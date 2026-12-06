using System;
using System.Linq;
using Bastion.Client;
using Bastion.Client.Effects;
using Bastion.Client.Map;
using Bastion.Client.Units;
using Bastion.Engine;
using UnityEditor;
using UnityEngine;

namespace Bastion.EditorTools
{
    /// <summary>
    /// A few of the battle's actions played on the units' figures and the effects, for strips in play mode (Shots
    /// -shotPlay): on a recorded state (BASTION_MAP, city-7 unless said) a soldier walks a move, shoots the nearest of
    /// the dead twice (a hit, then a critical that kills), lowers the weapon and throws a grenade. It starts a second
    /// in, as the strip's first frame is taken (Shots waits 10 frames: at 10 fps, a second):
    ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Shoot -shotPlay -shotCamera "Shot camera"
    ///     -shotFrames 90 -shotFps 10 -shotOut &lt;folder&gt;
    /// </summary>
    public static partial class CombatLab
    {
        static UnitViews units;
        static Fx fx;
        static GameState state;
        static Unit soldier;
        static Unit target;
        static Pos[] path;

        public static void Shoot()
        {
            if (Environment.GetEnvironmentVariable("BASTION_TINTE") == "1") Bastion.Client.Units.SquadTint.On = true;
            if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "city-7";
            state = Seen(MapLab.Golden(name));
            MapLab.Lighting(true);
            MapLab.Map(state, name);
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            // A soldier walks a move of four tiles or more, and one of the dead is put five or six tiles past where it
            // ends, on a tile it could walk to (the state is the lab's: nobody plays it).
            static int Off(Pos a, Pos b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
            soldier = state.Units.First(u => u.Alive && u.Team == "xcom" && !u.Objective);
            target = state.Units.Where(u => u.Alive && u.Team != "xcom" && !u.Objective).OrderBy(u => Off(u.Pos, soldier.Pos)).First();
            var start = soldier.Pos;
            var reach = Paths.ComputeReach(state, soldier, Paths.CostPerAp(soldier));
            var end = Paths.Destinations(state, soldier, reach).Where(d => Off(d.Pos, start) >= 4).OrderByDescending(d => Off(d.Pos, start)).ThenBy(d => d.Cost).First();
            path = Paths.BuildPath(state, soldier, reach, end.Pos).ToArray();
            var far = Paths.ComputeReach(state, soldier, Paths.MaxMoveCost(soldier) * 2);
            var spot = Paths.Destinations(state, soldier, far).Where(d => Off(d.Pos, end.Pos) is 5 or 6)
                .OrderByDescending(d => Off(d.Pos, start)).First().Pos;
            target.Pos = new Pos { X = spot.X, Y = spot.Y, Z = spot.Z };
            Debug.Log($"[combat] {name}: {soldier.Id} ({start.X},{start.Y}) walks {path.Length} tiles to ({end.Pos.X},{end.Pos.Y}) and shoots {target.Id} {target.Template} put at ({spot.X},{spot.Y})");

            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 800;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            // Over where it ends and the target (the walk comes into the picture), far enough off for both.
            var ends = MapSpace.TileToWorld(state, end.Pos);
            var aimed = MapSpace.TileToWorld(state, spot);
            MapSpace.Aim(camera, (ends + aimed) / 2, Mathf.Max(9, Vector3.Distance(ends, aimed) / MapSpace.Tile * 1.2f + 4));

            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// The same actions close up, on a plain floor (Gameplay reviews each figure's strips so, and from the game's camera):
        /// a soldier and one of the dead alone (BASTION_TEMPLATE, zombie unless said), the soldier walking three tiles and
        /// stopping four short of it; the camera at BASTION_DIST tiles (6 unless said; 24 is the game's). BASTION_AP=2: the
        /// walk as a dash; BASTION_PIES=1: its feet and root logged each frame of it and FeetAfter more ([pies]), for how far the
        /// planted foot slides.
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Close -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 110 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Close()
        {
            if (Environment.GetEnvironmentVariable("BASTION_TINTE") == "1") Bastion.Client.Units.SquadTint.On = true;
            if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
            state = Seen(MapLab.Golden("city-7"));
            MapLab.Lighting(true);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Suelo";
            floor.transform.position = MapSpace.World(12, 10);
            floor.transform.localScale = Vector3.one * 4;
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.42f, 0.42f, 0.44f) };
            UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
            string template = Environment.GetEnvironmentVariable("BASTION_TEMPLATE") ?? "zombie";
            soldier = state.Units.First(u => u.Alive && u.Team == "xcom");
            target = state.Units.FirstOrDefault(u => u.Alive && u.Template == template) ?? state.Units.First(u => u.Alive && u.Team != "xcom");
            soldier.Pos = new Pos { X = 8, Y = 10 };
            soldier.Facing = 0;
            target.Pos = new Pos { X = 15, Y = 10 };
            target.Facing = Math.PI;
            state.Units = new System.Collections.Generic.List<Unit> { soldier, target };
            path = new[] { new Pos { X = 9, Y = 10 }, new Pos { X = 10, Y = 10 }, new Pos { X = 11, Y = 10 } };
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 400;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            float distance = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d) ? d : 6;
            // From the south, the row across the picture: the soldier on the left, the dead on the right. BASTION_VIEW=side:
            // low and from the side, a figure a third of the picture's height (Gameplay's strips that close an animation).
            var middle = (MapSpace.World(11, 10) + MapSpace.World(15, 10)) / 2;
            if (Environment.GetEnvironmentVariable("BASTION_VIEW") == "side")
            {
                camera.fieldOfView = 40;
                camera.transform.position = middle + new Vector3(0, 1.3f, -6.5f);
                camera.transform.LookAt(middle + Vector3.up * 0.95f);
            }
            else MapSpace.Aim(camera, middle + Vector3.up * 0.9f, distance, 0);
            Debug.Log($"[combat] close: {soldier.Id} and {target.Id} {target.Template}, the camera {distance} tiles off");
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>Seconds Close's [pies] go on once the walk is there (BASTION_PIES=1).</summary>
        const float FeetAfter = 0.8f;

        /// <summary>The play-mode sequence the setup chose (Shoot's and Close's: Play).</summary>
        static Func<Awaitable> sequence;

        /// <summary>
        /// BASTION_MEDIR=salto (the 3D review's M-1, M-2, A-13, A-17 and A-26; 10/11): every frame till play ends, for each of
        /// `ids` drawn, a line [salto]: its head and its hips over its feet (m), and its feet from `body`'s chest along the
        /// ground (tiles; while that body is drawn). At 30 fps, a clip over the whole body that cuts in moves the head tens of
        /// centimetres in a line.
        /// </summary>
        static async void Jumps(Func<System.Collections.Generic.IEnumerable<string>> ids, string body)
        {
            if (Environment.GetEnvironmentVariable("BASTION_MEDIR") != "salto") return;
            try
            {
                while (Application.isPlaying && units != null)
                {
                    await Awaitable.NextFrameAsync();
                    if (units == null) return;
                    var lying = body != null ? Figures.FeetOf(body) : null;
                    var chest = lying != null && lying.gameObject.activeInHierarchy ? units.Chest(body) : (Vector3?)null;
                    foreach (string id in ids())
                    {
                        var feet = Figures.FeetOf(id);
                        if (feet == null || !feet.gameObject.activeInHierarchy) continue;
                        var a = feet.GetComponentInChildren<Animator>();
                        var hips = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Hips) : null;
                        string near = chest is Vector3 c && id != body ? FormattableString.Invariant($" chest {new Vector2(feet.position.x - c.x, feet.position.z - c.z).magnitude / MapSpace.Tile:0.00}") : "";
                        Debug.Log(FormattableString.Invariant($"[salto] {Time.time:0.000} {id} head {units.Head(id).y - feet.position.y:0.000} hips {(hips != null ? hips.position.y - feet.position.y : 0):0.000}{near}"));
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>
        /// The state with the squad seen, as the strips have always had it: unseen (GameState.Concealed, as a mission
        /// starts) it goes crouched, Ana's #1 of 1/11. BASTION_OCULTOS=1 keeps it unseen.
        /// </summary>
        static GameState Seen(GameState s)
        {
            if (Environment.GetEnvironmentVariable("BASTION_OCULTOS") != "1") s.Concealed = false;
            return s;
        }

        /// <summary>
        /// A plain floor round tile (12, 10) of city-7's state with these of its units alone, each where it is put, and the
        /// camera low from the side on tiles `from` to `to` (Gameplay's strips that close an animation).
        /// </summary>
        static void Plain(Func<Unit, bool> keep, int from, int to)
        {
            if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
            state = Seen(MapLab.Golden("city-7"));
            MapLab.Lighting(true);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Suelo";
            floor.transform.position = MapSpace.World(12, 10);
            floor.transform.localScale = Vector3.one * 4;
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.42f, 0.42f, 0.44f) };
            UnityEngine.Object.DestroyImmediate(floor.GetComponent<Collider>());
            state.Units = state.Units.Where(keep).ToList();
            // The state as open as the floor drawn (city-7 has walls on row 10): what a body falls across (UnitViews.Blows) finds room.
            for (int y = 0; y < Mathf.Min(state.Height, 24); y++)
                for (int x = 0; x < Mathf.Min(state.Width, 28); x++)
                {
                    int i = y * state.Width + x;
                    state.Tiles[i] = TileKinds.Floor;
                    if (state.Elev != null && i < state.Elev.Count) state.Elev[i] = 0;
                    if (state.Decor != null && i < state.Decor.Count) state.Decor[i] = 0;
                }
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 400;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            var middle = (MapSpace.World(from, 10) + MapSpace.World(to, 10)) / 2;
            camera.fieldOfView = 40;
            // (BASTION_DIST: the game's camera that many tiles off, 24 unless said; 9 its nearest.)
            float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 24;
            // (BASTION_VIEW=norte: low from the north, as referencia.html?map=plaza's films are, the sun's side.)
            string view = Environment.GetEnvironmentVariable("BASTION_VIEW");
            if (view == "game") MapSpace.Aim(camera, middle, off);
            else
            {
                camera.transform.position = middle + new Vector3(0, 1.3f, view == "norte" ? 6.5f : -6.5f);
                camera.transform.LookAt(middle + Vector3.up * 0.95f);
            }
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// The walk (Gameplay 26/10, A1: unitViews.ts walkRun): two soldiers on a plain floor, one coming down from (20, 12)
        /// round the corner at (20, 15) and west along row 15, the other east along it from (12, 15), passing each other on
        /// (15–17, 15) (`passes`: each to its right). BASTION_VIEW=game the game's camera BASTION_DIST tiles off (24), else 8.
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Andar -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 110 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Andar()
        {
            var first = MapLab.Golden("city-7");
            var ids = first.Units.Where(u => u.Alive && u.Team == "xcom").Select(u => u.Id).Take(2).ToList();
            Plain(u => ids.Contains(u.Id), 14, 20);
            var a = Put(state.Units.First(u => u.Id == ids[0]), 20, 12, -Math.PI / 2);
            var b = Put(state.Units.First(u => u.Id == ids[1]), 12, 15, 0);
            // (BASTION_OTRA=blade: «Dos manos», both with a machete and that one at the other hip.)
            if (Environment.GetEnvironmentVariable("BASTION_OTRA") is string second && second != "") a.Arms = b.Arms = new Arms { Primary = "assaultRifle", Melee = "machete", Second = second };
            var camera = GameObject.Find("Shot camera").GetComponent<Camera>();
            float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 24;
            MapSpace.Aim(camera, MapSpace.World(17, 15), Environment.GetEnvironmentVariable("BASTION_VIEW") == "game" ? off : 8);
            Pos P(int x, int y) => new Pos { X = x, Y = y };
            var pathA = new[] { P(20, 13), P(20, 14), P(20, 15), P(19, 15), P(18, 15), P(17, 15), P(16, 15), P(15, 15), P(14, 15) };
            var passA = pathA.Select(p => p.Y == 15 && p.X >= 15 && p.X <= 17).ToArray();
            var pathB = new[] { P(13, 15), P(14, 15), P(15, 15), P(16, 15), P(17, 15), P(18, 15), P(19, 15) };
            var passB = pathB.Select(p => p.X >= 15 && p.X <= 17).ToArray();
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[combat] {Time.time:0.00} s: walk");
                    var one = units.MoveAlong(a.Id, pathA, 1, 1, null, passA);
                    var two = units.MoveAlong(b.Id, pathB, 1, 1, null, passB);
                    // (Each frame of the walk, [andar] cerca: how far apart their roots are along the floor, tiles; the 3D review's
                    // A-25, 10/11: two crossing went half into each other.)
                    while (!one.IsCompleted || !two.IsCompleted)
                    {
                        var gap = units.Feet(a.Id) - units.Feet(b.Id);
                        gap.y = 0;
                        Debug.Log(FormattableString.Invariant($"[andar] cerca {Time.time:0.000} {gap.magnitude / MapSpace.Tile:0.000}"));
                        await Awaitable.NextFrameAsync();
                    }
                    await one;
                    await two;
                    Debug.Log($"[combat] {Time.time:0.00} s: there, {units.Feet(a.Id)} and {units.Feet(b.Id)}");
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
        }

        /// <summary>
        /// Soldiers with no gun (Arturo, 1/11: nobody starts with a pistol; Arms.Pistol false, nothing from the Armería): one
        /// with the knife on row 9, one with the machete on row 11, waiting, walking four tiles east, running six, waiting
        /// again. The camera low from the side (on the start, BASTION_TRAMO=inicio, or the end, final; else the middle), or
        /// the game's (BASTION_VIEW=game, BASTION_DIST tiles off).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Desarmado -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 110 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Desarmado()
        {
            var first = MapLab.Golden("city-7");
            var ids = first.Units.Where(u => u.Alive && u.Team == "xcom").Select(u => u.Id).Take(2).ToList();
            string stretch = Environment.GetEnvironmentVariable("BASTION_TRAMO");
            Plain(u => ids.Contains(u.Id), stretch == "inicio" ? 6 : stretch == "final" ? 16 : 8, stretch == "inicio" ? 8 : 18);
            var a = Put(state.Units.First(u => u.Id == ids[0]), 7, 9, 0);
            var b = Put(state.Units.First(u => u.Id == ids[1]), 7, 11, 0);
            a.Arms = new Arms { Pistol = false };
            b.Arms = new Arms { Pistol = false, Melee = "machete" };
            Pos P(int x, int y) => new Pos { X = x, Y = y };
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: walk");
                    var one = units.MoveAlong(a.Id, Enumerable.Range(8, 4).Select(x => P(x, 9)).ToList(), 1, 1);
                    var two = units.MoveAlong(b.Id, Enumerable.Range(8, 4).Select(x => P(x, 11)).ToList(), 1, 1);
                    await one;
                    await two;
                    await Awaitable.WaitForSecondsAsync(0.8f);
                    Debug.Log($"[combat] {Time.time:0.00} s: run");
                    one = units.MoveAlong(a.Id, Enumerable.Range(12, 6).Select(x => P(x, 9)).ToList(), 2, 1);
                    two = units.MoveAlong(b.Id, Enumerable.Range(12, 6).Select(x => P(x, 11)).ToList(), 2, 1);
                    await one;
                    await two;
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
        }

        /// <summary>
        /// A molotov (Arturo, 1/11): a soldier with no gun at (9, 10) throws one at (14, 10), the bottle lit in its hand and
        /// tumbling in its arc (UnitViews.ThrowMotion's held, Fx.MolotovArc); where it breaks a flash and sparks, and the
        /// 3×3 round it burns (FireView.Light) three seconds, then goes out (FireView.Out). Camera as Desarmado's.
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Molotov -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 100 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Molotov()
        {
            var first = MapLab.Golden("city-7");
            string id = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            Plain(u => u.Id == id, 9, 14);
            var soldier = Put(state.Units.First(u => u.Id == id), 9, 10, 0);
            soldier.Arms = new Arms { Pistol = false };
            var target = new Pos { X = 14, Y = 10 };
            var fire = new Fire { Id = "m1", Source = target.Y * state.Width + target.X, Turns = 2 };
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) fire.Tiles.Add((target.Y + dy) * state.Width + target.X + dx);
            FireView.Make(new GameObject("Mapa").transform, state);
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1);
                    var to = MapSpace.TileToWorld(state, target, 0.2f);
                    units.Face(id, to);
                    await Awaitable.WaitForSecondsAsync(0.25f);
                    Debug.Log($"[combat] {Time.time:0.00} s: throw");
                    bool landed = false;
                    async Awaitable Arc()
                    {
                        await fx.MolotovArc(units.ThrowHand(id), to);
                        landed = true;
                        fx.MuzzleFlash(to + Vector3.up * 0.3f, Fx.Hex(0xff9a40));
                        fx.Sparks(to + Vector3.up * 0.2f, Fx.Hex(0xffb060), 18);
                        state.Fires = new System.Collections.Generic.List<Fire> { fire };
                        FireView.Current?.Light(state, fire);
                        Debug.Log($"[combat] {Time.time:0.00} s: broken, burning");
                    }
                    await units.ThrowMotion(id, () => _ = Arc(), default, "molotov");
                    while (!landed) await Awaitable.NextFrameAsync();
                    await Awaitable.WaitForSecondsAsync(3);
                    FireView.Current?.Out(fire.Id);
                    Debug.Log($"[combat] {Time.time:0.00} s: out");
                    await Awaitable.WaitForSecondsAsync(3);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
        }

        /// <summary>
        /// A siege's door as the dead beat on it (Gameplay 27/10, D2: unitViews.ts smash, doors.ts knock and WEAR): on the
        /// base's map (step2/bastion-siege), one of the dead at (17, 5) strikes the gate at (17, 6) BASTION_GOLPES times (5),
        /// 4 of its 18 a blow, a second apart: its leaf shakes, ajar, leant and sagging as it gives. The game's camera
        /// BASTION_DIST tiles off (8), or low from the north (BASTION_VIEW=norte).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Asedio -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 80 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Asedio()
        {
            if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
            state = Seen(MapLab.Golden("../step2/bastion-siege"));
            var dead = MapLab.Golden("city-7").Units.First(u => u.Alive && u.Template == "zombie");
            dead.Pos = new Pos { X = 17, Y = 5, Z = 0 };
            dead.Facing = 0;
            state.Units = new System.Collections.Generic.List<Unit> { dead };
            MapLab.Lighting(true);
            MapLab.Map(state, "bastion");
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 800;
            camera.fieldOfView = 40;
            var gate = new Pos { X = 17, Y = 6, Z = 0 };
            float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 8;
            var at = MapSpace.TileToWorld(state, gate);
            if (Environment.GetEnvironmentVariable("BASTION_VIEW") == "norte")
            {
                camera.transform.position = at + new Vector3(1.2f, 1.6f, 4.5f);
                camera.transform.LookAt(at + Vector3.up * 1.2f);
            }
            else MapSpace.Aim(camera, at, off);
            int blows = int.TryParse(Environment.GetEnvironmentVariable("BASTION_GOLPES"), out int n) ? n : 5;
            int node = Bastion.Engine.Grid.NodeOf(state, gate);
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1);
                    for (int k = 0; k < blows; k++)
                    {
                        int left = Math.Max(0, state.Breakables[node] - 4);
                        state.Breakables[node] = left;
                        Debug.Log($"[asedio] {Time.time:0.00} s: blow {k + 1}, {left} left; gate tile {node}; {MapView.Current?.Doors}");
                        await units.Smash(dead.Id, gate);
                        fx.Smash(MapSpace.TileToWorld(state, gate, 1.65f), "door", left <= 0);
                        await Awaitable.WaitForSecondsAsync(1);
                    }
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// The steps that aren't on the flat (Gameplay 27/10, C2: unitViews.ts walk's stairs, sill, offSill, ladder and drop):
        /// a soldier with a rifle on BASTION_MAP (torre unless said) goes, by the engine's paths, to each of BASTION_RUTA's
        /// places in turn ("x,y,z;x,y,z": unless said, up the ladder by the door to the first storey, out of a window to the
        /// ground, and back). The game's camera over the map's middle, BASTION_DIST tiles off (14), BASTION_AT=x,y another
        /// middle; the cutaway following the soldier. BASTION_DESDE=x,y,z where it starts; BASTION_MUERTO=x,y one of the
        /// map's dead standing there; BASTION_FOG=1 the fog of war.
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Pasos -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 200 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Pasos()
        {
            if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "torre";
            // BASTION_GENERAR=biome,seed[,kind]: the mission referencia.html?biome=…&seed=…&kind=… makes (reference.ts), not a recorded one.
            var made = Environment.GetEnvironmentVariable("BASTION_GENERAR")?.Split(',');
            state = Seen(made != null && made.Length >= 2
                ? Setup.CreateMission(new MissionOptions
                {
                    Map = new MapSource { Kind = MapSourceKinds.Generated, Biome = made[0], Seed = int.Parse(made[1]) },
                    Slots = new System.Collections.Generic.List<int> { 0 },
                    Rng = new Rng((uint)int.Parse(made[1])),
                    Kind = made.Length > 2 ? made[2] : "elimination",
                    Difficulty = 3,
                })
                : MapLab.Golden(name));
            Debug.Log($"[pasos] {state.MapId} {state.Width}x{state.Height}: {string.Join(" ", state.Tiles.GroupBy(t => t).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}"))}; units {state.Units.Count}");
            soldier = state.Units.First(u => u.Alive && u.Team == "xcom");
            soldier.Template = "rookie";
            soldier.Arms = new Arms { Primary = "assaultRifle" };
            var dead = state.Units.FirstOrDefault(u => u.Alive && u.Team != "xcom" && u.Template == "zombie");
            state.Units = new System.Collections.Generic.List<Unit> { soldier };
            // BASTION_MUERTO=x,y[,z]: one of the map's dead there too, standing still (who is seen inside: Ana's #5).
            if (dead != null && Environment.GetEnvironmentVariable("BASTION_MUERTO")?.Split(',').Select(int.Parse).ToArray() is int[] place && place.Length >= 2)
            {
                dead.Pos = new Pos { X = place[0], Y = place[1], Z = place.Length > 2 ? place[2] : 0 };
                state.Units.Add(dead);
            }
            // BASTION_DESDE=x,y,z: where it starts.
            if (Environment.GetEnvironmentVariable("BASTION_DESDE")?.Split(',').Select(int.Parse).ToArray() is int[] start && start.Length >= 2)
                soldier.Pos = new Pos { X = start[0], Y = start[1], Z = start.Length > 2 ? start[2] : 0 };
            // BASTION_NOCHE=1: by night, with its street lights (NightLights); BASTION_FRENTE, its facing (radians, 0.10.1's).
            bool dark = Environment.GetEnvironmentVariable("BASTION_NOCHE") == "1";
            if (dark && state.Mission != null) state.Mission.Night = true;
            if (Environment.GetEnvironmentVariable("BASTION_FRENTE") is string facing) soldier.Facing = double.Parse(facing, System.Globalization.CultureInfo.InvariantCulture);
            Bastion.Client.NightLights.StateForLab = state;
            MapLab.Lighting(!dark);
            var view = MapLab.Map(state, name);
            var cutaway = view.GetComponent<Cutaway>();
            if (cutaway != null) cutaway.Focus.selected = soldier.Id;
            // BASTION_FOG=1: the fog of war as the squad sees (its lit tiles' glow by night too); BASTION_FOG_ALL=1, all in sight
            // as referencia.html has it.
            if (Environment.GetEnvironmentVariable("BASTION_FOG") == "1")
            {
                var fog = new GameObject("Niebla").AddComponent<Fog>();
                fog.Reset(state);
                fog.Show(state, true);
                if (Environment.GetEnvironmentVariable("BASTION_FOG_ALL") == "1") fog.SeeAll();
                Debug.Log($"[pasos] fog: night {Bastion.Client.Mood.IsNight}, {state.Lights?.Count ?? 0} lights, {Los.LitMask(state).Count(b => b)} lit");
            }
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 800;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 10;
            var middle = Environment.GetEnvironmentVariable("BASTION_AT")?.Split(',').Select(int.Parse).ToArray() ?? new[] { state.Width / 2, state.Height / 2 };
            MapSpace.Aim(camera, MapSpace.World(middle[0], middle[1]), off);
            // BASTION_CAMARA=x,y,z,lx,ly,lz: the camera there looking there, fixed (0.10.1's frame, tiles: as a referencia.html setup puts it).
            var fixedAt = Environment.GetEnvironmentVariable("BASTION_CAMARA")?.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if (fixedAt != null && fixedAt.Length == 6)
            {
                camera.fieldOfView = 40;
                camera.transform.position = new Vector3(fixedAt[0], fixedAt[1], -fixedAt[2]) * MapSpace.Tile;
                camera.transform.LookAt(new Vector3(fixedAt[3], fixedAt[4], -fixedAt[5]) * MapSpace.Tile);
            }
            // (Every ladder on the ground that isn't a flight of stairs, and the floor beside it a storey up: to find one.)
            for (int i = 0; i < state.Tiles.Count; i++)
            {
                var at = new Pos { X = i % state.Width, Y = i / state.Width, Z = 0 };
                if (state.Tiles[i] != TileKinds.Ladder || Flights.FlightAt(state, at) != null) continue;
                var tops = Bastion.Engine.Grid.Dirs4.Select(d => new Pos { X = at.X + d.X, Y = at.Y + d.Y, Z = 1 }).Where(p => Bastion.Engine.Grid.InBounds(state, p.X, p.Y) && Bastion.Engine.Grid.CanStandOn(Bastion.Engine.Grid.KindAt(state, p)));
                Debug.Log($"[pasos] ladder at {at.X},{at.Y}: up to {string.Join(" ", tops.Select(p => $"{p.X},{p.Y},1"))}");
            }
            // ("arriba": the nearest floor a storey up; "abajo", back where it started.)
            var home = soldier.Pos;
            var route = (Environment.GetEnvironmentVariable("BASTION_RUTA") ?? "10,4,1;9,8,0;1,18,0").Split(';')
                .Select(p => p == "arriba" ? null : p == "abajo" ? home : p.Split(',').Select(int.Parse).ToArray() is int[] v ? new Pos { X = v[0], Y = v[1], Z = v.Length > 2 ? v[2] : 0 } : null).ToList();
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    // (With the fog, the dead as the game shows them: only those in the squad's sight.)
                    if (Environment.GetEnvironmentVariable("BASTION_FOG") != "1") Reveal();
                    // (BASTION_AT unsaid: the camera after the soldier, as the game's follows the one it moves.)
                    bool done = false;
                    if (Environment.GetEnvironmentVariable("BASTION_AT") == null && fixedAt == null)
                        _ = Follow();
                    async Awaitable Follow()
                    {
                        while (!done)
                        {
                            MapSpace.Aim(camera, units.Feet(soldier.Id), off);
                            await Awaitable.NextFrameAsync();
                        }
                    }
                    await Awaitable.WaitForSecondsAsync(1);
                    foreach (var asked in route)
                    {
                        var reach = Paths.ComputeReach(state, soldier, 999);
                        var to = asked ?? Paths.Destinations(state, soldier, reach).Where(d => d.Pos.Z == 1).OrderBy(d => d.Cost).Select(d => d.Pos).FirstOrDefault() ?? soldier.Pos;
                        var path = Paths.BuildPath(state, soldier, reach, to);
                        if (path == null || path.Count == 0)
                        {
                            var near = Paths.Destinations(state, soldier, reach).Where(d => d.Pos.Z == to.Z).OrderBy(d => Math.Abs(d.Pos.X - to.X) + Math.Abs(d.Pos.Y - to.Y)).Take(6);
                            Debug.LogWarning($"[pasos] no way to {to.X},{to.Y},{to.Z} ({reach.Cost.Count} reached); nearest there: {string.Join(" ", near.Select(d => $"{d.Pos.X},{d.Pos.Y},{d.Pos.Z}"))}");
                            continue;
                        }
                        Debug.Log($"[pasos] {Time.time:0.00} s: to {to.X},{to.Y},{to.Z}: {units.StepsOf(soldier.Pos, path)}");
                        await units.MoveAlong(soldier.Id, path, 1, 1, at => Debug.Log($"[pasos] step {Time.time:0.00}"));
                        soldier.Pos = new Pos { X = to.X, Y = to.Y, Z = to.Z };
                        Debug.Log($"[pasos] {Time.time:0.00} s: there, {units.Feet(soldier.Id)}");
                        await Awaitable.WaitForSecondsAsync(0.5f);
                    }
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                    done = true;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// A body that gets up as one of the dead (Gameplay 27/10, D4: unitViews.ts reanimate): a soldier at (11, 10) shot dead
        /// from two tiles west 0.8 s in, a second later risen as a zombie out of its body's death played backwards: as the
        /// engine makes it (Rules.RisenUnit), with that soldier's look, so the soldier dead (Ana's #5, 1/11). On a plain
        /// floor, the camera low (BASTION_VIEW: norte, game).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Levanta -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 50 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Levanta()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            var risen = first.Units.First(u => u.Alive && u.Template == "zombie");
            Plain(u => u.Id == soldierId, 10, 13);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 11, 10, 0);
            soldier.Template = "rookie";
            soldier.Arms = new Arms { Primary = "assaultRifle" };
            soldier.Appearance ??= new Appearance();
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Jumps(() => new[] { soldier.Id, "r1" }, null);
                    await Awaitable.WaitForSecondsAsync(0.8f);
                    Debug.Log($"[combat] {Time.time:0.00} s: dies");
                    units.StruckFrom(soldier.Id, units.Feet(soldier.Id) + Vector3.left * 2 * MapSpace.Tile);
                    await units.Die(soldier.Id);
                    soldier.Alive = false;
                    await Awaitable.WaitForSecondsAsync(1);
                    risen.Id = "r1";
                    risen.Pos = new Pos { X = soldier.Pos.X, Y = soldier.Pos.Y, Z = 0 };
                    risen.Facing = soldier.Facing;
                    risen.Name = Rules.RisenName(soldier);
                    risen.RisenFrom = soldier.Id;
                    risen.Appearance = Bastion.Net.Json.Read<Appearance>(Bastion.Net.Json.Write(soldier.Appearance));
                    state.Units.Add(risen);
                    Debug.Log($"[combat] {Time.time:0.00} s: rises");
                    await units.Reanimate(soldier.Id, risen.Id);
                    Debug.Log($"[combat] {Time.time:0.00} s: up");
                    await Awaitable.WaitForSecondsAsync(1);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
        }

        /// <summary>
        /// A weapon from the backpack taken in hand (Gameplay 27/10, D3: unitViews.ts equip): a soldier with the assault rifle
        /// takes a pump shotgun a second in (its Unit.arms changed and shown: Sync). On a plain floor, the camera low
        /// (BASTION_VIEW: norte, game).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Cambiar -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 30 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Cambiar()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            Plain(u => u.Id == soldierId, 10, 13);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 11, 10, 0);
            soldier.Template = "rookie";
            soldier.Arms = new Arms { Primary = "assaultRifle" };
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[combat] {Time.time:0.00} s: takes the shotgun");
                    soldier.Arms = new Arms { Primary = "pumpShotgun" };
                    units.Sync(state);
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
        }

        /// <summary>
        /// A search (Gameplay 27/10, C3: unitViews.ts rummage): a soldier with a rifle searches the tile ahead of it twice,
        /// a second apart. On a plain floor, the camera low (BASTION_VIEW: norte, game).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Registrar -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 40 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Registrar()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            Plain(u => u.Id == soldierId, 10, 13);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 11, 10, 0);
            soldier.Template = "rookie";
            soldier.Arms = new Arms { Primary = "assaultRifle" };
            // (Each frame, [registrar]: the barrel's rise over the level, degrees, and the left palm over the feet, m; the 3D
            // review's A-18, 10/11.)
            bool done = false;
            async Awaitable Watch()
            {
                while (!done)
                {
                    await Awaitable.NextFrameAsync();
                    var rig = units.transform.Find(soldier.Id)?.GetComponentInChildren<Animator>();
                    var gun = units.CarriedForLab(soldier.Id).FirstOrDefault(c => c.drawn).model;
                    if (rig == null || !rig.isHuman || gun == null || !(rig.GetBoneTransform(HumanBodyBones.LeftHand) is Transform hand)) continue;
                    float up = Mathf.Asin(Mathf.Clamp(gun.forward.y, -1, 1)) * Mathf.Rad2Deg;
                    Debug.Log(FormattableString.Invariant($"[registrar] {Time.time:0.000} up {up:0.0} L {hand.position.y - units.Feet(soldier.Id).y:0.000}"));
                }
            }
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    _ = Watch();
                    await Awaitable.WaitForSecondsAsync(1);
                    for (int k = 0; k < 2; k++)
                    {
                        Debug.Log($"[combat] {Time.time:0.00} s: searches");
                        await units.Rummage(soldier.Id, MapSpace.World(12, 10));
                        await Awaitable.WaitForSecondsAsync(1);
                    }
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
                finally
                {
                    done = true;
                }
            };
        }

        /// <summary>
        /// The dead's blow (Gameplay 26/10, A5: unitViews.ts lunge): one of the dead beside a soldier strikes it (a step in
        /// and back), then bites as one that kills and would eat, with nothing eating after: it holds on 2 s and lets go.
        /// On a plain floor, the camera low (BASTION_VIEW: norte, game).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Mordisco -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 80 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Mordisco()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            string deadId = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            Plain(u => u.Id == soldierId || u.Id == deadId, 10, 13);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 11, 10, 0);
            target = Put(state.Units.First(u => u.Id == deadId), 12, 10, Math.PI);
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1);
                    var home = units.Feet(target.Id);
                    Debug.Log($"[combat] {Time.time:0.00} s: strikes");
                    await units.Lunge(target.Id, soldier.Id, false, () =>
                        Debug.Log($"[combat] {Time.time:0.00} s: lands, {(units.Feet(target.Id) - home).magnitude / MapSpace.Tile:0.00} tiles in"));
                    // (As the game's damage event, once the lunge is back: unitViews.ts lunge resolves as the blow lands.)
                    Debug.Log($"[combat] {Time.time:0.00} s: hit react");
                    _ = units.HitReact(soldier.Id, 1);
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[combat] {Time.time:0.00} s: bites, back by {(units.Feet(target.Id) - home).magnitude / MapSpace.Tile:0.00}");
                    await units.Lunge(target.Id, soldier.Id, true, () => _ = units.HitReact(soldier.Id, 1));
                    Debug.Log($"[combat] {Time.time:0.00} s: holds, {(units.Feet(target.Id) - home).magnitude / MapSpace.Tile:0.00} tiles in");
                    // (Its chest and head ahead of its feet, and the soldier's chest from its feet, along the way it bites: tiles.)
                    var way = (units.Feet(soldier.Id) - home).normalized;
                    float Ahead(Vector3 p) => Vector3.Dot(p - home, way) / MapSpace.Tile;
                    Debug.Log($"[combat] holding: feet {Ahead(units.Feet(target.Id)):0.00}, chest {Ahead(units.Chest(target.Id)):0.00}, head {Ahead(units.Head(target.Id)):0.00}; the soldier's chest {Ahead(units.Chest(soldier.Id)):0.00}, head {Ahead(units.Head(soldier.Id)):0.00}");
                    await Awaitable.WaitForSecondsAsync(3.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done, {(units.Feet(target.Id) - home).magnitude / MapSpace.Tile:0.00} tiles in");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
        }

        /// <summary>
        /// Eating the fallen (Ana, 1/11, #6 and #7): on a plain floor, one of the dead at (12, 10) bites the soldier at (11, 10)
        /// dead and eats it (UnitViews.Die and Feed, as UI's event player does), the others of the dead as BASTION_JUNTO
        /// lists them (x,y;…: (11,9);(12,11);(13,12) unless said) joining in (CanJoinFeed, JoinFeed) or reaching for it
        /// (ReachFor) within two tiles; then the battle going on (one of them walking off, a Sync every 0.7 s, as each event
        /// brings one) for BASTION_SEGUNDOS (6), and up (StandUpFed); BASTION_LEVANTA=1, the body getting up as one of the
        /// dead instead (a Chillón's, Reanimate) while they eat. It logs how far each eater is from the body's chest and
        /// whether the body is drawn. The camera low from the south (BASTION_VIEW: norte, game).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Devorar -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 120 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Devorar()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            var deadIds = first.Units.Where(u => u.Alive && u.Template == "zombie").Select(u => u.Id).ToList();
            var others = (Environment.GetEnvironmentVariable("BASTION_JUNTO") ?? "11,9;12,11;13,12").Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Split(',').Select(int.Parse).ToArray()).ToList();
            var keep = new System.Collections.Generic.HashSet<string>(deadIds.Take(1 + others.Count + 2)) { soldierId };
            Plain(u => keep.Contains(u.Id), 10, 13);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 11, 10, 0);
            var dead = state.Units.Where(u => u.Team != "xcom").ToList();
            target = Put(dead[0], 12, 10, -Math.PI / 2);
            for (int k = 0; k < others.Count && k + 1 < dead.Count; k++) Put(dead[k + 1], others[k][0], others[k][1], -Math.PI / 2);
            // (One more, off at (15, 12), that walks by later: an event of the battle going on.)
            var walker = dead.Count > others.Count + 1 ? Put(dead[others.Count + 1], 15, 12, Math.PI) : null;
            // (And one kept off the floor for the body to get up as, BASTION_LEVANTA=1.)
            var risen = dead.Count > others.Count + 2 ? dead[others.Count + 2] : null;
            bool rises = Environment.GetEnvironmentVariable("BASTION_LEVANTA") == "1" && risen != null;
            if (risen != null) state.Units.Remove(risen);
            float seconds = float.TryParse(Environment.GetEnvironmentVariable("BASTION_SEGUNDOS"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sec) ? sec : 6;
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    Jumps(() => dead.Take(1 + others.Count).Select(u => u.Id).Concat(risen != null ? new[] { risen.Id } : new string[0]).Append(soldier.Id), soldier.Id);
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[devorar] {Time.time:0.00} s: bites");
                    await units.Lunge(target.Id, soldier.Id, true, () => _ = units.HitReact(soldier.Id, 1));
                    soldier.Alive = false;
                    soldier.Hp = 0;
                    var fall = units.Die(soldier.Id);
                    var eat = units.Feed(target.Id, soldier.Id);
                    var joined = new System.Collections.Generic.List<Awaitable>();
                    foreach (var u in dead.Skip(1).Take(others.Count))
                    {
                        if (units.CanJoinFeed(u.Id, soldier.Id)) joined.Add(units.JoinFeed(u.Id, soldier.Id));
                        else if (Math.Max(Math.Abs(u.Pos.X - soldier.Pos.X), Math.Abs(u.Pos.Y - soldier.Pos.Y)) <= 2) joined.Add(units.ReachFor(u.Id, soldier.Id));
                    }
                    await fall;
                    await eat;
                    foreach (var j in joined) await j;
                    Debug.Log($"[devorar] {Time.time:0.00} s: eating; {Eaters()}");
                    units.Sync(state);
                    for (float t = 0; t < seconds; t += 0.7f)
                    {
                        if (walker != null && t >= 1.4f && t < 2.1f)
                        {
                            var from = walker.Pos;
                            var path = new[] { new Pos { X = 15, Y = 13 }, new Pos { X = 16, Y = 13 } };
                            walker.Pos = path[path.Length - 1];
                            _ = units.MoveAlong(walker.Id, path, 1);
                        }
                        await Awaitable.WaitForSecondsAsync(0.7f);
                        units.Sync(state);
                        Debug.Log($"[devorar] {Time.time:0.00} s: synced; {Eaters()}");
                    }
                    if (rises)
                    {
                        risen.Pos = new Pos { X = soldier.Pos.X, Y = soldier.Pos.Y };
                        state.Units.Add(risen);
                        soldier.Reanimated = true;
                        Debug.Log($"[devorar] {Time.time:0.00} s: the body gets up as {risen.Id}");
                        await units.Reanimate(soldier.Id, risen.Id);
                        units.Sync(state);
                        await Awaitable.WaitForSecondsAsync(1.5f);
                        units.Sync(state);
                        Debug.Log($"[devorar] {Time.time:0.00} s: risen; {Eaters()}");
                    }
                    await units.StandUpFed();
                    Debug.Log($"[devorar] {Time.time:0.00} s: up; {Eaters()}");
                    await Awaitable.WaitForSecondsAsync(1);
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
            string Eaters()
            {
                var chest = units.Chest(soldier.Id);
                var flat = new Vector3(chest.x, 0, chest.z);
                var body = units.transform.Find(soldier.Id);
                int drawn = body == null ? -1 : body.GetComponentsInChildren<Renderer>().Count(r => r.enabled && r.gameObject.activeInHierarchy);
                var near = string.Join(", ", dead.Take(1 + others.Count).Select(u => $"{u.Id} {Vector3.Distance(new Vector3(units.Feet(u.Id).x, 0, units.Feet(u.Id).z), flat) / MapSpace.Tile:0.00}"));
                return $"body {(body != null && body.gameObject.activeInHierarchy ? "shown" : "gone")} ({drawn} drawn); from its chest (tiles): {near}";
            }
        }

        /// <summary>
        /// Coming into sight (Gameplay 26/10, A4: unitViews.ts FADE_IN, syntyFigures.ts fadeIn and veil): one of the dead
        /// out of the soldier's sight at (26, 22), hidden, put four tiles off it at (14, 10) and faded in as Sync shows it;
        /// 1.5 s on veiled (the shot over a shoulder) and back. On a plain floor, the camera low (BASTION_VIEW: norte, game).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Fundido -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 50 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Fundido()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            string deadId = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            Plain(u => u.Id == soldierId || u.Id == deadId, 10, 13);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 10, 10, 0);
            target = Put(state.Units.First(u => u.Id == deadId), 26, 22, Math.PI);
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Debug.Log($"[combat] {Time.time:0.00} s: far off, shown {Figures.FeetOf(target.Id)?.gameObject.activeInHierarchy}");
                    await Awaitable.WaitForSecondsAsync(1);
                    target.Pos = new Pos { X = 14, Y = 10 };
                    units.Sync(state);
                    Debug.Log($"[combat] {Time.time:0.00} s: in sight, shown {Figures.FeetOf(target.Id)?.gameObject.activeInHierarchy}");
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: veiled");
                    units.Veil(target.Id, true);
                    await Awaitable.WaitForSecondsAsync(1f);
                    units.Veil(target.Id, false);
                    await Awaitable.WaitForSecondsAsync(1f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
        }

        /// <summary>
        /// What is left on the floor (Gameplay 26/10, B2: dropped.ts, MapBuilder.Dropped) along row 12 of city-7: a rifle, a
        /// medicine, food, two things together (a bag), and a fallen soldier's (its rucksack and its rifle), every other
        /// tile from (20, 12). The game's camera BASTION_DIST tiles off (10 unless said). Still.
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Tirado -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 10 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Tirado()
        {
            state = Seen(MapLab.Golden("city-7"));
            Pos At(int x) => new Pos { X = x, Y = 12 };
            state.Dropped = new System.Collections.Generic.List<DroppedLoot>
            {
                new DroppedLoot { Id = "d1", Pos = At(20), Loot = new Loot { Weapon = "assaultRifle" } },
                new DroppedLoot { Id = "d2", Pos = At(22), Loot = new Loot { Medicines = 1 } },
                new DroppedLoot { Id = "d3", Pos = At(24), Loot = new Loot { Food = 2 } },
                new DroppedLoot { Id = "d4", Pos = At(26), Loot = new Loot { Parts = 3 } },
                new DroppedLoot { Id = "d5", Pos = At(26), Loot = new Loot { Supplies = 2 } },
                new DroppedLoot { Id = "d6", Pos = At(28), Loot = new Loot { Weapon = "precisionRifle" }, From = "s1" },
                new DroppedLoot { Id = "d7", Pos = At(28), Loot = new Loot { Medicines = 1 }, From = "s1" },
            };
            state.Units = new System.Collections.Generic.List<Unit>();
            MapLab.Lighting(true);
            MapLab.Map(state, "city-7");
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 800;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 10;
            MapSpace.Aim(camera, MapSpace.TileToWorld(state, At(24)), off);
            // (Each thing's box as the map fits it, in tiles: to set against 0.10.1's syntyProp.)
            var probe = new GameObject("Medida").transform;
            foreach (var id in new[] { "dropBag", "fallenPack", "lootMedicalKit", "lootFoodTop", "lootCan" })
            {
                var placed = MapBuilder.Prop(probe, id, MapLab.Prefabs());
                if (placed == null) { Debug.Log($"[tirado] {id}: none"); continue; }
                var box = placed.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                Debug.Log($"[tirado] {id}: {box.size.x / MapSpace.Tile:0.000} {box.size.y / MapSpace.Tile:0.000} {box.size.z / MapSpace.Tile:0.000}");
            }
            UnityEngine.Object.DestroyImmediate(probe.gameObject);
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("tirado ")).OrderBy(t => t.name))
                foreach (Transform part in t)
                {
                    var rs = part.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0) continue;
                    var box = rs.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                    Debug.Log($"[tirado] {t.name} {part.name}: {box.size.x / MapSpace.Tile:0.000} {box.size.y / MapSpace.Tile:0.000} {box.size.z / MapSpace.Tile:0.000}");
                }
            sequence = async () => await Awaitable.WaitForSecondsAsync(2);
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// The walk on city-7 itself (Gameplay 26/10, A1): a soldier down the street along the west wall of the block at
        /// (33–39, 5–11) and round its south-west corner east along row 12, the rounded corner passing the building's.
        /// BASTION_DIST: the game's camera that many tiles off (24 unless said).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Esquina -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 90 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Esquina()
        {
            if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
            state = Seen(MapLab.Golden("city-7"));
            MapLab.Lighting(true);
            MapLab.Map(state, "city-7");
            var walker = state.Units.First(u => u.Alive && u.Team == "xcom");
            state.Units = new System.Collections.Generic.List<Unit> { Put(walker, 32, 6, Math.PI / 2) };
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 800;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 24;
            MapSpace.Aim(camera, MapSpace.TileToWorld(state, new Pos { X = 33, Y = 11 }), off);
            var way = new System.Collections.Generic.List<Pos>();
            for (int y = 7; y <= 12; y++) way.Add(new Pos { X = 32, Y = y });
            for (int x = 33; x <= 38; x++) way.Add(new Pos { X = x, Y = 12 });
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[combat] {Time.time:0.00} s: walk");
                    await units.MoveAlong(walker.Id, way, 1);
                    Debug.Log($"[combat] {Time.time:0.00} s: there, {units.Feet(walker.Id)}");
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// The diagonal walk (Arturo's notes of 15/11, E2: «al caminar en diagonal, los personajes avanzan en zigzag»): since
        /// 7/11 a path has no diagonal steps, so a diagonal one is a staircase, which the figures walked turning at every tile;
        /// now as a line where nothing is in between (UnitViews.Walk, Straighten). BASTION_DIAGONAL=abierto (unless said): on
        /// a plain floor a soldier and one of the dead each walk a staircase of BASTION_PASOS steps (10: east, north, east…),
        /// side by side; BASTION_QUIEN=soldado|zombi, only that one, the camera on its walk. esquina: on city-7 a soldier walks a
        /// staircase south-east round the south-west corner of the block at (33–39, 5–11), whose straight line goes through
        /// the corner (the figure must go round it), the camera from the south-west. BASTION_RUTA=motor: the engine's own path
        /// to the same tile (Paths.BuildPath) instead of the staircase. The game's camera BASTION_DIST tiles off (24 unless
        /// said; 9 its nearest). A line [diagonal] a walk: its seconds and seconds a tile, how far its root strayed from the
        /// staircase's tile middles at most, how near it came to a tile nobody walks on (tiles), and how far its heading swung
        /// over the middle of the walk (degrees: a zigzag's some 90).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Diagonal -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 120 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Diagonal()
        {
            string mode = Environment.GetEnvironmentVariable("BASTION_DIAGONAL") ?? "abierto";
            string who = Environment.GetEnvironmentVariable("BASTION_QUIEN") ?? "ambos";
            int steps = int.TryParse(Environment.GetEnvironmentVariable("BASTION_PASOS"), out int n) ? n : 10;
            float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 24;
            Pos P(int x, int y) => new Pos { X = x, Y = y };
            // A staircase from `from`: east, then `dy` (−1 north, 1 south), and so on.
            System.Collections.Generic.List<Pos> Stair(Pos from, int dy, int count)
            {
                var list = new System.Collections.Generic.List<Pos>();
                int x = from.X, y = from.Y;
                for (int k = 0; k < count; k++)
                {
                    if (k % 2 == 0) x++;
                    else y += dy;
                    list.Add(P(x, y));
                }
                return list;
            }
            var walks = new System.Collections.Generic.List<(Unit unit, System.Collections.Generic.List<Pos> way)>();
            Camera camera;
            Vector3 middle;
            float yaw = 45;
            if (mode == "esquina")
            {
                if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
                state = Seen(MapLab.Golden("city-7"));
                MapLab.Lighting(true);
                MapLab.Map(state, "city-7");
                var walker = state.Units.First(u => u.Alive && u.Team == "xcom");
                state.Units = new System.Collections.Generic.List<Unit> { Put(walker, 30, 9, 0) };
                walks.Add((walker, new System.Collections.Generic.List<Pos> { P(31, 9), P(31, 10), P(32, 10), P(32, 11), P(32, 12), P(33, 12), P(33, 13), P(34, 13), P(35, 13), P(36, 13), P(37, 13) }));
                units = new GameObject("Unidades").AddComponent<UnitViews>();
                fx = new GameObject("Efectos").AddComponent<Fx>();
                camera = new GameObject("Shot camera").AddComponent<Camera>();
                camera.tag = "MainCamera";
                camera.farClipPlane = 800;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
                middle = MapSpace.TileToWorld(state, P(33, 11));
                // (From the south-west, the walk across the picture: the game's camera turned a quarter.)
                yaw = -45;
                // (Plain does this for the other.)
                EditorApplication.playModeStateChanged += Started;
            }
            else
            {
                var first = MapLab.Golden("city-7");
                string sid = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
                string zid = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
                Plain(u => (u.Id == sid && who != "zombi") || (u.Id == zid && who != "soldado"), 4, 13);
                camera = GameObject.Find("Shot camera").GetComponent<Camera>();
                // North-east (east, north…), across the game's camera from the south-east.
                if (who != "zombi") walks.Add((Put(state.Units.First(u => u.Id == sid), 4, 14, 0), Stair(P(4, 14), -1, steps)));
                if (who != "soldado") walks.Add((Put(state.Units.First(u => u.Id == zid), 8, 18, 0), Stair(P(8, 18), -1, steps)));
                var ends = walks.SelectMany(w => new[] { w.unit.Pos, w.way[w.way.Count - 1] }).Select(p => MapSpace.TileToWorld(state, p)).ToList();
                middle = ends.Aggregate(Vector3.zero, (a, b) => a + b) / ends.Count;
            }
            if (Environment.GetEnvironmentVariable("BASTION_RUTA") == "motor")
                for (int k = 0; k < walks.Count; k++)
                {
                    var (u, way) = walks[k];
                    var reach = Paths.ComputeReach(state, u, 1000);
                    var made = Paths.BuildPath(state, u, reach, way[way.Count - 1]);
                    if (made != null) walks[k] = (u, made);
                }
            foreach (var (u, way) in walks) Debug.Log($"[diagonal] {u.Id} {u.Template} from ({u.Pos.X},{u.Pos.Y}): {string.Join(" ", way.Select(p => $"{p.X},{p.Y}"))}");
            MapSpace.Aim(camera, middle, off, yaw);
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[combat] {Time.time:0.00} s: walk");
                    var going = walks.Select(w => (w.unit, w.way, from: w.unit.Pos, start: Time.time, walk: units.MoveAlong(w.unit.Id, w.way, 1))).ToList();
                    var stray = new float[going.Count];
                    var clear = Enumerable.Repeat(float.MaxValue, going.Count).ToArray();
                    var yaws = going.Select(_ => new System.Collections.Generic.List<(float t, float yaw)>()).ToList();
                    var took = new float[going.Count];
                    while (going.Any(g => !g.walk.IsCompleted))
                    {
                        await Awaitable.NextFrameAsync();
                        for (int k = 0; k < going.Count; k++)
                        {
                            var g = going[k];
                            if (took[k] > 0) continue;
                            if (g.walk.IsCompleted)
                            {
                                took[k] = Time.time - g.start;
                                continue;
                            }
                            var at = units.Feet(g.unit.Id);
                            // (BASTION_DIAGONAL_XY=1: where it is each frame, in tiles: the labs' plans of the walk.)
                            if (Environment.GetEnvironmentVariable("BASTION_DIAGONAL_XY") == "1")
                                Debug.Log(FormattableString.Invariant($"[diagonal-xy] {g.unit.Id} {at.x / MapSpace.Tile - 0.5f:0.000} {-at.z / MapSpace.Tile - 0.5f:0.000}"));
                            var (s, c) = Strayed(at, g.from, g.way);
                            stray[k] = Mathf.Max(stray[k], s);
                            clear[k] = Mathf.Min(clear[k], c);
                            yaws[k].Add((Time.time - g.start, units.FacingNow(g.unit.Id) ?? 0));
                        }
                    }
                    for (int k = 0; k < going.Count; k++)
                    {
                        var g = going[k];
                        if (took[k] <= 0) took[k] = Time.time - g.start;
                        // The heading's swing over the middle 60 % of the walk, round its mean.
                        var middleYaws = yaws[k].Where(y => y.t > 0.2f * took[k] && y.t < 0.8f * took[k]).Select(y => y.yaw).ToList();
                        float mean = middleYaws.Count > 0 ? middleYaws[0] : 0;
                        var swings = middleYaws.Select(y => Mathf.DeltaAngle(mean, y)).ToList();
                        float swing = swings.Count > 0 ? swings.Max() - swings.Min() : 0;
                        Debug.Log(FormattableString.Invariant($"[diagonal] {g.unit.Id} {g.unit.Template}: {g.way.Count} tiles in {took[k]:0.00} s ({took[k] / g.way.Count:0.000} s a tile); strayed {stray[k]:0.00} tiles at most from the tiles' middles; {clear[k]:0.00} tiles from the nearest tile nobody walks on; heading swung {swing:0} degrees over the middle"));
                    }
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
        }

        /// <summary>
        /// How far `at` (the world) is from the line through `from` and `way`'s tile middles, and from the nearest tile of
        /// the state nobody walks on (tiles; within two).
        /// </summary>
        static (float stray, float clear) Strayed(Vector3 at, Pos from, System.Collections.Generic.IReadOnlyList<Pos> way)
        {
            float x = at.x / MapSpace.Tile - 0.5f, y = -at.z / MapSpace.Tile - 0.5f;
            var points = new[] { from }.Concat(way).Select(p => new Vector2(p.X, p.Y)).ToList();
            float stray = float.MaxValue;
            var q = new Vector2(x, y);
            for (int k = 1; k < points.Count; k++)
            {
                var a = points[k - 1];
                var ab = points[k] - a;
                float t = ab.sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude) : 0;
                stray = Mathf.Min(stray, (a + ab * t - q).magnitude);
            }
            float clear = float.MaxValue;
            int tx = Mathf.RoundToInt(x), ty = Mathf.RoundToInt(y);
            for (int j = ty - 2; j <= ty + 2; j++)
                for (int i = tx - 2; i <= tx + 2; i++)
                {
                    if (Bastion.Engine.Grid.IsWalkable(Bastion.Engine.Grid.TileAt(state, i, j))) continue;
                    float dx = Mathf.Max(Mathf.Abs(x - i) - 0.5f, 0), dy = Mathf.Max(Mathf.Abs(y - j) - 0.5f, 0);
                    clear = Mathf.Min(clear, Mathf.Sqrt(dx * dx + dy * dy));
                }
            return (stray, clear);
        }

        /// <summary>
        /// A stone behind one of the dead (Arturo's notes of 15/11, E3: «no se le vio girar ni ir»): on a plain floor a soldier
        /// at (6, 10) throws a stone (TossStone, Fx.Stone) to (17, 10), three tiles behind one of the dead at (14, 10) that
        /// faces the soldier. Then as the game does with the noise (NoiseEvent on the view: Heard and Facing; then Sync), and
        /// BASTION_PIEDRA_ANDA seconds on (1.5 unless said) the one that heard it walks two tiles towards it (its move, the
        /// enemy's next events). Its yaw each tenth of a second from the noise, [piedra]. Camera: the game's over the dead
        /// one, BASTION_DIST tiles off (24; 9 its nearest), or low from the side (BASTION_VIEW=side).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Piedra -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 80 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Piedra()
        {
            var first = MapLab.Golden("city-7");
            string sid = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            string zid = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            Plain(u => u.Id == sid || u.Id == zid, 12, 16);
            var thrower = Put(state.Units.First(u => u.Id == sid), 6, 10, 0);
            var heard = Put(state.Units.First(u => u.Id == zid), 14, 10, Math.PI);
            soldier = thrower;
            var tile = new Pos { X = 17, Y = 10 };
            float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 24;
            var camera = GameObject.Find("Shot camera").GetComponent<Camera>();
            if (Environment.GetEnvironmentVariable("BASTION_VIEW") != "side") MapSpace.Aim(camera, MapSpace.World(14.5f, 10), off);
            else
            {
                var middle = MapSpace.World(15, 10);
                camera.transform.position = middle + new Vector3(0, 1.3f, -6.5f);
                camera.transform.LookAt(middle + Vector3.up * 0.95f);
            }
            float walkAfter = float.TryParse(Environment.GetEnvironmentVariable("BASTION_PIEDRA_ANDA"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : 1.5f;
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[combat] {Time.time:0.00} s: throw");
                    var to = MapSpace.TileToWorld(state, tile);
                    var hand = await units.TossStone(thrower.Id, to);
                    await fx.Stone(hand, to, false);
                    // The noise on the view (Events.ApplyEvent's NoiseEvent: whoever hears it turns to look), and the figures synced.
                    heard.Heard = new Pos { X = tile.X, Y = tile.Y, Z = tile.Z };
                    heard.Facing = Los.FacingTo(heard.Pos, tile) ?? heard.Facing;
                    units.Sync(state);
                    float noise = Time.time;
                    Debug.Log($"[combat] {Time.time:0.00} s: noise at ({tile.X},{tile.Y}), {heard.Id} heard it");
                    for (float t = 0; t < walkAfter; t += 0.1f)
                    {
                        Debug.Log(FormattableString.Invariant($"[piedra] {Time.time - noise:0.00} s {heard.Id} yaw {units.FacingNow(heard.Id) ?? 0:0}"));
                        await Awaitable.WaitForSecondsAsync(0.1f);
                    }
                    Debug.Log($"[combat] {Time.time:0.00} s: walks to it");
                    var walk = units.MoveAlong(heard.Id, new[] { new Pos { X = 15, Y = 10 }, new Pos { X = 16, Y = 10 } }, 1);
                    while (!walk.IsCompleted)
                    {
                        Debug.Log(FormattableString.Invariant($"[piedra] {Time.time - noise:0.00} s {heard.Id} yaw {units.FacingNow(heard.Id) ?? 0:0} walking"));
                        await Awaitable.WaitForSecondsAsync(0.1f);
                    }
                    await walk;
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
        }

        /// <summary>
        /// Aiming (Gameplay 26/10, A2: unitViews.ts aimAt, raiseWeapon, apply's step back): a soldier with a machine gun
        /// (BASTION_ARMA: assaultRifle, pumpShotgun…) aims at one of the dead four tiles off as it is picked (marked: A6,
        /// Highlight, taken off as it fires, as UI does), fires, lowers;
        /// the dead one comes up beside it, and it aims again at point blank, stepping back, fires and lowers. On a plain
        /// floor, the camera low from the side (BASTION_VIEW=game, the game's).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Apuntar -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 110 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Apuntar()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            string deadId = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            Plain(u => u.Id == soldierId || u.Id == deadId, 10, 13);
            // (BASTION_SOLO_CERCA=1: the target beside it from the start, the point-blank round alone, its gun's reach not yet
            // measured: the 3D review's A-15.)
            bool onlyClose = Environment.GetEnvironmentVariable("BASTION_SOLO_CERCA") == "1";
            soldier = Put(state.Units.First(u => u.Id == soldierId), 10, 10, 0);
            target = Put(state.Units.First(u => u.Id == deadId), onlyClose ? 11 : 14, 10, Math.PI);
            soldier.Template = "rookie";
            soldier.Arms = new Arms { Primary = Environment.GetEnvironmentVariable("BASTION_ARMA") ?? "machineGun" };
            // (BASTION_TEMPLATE: the target another kind, a Cuervo with its weapons: trooper, lancer.)
            if (Environment.GetEnvironmentVariable("BASTION_TEMPLATE") is string kind) target.Template = kind;
            // (At point blank, each frame, [quemarropa]: how far the muzzle is from the box round the target's body, cm, less
            // than 0 inside it; and how far the body is stepped back, cm. The 3D review's A-15, 10/11.)
            bool done = false, blank = false;
            async Awaitable Watch()
            {
                while (!done)
                {
                    await Awaitable.NextFrameAsync();
                    if (!blank) continue;
                    var body = units.BodyRenderers(target.Id);
                    if (body == null || body.Count == 0) continue;
                    var box = body[0].bounds;
                    foreach (var r in body) box.Encapsulate(r.bounds);
                    var muzzle = units.Muzzle(soldier.Id);
                    float into = box.Contains(muzzle) ? -Mathf.Min(Mathf.Min(muzzle.x - box.min.x, box.max.x - muzzle.x), Mathf.Min(Mathf.Min(muzzle.y - box.min.y, box.max.y - muzzle.y), Mathf.Min(muzzle.z - box.min.z, box.max.z - muzzle.z)))
                        : Mathf.Sqrt(box.SqrDistance(muzzle));
                    var rig = units.transform.Find(soldier.Id);
                    var stepped = rig != null && rig.childCount > 0 ? -rig.GetChild(0).localPosition.z : 0;
                    // (And from its skin and from what it holds, as drawn: the box takes in a Cuervo's own gun held out. The 3D
                    // review's A-15, 10/11, the Cuervo at point blank.)
                    float skin = SkinGap(units.BodyOnlyForLab(target.Id), muzzle);
                    float guns = SkinGap(units.CarriedForLab(target.Id).SelectMany(c => c.model.GetComponentsInChildren<Renderer>()).ToList(), muzzle);
                    Debug.Log(FormattableString.Invariant($"[quemarropa] {Time.time:0.000} muzzleIn={into * 100:0.0} back={stepped * 100:0.0} body={skin * 100:0.0} gun={guns * 100:0.0}"));
                }
            }
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    _ = Watch();
                    await Awaitable.WaitForSecondsAsync(1);
                    for (int round = onlyClose ? 1 : 0; round < 2; round++)
                    {
                        blank = round == 1;
                        var at = units.Chest(target.Id);
                        Debug.Log($"[combat] {Time.time:0.00} s: picked ({Vector3.Distance(units.Feet(soldier.Id), units.Feet(target.Id)) / MapSpace.Tile:0.00} tiles)");
                        units.AimAt(soldier.Id, at);
                        units.Highlight(target.Id);
                        await Awaitable.WaitForSecondsAsync(1.2f);
                        Debug.Log($"[combat] {Time.time:0.00} s: fires; muzzle {units.Muzzle(soldier.Id):F2}, feet {units.Feet(soldier.Id):F2}; {units.Stance(soldier.Id)}");
                        units.Highlight(null);
                        int aim = await units.RaiseWeapon(soldier.Id, at);
                        // (BASTION_DISPAROS=n: so many shots, 2 unless said; one, a bolt-action's worked bolt seen whole: T14.)
                        int shots = int.TryParse(Environment.GetEnvironmentVariable("BASTION_DISPAROS"), out int n) ? n : 2;
                        for (int shot = 0; shot < shots; shot++)
                        {
                            var from = units.Muzzle(soldier.Id);
                            fx.MuzzleFlash(from, Fx.Hex(0xffd27a));
                            units.Recoil(soldier.Id);
                            await fx.Bullet(from, at, Fx.Hex(0xffd27a));
                            _ = units.HitReact(target.Id, 1);
                            await Awaitable.WaitForSecondsAsync(0.3f);
                        }
                        await Awaitable.WaitForSecondsAsync(0.8f);
                        await units.LowerWeapon(soldier.Id, aim);
                        await Awaitable.WaitForSecondsAsync(0.8f);
                        if (round == 0) await units.MoveAlong(target.Id, new[] { new Pos { X = 13, Y = 10 }, new Pos { X = 12, Y = 10 }, new Pos { X = 11, Y = 10 } }, 1);
                    }
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
                finally
                {
                    done = true;
                }
            };
        }

        /// <summary>
        /// How far `point` is from the surface of `renderers` as drawn now (m; below 0, inside): from the nearest point of
        /// their triangles, on the side that triangle faces (a skinned one baked as posed). One whose mesh can't be read (a
        /// weapon's) by its own box, turned with it. The 3D review's A-15, 10/11.
        /// </summary>
        static float SkinGap(System.Collections.Generic.List<Renderer> renderers, Vector3 point)
        {
            if (renderers == null) return float.NaN;
            // (Each renderer's own: its nearest surface, on the side it faces; then the deepest in, or else the nearest.)
            float worst = float.PositiveInfinity;
            var baked = new Mesh();
            foreach (var r in renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Mesh mesh = null;
                if (r is SkinnedMeshRenderer skin)
                {
                    skin.BakeMesh(baked, false);
                    mesh = baked;
                }
                else if (r.GetComponent<MeshFilter>() is MeshFilter filter && filter.sharedMesh != null)
                {
                    if (!filter.sharedMesh.isReadable)
                    {
                        // (Its box in its own frame: inside, by how far to its nearest face.)
                        var local = r.transform.InverseTransformPoint(point);
                        var box = filter.sharedMesh.bounds;
                        float k = r.transform.lossyScale.x;
                        float own = box.Contains(local)
                            ? -Mathf.Min(Mathf.Min(local.x - box.min.x, box.max.x - local.x), Mathf.Min(Mathf.Min(local.y - box.min.y, box.max.y - local.y), Mathf.Min(local.z - box.min.z, box.max.z - local.z))) * k
                            : Mathf.Sqrt(box.SqrDistance(local)) * k;
                        worst = Mathf.Min(worst, own);
                        continue;
                    }
                    mesh = filter.sharedMesh;
                }
                if (mesh == null) continue;
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                var to = r.transform;
                for (int i = 0; i < vertices.Length; i++) vertices[i] = to.TransformPoint(vertices[i]);
                float nearest = float.PositiveInfinity, side = 1;
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                    var near = Nearest(point, a, b, c);
                    float d = (near - point).sqrMagnitude;
                    if (d >= nearest) continue;
                    var normal = Vector3.Cross(b - a, c - a);
                    if (normal.sqrMagnitude < 1e-12f) continue;
                    nearest = d;
                    side = Vector3.Dot(point - near, normal) < 0 ? -1 : 1;
                }
                if (!float.IsInfinity(nearest)) worst = Mathf.Min(worst, side * Mathf.Sqrt(nearest));
            }
            UnityEngine.Object.DestroyImmediate(baked);
            return float.IsInfinity(worst) ? float.NaN : worst;
        }

        /// <summary>The nearest point to `p` of the triangle (a, b, c) (Ericson's Real-Time Collision Detection, 5.1.5).</summary>
        static Vector3 Nearest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return a;
            var bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + ab * (d1 / (d1 - d3));
            var cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float denom = 1 / (va + vb + vc);
            return a + ab * (vb * denom) + ac * (vc * denom);
        }

        /// <summary>
        /// Aiming all round (Arturo, 31/10, his #4: «mira como de lado»): a soldier with BASTION_ARMA (assaultRifle) on tile
        /// (12, 10), facing north, and one of the dead four tiles off in each of BASTION_ANGULOS (degrees clockwise from
        /// north: 0,90,180,270 unless said) in turn: it aims at it, fires once, lowers. Each aim logs where its root, chest,
        /// hands, barrel and eyes point, and the target (Stance's yaws). The camera low from the south (BASTION_VIEW=game, the
        /// game's, BASTION_DIST tiles off; =hombro, over its right shoulder at each aim, as UI's shot camera; =cara, from in
        /// front and to its left, on its face). BASTION_SIN_MIRA=1, the head (and the pistol's trunk) as the clips leave them
        /// (UnitViews.SightOff); BASTION_AGACHADO=1, crouched (the kneeling aim).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Angulos -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 140 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Angulos()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            string deadId = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            Plain(u => u.Id == soldierId || u.Id == deadId, 11, 13);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 12, 10, 0);
            target = Put(state.Units.First(u => u.Id == deadId), 12, 6, Math.PI);
            soldier.Template = "rookie";
            soldier.Arms = new Arms { Primary = Environment.GetEnvironmentVariable("BASTION_ARMA") ?? "assaultRifle" };
            // (BASTION_AGACHADO=1: crouched, as one hunkered down: the kneeling aim.)
            soldier.Hunkered = Environment.GetEnvironmentVariable("BASTION_AGACHADO") == "1";
            UnitViews.SightOff = Environment.GetEnvironmentVariable("BASTION_SIN_MIRA") == "1";
            string close = Environment.GetEnvironmentVariable("BASTION_VIEW");
            var angles = (Environment.GetEnvironmentVariable("BASTION_ANGULOS") ?? "0,90,180,270").Split(',').Select(a => double.Parse(a, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            // (Each frame from the aim till it is lowered, [giro]: where the root, the barrel and the eyes point and how far
            // the gun is up; the 3D review's A-03, 10/11, the turn and the gun raised after it.)
            bool done = false;
            Vector3? turning = null;
            double turningAt = 0;
            async Awaitable Watch()
            {
                while (!done)
                {
                    await Awaitable.NextFrameAsync();
                    if (turning is Vector3 p) Debug.Log(FormattableString.Invariant($"[giro] {Time.time:0.000} {turningAt:0} {units.AimReport(soldier.Id, p)}"));
                }
            }
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    _ = Watch();
                    var fire = FigureCatalog.Load()?.Clip("rifleFire");
                    Debug.Log($"[angulos] rifleFire: {(fire != null ? $"{fire.length:0.000} s, {fire.frameRate} fps" : "none")}");
                    await Awaitable.WaitForSecondsAsync(0.8f);
                    foreach (var angle in angles)
                    {
                        // (North is −y on the map: y grows south.)
                        double r = angle * Math.PI / 180;
                        target.Pos = new Pos { X = 12 + (int)Math.Round(4 * Math.Sin(r)), Y = 10 - (int)Math.Round(4 * Math.Cos(r)) };
                        target.Facing = r + Math.PI;
                        units.Sync(state);
                        Reveal();
                        var at = units.Chest(target.Id);
                        var to = units.Feet(target.Id) - units.Feet(soldier.Id);
                        (turning, turningAt) = (at, angle);
                        units.AimAt(soldier.Id, at);
                        if ((close == "hombro" || close == "cara") && Camera.main is Camera eye)
                        {
                            var feet = units.Feet(soldier.Id);
                            var ahead = new Vector3(to.x, 0, to.z).normalized;
                            var side = Vector3.Cross(Vector3.up, ahead);
                            eye.transform.position = close == "hombro" ? feet - ahead * 2.4f + side * 1.0f + Vector3.up * 2.0f : feet + ahead * 2.2f - side * 1.6f + Vector3.up * 1.75f;
                            eye.transform.LookAt(close == "hombro" ? feet + ahead * 3.5f + Vector3.up * 1.2f : feet + Vector3.up * 1.45f);
                        }
                        await Awaitable.WaitForSecondsAsync(1.0f);
                        Debug.Log($"[angulos] {Time.time:0.00} s {angle:0}°: target {Mathf.Atan2(to.x, -to.z) * Mathf.Rad2Deg:0.0} | aimed: {units.Stance(soldier.Id)}");
                        int aim = await units.RaiseWeapon(soldier.Id, at);
                        var from = units.Muzzle(soldier.Id);
                        fx.MuzzleFlash(from, Fx.Hex(0xffd27a));
                        units.Recoil(soldier.Id);
                        var flying = fx.Bullet(from, at, Fx.Hex(0xffd27a));
                        // (Frame by frame: at 60 fps, the game's, the kick is on for some 0.2 s.)
                        for (int k = 1; k <= 16; k++)
                        {
                            await Awaitable.NextFrameAsync();
                            Debug.Log($"[angulos] {Time.time:0.00} s {angle:0}°: firing +{k}: {units.Stance(soldier.Id)}");
                        }
                        await flying;
                        await Awaitable.WaitForSecondsAsync(0.4f);
                        await units.LowerWeapon(soldier.Id, aim);
                        turning = null;
                        await Awaitable.WaitForSecondsAsync(0.4f);
                    }
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
                finally
                {
                    done = true;
                }
            };
        }

        /// <summary>
        /// On watch (Gameplay 26/10, A3: unitViews.ts sync's aimTarget, the blade on guard): a soldier with a rifle and one
        /// with the knife at rest, both put on watch (the second with the blade, Unit.WatchMelee), one of the dead walks up
        /// and the rifle fires at it from the watch and goes back to it; then both off watch. On a plain floor, the camera
        /// low from the side (BASTION_VIEW=game, the game's).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Vigilancia -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 100 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Vigilancia()
        {
            var first = MapLab.Golden("city-7");
            var ids = first.Units.Where(u => u.Alive && u.Team == "xcom").Select(u => u.Id).Take(2).ToList();
            string deadId = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            Plain(u => ids.Contains(u.Id) || u.Id == deadId, 10, 13);
            soldier = Put(state.Units.First(u => u.Id == ids[0]), 10, 10, 0);
            var blade = Put(state.Units.First(u => u.Id == ids[1]), 12, 11, 0);
            target = Put(state.Units.First(u => u.Id == deadId), 16, 9, Math.PI);
            soldier.Template = blade.Template = "rookie";
            soldier.Arms = new Arms { Primary = "assaultRifle" };
            blade.Arms = new Arms { Primary = "assaultRifle", Melee = Environment.GetEnvironmentVariable("BASTION_HOJA") };
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[combat] {Time.time:0.00} s: on watch");
                    soldier.Overwatch = blade.Overwatch = true;
                    blade.WatchMelee = true;
                    units.Sync(state);
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: the dead walk; {units.ArmsReport(blade.Id)}");
                    await units.MoveAlong(target.Id, new[] { new Pos { X = 15, Y = 9 }, new Pos { X = 14, Y = 9 } }, 1);
                    var at = units.Chest(target.Id);
                    Debug.Log($"[combat] {Time.time:0.00} s: fires from the watch");
                    int aim = await units.RaiseWeapon(soldier.Id, at);
                    var from = units.Muzzle(soldier.Id);
                    fx.MuzzleFlash(from, Fx.Hex(0xffd27a));
                    units.Recoil(soldier.Id);
                    await fx.Bullet(from, at, Fx.Hex(0xffd27a));
                    await units.HitReact(target.Id, 1);
                    soldier.Overwatch = false;
                    units.Sync(state);
                    await Awaitable.WaitForSecondsAsync(0.5f);
                    await units.LowerWeapon(soldier.Id, aim);
                    await Awaitable.WaitForSecondsAsync(1.2f);
                    Debug.Log($"[combat] {Time.time:0.00} s: the blade off watch");
                    blade.Overwatch = false;
                    blade.WatchMelee = null;
                    units.Sync(state);
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
        }

        /// <summary>
        /// Where the blade's guard is in its stroke's clip (A3): soldiers in a row with the knife (BASTION_HOJA=machete, the
        /// machete), each holding the clip at a time BASTION_GUARDIA_PASO apart (0.1 s unless said), from the left. Still.
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Guardia -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 30 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Guardia()
        {
            var first = MapLab.Golden("city-7");
            var soldiers = first.Units.Where(u => u.Alive && u.Team == "xcom").ToList();
            var ids = soldiers.Select(u => u.Id).ToList();
            Plain(u => ids.Contains(u.Id), 9, 9 + ids.Count - 1);
            float step = float.TryParse(Environment.GetEnvironmentVariable("BASTION_GUARDIA_PASO"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float st) ? st : 0.1f;
            float start = float.TryParse(Environment.GetEnvironmentVariable("BASTION_GUARDIA_DESDE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float sf) ? sf : 0;
            for (int k = 0; k < ids.Count; k++)
            {
                var u = Put(state.Units.First(x => x.Id == ids[k]), 9 + k, 10, 0);
                u.Template = "rookie";
                u.Arms = new Arms { Primary = "assaultRifle", Melee = Environment.GetEnvironmentVariable("BASTION_HOJA") };
            }
            sequence = async () =>
            {
                units.Sync(state);
                Reveal();
                for (int k = 0; k < ids.Count; k++)
                {
                    units.GuardForLab(ids[k], start + k * step);
                    Debug.Log($"[combat] {ids[k]} at {start + k * step:0.00} s");
                }
                await Awaitable.WaitForSecondsAsync(2);
            };
        }

        /// <summary>
        /// A blade's blow (Ana's #10: the pan, the bat, the crowbar, the chainsaw; BASTION_HOJA, the machete unless said): a
        /// soldier with a rifle in the hands and the blade at the belt (the chainsaw on the back), one of the dead on the next
        /// tile, as the game strikes; a second in, the blow (Lunge: drawn, swung, back, the rifle again), and then on watch
        /// with the blade, on guard. On a plain floor, the camera low from the side (BASTION_VIEW=game, the game's).
        /// BASTION_ELEGIR=1: the target picked first, as the game does (the blade drawn on guard, let go at the confirm).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Golpes -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 50 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Golpes()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            string deadId = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            Plain(u => u.Id == soldierId || u.Id == deadId, 10, 11);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 10, 10, 0);
            target = Put(state.Units.First(u => u.Id == deadId), 11, 10, Math.PI);
            soldier.Template = "rookie";
            // (The knife is no weapon of the Armería: what one strikes with when the belt's slot is empty.)
            string blade = Environment.GetEnvironmentVariable("BASTION_HOJA") ?? "machete";
            soldier.Arms = new Arms { Primary = "assaultRifle", Melee = blade == "knife" ? null : blade };
            // (BASTION_OTRA=blade: «Dos manos», N12: that one in the pistol's place, and the Tajo's second blow with it
            // BASTION_ENTRE seconds after the first lands, 0.85 unless said, as the game's events leave them; BASTION_SIN_FUSIL=1, no gun.)
            string other = Environment.GetEnvironmentVariable("BASTION_OTRA");
            if (!string.IsNullOrEmpty(other)) (soldier.Arms.Second, soldier.Arms.Pistol) = (other, false);
            if (Environment.GetEnvironmentVariable("BASTION_SIN_FUSIL") == "1") soldier.Arms.Primary = null;
            // The blow's sounds as EventPlayer plays them (Red's, 29/10: BASTION_SONIDO_TRAZA=1 says which and when).
            var sfx = new Bastion.Client.Audio.CombatSound();
            var camera = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "Shot camera");
            sfx.Attach(camera, () => units.Chest(target.Id), MapSpace.Tile, (s, p) => MapSpace.TileToWorld(s, p, MapSpace.Tile));
            string weapon = Content.AttackWeapon(soldier, AbilityIds.Slash).Id;
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    Debug.Log($"[combat] {units.ArmsReport(soldier.Id)}");
                    // (As the game: CombatController.Orders' pick, EventPlayer's wait before the lunge.)
                    bool pick = Environment.GetEnvironmentVariable("BASTION_ELEGIR") == "1";
                    if (pick) units.AimAt(soldier.Id, units.Chest(target.Id), true);
                    await Awaitable.WaitForSecondsAsync(1);
                    if (pick)
                    {
                        units.AimAt(soldier.Id, null);
                        await Awaitable.WaitForSecondsAsync(0.2f);
                    }
                    Debug.Log($"[combat] {Time.time:0.00} s: the blow ({weapon})");
                    // (Each frame of it, [cabezas]: the two heads apart along the ground, m; the 3D review's A-24 c, 10/11.)
                    async void Heads()
                    {
                        for (float t0 = Time.time; Time.time - t0 < 1.4f && units != null;)
                        {
                            await Awaitable.NextFrameAsync();
                            var d = units.Head(soldier.Id) - units.Head(target.Id);
                            Debug.Log(FormattableString.Invariant($"[cabezas] {Time.time:0.000} apart {new Vector2(d.x, d.z).magnitude:0.000} over {d.y:0.000}"));
                        }
                    }
                    Heads();
                    sfx.Melee("swing", units.Chest(soldier.Id), weapon);
                    await units.Lunge(soldier.Id, target.Id, false, () =>
                    {
                        Debug.Log($"[combat] {Time.time:0.00} s: it lands");
                        sfx.Melee("sword", units.Chest(target.Id), weapon);
                        sfx.Impact(Bastion.Client.Audio.CombatSound.Body(target), units.Chest(target.Id));
                        _ = units.HitReact(target.Id, 1);
                    });
                    Debug.Log($"[combat] {Time.time:0.00} s: struck; {units.ArmsReport(soldier.Id)}");
                    if (!string.IsNullOrEmpty(other))
                    {
                        await Awaitable.WaitForSecondsAsync(float.TryParse(Environment.GetEnvironmentVariable("BASTION_ENTRE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float between) ? between : 0.85f);
                        sfx.Melee("swing", units.Chest(soldier.Id), other);
                        await units.Lunge(soldier.Id, target.Id, false, () =>
                        {
                            Debug.Log($"[combat] {Time.time:0.00} s: the other hand's lands");
                            sfx.Melee("sword", units.Chest(target.Id), other);
                            _ = units.HitReact(target.Id, 1);
                        }, default, true);
                    }
                    await Awaitable.WaitForSecondsAsync(1);
                    soldier.Overwatch = true;
                    soldier.WatchMelee = true;
                    units.Sync(state);
                    await Awaitable.WaitForSecondsAsync(1.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: on guard; {units.ArmsReport(soldier.Id)}");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
        }

        static Unit Put(Unit u, int x, int y, double facing)
        {
            u.Pos = new Pos { X = x, Y = y };
            u.Facing = facing;
            return u;
        }

        /// <summary>
        /// The dead (Gameplay: their waiting, their feeding): one walks up to a soldier dragging its feet, lunges, bites;
        /// the soldier falls and it kneels and eats; three seconds on it gets up and walks on; another stands by swaying.
        /// </summary>
        public static void Dead()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            var deadIds = first.Units.Where(u => u.Alive && u.Template == "zombie").Select(u => u.Id).Take(2).ToList();
            Plain(u => u.Id == soldierId || deadIds.Contains(u.Id), 10, 14);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 10, 10, 0);
            target = Put(state.Units.First(u => u.Id == deadIds[0]), 14, 10, Math.PI);
            Put(state.Units.First(u => u.Id == deadIds[1]), 15, 9, Math.PI);
            sequence = async () =>
            {
                units.Sync(state);
                Reveal();
                Jumps(() => new[] { target.Id, soldier.Id }, soldier.Id);
                await Awaitable.WaitForSecondsAsync(1);
                // Where each figure's head is registered against the top of what is drawn (UI's marks hang there).
                foreach (var u in state.Units)
                {
                    var feet = Figures.FeetOf(u.Id);
                    var head = Figures.HeadOf(u.Id);
                    var drawn = feet.GetComponentsInChildren<SkinnedMeshRenderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                    Debug.Log($"[combat] {u.Id} {u.Template}: feet {feet.position:F2}, head bone {head.position:F2} ({head.name}), drawn centre {drawn.center:F2} top {drawn.max.y:F2}");
                }
                Debug.Log($"[combat] {Time.time:0.00} s: the dead walk");
                await units.MoveAlong(target.Id, new[] { new Pos { X = 13, Y = 10 }, new Pos { X = 12, Y = 10 }, new Pos { X = 11, Y = 10 } }, 1);
                Debug.Log($"[combat] {Time.time:0.00} s: lunge");
                await units.Lunge(target.Id, soldier.Id, true, () =>
                {
                    fx.Bite(units.Chest(soldier.Id), units.Chest(target.Id));
                    _ = units.HitReact(soldier.Id, 1);
                });
                Debug.Log($"[combat] {Time.time:0.00} s: dies and is eaten");
                var dies = units.Die(soldier.Id);
                await units.Feed(target.Id, soldier.Id, () => fx.Bite(units.Chest(soldier.Id), units.Head(target.Id)));
                await dies;
                await Awaitable.WaitForSecondsAsync(3);
                Debug.Log($"[combat] {Time.time:0.00} s: gets up");
                await units.StandUpFed();
                await units.MoveAlong(target.Id, new[] { new Pos { X = 12, Y = 11 } }, 1);
                Debug.Log($"[combat] {Time.time:0.00} s: done");
            };
        }

        /// <summary>
        /// The special dead (City Zombies' and Boss Zombies' bodies: UnitViews.Dead) as 0.10.1's referencia.html?map=plaza
        /// films them (scratchpad muertos/make.cjs, seen from the other side): BASTION_TEMPLATE (xenoid unless said; mec,
        /// sectoid, bloater) with the id BASTION_ID (m0 unless said: which of its bodies) walks three tiles up to a soldier,
        /// takes a hit, screams if it is the Chillón and, if it eats, lunges, bites, eats it three seconds and gets up; then
        /// dies (the Hinchado bursting as it falls). BASTION_FILA=1: every
        /// special body in a row facing the camera, a Sidekick zombie first for size. BASTION_VIEW=game: the game's camera.
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Especiales -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 140 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Especiales()
        {
            UnitViews.DeadArmsOff = Environment.GetEnvironmentVariable("BASTION_SIN_BRAZOS") == "1";
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            string deadId = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            Unit Like(Unit u, string id, string template)
            {
                var copy = Bastion.Net.Json.Read<Unit>(Bastion.Net.Json.Write(u));
                copy.Id = id;
                copy.Template = template;
                return copy;
            }
            string fila = Environment.GetEnvironmentVariable("BASTION_FILA");
            if (fila == "1" || fila == "comunes" || fila == "hinchados" || fila == "uniformes")
            {
                // (comunes: the common dead's 17 bodies, in their order, each its id's pick: syntyManifest.ts UNIT_BODIES zombie.
                // hinchados: a common one for size and the five Hinchados, in DeadBodies' order, Ana's #13.)
                // (uniformes: twelve of the common dead, the first four in a policeman's uniform, the next two in a soldier's,
                // the rest of no uniform: Unit.Outfit, Arturo's A9 of 2/11.)
                var row = fila == "uniformes" ? Enumerable.Range(0, 12).Select(i => ("zombie", "u" + i)).ToArray()
                    : fila == "comunes"
                    ? new[] { "c2", "c6", "c11", "c15", "c29", "c1", "c5", "c9", "c16", "c0", "c4", "c8", "c17", "c3", "c7", "c10", "c14" }.Select(i => ("zombie", i)).ToArray()
                    : fila == "hinchados" ? new[] { ("zombie", "z0"), ("bloater", "h4"), ("bloater", "h0"), ("bloater", "h1"), ("bloater", "h2"), ("bloater", "h3") }
                    : new[] { ("zombie", "z0"), ("xenoid", "m0"), ("xenoid", "m3"), ("xenoid", "m2"), ("xenoid", "m1"), ("mec", "m0"), ("mec", "m3"), ("mec", "m2"), ("mec", "m1"), ("sectoid", "c0"), ("bloater", "h0") };
                int last = 2 + row.Length - 1;
                Plain(u => u.Id == deadId, 2, last);
                var like = state.Units[0];
                state.Units = row.Select((r, k) => Put(Like(like, fila == "comunes" || fila == "uniformes" ? r.Item2 : r.Item1 + "-" + r.Item2, r.Item1), 2 + k, 10, Math.PI / 2)).ToList();
                if (fila == "uniformes") for (int k = 0; k < state.Units.Count; k++) state.Units[k].Outfit = k < 4 ? Outfits.Police : k < 6 ? Outfits.Military : null;
                // From high up, as 0.10.1's (8 tiles up and 9 off, over the row's middle).
                var shot = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c => c.name == "Shot camera");
                var middle = (MapSpace.World(2, 10) + MapSpace.World(last, 10)) / 2;
                shot.transform.position = middle + new Vector3(0, 8, -9) * MapSpace.Tile * (row.Length / 11f);
                shot.transform.LookAt(middle + Vector3.up * 0.9f * MapSpace.Tile);
                sequence = async () =>
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(0.5f);
                    Debug.Log($"[combat] especiales: {string.Join(", ", state.Units.Select(u => $"{u.Id} {Figures.FeetOf(u.Id)?.GetComponentInChildren<Animator>()?.name}"))}");
                    // What each is drawn with: its renderers, each one's submeshes and materials.
                    foreach (var u in state.Units.Take(3).Concat(state.Units.Skip(9)))
                        Debug.Log($"[combat] {u.Id} drawn by " + string.Join("; ", Figures.FeetOf(u.Id).GetComponentsInChildren<Renderer>().Select(r => $"{r.name} {(r is SkinnedMeshRenderer s ? s.sharedMesh?.subMeshCount : r.GetComponent<MeshFilter>()?.sharedMesh?.subMeshCount)} sub, {r.sharedMaterials.Length} mat")));
                    // (BASTION_PALETA=c17: that one's colour maps, each material's and the one its renderer draws with, and the
                    // colour of each cell its mesh paints from, as drawn.)
                    if (Environment.GetEnvironmentVariable("BASTION_PALETA") is string paint && Figures.FeetOf(paint) is Transform feet)
                        foreach (var r in feet.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            var block = new MaterialPropertyBlock();
                            r.GetPropertyBlock(block);
                            var drawn = (block.GetTexture("_ColorMap") ?? r.sharedMaterial?.GetTexture("_ColorMap")) as Texture2D;
                            Debug.Log($"[paleta] {r.name}: {string.Join(", ", r.sharedMaterials.Select(m => $"{m?.name} ({(m != null && m.HasTexture("_ColorMap") ? m.GetTexture("_ColorMap")?.name : "-")})"))}; drawn with {drawn?.name}");
                            if (drawn == null || r.sharedMesh == null) continue;
                            var cells = SoldierPalette.Cells(drawn);
                            var used = r.sharedMesh.uv.Select(SoldierPalette.CellOf).Distinct().OrderBy(c => c);
                            Debug.Log("[paleta]   " + string.Join(" ", used.Select(c =>
                            {
                                Color.RGBToHSV(cells[c], out float h, out float sat, out float v);
                                return FormattableString.Invariant($"{c % 16},{c / 16}={ColorUtility.ToHtmlStringRGB(cells[c])}(s{sat:0.00} v{v:0.00})");
                            })));
                        }
                };
                return;
            }
            string template = Environment.GetEnvironmentVariable("BASTION_TEMPLATE") ?? "xenoid";
            string id = Environment.GetEnvironmentVariable("BASTION_ID") ?? "m0";
            // BASTION_CUERPO=brute: drawn with that body of UnitViews' (its rules the template's: the Brute before the engine has it).
            UnitViews.LabBody = Environment.GetEnvironmentVariable("BASTION_CUERPO");
            Plain(u => u.Id == soldierId || u.Id == deadId, 14, 18);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 14, 10, 0);
            target = Put(Like(state.Units.First(u => u.Id == deadId), id, template), 18, 10, Math.PI);
            state.Units = new System.Collections.Generic.List<Unit> { soldier, target };
            // BASTION_MEDIR=1: how far it leans (its trunk, hips to neck, and its head, from upright along its facing, in
            // degrees), standing six seconds and walking back and forth, as 0.10.1's measured (scratchpad muertos/medir-inclinacion.js).
            // BASTION_MEDIR=brazos: where its hands are from its upper chest along its facing (tiles, ahead and up) and how bent
            // its elbows (180° straight), standing three seconds and walking, as 0.10.1's (scratchpad muertos/medir-brazos-*.js).
            if (Environment.GetEnvironmentVariable("BASTION_MEDIR") == "brazos")
            {
                sequence = async () =>
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(2);
                    var root = Figures.FeetOf(target.Id);
                    var a = root.GetComponentInChildren<Animator>();
                    var chest = a.GetBoneTransform(HumanBodyBones.UpperChest) ?? a.GetBoneTransform(HumanBodyBones.Chest);
                    (float ahead, float up, float bend) Probe()
                    {
                        float ahead = 0, up = 0, bend = 0;
                        foreach (var (sh, el, ha) in new[] { (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand) })
                        {
                            Vector3 S = a.GetBoneTransform(sh).position, E = a.GetBoneTransform(el).position, H = a.GetBoneTransform(ha).position;
                            var d = H - chest.position;
                            ahead += Vector3.Dot(d, root.forward) / MapSpace.Tile / 2;
                            up += d.y / MapSpace.Tile / 2;
                            bend += Vector3.Angle(S - E, H - E) / 2;
                        }
                        return (ahead, up, bend);
                    }
                    async Awaitable<string> Mean(float seconds)
                    {
                        float t0 = Time.time, x = 0, y = 0, z = 0;
                        int n = 0;
                        while (Time.time - t0 < seconds)
                        {
                            await Awaitable.NextFrameAsync();
                            var (p, q, r) = Probe();
                            x += p; y += q; z += r; n++;
                        }
                        return FormattableString.Invariant($"ahead {x / n:0.000}, up {y / n:0.000}, elbow {z / n:0}°");
                    }
                    Debug.Log($"[arms] {template} still: {await Mean(3)}");
                    var walk = units.MoveAlong(target.Id, new[] { new Pos { X = 17, Y = 10 }, new Pos { X = 16, Y = 10 }, new Pos { X = 15, Y = 10 } }, 1);
                    await Awaitable.WaitForSecondsAsync(0.5f);
                    Debug.Log($"[arms] {template} walking: {await Mean(1.2f)}");
                    await walk;
                };
                return;
            }
            if (Environment.GetEnvironmentVariable("BASTION_MEDIR") == "1")
            {
                sequence = async () =>
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(2);
                    var a = Figures.FeetOf(target.Id).GetComponentInChildren<Animator>();
                    var root = Figures.FeetOf(target.Id);
                    (float trunk, float head) Lean()
                    {
                        var hips = a.GetBoneTransform(HumanBodyBones.Hips).position;
                        float Of(Vector3 p) { var d = p - hips; return Mathf.Atan2(Vector3.Dot(d, root.forward), Vector3.Dot(d, Vector3.up)) * Mathf.Rad2Deg; }
                        return (Of((a.GetBoneTransform(HumanBodyBones.Neck) ?? a.GetBoneTransform(HumanBodyBones.Head)).position), Of(a.GetBoneTransform(HumanBodyBones.Head).position));
                    }
                    async Awaitable<string> Mean(float seconds)
                    {
                        float t0 = Time.time, trunk = 0, head = 0;
                        int n = 0;
                        while (Time.time - t0 < seconds)
                        {
                            await Awaitable.NextFrameAsync();
                            var (x, y) = Lean();
                            trunk += x;
                            head += y;
                            n++;
                        }
                        return FormattableString.Invariant($"trunk {trunk / n:0.0}°, head {head / n:0.0}°");
                    }
                    Debug.Log($"[lean] {template} still: {await Mean(6)}");
                    var walk = units.MoveAlong(target.Id, new[] { new Pos { X = 17, Y = 10 }, new Pos { X = 16, Y = 10 }, new Pos { X = 15, Y = 10 } }, 1);
                    await Awaitable.WaitForSecondsAsync(0.5f);
                    Debug.Log($"[lean] {template} walking: {await Mean(1.2f)}");
                    await walk;
                };
                return;
            }
            bool eats = template == "zombie" || template == "xenoid" || template == "mec";
            sequence = async () =>
            {
                units.Sync(state);
                Reveal();
                Jumps(() => new[] { target.Id, soldier.Id }, soldier.Id);
                await Awaitable.WaitForSecondsAsync(1);
                Debug.Log($"[combat] {Time.time:0.00} s: {template} {id} ({Figures.FeetOf(target.Id)?.GetComponentInChildren<Animator>()?.name}) walks");
                Debug.Log($"[combat] {soldier.Id} drawn by " + string.Join("; ", Figures.FeetOf(soldier.Id).GetComponentsInChildren<Renderer>().Select(r => $"{r.name} {(r is SkinnedMeshRenderer s ? s.sharedMesh?.subMeshCount : r.GetComponent<MeshFilter>()?.sharedMesh?.subMeshCount)} sub, {r.sharedMaterials.Length} mat")));
                await units.MoveAlong(target.Id, new[] { new Pos { X = 17, Y = 10 }, new Pos { X = 16, Y = 10 }, new Pos { X = 15, Y = 10 } }, 1);
                Debug.Log($"[combat] {Time.time:0.00} s: hit");
                // (The soldier's aim at it: the blow comes from the soldier, as 0.10.1's lab's die(T, from).)
                await units.RaiseWeapon(soldier.Id, units.Chest(target.Id));
                await units.HitReact(target.Id, 1);
                await Awaitable.WaitForSecondsAsync(0.4f);
                if (template == "sectoid")
                {
                    Debug.Log($"[combat] {Time.time:0.00} s: screams");
                    _ = units.Scream(target.Id);
                    fx.Scream(units.Head(target.Id));
                    // (Each frame of it, [grito]: the line from its neck to its head back from the upright, degrees, behind it
                    // along its facing positive; and each hand over its shoulder, m. The 3D review's A-28, 10/11.)
                    async void Screamed()
                    {
                        var root = Figures.FeetOf(target.Id);
                        var rig = root != null ? root.GetComponentInChildren<Animator>() : null;
                        if (rig == null || !rig.isHuman) return;
                        for (float t0 = Time.time; Time.time - t0 < 1.2f;)
                        {
                            await Awaitable.NextFrameAsync();
                            Transform neck = rig.GetBoneTransform(HumanBodyBones.Neck), head = rig.GetBoneTransform(HumanBodyBones.Head);
                            if (neck == null || head == null) return;
                            var d = head.position - neck.position;
                            float back = Mathf.Atan2(-Vector3.Dot(d, root.forward), d.y) * Mathf.Rad2Deg;
                            float Over(HumanBodyBones hand, HumanBodyBones shoulder) => rig.GetBoneTransform(hand).position.y - rig.GetBoneTransform(shoulder).position.y;
                            Debug.Log(FormattableString.Invariant($"[grito] {Time.time:0.000} headBack {back:0.0} L {Over(HumanBodyBones.LeftHand, HumanBodyBones.LeftUpperArm):0.000} R {Over(HumanBodyBones.RightHand, HumanBodyBones.RightUpperArm):0.000}"));
                        }
                    }
                    Screamed();
                    await Awaitable.WaitForSecondsAsync(0.4f);
                    // Where its arms point at the scream's height (in its own frame: x its right, z ahead).
                    var a = Figures.FeetOf(target.Id).GetComponentInChildren<Animator>();
                    string Dir(HumanBodyBones from, HumanBodyBones to) => a.GetBoneTransform(from) is Transform f && a.GetBoneTransform(to) is Transform t2 ? Figures.FeetOf(target.Id).InverseTransformDirection(t2.position - f.position).normalized.ToString("F2") : "-";
                    Debug.Log($"[combat] scream: left upper {Dir(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm)} fore {Dir(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand)}; right upper {Dir(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm)} fore {Dir(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand)}");
                    await Awaitable.WaitForSecondsAsync(0.8f);
                }
                if (eats)
                {
                    Debug.Log($"[combat] {Time.time:0.00} s: lunge");
                    await units.Lunge(target.Id, soldier.Id, true, () =>
                    {
                        fx.Bite(units.Chest(soldier.Id), units.Chest(target.Id));
                        _ = units.HitReact(soldier.Id, 1);
                    });
                    var dies = units.Die(soldier.Id);
                    await units.Feed(target.Id, soldier.Id, () => fx.Bite(units.Chest(soldier.Id), units.Head(target.Id)));
                    await dies;
                    await Awaitable.WaitForSecondsAsync(3);
                    Debug.Log($"[combat] {Time.time:0.00} s: up");
                    await units.StandUpFed();
                    await Awaitable.WaitForSecondsAsync(0.5f);
                }
                Debug.Log($"[combat] {Time.time:0.00} s: dies");
                if (template == "bloater")
                {
                    // It bursts as it falls (EventPlayer: the death not waited for, the blast 0.15 s on).
                    var at = units.Feet(target.Id) + Vector3.up * 0.2f * MapSpace.Tile;
                    var falls = units.Die(target.Id);
                    await Awaitable.WaitForSecondsAsync(0.15f);
                    units.BlastAt(at);
                    _ = fx.Explosion(at, 1.5f);
                    fx.Burst(at, 1.5f);
                    await falls;
                }
                else await units.Die(target.Id);
                Debug.Log($"[combat] {Time.time:0.00} s: done");
            };
        }

        /// <summary>
        /// What a horde costs a frame (Gameplay 26/10, the special dead's bodies): BASTION_N of the dead (40 unless said) on a
        /// plain floor under the game's camera (24 tiles), in 0.10.1's horde lab's mix (horde.ts TEMPLATES: three common for
        /// a Corredor, an Acorazado and a Hinchado), every other one walking back and forth; BASTION_SOLO_ZOMBIS=1, all of
        /// them common (Sidekick's), to weigh against. In play mode, three turns of 120 frames, the least of each turn's
        /// mean (real time a frame, in the editor on this machine). BASTION_QUIETOS=1: nobody walks (each waiting in its
        /// own time, Ana 28/10; FigureAnimator's BASTION_SIN_FASE=1, all in step as before); BASTION_DIST its distance;
        /// BASTION_MIRA=x,y the camera on that tile instead (to have the crowd far from where it looks: UnitViews' far ones
        /// every other frame, 4/11). The time a frame is the real one (a stopwatch: the capture's clock is fixed).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Horda -shotPlay -shotCamera "Shot camera" -shotWarm 16 -shotFrames 1 -shotOut &lt;file&gt;
        /// </summary>
        public static void Horda()
        {
            var first = MapLab.Golden("city-7");
            string deadId = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            int n = int.TryParse(Environment.GetEnvironmentVariable("BASTION_N"), out int count) ? count : 40;
            bool plain = Environment.GetEnvironmentVariable("BASTION_SOLO_ZOMBIS") == "1";
            string[] mix = { "zombie", "zombie", "zombie", "xenoid", "mec", "bloater" };
            if (Environment.GetEnvironmentVariable("BASTION_VIEW") == null) Environment.SetEnvironmentVariable("BASTION_VIEW", "game");
            bool still = Environment.GetEnvironmentVariable("BASTION_QUIETOS") == "1";
            Plain(u => u.Id == deadId, 8, 16);
            var like = state.Units[0];
            state.Units = Enumerable.Range(0, n).Select(k =>
            {
                var u = Bastion.Net.Json.Read<Unit>(Bastion.Net.Json.Write(like));
                u.Id = $"h{k}";
                u.Template = plain ? "zombie" : mix[k % mix.Length];
                return Put(u, 6 + k % 8 * 2, 4 + k / 8 * 2, Math.PI / 2);
            }).ToList();
            // (Still: the camera on the crowd's middle, at BASTION_DIST; or on BASTION_MIRA.)
            var aimed = Environment.GetEnvironmentVariable("BASTION_MIRA")?.Split(',').Select(int.Parse).ToArray();
            if ((still || aimed != null) && GameObject.Find("Shot camera")?.GetComponent<Camera>() is Camera shot)
            {
                float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 24;
                int rows = (n + 7) / 8;
                MapSpace.Aim(shot, aimed != null ? MapSpace.World(aimed[0], aimed[1]) : (MapSpace.World(6, 4) + MapSpace.World(6 + Math.Min(n, 8) * 2 - 2, 4 + rows * 2 - 2)) / 2, off);
            }
            sequence = async () =>
            {
                units.Sync(state);
                Reveal();
                // Every other one walking two tiles and back, on and on.
                bool on = true;
                foreach (var u in state.Units.Where((u, k) => !still && k % 2 == 1))
                    Walk(u);
                async void Walk(Unit u)
                {
                    var there = new[] { new Pos { X = u.Pos.X + 1, Y = u.Pos.Y }, new Pos { X = u.Pos.X + 2, Y = u.Pos.Y } };
                    var back = new[] { new Pos { X = u.Pos.X + 1, Y = u.Pos.Y }, new Pos { X = u.Pos.X, Y = u.Pos.Y } };
                    while (on && Application.isPlaying)
                    {
                        await units.MoveAlong(u.Id, there, 1);
                        await units.MoveAlong(u.Id, back, 1);
                    }
                }
                await Awaitable.WaitForSecondsAsync(3);
                double least = double.MaxValue;
                for (int turn = 0; turn < 3; turn++)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    for (int k = 0; k < 120; k++) await Awaitable.NextFrameAsync();
                    least = Math.Min(least, watch.Elapsed.TotalMilliseconds / 120);
                }
                on = false;
                var mixed = state.Units.GroupBy(u => u.Template).Select(g => $"{g.Key} ×{g.Count()}");
                Debug.Log(FormattableString.Invariant($"[horde] {n} of the dead ({string.Join(", ", mixed)}), half walking: {least:0.00} ms a frame (the least of three turns of 120), {QualitySettings.names[QualitySettings.GetQualityLevel()]}"));
            };
        }

        /// <summary>A soldier in cover (hunkered): kneeling with the rifle, two tiles crouched, aims kneeling, fires, back at rest.</summary>
        public static void Crouch()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            Plain(u => u.Id == soldierId, 10, 13);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 10, 10, 0);
            soldier.Hunkered = true;
            // (BASTION_OTRA=blade: «Dos manos», a machete and that one at the other hip.)
            if (Environment.GetEnvironmentVariable("BASTION_OTRA") is string second && second != "") soldier.Arms = new Arms { Primary = "assaultRifle", Melee = "machete", Second = second };
            sequence = async () =>
            {
                units.Sync(state);
                Reveal();
                await Awaitable.WaitForSecondsAsync(1.5f);
                Debug.Log($"[combat] {Time.time:0.00} s: crouched walk");
                await units.MoveAlong(soldier.Id, new[] { new Pos { X = 11, Y = 10 }, new Pos { X = 12, Y = 10 } }, 1);
                await Awaitable.WaitForSecondsAsync(0.5f);
                var at = MapSpace.World(17, 10) + Vector3.up * 1.2f;
                int aim = await units.RaiseWeapon(soldier.Id, at);
                await Awaitable.WaitForSecondsAsync(0.4f);
                for (int shot = 0; shot < 2; shot++)
                {
                    var from = units.Muzzle(soldier.Id);
                    fx.MuzzleFlash(from, Fx.Hex(0xffd27a));
                    units.Recoil(soldier.Id);
                    await fx.Bullet(from, at, Fx.Hex(0xffd27a));
                    await Awaitable.WaitForSecondsAsync(0.6f);
                }
                await units.LowerWeapon(soldier.Id, aim);
                Debug.Log($"[combat] {Time.time:0.00} s: done");
            };
        }

        /// <summary>
        /// The crowbar on a boarded window (Arturo's A11 of 2/11): on city-7's map (BASTION_MAP), a soldier with the pistol and
        /// the crowbar on a free tile inside beside the first boarded window (Abilities.BoardedBeside), the cutaway open on
        /// it; it pries (UnitViews.Pry: the heap topples), then BoardsRemovedEvent and the map drawn again, as UI's event
        /// player does. BASTION_PUERTA=1: a boarded doorway, from the tile out in front of it (city-1 has two; BASTION_N=1
        /// the second). The camera the game's, BASTION_DIST tiles off (12), low from the side (BASTION_VIEW=side) or in front
        /// (=front, BASTION_DIST metres off, 5.5).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Palanca -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 60 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Palanca()
        {
            if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "city-7";
            state = Seen(MapLab.Golden(name));
            MapLab.Lighting(true);
            // (The map from a copy, as UI's event player's: Rebuild tells what changed against it.)
            var view = MapLab.Map(Events.CloneState(state), name);
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            soldier = state.Units.First(u => u.Alive && u.Team == "xcom" && !u.Objective);
            soldier.Arms = new Arms { Primary = null, Pistol = true, Melee = FoundWeaponIds.Crowbar };
            Pos stand = null, boards = null;
            int skip = int.TryParse(Environment.GetEnvironmentVariable("BASTION_N"), out int nth) ? nth : 0;
            for (int i = 0; i < state.Width * state.Height && boards == null && Environment.GetEnvironmentVariable("BASTION_PUERTA") == "1"; i++)
            {
                var look = Bastion.Engine.Decor.DecorOf(state.Decor[i]);
                if (state.Tiles[i] != TileKinds.High || look?.Kind != DecorKinds.DoorBoards || skip-- > 0) continue;
                var d = Bastion.Engine.Grid.Dirs4[look.Facing];
                boards = new Pos { X = i % state.Width, Y = i / state.Width };
                stand = new Pos { X = boards.X + d.X, Y = boards.Y + d.Y };
            }
            for (int i = 0; i < state.Width * state.Height && boards == null; i++)
            {
                var p = new Pos { X = i % state.Width, Y = i / state.Width };
                if (state.Tiles[i] != TileKinds.Floor || Bastion.Engine.Grid.UnitAt(state, p) != null) continue;
                var near = Abilities.BoardedBeside(state, p);
                if (near.Count == 0) continue;
                stand = p;
                boards = near[0];
            }
            soldier.Pos = stand;
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 800;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            camera.fieldOfView = 40;
            var at = Vector3.Lerp(MapSpace.TileToWorld(state, stand), MapSpace.TileToWorld(state, boards), 0.5f);
            if (Environment.GetEnvironmentVariable("BASTION_VIEW") == "side")
            {
                var across = Vector3.Cross(Vector3.up, MapSpace.TileToWorld(state, boards) - MapSpace.TileToWorld(state, stand)).normalized;
                camera.transform.position = at + across * 4.5f + Vector3.up * 1.6f;
                camera.transform.LookAt(at + Vector3.up * 0.7f);
            }
            else if (Environment.GetEnvironmentVariable("BASTION_VIEW") == "front")
            {
                // (In front of it, a little to one side, past the soldier.)
                var wall = MapSpace.TileToWorld(state, boards);
                var outward = (MapSpace.TileToWorld(state, stand) - wall).normalized;
                float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float metres) ? metres : 5.5f;
                camera.transform.position = wall + outward * off + Vector3.Cross(Vector3.up, outward).normalized * off * 0.58f + Vector3.up * 1.8f;
                camera.transform.LookAt(wall + Vector3.up * 1.2f);
            }
            else
            {
                float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 12;
                MapSpace.Aim(camera, at, off);
            }
            if (Cutaway.Current != null) Cutaway.Current.Focus.selected = soldier.Id;
            // BASTION_CORTE=0: no cutaway (to see the walls whole).
            if (Cutaway.Current != null && Environment.GetEnvironmentVariable("BASTION_CORTE") == "0") Cutaway.Current.enabled = false;
            Debug.Log($"[combat] {name}: {soldier.Id} on ({stand.X},{stand.Y}) by the boarded {Abilities.Boards(state, boards)} at ({boards.X},{boards.Y})");
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[combat] {Time.time:0.00} s: pries; {units.ArmsReport(soldier.Id)}; map {(MapView.Current == view ? "current" : "not current")}");
                    // (Each frame of it, [palanca]: the bar's tip short of the edge between its tile and the boards' (m, past it
                    // below 0) and its height, and the left palm from the bar's line (m); the 3D review's A-20, 10/11.)
                    bool pried = false;
                    async void Bar()
                    {
                        var edge = (MapSpace.TileToWorld(state, stand) + MapSpace.TileToWorld(state, boards)) / 2;
                        var outward = MapSpace.TileToWorld(state, stand) - MapSpace.TileToWorld(state, boards);
                        outward.y = 0;
                        outward.Normalize();
                        var rig = Figures.FeetOf(soldier.Id)?.GetComponentInChildren<Animator>();
                        while (!pried && units != null)
                        {
                            await Awaitable.NextFrameAsync();
                            if (!(units.BladeForLab(soldier.Id) is var (grip, tip)) || rig == null) continue;
                            float l = -1;
                            if (rig.GetBoneTransform(HumanBodyBones.LeftHand) is Transform h && rig.GetBoneTransform(HumanBodyBones.LeftMiddleProximal) is Transform k)
                            {
                                var palm = Vector3.Lerp(h.position, k.position, 0.6f);
                                var line = tip - grip;
                                float u = Mathf.Clamp01(Vector3.Dot(palm - grip, line) / Mathf.Max(line.sqrMagnitude, 1e-6f));
                                l = Vector3.Distance(palm, grip + line * u);
                            }
                            Debug.Log(FormattableString.Invariant($"[palanca] {Time.time:0.000} tip {Vector3.Dot(tip - edge, outward):0.000} up {tip.y - units.Feet(soldier.Id).y:0.000} L {l:0.000}"));
                        }
                    }
                    Bar();
                    await units.Pry(soldier.Id, MapSpace.TileToWorld(state, boards, 0.9f), boards);
                    pried = true;
                    Events.ApplyEvent(state, new BoardsRemovedEvent { Unit = soldier.Id, Tile = boards });
                    Debug.Log($"[combat] rebuilt {view.Rebuild(Events.CloneState(state))} tiles");
                    units.Sync(state);
                    Debug.Log($"[combat] {Time.time:0.00} s: boards gone, ({boards.X},{boards.Y}) {state.Tiles[boards.Y * state.Width + boards.X]}");
                    await Awaitable.WaitForSecondsAsync(2);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// Hiding (Esconderse, Ana's #1 of 1/11): on city-7's map (BASTION_MAP), a soldier walks to a tile with cover two to
        /// six tiles off, with one of the dead in sight beyond that cover, hides (UnitViews.Hide, then HiddenEvent, as UI's
        /// event player plays it), waits hidden, and gets up as the squad's turn comes (Unit.Hidden gone). BASTION_ARMAS=
        /// pistola: the pistol alone. BASTION_ANTES=1: the event left out, as the client was before it. The camera the
        /// game's, BASTION_DIST tiles off (24 unless said; 9 its nearest), or low from the side (BASTION_VIEW=side).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Esconderse -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 100 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Esconderse()
        {
            if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "city-7";
            state = Seen(MapLab.Golden(name));
            MapLab.Lighting(true);
            MapLab.Map(state, name);
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            static int Off(Pos a, Pos b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
            soldier = state.Units.First(u => u.Alive && u.Team == "xcom" && !u.Objective);
            if (Environment.GetEnvironmentVariable("BASTION_ARMAS") == "pistola") soldier.Arms = new Arms { Primary = null, Pistol = true };
            var start = soldier.Pos;
            var reach = Paths.ComputeReach(state, soldier, Paths.CostPerAp(soldier));
            var far = Paths.ComputeReach(state, soldier, Paths.MaxMoveCost(soldier) * 3);
            // (Where it ends and where the dead one stands: cover between them, in its sight; the nearest such, the higher cover first.)
            var dead = state.Units.Where(u => u.Alive && u.Team != "xcom" && !u.Objective).ToList();
            Pos end = null, spot = null;
            foreach (var d in Paths.Destinations(state, soldier, reach).Where(d => Off(d.Pos, start) is >= 2 and <= 6 && Cover.HasAnyCover(state, d.Pos))
                .OrderByDescending(d => Cover.CoverSides(state, d.Pos).Max()).ThenBy(d => d.Cost))
            {
                soldier.Pos = d.Pos;
                foreach (var t in Paths.Destinations(state, soldier, far).Where(t => Off(t.Pos, d.Pos) is >= 5 and <= 7 && Cover.CoverAgainst(state, d.Pos, t.Pos) > 0))
                {
                    dead[0].Pos = new Pos { X = t.Pos.X, Y = t.Pos.Y, Z = t.Pos.Z };
                    if (!Los.CanSee(state, soldier, dead[0])) continue;
                    spot = dead[0].Pos;
                    break;
                }
                if (spot == null) continue;
                end = d.Pos;
                break;
            }
            soldier.Pos = start;
            target = dead[0];
            path = Paths.BuildPath(state, soldier, reach, end).ToArray();
            Debug.Log($"[combat] {name}: {soldier.Id} ({start.X},{start.Y}) walks {path.Length} tiles to ({end.X},{end.Y}), cover {string.Join(" ", Cover.CoverSides(state, end))} (N E S W), {target.Id} {target.Template} at ({spot.X},{spot.Y})");

            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 800;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            camera.fieldOfView = 40;
            float off = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float tiles) ? tiles : 24;
            // (BASTION_VIEW=side: low from the west, the soldier in profile, to check the clip.)
            if (Environment.GetEnvironmentVariable("BASTION_VIEW") == "side")
            {
                var at = MapSpace.TileToWorld(state, end);
                camera.transform.position = at + new Vector3(-5.5f, 1.3f, -1.5f);
                camera.transform.LookAt(at + Vector3.up * 0.8f);
            }
            else MapSpace.Aim(camera, Vector3.Lerp(MapSpace.TileToWorld(state, end), MapSpace.TileToWorld(state, spot), 0.3f), off);
            bool before = Environment.GetEnvironmentVariable("BASTION_ANTES") == "1";
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    // (Every half second, [armas]: where each of its weapons is and whether it shows, and how deep they go into
                    // the body; the 3D review's A-23, 10/11: the pistol «gone» while hidden.)
                    bool over = false;
                    async void Arms()
                    {
                        while (!over && units != null)
                        {
                            Debug.Log(FormattableString.Invariant($"[armas] {Time.time:0.00} {units.ArmsReport(soldier.Id)} {IntoReport(soldier.Id)}"));
                            await Awaitable.WaitForSecondsAsync(0.5f);
                        }
                    }
                    Arms();
                    await Awaitable.WaitForSecondsAsync(1);
                    Debug.Log($"[combat] {Time.time:0.00} s: walks");
                    await units.MoveAlong(soldier.Id, path, 1);
                    soldier.Pos = end;
                    units.Sync(state);
                    await Awaitable.WaitForSecondsAsync(0.5f);
                    Debug.Log($"[combat] {Time.time:0.00} s: hides");
                    if (!before)
                    {
                        await units.Hide(soldier.Id);
                        Events.ApplyEvent(state, new HiddenEvent { Unit = soldier.Id });
                        units.Sync(state);
                    }
                    Debug.Log($"[combat] {Time.time:0.00} s: hidden, facing {units.Feet(soldier.Id)}");
                    await Awaitable.WaitForSecondsAsync(3);
                    Debug.Log($"[combat] {Time.time:0.00} s: the squad's turn");
                    soldier.Hidden = null;
                    units.Sync(state);
                    await Awaitable.WaitForSecondsAsync(2);
                    over = true;
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// A soldier's weapons as 0.10.1's ARMS_CASES (weaponLab.ts; BASTION_ARMAS: «pistola» the pistol alone, «fusil» a
        /// rifle and the pistol drawn to fire, «cuchillo» a rifle and the knife at the belt, «machete» a shotgun and the
        /// machete): at rest 2 s, aims at one of the dead four tiles off and fires twice, lowers it, reloads, and strikes the
        /// dead one brought up beside it. On a plain floor, the camera low from the side (BASTION_VIEW=game, the game's).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Armas -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 120 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Armas()
        {
            var first = MapLab.Golden("city-7");
            string soldierId = first.Units.First(u => u.Alive && u.Team == "xcom").Id;
            string deadId = first.Units.First(u => u.Alive && u.Template == "zombie").Id;
            Plain(u => u.Id == soldierId || u.Id == deadId, 10, 13);
            soldier = Put(state.Units.First(u => u.Id == soldierId), 10, 10, 0);
            target = Put(state.Units.First(u => u.Id == deadId), 14, 10, Math.PI);
            string which = Environment.GetEnvironmentVariable("BASTION_ARMAS") ?? "pistola";
            soldier.Template = "rookie";
            // (BASTION_COMPLEXION=heavy, slim…: its build, the sex kept.)
            if (Environment.GetEnvironmentVariable("BASTION_COMPLEXION") is string build && soldier.Appearance != null) soldier.Appearance.Build = build;
            soldier.Arms = which switch
            {
                "fusil" => new Arms { Primary = "assaultRifle" },
                "cuchillo" => new Arms { Primary = "assaultRifle" },
                "machete" => new Arms { Primary = "pumpShotgun", Melee = "machete" },
                // (hoja:katana, hoja:rake…: a rifle and that blade where it rides, at the belt or across the back.)
                _ when which.StartsWith("hoja:") => new Arms { Primary = "assaultRifle", Melee = which.Substring(5) },
                // (pistola-hoja:crowbar…: the pistol in the hand and that blade, as a new campaign's start.)
                _ when which.StartsWith("pistola-hoja:") => new Arms { Primary = null, Pistol = true, Melee = which.Substring(13) },
                _ => new Arms { Primary = null },
            };
            bool sidearm = which == "fusil";
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    // (BASTION_SIN_ABRIR=1: the pistol at rest not kept out of the thigh.)
                    PistolSpread.Off = Environment.GetEnvironmentVariable("BASTION_SIN_ABRIR") == "1";
                    Debug.Log($"[combat] {Time.time:0.00} s: {which}, at rest");
                    // (Its arm as it waits, every tenth of a second: the pistol's kept out of the thigh, PistolSpread.)
                    for (int k = 0; k < 20; k++)
                    {
                        await Awaitable.WaitForSecondsAsync(0.1f);
                        string report = units.ArmsReport(soldier.Id);
                        int outAt = report.IndexOf("the arm out ", StringComparison.Ordinal);
                        if (outAt >= 0) Debug.Log($"[armas] {Time.time:0.00} s: {report.Substring(outAt, 17)}");
                    }
                    Debug.Log($"[armas] at rest: {units.ArmsReport(soldier.Id)}");
                    var at = units.Chest(target.Id);
                    Debug.Log($"[combat] {Time.time:0.00} s: aims");
                    int aim = await units.RaiseWeapon(soldier.Id, at, sidearm);
                    await Awaitable.WaitForSecondsAsync(0.4f);
                    for (int shot = 0; shot < 2; shot++)
                    {
                        var from = units.Muzzle(soldier.Id);
                        fx.MuzzleFlash(from, Fx.Hex(0xffd27a));
                        units.Recoil(soldier.Id);
                        await fx.Bullet(from, at, Fx.Hex(0xffd27a));
                        await Awaitable.WaitForSecondsAsync(0.4f);
                    }
                    await units.LowerWeapon(soldier.Id, aim);
                    await Awaitable.WaitForSecondsAsync(0.8f);
                    Debug.Log($"[combat] {Time.time:0.00} s: reloads");
                    await units.Reload(soldier.Id);
                    await Awaitable.WaitForSecondsAsync(0.8f);
                    // The dead one brought up beside it, to strike.
                    await units.MoveAlong(target.Id, new[] { new Pos { X = 13, Y = 10 }, new Pos { X = 12, Y = 10 }, new Pos { X = 11, Y = 10 } }, 1);
                    await Awaitable.WaitForSecondsAsync(0.3f);
                    Debug.Log($"[combat] {Time.time:0.00} s: strikes");
                    await units.Lunge(soldier.Id, target.Id, false, () => Debug.Log($"[combat] {Time.time:0.00} s: the blow lands; {units.ArmsReport(soldier.Id)}"));
                    Debug.Log($"[armas] after: {units.ArmsReport(soldier.Id)}");
                    await Awaitable.WaitForSecondsAsync(1f);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
        }

        /// <summary>
        /// Each figure of a state (BASTION_MAP, step2/city-3-elimination unless said) checked in play mode: how far its head
        /// bone is, across, from the middle of what is drawn (UI's marks hang over the head bone).
        /// </summary>
        public static void Heads()
        {
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "../step2/city-3-elimination";
            state = Seen(MapLab.Golden(name));
            MapLab.Lighting(true);
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            sequence = async () =>
            {
                units.Sync(state);
                Reveal();
                await Awaitable.WaitForSecondsAsync(0.5f);
                foreach (var u in state.Units.Where(u => u.Alive))
                {
                    var feet = Figures.FeetOf(u.Id);
                    var head = Figures.HeadOf(u.Id);
                    if (feet == null || head == null) continue;
                    var renderers = feet.GetComponentsInChildren<SkinnedMeshRenderer>();
                    if (renderers.Length == 0) continue;
                    var drawn = renderers.Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                    var off = head.position - drawn.center;
                    off.y = 0;
                    var lean = head.position - feet.position;
                    lean.y = 0;
                    Debug.Log($"[heads] {u.Id}: head {lean.magnitude:0.00} m across from its feet");
                    string figure = feet.childCount > 0 ? feet.GetChild(0).name : "-";
                    Debug.Log($"[heads] {u.Id} {u.Template} {figure}: head {off.magnitude:0.00} m across from the middle of what is drawn" + (off.magnitude > 0.3f ? "  <<<" : ""));
                    // A red ball on the head bone, to see it against the head drawn.
                    var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    ball.transform.SetParent(head, false);
                    ball.transform.localScale = Vector3.one * 0.12f / head.lossyScale.x;
                    ball.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.red };
                }
                // The camera, as UI's game camera, on the first of the dead of preset BASTION_PRESET (ApocalypseZombie_02 unless said).
                string preset = Environment.GetEnvironmentVariable("BASTION_PRESET") ?? "ApocalypseZombie_02";
                var one = state.Units.FirstOrDefault(u => u.Alive && Figures.FeetOf(u.Id) is Transform f && f.childCount > 0 && f.GetChild(0).name == preset);
                if (one != null) MapSpace.Aim(Camera.main, Figures.FeetOf(one.Id).position, 12);
            };
            var shot = new GameObject("Shot camera").AddComponent<Camera>();
            shot.tag = "MainCamera";
            shot.clearFlags = CameraClearFlags.SolidColor;
            shot.backgroundColor = new Color(0.5f, 0.5f, 0.52f);
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// The scene Partida as the game starts it, without UI: in play mode a recorded state (BASTION_MAP) is shown by
        /// Battlefield (the map from the game's catalog, not the editor's) and the figures put on it; the camera
        /// («Cámara») over the squad, 24 tiles off (UI's default). Run with -shotScene Assets/Bastion/Scenes/Partida.unity
        /// -shotPlay -shotCamera Cámara.
        /// </summary>
        public static void Partida()
        {
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "city-7";
            state = Seen(MapLab.Golden(name));
            EditorApplication.playModeStateChanged += change =>
            {
                if (change != PlayModeStateChange.EnteredPlayMode) return;
                try
                {
                    Battlefield.Current.Show(state);
                    UnitViews.Current.Sync(state);
                    var squad = state.Units.Where(u => u.Alive && u.Team == "xcom").Select(u => MapSpace.TileToWorld(state, u.Pos)).ToList();
                    var middle = squad.Aggregate(Vector3.zero, (a, b) => a + b) / Mathf.Max(1, squad.Count);
                    MapSpace.Aim(Camera.main, middle, 24);
                    Debug.Log($"[combat] Partida: {name} shown, {state.Units.Count} units");
                }
                catch (Exception e)
                {
                    Debug.LogError("[combat] " + e);
                }
            };
        }

        /// <summary>
        /// One of the dead inside a building not found (Ana, 7/11 #14), in the scene Partida as Partida: the door of a
        /// building nobody has found nearest the squad, one of the dead put on the tile inside it and a soldier two tiles
        /// out in the street, on a wall the game's camera looks over (north or east: what is inside it in sight from the
        /// street side); the camera on the door, 24 tiles off. In play mode, from 5 s in (a strip's first frame), 1.2 s
        /// apart: UI's contact (ForceVisible), the event's Sync after it, the dead one in the doorway (Sync), back inside
        /// as a shade, and the building found (Discovered). Each step logged ([sin descubrir]: drawn or not). BASTION_PASO=n
        /// stops at step n (0 the first Sync … 5 found); BASTION_ANTES=1, the contact as it was before 7/11 (shown for
        /// good, wherever it stands: Reveal).
        ///   unity/tools/captura.sh -shotScene Assets/Bastion/Scenes/Partida.unity -shotSetup Bastion.EditorTools.CombatLab.SinDescubrir
        ///     -shotPlay -shotCamera Cámara -shotFrames 16 -shotFps 2 -shotOut &lt;folder&gt;
        /// </summary>
        public static void SinDescubrir()
        {
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "city-7";
            state = Seen(MapLab.Golden(name));
            int last = int.TryParse(Environment.GetEnvironmentVariable("BASTION_PASO"), out int n) ? n : 5;
            bool before = Environment.GetEnvironmentVariable("BASTION_ANTES") == "1";
            static bool Door(string k) => k == TileKinds.Door || k == TileKinds.DoorOpen;
            var squad = state.Units.Where(u => u.Alive && u.Team == "xcom" && !u.Objective).ToList();
            var middle = new Pos { X = (int)squad.Average(u => u.Pos.X), Y = (int)squad.Average(u => u.Pos.Y), Z = 0 };
            // A door on the ground with a building not found on one side (its floor) and the street on the other.
            (Pos door, Pos inside, Pos outside)? best = null;
            for (int y = 1; y < state.Height - 1; y++)
                for (int x = 1; x < state.Width - 1; x++)
                {
                    var at = new Pos { X = x, Y = y, Z = 0 };
                    if (!Door(Bastion.Engine.Grid.KindAt(state, at))) continue;
                    foreach (var d in Bastion.Engine.Grid.Dirs4)
                    {
                        // (Inside it south or west of its door: the door on its far side, the inside in front of it.)
                        if (!(d.Y == 1 || d.X == -1)) continue;
                        var a = new Pos { X = x + d.X, Y = y + d.Y, Z = 0 };
                        var b = new Pos { X = x - d.X * 3, Y = y - d.Y * 3, Z = 0 };
                        if (!Bastion.Engine.Grid.InBounds(state, a.X, a.Y) || !Bastion.Engine.Grid.InBounds(state, b.X, b.Y)) continue;
                        if (state.Storeys[Bastion.Engine.Grid.TileIndex(state, a.X, a.Y)] <= 0 || state.Storeys[Bastion.Engine.Grid.TileIndex(state, b.X, b.Y)] > 0) continue;
                        if (Bastion.Engine.Grid.KindAt(state, a) != TileKinds.Floor || !Bastion.Engine.Grid.CanStandOn(Bastion.Engine.Grid.KindAt(state, b))) continue;
                        if (Bastion.Engine.Grid.UnitAt(state, a) != null || Bastion.Engine.Grid.UnitAt(state, b) != null || !Buildings.Hidden(state, a)) continue;
                        if (best == null || Bastion.Engine.Grid.Distance(at, middle) < Bastion.Engine.Grid.Distance(best.Value.door, middle)) best = (at, a, b);
                    }
                }
            if (best == null) { Debug.LogError("[sin descubrir] no door of a building not found"); return; }
            var (doorAt, insideAt, outsideAt) = best.Value;
            var dead = state.Units.Where(u => u.Alive && u.Team != "xcom" && Gaits.MovesDead(u.Template)).OrderBy(u => Bastion.Engine.Grid.Distance(u.Pos, doorAt)).First();
            dead.Pos = insideAt;
            var looker = squad[0];
            looker.Pos = outsideAt;
            Debug.Log($"[sin descubrir] {name}: door {doorAt.X},{doorAt.Y}; {dead.Id} inside on {insideAt.X},{insideAt.Y}; {looker.Id} out on {outsideAt.X},{outsideAt.Y}");
            EditorApplication.playModeStateChanged += change =>
            {
                if (change != PlayModeStateChange.EnteredPlayMode) return;
                _ = Steps();
            };
            async Awaitable Steps()
            {
                try
                {
                    Battlefield.Current.Show(state);
                    var figures = UnitViews.Current;
                    MapSpace.Aim(Camera.main, MapSpace.TileToWorld(state, doorAt), 24);
                    void Say(int step, string what)
                    {
                        bool shown = figures.Shown(dead.Id);
                        bool drawn = shown && (figures.BodyRenderers(dead.Id)?.Any(r => r.enabled) ?? false);
                        Debug.Log($"[sin descubrir] {step} {what}: {(drawn ? "drawn" : shown ? "active, not drawn" : "not shown")}");
                    }
                    // (As UI's event player after each event: the figures and the fog as the state is now.)
                    void Settle()
                    {
                        state.Seq++;
                        figures.Sync(state);
                        Fog.Current?.Show(state, true);
                    }
                    Settle();
                    Say(0, "Sync");
                    if (last <= 0) return;
                    await Awaitable.WaitForSecondsAsync(5);
                    if (before) figures.Reveal(dead.Id);
                    else figures.ForceVisible(dead.Id);
                    await Awaitable.NextFrameAsync();
                    Say(1, "contact (ForceVisible)");
                    if (last <= 1) return;
                    await Awaitable.WaitForSecondsAsync(1.2f);
                    Settle();
                    Say(2, "the event's Sync after");
                    if (last <= 2) return;
                    await Awaitable.WaitForSecondsAsync(1.2f);
                    dead.Pos = doorAt;
                    Settle();
                    Say(3, $"in the doorway (in the squad's sight: {Los.TeamVisibility(state, "xcom")[Bastion.Engine.Grid.NodeOf(state, doorAt)]})");
                    if (last <= 3) return;
                    await Awaitable.WaitForSecondsAsync(1.2f);
                    dead.Pos = insideAt;
                    Settle();
                    figures.Shade(dead.Id, true);
                    await Awaitable.NextFrameAsync();
                    Say(4, "inside again, a shade");
                    if (last <= 4) return;
                    await Awaitable.WaitForSecondsAsync(1.2f);
                    figures.Shade(dead.Id, false);
                    Buildings.Discover(state, insideAt, true);
                    Settle();
                    figures.ForceVisible(dead.Id);
                    await Awaitable.NextFrameAsync();
                    Say(5, $"its building found ({state.Discovered?.Count ?? 0} tiles known), ForceVisible");
                }
                catch (Exception e)
                {
                    Debug.LogError("[sin descubrir] " + e);
                }
            }
        }

        /// <summary>
        /// One of the dead out through a window of a building not found (Arturo, 6/12: «parecía haber spawneado en lugar de
        /// salir por la ventana»), in the scene Partida: the ground window of a building nobody has found nearest the squad,
        /// one of the dead two tiles inside, a soldier out in the street to a side; the camera on the window (BASTION_DIST
        /// tiles off, 12 unless said). In play mode, 5.5 s in, it walks out through the window as UI's event player plays a
        /// MovedEvent out of the fog: a shade till the step into the first tile the squad sees, then ForceVisible. Each
        /// frame logged ([ventana]: seconds into the walk, its tile, drawn or not).
        ///   unity/tools/captura.sh -shotScene Assets/Bastion/Scenes/Partida.unity -shotSetup Bastion.EditorTools.CombatLab.Ventana
        ///     -shotPlay -shotCamera Cámara -shotFrames 40 -shotFps 20 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Ventana()
        {
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "city-7";
            state = Seen(MapLab.Golden(name));
            float far = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) ? f : 12;
            var squad = state.Units.Where(u => u.Alive && u.Team == "xcom" && !u.Objective).ToList();
            var middle = new Pos { X = (int)squad.Average(u => u.Pos.X), Y = (int)squad.Average(u => u.Pos.Y), Z = 0 };
            bool In(Pos p) => Bastion.Engine.Grid.InBounds(state, p.X, p.Y);
            int Storeys(Pos p) => state.Storeys[Bastion.Engine.Grid.TileIndex(state, p.X, p.Y)];
            bool Free(Pos p) => In(p) && Bastion.Engine.Grid.CanStandOn(Bastion.Engine.Grid.KindAt(state, p)) && Bastion.Engine.Grid.UnitAt(state, p) == null;
            (Pos window, Vec2 d, Pos looker)? best = null;
            for (int y = 3; y < state.Height - 3; y++)
                for (int x = 3; x < state.Width - 3; x++)
                {
                    var at = new Pos { X = x, Y = y, Z = 0 };
                    if (!Bastion.Engine.Grid.IsWindow(Bastion.Engine.Grid.KindAt(state, at))) continue;
                    foreach (var d in Bastion.Engine.Grid.Dirs4)
                    {
                        // (Inside it north or west of its window: its street side, south or east, is the one the game's camera looks at.)
                        if (!(d.Y == -1 || d.X == -1)) continue;
                        Pos P(int along, int across) => new Pos { X = x + d.X * along - d.Y * across, Y = y + d.Y * along + d.X * across, Z = 0 };
                        if (!In(P(3, 0)) || !In(P(-5, 3)) || !In(P(-5, -3))) continue;
                        if (!Free(P(1, 0)) || !Free(P(2, 0)) || Storeys(P(1, 0)) <= 0 || Storeys(P(2, 0)) <= 0) continue;
                        if (!Free(P(-1, 0)) || !Free(P(-2, 0)) || Storeys(P(-1, 0)) > 0 || Storeys(P(-2, 0)) > 0) continue;
                        foreach (int across in new[] { 3, -3 })
                        {
                            var looker = P(-4, across);
                            if (!Free(looker) || Storeys(looker) > 0) continue;
                            if (!Buildings.Hidden(state, P(1, 0), new[] { looker }) || !Buildings.Hidden(state, P(2, 0), new[] { looker })) continue;
                            if (best == null || Bastion.Engine.Grid.Distance(at, middle) < Bastion.Engine.Grid.Distance(best.Value.window, middle)) best = (at, d, looker);
                        }
                    }
                }
            if (best == null) { Debug.LogError("[ventana] no window of a building not found"); return; }
            var (windowAt, into, lookerAt) = best.Value;
            Pos Q(int along) => new Pos { X = windowAt.X + into.X * along, Y = windowAt.Y + into.Y * along, Z = 0 };
            var dead = state.Units.Where(u => u.Alive && u.Team != "xcom" && Gaits.MovesDead(u.Template)).OrderBy(u => Bastion.Engine.Grid.Distance(u.Pos, windowAt)).First();
            dead.Pos = Q(2);
            // (The rest of the squad away from it: what they find is not this lab's.)
            squad[0].Pos = lookerAt;
            var path = new System.Collections.Generic.List<Pos> { Q(1), Q(0), Q(-1), Q(-2) };
            Debug.Log($"[ventana] {name}: window {windowAt.X},{windowAt.Y}; {dead.Id} ({dead.Template}) inside on {dead.Pos.X},{dead.Pos.Y}; {squad[0].Id} out on {lookerAt.X},{lookerAt.Y}");
            EditorApplication.playModeStateChanged += change =>
            {
                if (change != PlayModeStateChange.EnteredPlayMode) return;
                _ = Steps();
            };
            async Awaitable Steps()
            {
                try
                {
                    Battlefield.Current.Show(state);
                    var figures = UnitViews.Current;
                    MapSpace.Aim(Camera.main, MapSpace.TileToWorld(state, windowAt), far);
                    state.Seq++;
                    figures.Sync(state);
                    Fog.Current?.Show(state, true);
                    await Awaitable.WaitForSecondsAsync(5.5f);
                    // As UI's event player (EventPlayer, MovedEvent): a shade up to the step into the first tile in sight.
                    var sight = Los.TeamVisibility(state, "xcom");
                    int first = path.FindIndex(p => sight[p.Y * state.Width + p.X]);
                    var seconds = figures.StepSeconds(dead.Id, dead.Pos, path, 1, 1);
                    float reveal = 0;
                    for (int k = 0; k < first && k < seconds.Length; k++) reveal += seconds[k];
                    Debug.Log($"[ventana] steps {figures.StepsOf(dead.Pos, path)}; first tile in sight {first}; shown {reveal:0.00} s in; starts at game time {Time.time:0.00}");
                    if (first < 0) return;
                    if (first == 0) figures.ForceVisible(dead.Id);
                    else figures.Shade(dead.Id, true);
                    var walk = figures.MoveAlong(dead.Id, path, 1, 1);
                    float start = Time.time;
                    bool shown = first == 0, was = false;
                    while (!walk.GetAwaiter().IsCompleted)
                    {
                        if (!shown && Time.time - start >= reveal)
                        {
                            shown = true;
                            figures.ForceVisible(dead.Id);
                            figures.Shade(dead.Id, false);
                        }
                        await Awaitable.NextFrameAsync();
                        bool drawn = figures.Shown(dead.Id) && (figures.BodyRenderers(dead.Id)?.Any(r => r.enabled) ?? false);
                        var tile = MapSpace.WorldToTile(figures.Feet(dead.Id));
                        if (drawn != was) Debug.Log($"[ventana] {Time.time - start:0.00} s (game time {Time.time:0.00}): {(drawn ? "drawn" : "not drawn")} on {tile.x},{tile.y}, {Vector3.Distance(figures.Feet(dead.Id), MapSpace.TileToWorld(state, windowAt)):0.00} m from the window's middle");
                        was = drawn;
                    }
                    await walk;
                    figures.Shade(dead.Id, false);
                    dead.Pos = path[path.Count - 1];
                    state.Seq++;
                    figures.Sync(state);
                    Fog.Current?.Show(state, true);
                    Debug.Log($"[ventana] walked in {Time.time - start:0.00} s");
                }
                catch (Exception e)
                {
                    Debug.LogError("[ventana] " + e);
                }
            }
        }

        /// <summary>
        /// La Lata at a mission's evacuation (mapView.ts placeBus, evacBus.ts): a recorded mission with its bay (BASTION_MAP,
        /// step2/city-11-scavenge unless said), as the campaign's vehicle BASTION_VEHICULO (0 the 4×4, 1 the van, 2 the lorry,
        /// 3 the bus, as unless said; 4 the motorbike), the camera on its bay as the game puts it when it goes (16 tiles off; BASTION_DIST
        /// another). BASTION_IR=1, in play mode: it goes (MapView.LataDeparts) from the first frame of a strip. BASTION_SUBEN=1,
        /// a strip in edit mode instead: the squad on the zone, all boarding at once 0.3 s in (UnitViews.Board, as UI's event
        /// player does: Arturo, 31/10, his #1), and La Lata going once they have (made in play mode, the figures weren't drawn).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Evac -shotOut lata.png
        ///   BASTION_SUBEN=1 unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Evac -shotFrames 40 -shotFps 10 -shotOut tira
        ///   BASTION_IR=1 unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Evac -shotPlay -shotFrames 30 -shotFps 10 -shotOut tira
        /// BASTION_LAB_GUARDADO=a room's save instead of a recording (T21: an expedition's, its seats by La Lata's doors), and
        /// with BASTION_SUBEN=1 each one's nearest door logged ([plazas]); BASTION_GIRO=auto, the camera to its doors' side.
        /// </summary>
        public static void Evac()
        {
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "../step2/city-11-scavenge";
            // (BASTION_LAB_GUARDADO=a room's save: its state, an expedition's with La Lata's seats by its doors, T21.)
            string saved = Environment.GetEnvironmentVariable("BASTION_LAB_GUARDADO");
            if (!string.IsNullOrEmpty(saved)) name = "guardado";
            state = Seen(string.IsNullOrEmpty(saved) ? MapLab.Golden(name) : Bastion.Net.Json.Read<GameState>(Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(saved))["state"].ToString()));
            if (int.TryParse(Environment.GetEnvironmentVariable("BASTION_VEHICULO"), out int vehicle)) state.Vehicle = vehicle;
            // (BASTION_MORRO=1: a game saved before cuadro 250 as the engine makes one since, Setup.NoseIn: La Lata turned
            // nose in, to the side of its line with more map, its bay's decor with it.)
            if (Environment.GetEnvironmentVariable("BASTION_MORRO") == "1" && state.Mission?.EvacBus is EvacBus bus && bus.Tiles.Count > 0)
            {
                var way = Bastion.Engine.Grid.Dirs4[((bus.Heading % 4) + 4) % 4];
                double cx = bus.Tiles.Average(t => t.X), cy = bus.Tiles.Average(t => t.Y);
                double Room(int sign) => way.X * sign > 0 ? state.Width - 1 - cx : way.X * sign < 0 ? cx : way.Y * sign > 0 ? state.Height - 1 - cy : cy;
                bool turns = Room(1) < Room(-1);
                if (turns)
                {
                    bus.Heading = (((bus.Heading + 2) % 4) + 4) % 4;
                    foreach (var t in bus.Tiles)
                    {
                        int i = t.Y * state.Width + t.X;
                        if (state.Decor != null && i < state.Decor.Count && Decor.DecorOf(state.Decor[i])?.Kind == DecorKinds.Bus) state.Decor[i] = Decor.DecorCode(DecorKinds.Bus, bus.Heading);
                    }
                }
                Debug.Log($"[lata] nose in: {(turns ? "turned" : "as it was")}, heading {bus.Heading}, room ahead {Room(1)}, behind {Room(-1)}");
            }
            MapLab.Lighting(state.Mission?.Night != true);
            var view = MapLab.Map(state, name);
            var way_ = MapBuilder.BusWayOut(state);
            Debug.Log($"[lata] its way out: {way_.X},{way_.Y}{(MapBuilder.BusShutIn(state) ? ", shut in: it fades where it stands" : "")}");
            var bay = state.Mission?.EvacBus?.Tiles;
            var zone = state.Mission?.EvacZone;
            var tiles = bay != null && bay.Count > 0 ? bay : zone;
            // game.ts busTile: the bay's tile nearest its middle (else the zone's).
            float mx = (float)tiles.Average(t => t.X), my = (float)tiles.Average(t => t.Y);
            var at = tiles.OrderBy(t => (t.X - mx) * (t.X - mx) + (t.Y - my) * (t.Y - my)).First();
            var camera = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Shot camera") ?? new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 800;
            float distance = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float d) ? d : 16;
            MapSpace.Aim(camera, MapSpace.TileToWorld(state, new Pos { X = at.X, Y = at.Y }), distance);
            MapLab.Lighting(state.Mission?.Night != true);
            Debug.Log($"[combat] {name}: La Lata ({view.Lata?.Vehicle}) at the bay's ({at.X},{at.Y}), {(view.Lata != null && view.Lata.Shown ? "waiting" : "gone")}");
            if (Environment.GetEnvironmentVariable("BASTION_SUBEN") == "1" && zone != null)
            {
                var squad = state.Units.Where(u => u.Alive && u.Team == "xcom").ToList();
                for (int k = 0; k < squad.Count; k++)
                    if (k < zone.Count) squad[k].Pos = new Pos { X = zone[k].X, Y = zone[k].Y, Z = 0 };
                    else squad[k].Evacuated = true;
                units = new GameObject("Unidades").AddComponent<UnitViews>();
                units.Sync(state);
                units.MasksNow();
                // (T21: each one's place against La Lata's doors, the nearest's and how far, in metres; and the camera, at
                // BASTION_GIRO=auto, turned the game's way, 90° by 90°, to the side its doors are on.)
                if (view.Lata != null)
                {
                    // (Its doorways in tiles, 0.10.1's frame, z south: in Unity's world.)
                    var doors = view.Lata.Doorways().Select(t => new Vector3(t.x, t.y, -t.z) * MapSpace.Tile).ToList();
                    foreach (var u in squad.Where(u => !u.Evacuated))
                    {
                        var p = MapSpace.TileToWorld(state, u.Pos);
                        int near = Enumerable.Range(0, doors.Count).OrderBy(k => Vector3.Distance(Flat(doors[k]), Flat(p))).FirstOrDefault();
                        Debug.Log(FormattableString.Invariant($"[plazas] {u.Id} at {u.Pos.X},{u.Pos.Y}: door {near} of {doors.Count}, {(doors.Count > 0 ? Vector3.Distance(Flat(doors[near]), Flat(p)) : -1):0.00} m"));
                    }
                    // (BASTION_GIRO=degrees: from there, whatever its doors' side: trees in the way.)
                    if (float.TryParse(Environment.GetEnvironmentVariable("BASTION_GIRO"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float turned))
                    {
                        MapSpace.Aim(camera, MapSpace.TileToWorld(state, new Pos { X = at.X, Y = at.Y }), distance, turned);
                        Debug.Log($"[plazas] the camera from {turned}°");
                    }
                    if (Environment.GetEnvironmentVariable("BASTION_GIRO") == "auto" && doors.Count > 0)
                    {
                        var side = Flat(doors.Aggregate(Vector3.zero, (a, b) => a + b) / doors.Count) - Flat(view.Lata.transform.position);
                        float yaw = new[] { 45f, 135f, 225f, 315f }.OrderByDescending(y => Vector3.Dot(side, new Vector3(Mathf.Sin(y * Mathf.Deg2Rad), 0, -Mathf.Cos(y * Mathf.Deg2Rad)))).First();
                        MapSpace.Aim(camera, MapSpace.TileToWorld(state, new Pos { X = at.X, Y = at.Y }), distance, yaw);
                        Debug.Log($"[plazas] the camera from {yaw}°");
                    }
                }
                new GameObject("Subida").AddComponent<Boarding>().squad = squad.Where(u => !u.Evacuated).ToList();
                return;
            }
            if (Environment.GetEnvironmentVariable("BASTION_IR") != "1") return;
            // BASTION_ATROPELLO=n: n of the map's dead standing in its way, 2, 4.5, 7… m past its nose, a little to either
            // side, seen; it goes a second in and goes over them (MapView.RunOver, Arturo's #5 of 7/11).
            int.TryParse(Environment.GetEnvironmentVariable("BASTION_ATROPELLO"), out int thrown);
            void Go(PlayModeStateChange change)
            {
                if (change != PlayModeStateChange.EnteredPlayMode) return;
                EditorApplication.playModeStateChanged -= Go;
                float started = Time.time;
                Wait();
                async void Wait()
                {
                    var lata = MapView.Current.Lata;
                    if (thrown > 0 && lata != null)
                    {
                        var ahead = new Vector3(Mathf.Sin(lata.Heading), 0, Mathf.Cos(lata.Heading));
                        var aside = new Vector3(ahead.z, 0, -ahead.x);
                        float nose = lata.Length / 2 * MapSpace.Tile;
                        var dead = state.Units.Where(u => u.Team == "alien" && Gaits.MovesDead(u.Template)).Take(thrown).ToList();
                        for (int k = 0; k < dead.Count; k++)
                        {
                            var at = MapSpace.WorldToTile(lata.transform.position + ahead * (nose + 2 + k * 2.5f) + aside * (k % 2 == 0 ? 0.3f : -0.3f));
                            dead[k].Pos = new Pos { X = at.x, Y = at.y, Z = 0 };
                            dead[k].Alive = true;
                        }
                        // (Made in play mode, after its start: its clips' graphs would be lost otherwise.)
                        units = new GameObject("Unidades").AddComponent<UnitViews>();
                        units.Sync(state);
                        foreach (var u in dead) units.Reveal(u.Id);
                        units.Sync(state);
                        units.MasksNow();
                        Debug.Log($"[combat] in La Lata's way: {string.Join(", ", dead.Select(u => $"{u.Id} {u.Template} at {u.Pos.X},{u.Pos.Y}"))}");
                        // (The camera on its way, between its nose and the last of them, as the game's follows it: EventPlayer.LataLeaves.)
                        var shot = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).FirstOrDefault(c => c.name == "Shot camera");
                        float far = float.TryParse(Environment.GetEnvironmentVariable("BASTION_DIST"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float f) ? f : 16;
                        if (shot != null) MapSpace.Aim(shot, lata.transform.position + ahead * (nose + 1 + dead.Count * 1.25f), far);
                        await Awaitable.WaitForSecondsAsync(1);
                    }
                    // (BASTION_ESPERA=seconds before it goes: a strip starts 0.9 s in, and its fading where it stands is over at 1.3.)
                    if (float.TryParse(Environment.GetEnvironmentVariable("BASTION_ESPERA"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float held)) await Awaitable.WaitForSecondsAsync(held);
                    await MapView.Current.LataDeparts();
                    Debug.Log($"[combat] La Lata gone after {Time.time - started:0.00} s of game time");
                }
            }
            EditorApplication.playModeStateChanged += Go;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>Evac's boarding on a strip's clock (Shots steps it): all of `squad` boarding 0.3 s in, La Lata going once they have.</summary>
        sealed class Boarding : MonoBehaviour, IShotStep
        {
            public System.Collections.Generic.List<Unit> squad;
            float time;
            bool boarded, going, aboard, down;
            // (BASTION_BAJAN=1, T24: La Lata doesn't go; 1.2 s after they board the state has them aboard, and 0.6 s later
            // back on their tiles: they come down, UnitViews.Alight.)
            readonly bool alight = Environment.GetEnvironmentVariable("BASTION_BAJAN") == "1";

            public void ShotStep(float dt)
            {
                time += dt;
                if (!boarded && time >= 0.3f)
                {
                    boarded = true;
                    foreach (var u in squad) units.Board(u.Id);
                }
                if (alight)
                {
                    float done = 0.3f + UnitViews.BoardSeconds + 1.2f;
                    if (!aboard && time >= done)
                    {
                        aboard = true;
                        foreach (var u in squad) (u.Aboard, u.Evacuated, u.Alive) = (true, true, false);
                        units.Sync(state);
                    }
                    if (!down && time >= done + 0.6f)
                    {
                        down = true;
                        foreach (var u in squad) (u.Aboard, u.Evacuated, u.Alive) = (null, false, true);
                        units.Sync(state);
                        Debug.Log($"[combat] {squad.Count} down out of La Lata at {time:0.00} s");
                    }
                    return;
                }
                // (Onto the motorbike they walk and get on first: UnitViews.Ride; in the game MapView.LataDeparts waits by frames.)
                if (!going && time >= 0.3f + UnitViews.BoardSeconds && !units.Mounting)
                {
                    going = true;
                    _ = MapView.Current.LataDeparts();
                    Debug.Log($"[combat] {squad.Count} boarded; La Lata goes at {time:0.00} s");
                }
            }
        }

        /// <summary>The effects side by side on a plain floor, close up, a moment after they start (-shotWarm 0.05).</summary>
        public static void Effects()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 3;
            floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.35f, 0.35f, 0.37f) };
            fx = new GameObject("Efectos").AddComponent<Fx>();
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.2f, 0.2f, 0.22f);
            MapSpace.Aim(camera, new Vector3(0, 1, 0), 7, 0);
            float x = -6;
            Vector3 Next() => new Vector3(x += 2, 1.5f, 0);
            fx.MuzzleFlash(Next(), Fx.Hex(0xffd27a));
            fx.Sparks(Next(), Fx.Hex(0xffc46b));
            fx.Slash(Next(), Fx.Hex(0xd8f0ff));
            fx.Bite(Next(), new Vector3(x - 1, 1.5f, 0));
            fx.Heal(Next());
            _ = fx.Explosion(new Vector3(x += 3, 0, 0), 1);
            // BASTION_NOLAMP=1: the effects' lights off, to tell what they light from what is drawn.
            if (Environment.GetEnvironmentVariable("BASTION_NOLAMP") == "1")
                foreach (var light in fx.GetComponentsInChildren<UnityEngine.Light>()) light.enabled = false;
        }

        /// <summary>
        /// The squad's figures made ahead (UnitViews.Prepare; Arturo's M2, 23/11), in play: BASTION_GENERAR's mission (city,7,
        /// scavenge unless said) with its map built, then its figures a step a frame, each step's ms ([preparar]), and the
        /// first Sync after them; with BASTION_SIN_PREPARAR=1 the Sync alone, as the game has it today.
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Preparar -shotPlay -shotCamera "Shot camera" -shotFrames 40 -shotFps 10
        /// </summary>
        public static void Preparar()
        {
            new GameObject("Shot camera").AddComponent<Camera>();
            UnityEditor.EditorApplication.playModeStateChanged += change =>
            {
                if (change != UnityEditor.PlayModeStateChange.EnteredPlayMode) return;
                var made = (Environment.GetEnvironmentVariable("BASTION_GENERAR") ?? "city,7,scavenge").Split(',');
                var seen = MapLab.Generated(made[0], int.Parse(made[1]), made[2], made.Length > 3 ? made[3] : null);
                _ = FigureCatalog.Load();
                MapLab.Map(seen, string.Join(" ", made));
                new GameObject("Preparar").AddComponent<Preparing>().Seen = seen;
            };
        }

        /// <summary>
        /// A generated mission written as a room's save, for UI's play lab (BASTION_LAB_GUARDADO): BASTION_GENERAR=biome,seed,
        /// kind[,site] to BASTION_GUARDAR (a path).
        ///   unity/tools/unity.sh -executeMethod Bastion.EditorTools.CombatLab.Guardar
        /// </summary>
        public static void Guardar()
        {
            // (Several, «;» between them: each to the path with its «biome-seed-kind-site» for «{}».)
            string path = Environment.GetEnvironmentVariable("BASTION_GUARDAR");
            foreach (string spec in Environment.GetEnvironmentVariable("BASTION_GENERAR").Split(';'))
            {
                var made = spec.Split(',');
                var state = MapLab.Generated(made[0], int.Parse(made[1]), made[2], made.Length > 3 ? made[3] : null);
                string to = path.Replace("{}", string.Join("-", made));
                System.IO.File.WriteAllText(to, Bastion.Net.Json.Write(new System.Collections.Generic.Dictionary<string, object> { ["state"] = state }));
                Debug.Log($"[guardar] {state.MapId} {state.Width}×{state.Height} to {to}");
            }
        }

        /// <summary>
        /// The long frames of the game's own flow (M2: «Ir a esta etapa» to the battle, UI's real.sh): in play, each frame
        /// longer than BASTION_FOTOGRAMA_MS (50) by the clock on the wall, with the scene it fell in, a line [fotograma]; kept
        /// across the scenes. With a capture a frame, each carries the capture's own cost: compare runs alike.
        ///   … -shotScene Assets/Bastion/UI/Scenes/Inicio.unity -shotSetup Bastion.EditorTools.CombatLab.Fotogramas -shotPlay …
        /// </summary>
        public static void Fotogramas()
        {
            UnityEditor.EditorApplication.playModeStateChanged += change =>
            {
                if (change != UnityEditor.PlayModeStateChange.EnteredPlayMode) return;
                var o = new GameObject("Fotogramas") { hideFlags = HideFlags.HideAndDontSave };
                UnityEngine.Object.DontDestroyOnLoad(o);
                o.AddComponent<LongFrames>();
            };
        }

        sealed class LongFrames : MonoBehaviour
        {
            readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            double last = -1;
            readonly float least = float.TryParse(Environment.GetEnvironmentVariable("BASTION_FOTOGRAMA_MS"), out float ms) ? ms : 50;
            System.Collections.Generic.List<(string name, Unity.Profiling.ProfilerRecorder recorder)> marks = Environment.GetEnvironmentVariable("BASTION_FOTOGRAMA_MARCAS") == "1" ? new System.Collections.Generic.List<(string, Unity.Profiling.ProfilerRecorder)>() : null;
            readonly System.Collections.Generic.HashSet<string> marked = new System.Collections.Generic.HashSet<string>();

            /// <summary>A recorder for every marker of time the profiler knows by now (more come as the game goes).</summary>
            void Marks()
            {
                UnityEditorInternal.ProfilerDriver.enabled = true;
                var handles = new System.Collections.Generic.List<Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle>();
                Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetAvailable(handles);
                foreach (var h in handles)
                {
                    var d = Unity.Profiling.LowLevel.Unsafe.ProfilerRecorderHandle.GetDescription(h);
                    if (d.UnitType != Unity.Profiling.ProfilerMarkerDataUnit.TimeNanoseconds || !marked.Add(d.Category.Name + "/" + d.Name)) continue;
                    marks.Add((d.Name, Unity.Profiling.ProfilerRecorder.StartNew(d.Category, d.Name, 1)));
                }
            }

            void Update()
            {
                double now = clock.Elapsed.TotalMilliseconds;
                if (last >= 0 && now - last >= least)
                {
                    Debug.Log(FormattableString.Invariant($"[fotograma] {now - last:0} ms, ending {now / 1000:0.00} s in (frame {Time.frameCount}, game {Time.time:0.0} s), scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}"));
                    // (BASTION_FOTOGRAMA_MARCAS=1: what it went in, the profiler's costliest markers of that frame, 300 ms on.)
                    if (marks != null && now - last >= 300)
                        Debug.Log("[fotograma] its markers: " + string.Join(", ", marks.Where(m => m.recorder.Valid && m.recorder.LastValue > 20000000)
                            .OrderByDescending(m => m.recorder.LastValue).Take(28).Select(m => FormattableString.Invariant($"{m.name} {m.recorder.LastValue / 1e6:0}"))));
                }
                last = now;
                if (marks != null && (Time.frameCount < 12 || Time.frameCount % 20 == 1)) Marks();
            }
        }

        sealed class Preparing : MonoBehaviour
        {
            public GameState Seen;
            int frame;
            bool synced;
            double longest, total;

            void Update()
            {
                if (synced) return;
                frame++;
                if (frame == 2 && Environment.GetEnvironmentVariable("BASTION_SIN_PREPARAR") != "1") UnitViews.Prepare(Seen);
                if (frame <= 2) return;
                if (UnitViews.Preparing)
                {
                    longest = Math.Max(longest, SoldierFigure.LastStepMs);
                    total += SoldierFigure.LastStepMs;
                    return;
                }
                longest = Math.Max(longest, SoldierFigure.LastStepMs);
                total += SoldierFigure.LastStepMs;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                new GameObject("Unidades").AddComponent<UnitViews>().Sync(Seen);
                synced = true;
                Debug.Log(FormattableString.Invariant($"[preparar] {frame - 3} frames of steps, the longest {longest:0} ms, all about {total:0} ms; then Sync {watch.Elapsed.TotalMilliseconds:0} ms ({Seen.Units.Count} units)"));
            }
        }

        /// <summary>
        /// A mission's load weighed (Gameplay, 10/11: a city mission loaded 0.6 s slower in the 0.12.20 app): BASTION_MAP
        /// (city-3-elimination unless said, step2's) built as the game builds it, in edit mode, BASTION_VUELTAS times (2 unless
        /// said: the first pays for what loads once), each a line [carga]: the catalog of figures loaded (the first time), the
        /// map, the figures (UnitViews.Sync: with BASTION_LOG_BULK=1 each one's [bulk] lines), all in milliseconds.
        ///   unity/tools/unity.sh -executeMethod Bastion.EditorTools.CombatLab.Carga
        /// </summary>
        public static void Carga()
        {
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "../step2/city-3-elimination";
            int rounds = int.TryParse(Environment.GetEnvironmentVariable("BASTION_VUELTAS"), out int n) && n > 0 ? n : 2;
            // BASTION_CARGA_BASE=1: the base shown first, as the game has it before any stage (M2, 23/11: what of the first load the
            // base has already paid for: its figures' catalog, the ground's, the map's).
            if (Environment.GetEnvironmentVariable("BASTION_CARGA_BASE") == "1")
            {
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
                var first = System.Diagnostics.Stopwatch.StartNew();
                _ = FigureCatalog.Load();
                double figuresCatalog = first.Elapsed.TotalMilliseconds;
                SettlementLab.Clearing();
                Debug.Log(FormattableString.Invariant($"[carga] the base first: figures' catalog {figuresCatalog:0} ms, the clearing {first.Elapsed.TotalMilliseconds - figuresCatalog:0} ms"));
            }
            for (int round = 0; round < rounds; round++)
            {
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                _ = FigureCatalog.Load();
                double loaded = watch.Elapsed.TotalMilliseconds;
                // (BASTION_GENERAR=biome,seed,kind[,site]: a generated mission instead, as MapLab's; M2, 23/11: by kind of place.)
                var made0 = Environment.GetEnvironmentVariable("BASTION_GENERAR")?.Split(',');
                if (made0 != null && made0.Length >= 3) name = string.Join(" ", made0);
                var seen = made0 != null && made0.Length >= 3 ? MapLab.Generated(made0[0], int.Parse(made0[1]), made0[2], made0.Length > 3 ? made0[3] : null) : MapLab.Golden(name);
                double read = watch.Elapsed.TotalMilliseconds;
                MapLab.Map(seen, name);
                double map = watch.Elapsed.TotalMilliseconds;
                var made = new GameObject("Unidades").AddComponent<UnitViews>();
                made.Sync(seen);
                double figures = watch.Elapsed.TotalMilliseconds;
                Debug.Log(FormattableString.Invariant($"[carga] {name} round {round}: catalog {loaded:0} ms, state {read - loaded:0} ms, map {map - read:0} ms, figures {figures - map:0} ms ({seen.Units.Count} units, {seen.Units.Count(u => u.Team == "xcom")} of the squad); all {figures:0} ms"));
            }
            // (What the catalog holds, by what it weighs loaded: the clips, and of them what the 0.12.20 added, the Chillón's
            // two roars; the prefabs, and the knife's sheath.)
            var held = FigureCatalog.Load();
            long Size(UnityEngine.Object o) => o != null ? UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(o) : 0;
            long clips = held.clips.Sum(Size), roars = held.clipIds.Select((id, k) => id.StartsWith("roar") ? Size(held.clips[k]) : 0).Sum();
            long prefabs = held.presets.Sum(Size) + held.weapons.Sum(Size) + held.characters.Sum(Size), sheath = Size(held.Weapon(UnitViews.KnifeSheath));
            long maps = held.colourMaps.Sum(Size) + held.atlases.Sum(Size);
            Debug.Log(FormattableString.Invariant($"[carga] catalog: {held.clips.Length} clips {clips / 1048576.0:0.0} MB (the roars {roars / 1048576.0:0.00} MB), prefabs {prefabs / 1048576.0:0.0} MB (the sheath {sheath / 1048576.0:0.00} MB), maps {maps / 1048576.0:0.0} MB"));
        }

        /// <summary>
        /// The selected soldier's outline (UnitViews.Highlight(id, colour); Arturo's note on the battle, 15/11: «cuando está
        /// seleccionado el soldado tiene que estar resaltado de alguna forma»), from the game's camera: on a recorded map
        /// (BASTION_MAP, city-7 unless said), by night with BASTION_NOCHE=1, on a winter map with BASTION_NIEVE=1
        /// (BASTION_CLIMA, a weather), the squad's first soldier on BASTION_DESDE=x,y[,z] (calle: the street nearest it;
        /// arriba: a floor a storey up in a building; where it stands unless said), selected for the cutaway as the game's.
        /// For each distance of BASTION_DIST ("9,24" unless said, tiles), the camera on it: a second without the line, then a
        /// second in each colour of BASTION_COLORES ("#a678ff,#ffa630": Ana's, Arturo's), each logged ([resalte]: when,
        /// which). Then, BASTION_RESALTE_PRUEBAS=1: veiled and back (Veil, as one in the way of a shot over a shoulder), over
        /// to the second soldier, put out while that one is veiled, and off, each step's passes logged; BASTION_CORTE=1: the
        /// cursor on the ground storey under it and back (one a storey up is cut away, its line with it), =0 no cutaway (one
        /// inside a building behind its walls and roof, its line too); BASTION_RESALTE_COSTE=1: what it costs, a frame drawn without it and with it (the least of three rounds) and the
        /// step's own (its marker, Bastion.Units.Resalte).
        ///   unity/tools/captura.sh -shotSetup Bastion.EditorTools.CombatLab.Resalte -shotPlay -shotCamera "Shot camera"
        ///     -shotFrames 75 -shotFps 10 -shotOut &lt;folder&gt;
        /// </summary>
        public static void Resalte()
        {
            if (Resources.Load<FxArt>("FxArt") == null) FxArtMake.Run();
            string name = Environment.GetEnvironmentVariable("BASTION_MAP") ?? "city-7";
            state = Seen(MapLab.Golden(name));
            bool dark = Environment.GetEnvironmentVariable("BASTION_NOCHE") == "1";
            if (dark && state.Mission != null) state.Mission.Night = true;
            if (Environment.GetEnvironmentVariable("BASTION_NIEVE") is string snowy) state.Snow = snowy == "1";
            if (Environment.GetEnvironmentVariable("BASTION_CLIMA") is string weather) state.Weather = weather;
            var squad = state.Units.Where(u => u.Alive && u.Team == "xcom").ToList();
            soldier = squad[0];
            // (BASTION_DESDE=calle: the street's floor nearest it, Ground 1, with nobody on it or beside it.)
            string from = Environment.GetEnvironmentVariable("BASTION_DESDE");
            if (from == "calle" && state.Ground != null)
            {
                var near = Enumerable.Range(0, Math.Min(state.Ground.Count, state.Width * state.Height))
                    .Where(i => state.Ground[i] == 1 && state.Tiles[i] == TileKinds.Floor
                        && !state.Units.Any(u => u != soldier && u.Pos.Z == 0 && Math.Abs(u.Pos.X - i % state.Width) <= 1 && Math.Abs(u.Pos.Y - i / state.Width) <= 1))
                    .OrderBy(i => Math.Max(Math.Abs(i % state.Width - soldier.Pos.X), Math.Abs(i / state.Width - soldier.Pos.Y))).DefaultIfEmpty(-1).First();
                if (near >= 0) soldier.Pos = new Pos { X = near % state.Width, Y = near / state.Width, Z = 0 };
            }
            else if (from != "arriba" && from?.Split(',').Select(int.Parse).ToArray() is int[] start && start.Length >= 2)
                soldier.Pos = new Pos { X = start[0], Y = start[1], Z = start.Length > 2 ? start[2] : 0 };
            Bastion.Client.NightLights.StateForLab = state;
            Bastion.Client.Mood.Show(Bastion.Client.Mood.Of(state, dark));
            var view = MapLab.Map(state, name);
            // (BASTION_DESDE=arriba: a floor a storey up inside a building, floor round it too, the nearest it.)
            if (from == "arriba" && view.Builder?.Plan is BuildingPlan plan)
            {
                bool Inside(int x, int y) => Bastion.Engine.Grid.InBounds(state, x, y) && Bastion.Engine.Grid.CanStandOn(Bastion.Engine.Grid.KindAt(state, new Pos { X = x, Y = y, Z = 1 }))
                    && plan.At(new Vec2 { X = x, Y = y }) is int b && b >= 0 && !plan.Buildings[b].frame;
                var up = Enumerable.Range(0, state.Width * state.Height).Where(i => Inside(i % state.Width, i / state.Width)
                        && Bastion.Engine.Grid.Dirs4.All(d => Inside(i % state.Width + d.X, i / state.Width + d.Y)))
                    .OrderBy(i => Math.Max(Math.Abs(i % state.Width - soldier.Pos.X), Math.Abs(i / state.Width - soldier.Pos.Y))).DefaultIfEmpty(-1).First();
                if (up >= 0) soldier.Pos = new Pos { X = up % state.Width, Y = up / state.Width, Z = 1 };
            }
            var cutaway = view.GetComponent<Cutaway>();
            if (cutaway != null) cutaway.Focus.selected = soldier.Id;
            // (BASTION_CORTE=0: no cutaway, every wall and roof standing: one inside a building is seen through nothing.)
            if (cutaway != null && Environment.GetEnvironmentVariable("BASTION_CORTE") == "0") cutaway.enabled = false;
            units = new GameObject("Unidades").AddComponent<UnitViews>();
            fx = new GameObject("Efectos").AddComponent<Fx>();
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.farClipPlane = 800;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            var distances = (Environment.GetEnvironmentVariable("BASTION_DIST") ?? "9,24").Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            var colours = (Environment.GetEnvironmentVariable("BASTION_COLORES") ?? "#a678ff,#ffa630").Split(',').Select(h => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white).ToList();
            MapSpace.Aim(camera, MapSpace.TileToWorld(state, soldier.Pos), distances[0]);
            // (Again with the camera made: the fill light along it, as the battle's.)
            Bastion.Client.Mood.Show(Bastion.Client.Mood.Of(state, dark));
            Debug.Log($"[resalte] {name}: {soldier.Id} on {soldier.Pos.X},{soldier.Pos.Y},{soldier.Pos.Z}, {(dark ? "night" : "day")}, snow {state.Snow}, weather {state.Weather ?? "clear"}; the squad on {string.Join(" ", squad.Select(u => $"{u.Id} {u.Pos.X},{u.Pos.Y},{u.Pos.Z}"))}");
            // Each of the first two soldiers' renderers and the passes over them: the line's, the moon rims, the fade's copies.
            void Passes(string what)
            {
                foreach (var u in squad.Take(2))
                {
                    var rs = units.BodyRenderers(u.Id) ?? new System.Collections.Generic.List<Renderer>();
                    int Of(Renderer r, Func<Material, bool> which) => r.sharedMaterials.Count(m => m != null && which(m));
                    bool Line(Material m) => m.name.StartsWith("Resalte");
                    int lined = rs.Count(r => Of(r, Line) > 0), twice = rs.Count(r => Of(r, Line) > 3);
                    int drawn = rs.Count(r => Of(r, Line) > 0 && r.enabled && r.gameObject.activeInHierarchy);
                    int rims = rs.Sum(r => Of(r, m => m.name.EndsWith(" (luna)"))), doubled = rs.Count(r => Of(r, m => m.name.EndsWith(" (luna)")) > 1);
                    int faded = rs.Sum(r => Of(r, m => m.name.EndsWith(" (fundido)")));
                    Debug.Log($"[resalte] {Time.time:0.00} s, {what}: {u.Id} drawn {units.Drawn(u.Id)}, {rs.Count} renderers, {lined} with the line ({drawn} of them on, {twice} with it twice), {rims} moon rims ({doubled} with two), {faded} faded");
                }
            }
            sequence = async () =>
            {
                try
                {
                    units.Sync(state);
                    Reveal();
                    // (The strip's first frame is taken a second in: nothing asked before then.)
                    await Awaitable.WaitForSecondsAsync(1.2f);
                    foreach (float d in distances)
                    {
                        MapSpace.Aim(camera, units.Feet(soldier.Id), d);
                        units.Highlight(soldier.Id, null);
                        Debug.Log(FormattableString.Invariant($"[resalte] {Time.time:0.00} s: {d} tiles off, without"));
                        await Awaitable.WaitForSecondsAsync(1);
                        foreach (var colour in colours)
                        {
                            units.Highlight(soldier.Id, colour);
                            Debug.Log(FormattableString.Invariant($"[resalte] {Time.time:0.00} s: {d} tiles off, #{ColorUtility.ToHtmlStringRGB(colour)}"));
                            await Awaitable.WaitForSecondsAsync(1);
                        }
                    }
                    if (Environment.GetEnvironmentVariable("BASTION_RESALTE_PRUEBAS") == "1")
                    {
                        MapSpace.Aim(camera, units.Feet(soldier.Id), 9);
                        units.Highlight(soldier.Id, colours[0]);
                        await Awaitable.WaitForSecondsAsync(0.5f);
                        Passes("lit");
                        units.Veil(soldier.Id, true);
                        await Awaitable.WaitForSecondsAsync(0.1f);
                        Passes("veiling");
                        await Awaitable.WaitForSecondsAsync(0.4f);
                        Passes("veiled");
                        units.Veil(soldier.Id, false);
                        await Awaitable.WaitForSecondsAsync(0.6f);
                        Passes("back");
                        if (squad.Count > 1)
                        {
                            var other = squad[1].Id;
                            MapSpace.Aim(camera, (units.Feet(soldier.Id) + units.Feet(other)) / 2, 12);
                            units.Highlight(other, colours[colours.Count - 1]);
                            await Awaitable.WaitForSecondsAsync(0.5f);
                            Passes("over to the second");
                            // (Put out while its figure is faded out: once back, what was put out stays out.)
                            units.Veil(other, true);
                            await Awaitable.WaitForSecondsAsync(0.3f);
                            units.Highlight(other, null);
                            await Awaitable.WaitForSecondsAsync(0.3f);
                            units.Veil(other, false);
                            await Awaitable.WaitForSecondsAsync(0.6f);
                            Passes("put out while veiled, back");
                        }
                        units.Highlight(soldier.Id, colours[0]);
                        await Awaitable.WaitForSecondsAsync(0.3f);
                        units.Highlight(null, null);
                        await Awaitable.WaitForSecondsAsync(0.3f);
                        Passes("off");
                    }
                    if (Environment.GetEnvironmentVariable("BASTION_CORTE") == "1" && cutaway != null)
                    {
                        MapSpace.Aim(camera, units.Feet(soldier.Id), 12);
                        units.Highlight(soldier.Id, colours[0]);
                        await Awaitable.WaitForSecondsAsync(1);
                        Debug.Log(FormattableString.Invariant($"[resalte] {Time.time:0.00} s: on its storey"));
                        Passes("on its storey");
                        cutaway.Focus.hover = new Pos { X = soldier.Pos.X, Y = soldier.Pos.Y, Z = 0 };
                        cutaway.Focus.level = 0;
                        await Awaitable.WaitForSecondsAsync(1);
                        Debug.Log(FormattableString.Invariant($"[resalte] {Time.time:0.00} s: the ground storey shown"));
                        Passes("its storey cut away");
                        cutaway.Focus.hover = null;
                        cutaway.Focus.level = null;
                        await Awaitable.WaitForSecondsAsync(1);
                        Passes("its storey again");
                    }
                    if (Environment.GetEnvironmentVariable("BASTION_RESALTE_COSTE") == "1") await Cost(camera, colours[0]);
                    Debug.Log($"[combat] {Time.time:0.00} s: done");
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            };
            EditorApplication.playModeStateChanged += Started;
        }

        /// <summary>
        /// Resalte's cost: from the game's camera at 24 tiles, a frame drawn and read back (so the GPU's work is in it) 200
        /// times without the line and 200 with it, three rounds; and the line's step each frame (its marker), with the passes
        /// it draws.
        /// </summary>
        static async Awaitable Cost(Camera camera, Color colour)
        {
            MapSpace.Aim(camera, units.Feet(soldier.Id), 24);
            var made = camera.targetTexture == null ? camera.targetTexture = new RenderTexture(1920, 1080, 24) : null;
            var probe = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            double Frames(int n)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int k = 0; k < n; k++)
                {
                    camera.Render();
                    RenderTexture.active = camera.targetTexture;
                    probe.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    probe.Apply(false);
                    RenderTexture.active = null;
                }
                return watch.Elapsed.TotalMilliseconds / n;
            }
            Frames(20);
            double without = double.MaxValue, with = double.MaxValue;
            for (int round = 0; round < 3; round++)
            {
                units.Highlight(soldier.Id, null);
                await Awaitable.WaitForSecondsAsync(0.3f);
                double a = Frames(200);
                units.Highlight(soldier.Id, colour);
                await Awaitable.WaitForSecondsAsync(0.3f);
                double b = Frames(200);
                without = Math.Min(without, a);
                with = Math.Min(with, b);
                Debug.Log(FormattableString.Invariant($"[resalte] cost round {round}: a frame {a:0.000} ms without, {b:0.000} ms with ({camera.targetTexture.width}×{camera.targetTexture.height})"));
            }
            var rs = units.BodyRenderers(soldier.Id) ?? new System.Collections.Generic.List<Renderer>();
            var lined = rs.Where(r => r.sharedMaterials.Any(m => m != null && m.name.StartsWith("Resalte"))).ToList();
            long vertices = lined.Sum(r => (long)(r is SkinnedMeshRenderer s && s.sharedMesh != null ? s.sharedMesh.vertexCount : r.GetComponent<MeshFilter>()?.sharedMesh?.vertexCount ?? 0));
            using (var step = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Scripts, "Bastion.Units.Resalte", 64))
            {
                await Awaitable.WaitForSecondsAsync(3);
                double sum = 0;
                long most = 0;
                for (int k = 0; k < step.Count; k++)
                {
                    sum += step.GetSample(k).Value;
                    most = Math.Max(most, step.GetSample(k).Value);
                }
                Debug.Log(FormattableString.Invariant($"[resalte] cost: a frame {without:0.000} ms without the line, {with:0.000} ms with it (+{with - without:0.000}; the least of three rounds of 200); its step {(step.Count > 0 ? sum / step.Count / 1000 : -1):0.0} µs a frame on average ({step.Count} frames, most {most / 1000.0:0.0} µs); {lined.Count} renderers lined, {lined.Count * 3} draws more of {vertices} vertices each pass"));
            }
            if (made != null)
            {
                camera.targetTexture = null;
                UnityEngine.Object.DestroyImmediate(made);
            }
        }

        /// <summary>The labs' enemies shown wherever they are put (out of the squad's sight they would hide).</summary>
        static void Reveal()
        {
            foreach (var u in state.Units) units.Reveal(u.Id);
        }

        static void Started(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= Started;
            // BASTION_RESALTE=#rrggbb (any of these labs): the soldier it plays outlined in that colour, as the one selected
            // (UnitViews.Highlight; Resalte's own way). BASTION_RESALTE_LINEA=line,edge: the line's pixels and its dark edge's.
            if (Environment.GetEnvironmentVariable("BASTION_RESALTE_LINEA")?.Split(',') is string[] widths && widths.Length >= 2)
            {
                UnitViews.SelectLine = float.Parse(widths[0], System.Globalization.CultureInfo.InvariantCulture);
                UnitViews.SelectEdge = float.Parse(widths[1], System.Globalization.CultureInfo.InvariantCulture);
            }
            if (Environment.GetEnvironmentVariable("BASTION_RESALTE") is string lit && ColorUtility.TryParseHtmlString(lit, out var colour) && soldier != null && units != null)
            {
                units.Highlight(soldier.Id, colour);
                Debug.Log($"[resalte] {soldier.Id} outlined in {lit}");
            }
            _ = (sequence ?? Play)();
        }

        static async Awaitable Play()
        {
            try
            {
                var bullet = Fx.Hex(0xffd27a);
                // The figures made in play mode, as the game makes them: a graph made before it is gone once it starts.
                units.Sync(state);
                Reveal();
                await Awaitable.WaitForSecondsAsync(1);
                // (BASTION_AP=2: the walk as a dash.)
                int ap = Environment.GetEnvironmentVariable("BASTION_AP") == "2" ? 2 : 1;
                Debug.Log($"[combat] {Time.time:0.00} s: walks");
                var walking = units.MoveAlong(soldier.Id, path, ap);
                // (BASTION_PIES=1: both feet and the root each frame of the walk, for how far the foot it stands on slides.)
                var rig = Environment.GetEnvironmentVariable("BASTION_PIES") == "1" ? units.transform.Find(soldier.Id)?.GetComponentInChildren<Animator>() : null;
                // (And on for FeetAfter once there, as its legs come to rest: the 3D review's A-06, 10/11.)
                float after = -1;
                while (rig != null && (!walking.IsCompleted || after < 0 || Time.time < after))
                {
                    if (walking.IsCompleted && after < 0) after = Time.time + FeetAfter;
                    Vector3 l = rig.GetBoneTransform(HumanBodyBones.LeftFoot).position, r = rig.GetBoneTransform(HumanBodyBones.RightFoot).position, o = units.Feet(soldier.Id);
                    Debug.Log(FormattableString.Invariant($"[pies] {Time.time:0.0000} {l.x:0.0000} {l.y:0.0000} {l.z:0.0000} {r.x:0.0000} {r.y:0.0000} {r.z:0.0000} {o.x:0.0000} {o.z:0.0000}{(walking.IsCompleted ? " there" : "")}"));
                    await Awaitable.NextFrameAsync();
                }
                await walking;
                Debug.Log($"[combat] {Time.time:0.00} s: there, {units.Feet(soldier.Id)}");

                Debug.Log($"[combat] {Time.time:0.00} s: aims");
                int aim = await units.RaiseWeapon(soldier.Id, units.Chest(target.Id));
                for (int shot = 0; shot < 2; shot++)
                {
                    var from = units.Muzzle(soldier.Id);
                    var to = units.Chest(target.Id);
                    fx.MuzzleFlash(from, bullet);
                    units.Recoil(soldier.Id);
                    await fx.Bullet(from, to, bullet);
                    fx.Sparks(to, Fx.Hex(0xffc46b));
                    Debug.Log($"[combat] {Time.time:0.00} s: hit {shot + 1}");
                    await units.HitReact(target.Id, shot == 0 ? 1 : 1.5f);
                    if (shot == 0) await Awaitable.WaitForSecondsAsync(0.4f);
                }
                await units.Die(target.Id);
                await units.LowerWeapon(soldier.Id, aim);

                // A grenade a tile short of where the target lay.
                var feet = units.Feet(soldier.Id);
                var lay = units.BodyPos(target.Id);
                var blast = lay - (lay - feet).normalized * MapSpace.Tile;
                blast.y = lay.y;
                Debug.Log($"[combat] {Time.time:0.00} s: grenade");
                // The arc starts as the grenade leaves the hand, while the throw ends.
                Awaitable arc = null;
                await units.ThrowMotion(soldier.Id, () => arc = fx.GrenadeArc(units.ThrowHand(soldier.Id), blast));
                await arc;
                await fx.Explosion(blast, 2);
                Debug.Log($"[combat] {Time.time:0.00} s: done");
            }
            catch (Exception e)
            {
                Debug.LogError("[combat] " + e);
            }
        }
    }
}
