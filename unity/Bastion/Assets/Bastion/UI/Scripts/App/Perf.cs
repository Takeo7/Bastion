using System;
using Bastion.Client.Net;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Bastion.UI.App
{
    /// <summary>
    /// How the game runs on each player's computer, told to the host (perf.ts of the 0.10.1): every ten seconds of play,
    /// one line with the frame rate and the refresh that caps it, the slowest frames, the time a frame takes on the main
    /// thread (its work, timed here, and apart what the frame waited) and on the graphics card (mean / 95th percentile,
    /// Unity's FrameTimingManager), the draw calls and
    /// triangles, the graphics card, the settings and the size; and one line when the player goes somewhere else
    /// (combate, menú). They go to the host's red.log by Red's report («[rend Ana] …»), so a partner's machine is measured
    /// without them doing anything. And the frames-per-second counter of Ajustes, in a corner.
    ///
    /// A frame costs a few reads and sums and a slot of a ring: no allocations. Out of focus, nothing is counted.
    /// </summary>
    public sealed class Perf : MonoBehaviour
    {
        /// <summary>Seconds of frames per line.</summary>
        const float Window = 10;
        /// <summary>After a change of view, scenes build and shaders compile: those frames wait.</summary>
        const float WarmUp = 2;
        /// <summary>On a change of view, what was measured of the last goes out if it was at least this long.</summary>
        const float Flush = 3;
        /// <summary>A frame this long is a hitch the player sees.</summary>
        const float Hitch = 0.05f;
        /// <summary>A gap this long is a pause (a hang, the window dragged): it is no frame.</summary>
        const float Pause = 1;
        /// <summary>Times kept per line: ten seconds at 240 Hz; beyond that the oldest are overwritten.</summary>
        const int Ring = 2400;

        /// <summary>The battle's scene (AppFlow's); any other is the menu.</summary>
        public string BattleScene = "Partida";

        /// <summary>The counter's label, on AppFlow's document; null, none.</summary>
        public Label Counter;

        readonly float[] intervals = new float[Ring];
        readonly float[] cpuTimes = new float[Ring];
        readonly float[] gpuTimes = new float[Ring];
        readonly float[] sorted = new float[Ring];
        readonly FrameTiming[] timing = new FrameTiming[1];
        ProfilerRecorder drawCalls;
        ProfilerRecorder triangles;

        string view = "";
        float warmUntil;
        bool announced = true;
        int frames;
        float spent;
        int hitches;
        int cpuCount;
        float cpuSum;
        float waitSum;
        int gpuCount;
        float gpuSum;
        double calls;
        double tris;
        // What capped the frames as this line's counting started: Sample says that, not what caps them as the line goes
        // (a menu's last line goes out once the battle is loaded, with the battle's cap: in 0.11.4, «menú 57 fps (tope
        // 144 Hz sin vsync)»).
        string capNote = "";

        int counterFrames;
        float counterFrom;

        /// <summary>
        /// The main thread's work in the last frame, in ms: from the start of the player loop's Initialization to the end
        /// of its PostLateUpdate (rendering included). The waits between frames (for the screen, for the frame cap) fall
        /// outside: Unity's own `cpuMainThreadFrameTime` counts them (24/10: a still menu at 60 fps read 14 ms).
        /// </summary>
        static double work;
        static long workFrom;

        /// <summary>The main thread's work in the last frame, in ms (Perfil shows it next to the markers).</summary>
        public static double Work => work;

        struct WorkStart { }
        struct WorkEnd { }

        /// <summary>The two stamps in the player loop, once (a capture's play mode keeps the loop from the last one).</summary>
        static void Hook()
        {
            var loop = PlayerLoop.GetCurrentPlayerLoop();
            for (var i = 0; i < loop.subSystemList.Length; i++)
            {
                var phase = loop.subSystemList[i];
                var subs = phase.subSystemList ?? new PlayerLoopSystem[0];
                if (Array.Exists(subs, x => x.type == typeof(WorkStart) || x.type == typeof(WorkEnd))) return;
                if (phase.type == typeof(UnityEngine.PlayerLoop.Initialization))
                {
                    var with = new PlayerLoopSystem[subs.Length + 1];
                    with[0] = new PlayerLoopSystem { type = typeof(WorkStart), updateDelegate = () => workFrom = System.Diagnostics.Stopwatch.GetTimestamp() };
                    Array.Copy(subs, 0, with, 1, subs.Length);
                    loop.subSystemList[i].subSystemList = with;
                }
                else if (phase.type == typeof(UnityEngine.PlayerLoop.PostLateUpdate))
                {
                    var with = new PlayerLoopSystem[subs.Length + 1];
                    Array.Copy(subs, with, subs.Length);
                    with[subs.Length] = new PlayerLoopSystem { type = typeof(WorkEnd), updateDelegate = () => { if (workFrom != 0) work = (System.Diagnostics.Stopwatch.GetTimestamp() - workFrom) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; } };
                    loop.subSystemList[i].subSystemList = with;
                }
            }
            PlayerLoop.SetPlayerLoop(loop);
        }

        void OnEnable()
        {
            Hook();
            drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            GameSettings.Changed += OnSettings;
            OnSettings();
        }

        void OnDisable()
        {
            drawCalls.Dispose();
            triangles.Dispose();
            GameSettings.Changed -= OnSettings;
        }

        /// <summary>The settings changed: the counter shows or goes, and the next line starts afresh with them.</summary>
        void OnSettings()
        {
            if (Counter != null) Ui.Show(Counter, GameSettings.ShowFps);
            if (view == "") return;
            if (spent >= Flush) Sample();
            Restart();
            warmUntil = Time.realtimeSinceStartup + WarmUp / 2;
            announced = false;
        }

        // ---------------------------------------------------------- changes of screen

        static Perf instance;
        string changing;
        float changeFrom, changeLongest;
        int changeFrames;
        // Before its window is up (Covered): what is still seen, La Lata going (the 0.14.3's measure of the preload's share).
        float coveredAt, openLongest;
        int openFrames, openSlow;
        bool covered;

        void Awake() => instance = this;

        /// <summary>
        /// A change of screen begins (AppFlow's loading window up, M2: Red's inventory of the waits): `what` («base → etapa»,
        /// «abrir»…) timed till End, with its longest frame and how many there were, a line to red.log. The frames the
        /// rest of Perf leaves out (WarmUp, those over Pause) are just the ones this counts.
        /// </summary>
        public static void Begin(string what)
        {
            if (instance == null) return;
            // One not over yet: said as cut short, not as done (the 0.14.2's review, point 3: a quit closed one).
            if (instance.changing != null) instance.Unfinished($"cortado por «{what}»");
            instance.changing = what;
            instance.changeFrom = Time.realtimeSinceStartup;
            instance.changeLongest = 0;
            instance.changeFrames = 0;
            instance.covered = false;
            instance.openLongest = 0;
            instance.openFrames = instance.openSlow = 0;
        }

        /// <summary>The change's window is going up (AppFlow.RaiseVeil): what came before it is said apart.</summary>
        public static void Covered()
        {
            var p = instance;
            if (p == null || p.changing == null || p.covered) return;
            p.covered = true;
            p.coveredAt = Time.realtimeSinceStartup;
        }

        /// <summary>The change is over (the new screen drawn, its window going): its line.</summary>
        public static void End()
        {
            var p = instance;
            if (p == null || p.changing == null) return;
            var took = Time.realtimeSinceStartup - p.changeFrom;
            var open = p.covered && p.openFrames > 0
                ? FormattableString.Invariant($"; antes de la hoja {p.coveredAt - p.changeFrom:0.00} s, {p.openFrames} fotogramas, el más largo {p.openLongest * 1000:0} ms, {p.openSlow} de 40 ms o más")
                : "";
            Send(FormattableString.Invariant($"cambio {p.changing}: {took:0.00} s, fotograma más largo {p.changeLongest * 1000:0} ms, {p.changeFrames} fotogramas{open}"));
            p.changing = null;
        }

        void Unfinished(string why)
        {
            Send(FormattableString.Invariant($"cambio {changing}: sin acabar, {why}, a los {Time.realtimeSinceStartup - changeFrom:0.00} s"));
            changing = null;
        }

        void OnApplicationQuit()
        {
            if (changing != null) Unfinished("al cerrar");
        }

        void Update()
        {
            var now = Time.realtimeSinceStartup;
            var dt = Time.unscaledDeltaTime;
            if (changing != null)
            {
                changeFrames++;
                changeLongest = Mathf.Max(changeLongest, dt);
                if (!covered)
                {
                    openFrames++;
                    openLongest = Mathf.Max(openLongest, dt);
                    if (dt >= 0.04f) openSlow++;
                }
            }
            FrameTimingManager.CaptureFrameTimings();
            Count(now);
            // Out of focus (another window on top, the partner's app beside it) nothing counts; back, half the warm-up.
            if (!Application.isFocused && !Application.isBatchMode)
            {
                warmUntil = Mathf.Max(warmUntil, now + WarmUp / 2);
                return;
            }
            var where = SceneManager.GetActiveScene().name == BattleScene ? "combate" : "menú";
            if (where != view)
            {
                if (view != "" && spent >= Flush) Sample();
                Restart();
                view = where;
                warmUntil = now + WarmUp;
                announced = false;
                return;
            }
            if (dt <= 0 || dt > Pause || now < warmUntil) return;
            if (!announced) Announce();
            intervals[frames % Ring] = dt * 1000;
            frames++;
            spent += dt;
            if (dt >= Hitch) hitches++;
            // The main thread's work, timed in the loop (with or without the frame timings); the rest of Unity's
            // main-thread frame was waiting (for the screen, Metal's next drawable on a Mac; for the frame cap), no work.
            var known = FrameTimingManager.GetLatestTimings(1, timing) > 0;
            var cpu = (float)work;
            if (cpu > 0 && cpu < Pause * 1000)
            {
                cpuTimes[cpuCount++ % Ring] = cpu;
                cpuSum += cpu;
                if (known) waitSum += Mathf.Max(0, (float)timing[0].cpuMainThreadFrameTime - cpu);
            }
            var gpu = known ? (float)timing[0].gpuFrameTime : 0;
            if (gpu > 0 && gpu < Pause * 1000)
            {
                gpuTimes[gpuCount++ % Ring] = gpu;
                gpuSum += gpu;
            }
            if (drawCalls.Valid) calls += drawCalls.LastValue;
            if (triangles.Valid) tris += triangles.LastValue;
            if (spent >= Window)
            {
                Sample();
                Restart();
            }
        }

        /// <summary>The counter in the corner: frames in the last second.</summary>
        void Count(float now)
        {
            counterFrames++;
            if (now - counterFrom < 1) return;
            if (Counter != null && GameSettings.ShowFps)
            {
                Counter.text = $"{Mathf.RoundToInt(counterFrames / (now - counterFrom))} FPS";
                if (Bastion.Client.GameInput.Touch)
                {
                    // With the finger, bottom left: top right the base's Menú and the battle's ≡ and mission card take the
                    // corner (Arturo's Duo, 8/11: «60 FPS» over «MENÚ»); the foot's left end is free on every screen.
                    Counter.style.top = StyleKeyword.Auto;
                    Counter.style.right = StyleKeyword.Auto;
                    Counter.style.left = 8;
                    Counter.style.bottom = 6;
                }
                // In the battle, beside the Menú tab; in the base, under its «Menú» plate, which it lay over (Arturo's note 13,
                // 28/11): wherever that plate is drawn.
                else
                {
                    // (Since the 0.14.19 neither has a band nor a «Menú» on top, Arturo's note 1 of 28/11: in the battle, the top
                    // left corner, over the busts' column, the only one with nothing in it (top right is the mission's card); in
                    // the base, the top right corner.)
                    var battle = SceneManager.GetActiveScene().name == BattleScene;
                    Counter.style.right = battle ? StyleKeyword.Auto : 8;
                    Counter.style.left = battle ? 12 : StyleKeyword.Auto;
                    var top = 8f;
                    if (!battle)
                        foreach (var doc in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                            if (doc.rootVisualElement?.Q(className: "strat-menu") is VisualElement plate && !float.IsNaN(plate.worldBound.yMax) && plate.worldBound.height > 0)
                                top = plate.worldBound.yMax + 6;
                    Counter.style.top = top;
                }
            }
            counterFrames = 0;
            counterFrom = now;
        }

        void Restart()
        {
            frames = 0;
            spent = 0;
            hitches = 0;
            cpuCount = 0;
            cpuSum = 0;
            waitSum = 0;
            gpuCount = 0;
            gpuSum = 0;
            calls = 0;
            tris = 0;
            capNote = CapNote(QualitySettings.vSyncCount, (float)Screen.currentResolution.refreshRateRatio.value, Application.targetFrameRate, GameSettings.ScreenCap);
        }

        /// <summary>Where the player went, once the view has settled: the graphics card, the settings, the size, the cores.</summary>
        void Announce()
        {
            announced = true;
            Send($"→ {view} · {Gpu()} · {GameSettings.Summary()} · {Size()} · {SystemInfo.processorCount} núcleos");
        }

        /// <summary>
        /// One line: frames per second and the refresh that caps them, the slowest frames, the main thread's time and the
        /// graphics card's (mean / 95th percentile), what was drawn per frame, and the machine and settings.
        /// </summary>
        void Sample()
        {
            if (frames == 0 || spent <= 0) return;
            var fps = Mathf.RoundToInt(frames / spent);
            var p95 = Percentile(intervals, Math.Min(frames, Ring), 0.95f);
            var slow = hitches > 0 ? $" · {hitches} {(hitches == 1 ? "tirón" : "tirones")}" : "";
            var cpu = cpuCount > 0 ? $"{Ms(cpuSum / cpuCount)}/{Ms(Percentile(cpuTimes, Math.Min(cpuCount, Ring), 0.95f))} ms (+{Ms(waitSum / cpuCount)} de espera)" : "n/d";
            var gpu = gpuCount > 0 ? $"{Ms(gpuSum / gpuCount)}/{Ms(Percentile(gpuTimes, Math.Min(gpuCount, Ring), 0.95f))} ms" : "n/d";
            var drawn = drawCalls.Valid ? $" · {Amount(calls / frames)} llamadas · {Amount(tris / frames)} tri" : "";
            Send($"{view} {fps} fps{capNote} · p95 {Ms(p95)} ms{slow} · cpu {cpu} · gpu {gpu}{drawn} · {Gpu()} · {GameSettings.Summary()} · {Size()}");
        }

        /// <summary>
        /// What caps the frames, for the line: the screen's sync («tope 144 Hz»), its refresh as a cap without the sync (the
        /// Mac in the battle with no cap: «tope 144 Hz sin vsync»), a cap («límite 60»), or nothing.
        /// </summary>
        public static string CapNote(int sync, float refresh, int rate, bool screen) =>
            sync > 0 && refresh > 0 ? $" (tope {Mathf.RoundToInt(refresh / sync)} Hz)" : screen && rate > 0 ? $" (tope {rate} Hz sin vsync)" : rate > 0 ? $" (límite {rate})" : "";

        /// <summary>One line to the host's red.log, tagged with this player's name (the host puts the address if there is none).</summary>
        static void Send(string text)
        {
            var link = NetLink.Instance;
            var name = (link.LastName ?? "").Trim();
            if (name.Length > 24) name = name.Substring(0, 24);
            link.Report($"[rend{(name.Length > 0 ? " " + name : "")}] {text}");
        }

        /// <summary>The `q` quantile of the first `n` values (copied, so the ring stays as it is).</summary>
        float Percentile(float[] values, int n, float q)
        {
            Array.Copy(values, sorted, n);
            Array.Sort(sorted, 0, n);
            return sorted[Math.Min(n - 1, (int)(n * q))];
        }

        static string Gpu()
        {
            var name = SystemInfo.graphicsDeviceName ?? "";
            return string.IsNullOrEmpty(name) ? "tarjeta desconocida" : name.Length > 48 ? name.Substring(0, 48) : name;
        }

        static string Size() => $"{Screen.width}×{Screen.height}";

        /// <summary>Milliseconds: a decimal under ten.</summary>
        static string Ms(float v) => v < 10 ? v.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : Mathf.RoundToInt(v).ToString();

        /// <summary>A count per frame: 412, 38 k, 1.1 M.</summary>
        static string Amount(double v)
        {
            if (v >= 1e6) return (v / 1e6).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " M";
            if (v >= 1e4) return Math.Round(v / 1e3) + " k";
            return Math.Round(v).ToString();
        }
    }
}
