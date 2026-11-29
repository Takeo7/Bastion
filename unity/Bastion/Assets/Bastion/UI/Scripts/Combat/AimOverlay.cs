using System.Collections.Generic;
using Bastion.Engine;
using UnityEngine;

namespace Bastion.UI.Combat
{
    /// <summary>
    /// The marks of what is armed (overlays.ts showAim, showBlast, showRange, setSpots; UI's): the target's ring, red for an
    /// enemy, green for an ally, beating with a red light under it once an enemy is picked to shoot (Arturo, 23/10 #2: no
    /// line then), a line to an ally; a throw's area (orange, red on the squad's own, grey where it can't go), its centre
    /// and the walls it breaks; how far a throw reaches; the furniture or doors within the hand's reach. And a noise
    /// spreading from where it sounded (overlays.ts noise), which goes by itself.
    /// </summary>
    public sealed class AimOverlay : MonoBehaviour
    {
        static readonly Color32 Enemy = MoveOverlay.Hex(0xff4a4a);
        static readonly Color32 EnemyLine = MoveOverlay.Hex(0xff5a5a);
        /// <summary>Where a shot is taken from when it isn't the shooter's tile (U1): pale, as the path's end.</summary>
        static readonly Color32 Peek = MoveOverlay.Hex(0xfff2c0);
        static readonly Color32 Friend = MoveOverlay.Hex(0x4dff9a);
        static readonly Color32 Blast = MoveOverlay.Hex(0xff8a2a);
        /// <summary>A molotov's fire (Arturo, 01/11 #10): redder than a grenade's blast, and drawn as the reach is, with flames.</summary>
        static readonly Color32 Fire = MoveOverlay.Hex(0xff4f1e);
        static readonly Color32 Off = MoveOverlay.Hex(0x8a939c);
        static readonly Color32 Breach = MoveOverlay.Hex(0xffd08a);
        static readonly Color32 Reach = MoveOverlay.Hex(0xffb070);
        /// <summary>Furniture or a door within reach, and the one the hand would act on (overlays.ts SPOT_COLORS).</summary>
        static readonly Color32 SpotOpen = MoveOverlay.Hex(0xffd25a);
        static readonly Color32 SpotPick = MoveOverlay.Hex(0xffffff);

        const float T = Board.Tile;

        readonly MeshBuilder build = new MeshBuilder();
        MeshFilter ring;
        Material ringMaterial;
        MeshFilter glow;
        Material glowMaterial;
        MeshFilter line;
        MeshFilter area;
        MeshFilter centreRing;
        MeshFilter walls;
        /// <summary>The flames over a molotov's area as it is aimed.</summary>
        MeshFilter flames;
        MeshFilter range;
        MeshFilter spots;
        MeshFilter vision;
        /// <summary>Saqueadores' guards on watch (U28): where each looks, under the pointer's enemy's sight.</summary>
        MeshFilter posts;
        bool marked;

        /// <summary>A noise's disc or ring spreading: its radius (m), when it starts, how long, how bright at most.</summary>
        sealed class Spread
        {
            public Transform Shape;
            public Material Material;
            public float Radius;
            public float? Start;
            public float Delay;
            public float Duration;
            public float Peak;
        }

        readonly List<Spread> noises = new List<Spread>();

        /// <summary>A ping's beam or ring (fx.ts ping): when it was made, how long it lasts, how much it grows, how bright.</summary>
        sealed class Pulse
        {
            public Transform Shape;
            public Material Material;
            public float Born;
            public float Life;
            public float Grow;
            public float Peak;
            /// <summary>A mesh made for this one alone (a mark's arrow): gone with it.</summary>
            public Mesh Own;
        }

        readonly List<Pulse> pulses = new List<Pulse>();
        Mesh beam;
        Mesh pingRing;
        MeshFilter plans;
        /// <summary>El Toro's charge lines (H6): a lane on the ground with arrows, and a ring on whom it reaches.</summary>
        MeshFilter charges;
        static readonly Color32 Charge = MoveOverlay.Hex(0xff3b2a);
        Mesh disc;
        Mesh thick;
        Mesh thin;

        void Awake()
        {
            // The target's ring (the units' thin one, 0.56 of a tile), tinted by its material; the light under a picked one, a
            // disc that fades out.
            ring = Layer("Blanco", 3106, false);
            ring.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = MoveOverlay.RingTexture();
            build.Clear();
            MoveOverlay.Ring(build, Vector3.zero, 0.56f * T, MoveOverlay.Hex(0xffffff));
            ring.sharedMesh = build.Build(null);
            ringMaterial = ring.GetComponent<MeshRenderer>().sharedMaterial;
            ring.gameObject.SetActive(false);

            glow = Layer("Blanco (luz)", 3099, false);
            build.Clear();
            for (var k = 0; k < 40; k++)
            {
                var a0 = k * Mathf.PI * 2 / 40;
                var a1 = (k + 1) * Mathf.PI * 2 / 40;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * (0.75f * T);
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * (0.75f * T);
                // White in the middle, half at 55 % of the way out, gone at the edge (overlays.ts glowTexture).
                var mid = new Color32(0xff, 0xff, 0xff, 0x73);
                var none = new Color32(0xff, 0xff, 0xff, 0);
                build.Quad(Vector3.zero, Vector3.zero, d1 * 0.55f, d0 * 0.55f, MoveOverlay.Hex(0xffffff), MoveOverlay.Hex(0xffffff), mid, mid);
                build.Quad(d0 * 0.55f, d1 * 0.55f, d1, d0, mid, mid, none, none);
            }
            glow.sharedMesh = build.Build(null);
            glowMaterial = glow.GetComponent<MeshRenderer>().sharedMaterial;
            glowMaterial.color = MoveOverlay.Hex(0xff4a3a);
            glow.gameObject.SetActive(false);

            line = Layer("Línea al blanco", 3107, true);
            area = Layer("Área", 3100, false);
            centreRing = Layer("Área (centro)", 3106, false);
            walls = Layer("Área (paredes)", 3108, true);
            flames = Layer("Área (llamas)", 3101, false);
            flames.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = MoveOverlay.FlameTexture();
            range = Layer("Alcance de lanzar", 3104, true);
            spots = Layer("A mano", 3108, true);
            vision = Layer("Lo que ve", 3096, false);
            posts = Layer("Hacia dónde miran", 3095, false);
            plans = Layer("Planes", 3109, true);
            charges = Layer("Embestida", 3110, true);
        }

        MeshFilter Layer(string name, int queue, bool overAll)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshRenderer>().sharedMaterial = MeshBuilder.Material(queue, overAll);
            return go.AddComponent<MeshFilter>();
        }

        /// <summary>
        /// A noise (docs/FASE2.md) of `radius` tiles at `tile`: a faint disc and a ring (two for a loud one) spreading fast
        /// and slowing to its radius as they fade; a bigger noise takes longer.
        /// </summary>
        public void Noise(GameState s, Pos tile, float radius, Color32 color)
        {
            if (radius <= 0) return;
            if (disc == null)
            {
                build.Clear();
                for (var i = 0; i < 48; i++)
                {
                    var a0 = i * Mathf.PI * 2 / 48;
                    var a1 = (i + 1) * Mathf.PI * 2 / 48;
                    build.Quad(Vector3.zero, Vector3.zero, new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)), new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), MoveOverlay.Hex(0xffffff));
                }
                disc = build.Build(null);
                thick = Circle(2.5f);
                thin = Circle(1.5f);
            }
            var at = Board.TileToWorld(s, tile, 0.08f * T);
            var duration = 0.8f + radius * 0.08f;
            void Add(Mesh mesh, int queue, float delay, float peak)
            {
                var go = new GameObject("Ruido");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = at;
                go.transform.localScale = Vector3.one * 0.05f;
                var material = MeshBuilder.Material(queue, true);
                material.color = new Color32(color.r, color.g, color.b, 0);
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                noises.Add(new Spread { Shape = go.transform, Material = material, Radius = radius * T, Delay = delay, Duration = duration, Peak = peak });
            }
            Add(disc, 3098, 0, 0.045f);
            for (var i = 0; i < (radius >= 10 ? 2 : 1); i++) Add(i > 0 ? thin : thick, 3099, i * 0.35f, i > 0 ? 0.45f : 0.8f);
        }

        Mesh Circle(float px)
        {
            build.Clear();
            for (var i = 0; i < 72; i++)
            {
                var a0 = i * Mathf.PI * 2 / 72;
                var a1 = (i + 1) * Mathf.PI * 2 / 72;
                build.Line(new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)), px, MoveOverlay.Hex(0xffffff));
            }
            return build.Build(null);
        }

        /// <summary>
        /// A ping (fx.ts ping; playtest 18/10 #7): a beam of light going up past the top of the screen, seen through
        /// whatever stands in front, and three rings spreading one after another at its foot; red on an enemy.
        /// </summary>
        public void Ping(Vector3 at, Color32 colour, Vector3? to = null)
        {
            if (beam == null)
            {
                build.Clear();
                var r = 0.06f * T;
                for (var i = 0; i < 12; i++)
                {
                    var a0 = i * Mathf.PI * 2 / 12;
                    var a1 = (i + 1) * Mathf.PI * 2 / 12;
                    var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r;
                    var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r;
                    build.Quad(d0, d1, d1 + Vector3.up * (84 * T), d0 + Vector3.up * (84 * T), MoveOverlay.Hex(0xffffff));
                }
                beam = build.Build(null);
                build.Clear();
                build.Arc(Vector3.zero, 0.42f * T, 0.55f * T, 0, Mathf.PI * 2, 32, MoveOverlay.Hex(0xffffff));
                pingRing = build.Build(null);
            }
            Pulse Make(Mesh mesh, Vector3 where, float delay, float life, float grow, float peak, bool overAll)
            {
                var go = new GameObject("Señal");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = where;
                var material = MeshBuilder.Material(3111, overAll);
                material.color = new Color32(colour.r, colour.g, colour.b, 0);
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var p = new Pulse { Shape = go.transform, Material = material, Born = Time.time + delay, Life = life, Grow = grow, Peak = peak };
                pulses.Add(p);
                return p;
            }
            Make(beam, at, 0, 3.5f, 0, 0.5f, true);
            for (var i = 0; i < 3; i++) Make(pingRing, at + Vector3.up * (0.06f * T), i * 0.45f, 1.1f, 1.6f, 0.9f, false);
            // Dragged (Arturo, 29/11): an arrow on the ground to where it was let go, as long as the beam, seen through walls.
            if (to != null)
            {
                build.Clear();
                Arrow(build, at + Vector3.up * (0.08f * T), to.Value, MoveOverlay.Hex(0xffffff));
                var mesh = build.Build(null);
                Make(mesh, Vector3.zero, 0, 3.5f, 0, 0.95f, true).Own = mesh;
            }
        }

        /// <summary>A flat arrow on the ground from `a` to `b`: a shaft from the edge of a's ring and a head whose tip is b.</summary>
        static void Arrow(MeshBuilder build, Vector3 a, Vector3 b, Color32 colour)
        {
            var d = b - a;
            var flat = new Vector3(d.x, 0, d.z);
            if (flat.sqrMagnitude < 1e-6f) return;
            var side = new Vector3(-flat.z, 0, flat.x).normalized;
            var length = d.magnitude;
            d /= length;
            var head = Mathf.Min(0.62f * T, length * 0.5f);
            var from = a + d * Mathf.Min(0.5f * T, length * 0.25f);
            var neck = b - d * head;
            build.Quad(from - side * (0.1f * T), neck - side * (0.1f * T), neck + side * (0.1f * T), from + side * (0.1f * T), colour);
            build.Quad(neck - side * (0.36f * T), b, b, neck + side * (0.36f * T), colour);
        }

        MeshFilter draft;

        /// <summary>
        /// A mark being dragged, this player's alone until it is let go: a ring on the tile it was pressed on and the arrow
        /// so far to `to`, in their colour. `from` null: gone.
        /// </summary>
        public void MarkDraft(Vector3? from, Vector3 to, Color32 colour)
        {
            if (from == null)
            {
                if (draft != null) draft.gameObject.SetActive(false);
                return;
            }
            if (draft == null) draft = Layer("Señal (arrastrando)", 3111, true);
            draft.gameObject.SetActive(true);
            var c = new Color32(colour.r, colour.g, colour.b, 0xe0);
            build.Clear();
            build.Arc(from.Value, 0.42f * T, 0.55f * T, 0, Mathf.PI * 2, 32, c);
            Arrow(build, from.Value, to, c);
            draft.sharedMesh = build.Build(draft.sharedMesh);
        }

        /// <summary>
        /// Moves planned without the command (overlays.ts setPlans; UX-REVISION-2 #35): a thin line along the path each would
        /// take now and a ring on where it ends, in the planner's colour; one that no longer gets there, its ring alone.
        /// </summary>
        public void ShowPlans(GameState s, IList<(Pos from, IList<Pos> path, Color32 colour)> list)
        {
            build.Clear();
            if (s != null && list != null)
                foreach (var (from, path, colour) in list)
                {
                    var c = new Color32(colour.r, colour.g, colour.b, 0xe6);
                    var prev = Board.WayPoint(s, from, 0.1f * T);
                    foreach (var p in path)
                    {
                        var at = Board.WayPoint(s, p, 0.1f * T);
                        build.Line(prev, at, 1.8f, c);
                        prev = at;
                    }
                    var end = path.Count > 0 ? path[path.Count - 1] : from;
                    build.Arc(Board.TileToWorld(s, end, 0.05f * T), 0.33f * T, 0.41f * T, 0, Mathf.PI * 2, 36, c);
                }
            plans.sharedMesh = build.Build(plans.sharedMesh);
        }

        /// <summary>
        /// El Toro's charge (H6; Gameplay, 16/11): from where he stands to each one in `list` it would reach (Toro.ChargePath),
        /// a red lane on the ground with arrows towards them and a ring on them; `soon` false (not at his next turn), faint.
        /// </summary>
        public void ShowCharges(GameState s, IList<(Pos from, IList<Pos> path, Pos target)> list, bool soon)
        {
            build.Clear();
            if (s != null && list != null)
            {
                var lane = new Color32(Charge.r, Charge.g, Charge.b, (byte)(soon ? 0x48 : 0x1e));
                var mark = new Color32(Charge.r, Charge.g, Charge.b, (byte)(soon ? 0xf0 : 0x8c));
                // The arrows light on the red lane.
                var arrow = new Color32(0xff, 0xe4, 0xdc, (byte)(soon ? 0xf0 : 0x80));
                foreach (var (from, path, target) in list)
                {
                    var a = Board.TileToWorld(s, from, 0.06f * T);
                    var b = Board.TileToWorld(s, target, 0.06f * T);
                    var d = b - a;
                    d.y = 0;
                    if (d.sqrMagnitude < 1e-6f) continue;
                    d.Normalize();
                    var left = new Vector3(-d.z, 0, d.x) * (0.27f * T);
                    // From his tile's edge to the ring on whom it reaches.
                    var a0 = a + d * (0.45f * T);
                    var b0 = b - d * (0.46f * T);
                    build.Quad(a0 - left, b0 - left, b0 + left, a0 + left, lane);
                    // An arrow on each tile he runs through.
                    foreach (var p in path)
                    {
                        var tip = Board.TileToWorld(s, p, 0.07f * T) + d * (0.18f * T);
                        var back = tip - d * (0.3f * T);
                        build.Line(back - left * 0.9f, tip, 3, arrow);
                        build.Line(back + left * 0.9f, tip, 3, arrow);
                    }
                    build.Arc(Board.TileToWorld(s, target, 0.07f * T), 0.36f * T, 0.46f * T, 0, Mathf.PI * 2, 36, mark);
                }
            }
            charges.sharedMesh = build.Build(charges.sharedMesh);
        }

        /// <summary>Over a shoulder, the moves planned go with the rest of a move's marks (MoveOverlay.Cinematic); back as it ends.</summary>
        public void Cinematic(bool on)
        {
            if (plans != null && plans.gameObject.activeSelf == on) plans.gameObject.SetActive(!on);
            if (charges != null && charges.gameObject.activeSelf == on) charges.gameObject.SetActive(!on);
        }

        void Update()
        {
            var now = Time.time;
            for (var i = pulses.Count - 1; i >= 0; i--)
            {
                var p = pulses[i];
                var t = (now - p.Born) / p.Life;
                if (t < 0) continue;
                if (t >= 1)
                {
                    Destroy(p.Shape.gameObject);
                    Destroy(p.Material);
                    if (p.Own != null) Destroy(p.Own);
                    pulses.RemoveAt(i);
                    continue;
                }
                if (p.Grow > 0) p.Shape.localScale = Vector3.one * (1 + p.Grow * t);
                var tint = p.Material.color;
                tint.a = p.Peak * (1 - t);
                p.Material.color = tint;
            }
            // Each noise spreads fast and slows to its radius as it fades.
            var time = Time.time;
            for (var i = noises.Count - 1; i >= 0; i--)
            {
                var n = noises[i];
                n.Start ??= time + n.Delay;
                var t = (time - n.Start.Value) / n.Duration;
                if (t < 0) continue;
                if (t >= 1)
                {
                    Destroy(n.Shape.gameObject);
                    Destroy(n.Material);
                    noises.RemoveAt(i);
                    continue;
                }
                var r = Mathf.Max(0.05f, n.Radius * (1 - Mathf.Pow(1 - t, 3)));
                n.Shape.localScale = new Vector3(r, 1, r);
                var tint = n.Material.color;
                tint.a = n.Peak * (t < 0.15f ? t / 0.15f : (1 - t) / 0.85f);
                n.Material.color = tint;
            }

            // A picked target's ring beats slowly, and its light with it (#2).
            var k = 0.5f + 0.5f * Mathf.Sin(Time.time * 4);
            var c = ringMaterial.color;
            c.a = marked ? 0.75f + 0.25f * k : 0.95f;
            ringMaterial.color = c;
            var g = glowMaterial.color;
            g.a = 0.35f + 0.3f * k;
            glowMaterial.color = g;
        }

        public void Clear()
        {
            ShowAim(null, null, null);
            ShowBlast(null, null, null, false, null, null);
            ShowRange(null, null, 0);
            ShowSpots(null, null, null);
        }

        /// <summary>
        /// The target's ring on `to`; `marked`, an enemy picked to shoot or strike: beating, a light under it, no line. Else
        /// a line from `from` at chest height, green to an ally (`friendly`). `peek` (U1, 25/11): the tile the shot is taken
        /// from when it isn't the shooter's own (leaning out of a door or round a corner), ringed, and the line from it even
        /// when marked. `cover`: the tile of what covers the target from it, washed red and framed (Gameplay's P5).
        /// </summary>
        public void ShowAim(GameState s, Pos from, Pos to, bool friendly = false, bool marked = false, Pos peek = null, Pos cover = null)
        {
            this.marked = marked;
            ring.gameObject.SetActive(s != null && to != null);
            glow.gameObject.SetActive(s != null && to != null && marked);
            build.Clear();
            if (s != null && to != null)
            {
                ring.transform.localPosition = Board.TileToWorld(s, to, 0.05f * T);
                ring.transform.localScale = Vector3.one * (marked ? 1.15f : 1);
                ringMaterial.color = friendly ? Friend : Enemy;
                glow.transform.localPosition = Board.TileToWorld(s, to, 0.04f * T);
                if (from != null && !marked) build.Line(Board.TileToWorld(s, from, 1.1f * T), Board.TileToWorld(s, to, 1.1f * T), 3, friendly ? Friend : EnemyLine);
                if (peek != null)
                {
                    build.Arc(Board.TileToWorld(s, peek, 0.06f * T), 0.34f * T, 0.44f * T, 0, Mathf.PI * 2, 36, Peek);
                    build.Line(Board.TileToWorld(s, peek, 1.1f * T), Board.TileToWorld(s, to, 1.1f * T), 2, Peek);
                }
                if (cover != null)
                {
                    var c = Board.Corner(cover.X, cover.Y, Board.TileToWorld(s, cover).y + 0.07f * T);
                    build.Flat(c.x, c.z, c.x + T, c.z - T, c.y, new Color32(Enemy.r, Enemy.g, Enemy.b, 0x48));
                    build.Line(c, c + new Vector3(T, 0, 0), 2, Enemy);
                    build.Line(c + new Vector3(T, 0, 0), c + new Vector3(T, 0, -T), 2, Enemy);
                    build.Line(c + new Vector3(T, 0, -T), c + new Vector3(0, 0, -T), 2, Enemy);
                    build.Line(c + new Vector3(0, 0, -T), c, 2, Enemy);
                }
            }
            line.sharedMesh = build.Build(line.sharedMesh);
        }

        /// <summary>
        /// A throw's area round `centre`: its tiles orange (red where one of the squad stands: `danger`), all grey if it can't
        /// be thrown there (`valid`); a ring on the centre; a frame halfway up each wall it breaks (docs/FASE7.md §4). A
        /// molotov's (`fire`), what will burn: bordered as the reach, in the fire's red-orange, a flame on each tile (Arturo,
        /// 01/11 #10: unlike a grenade's).
        /// </summary>
        public void ShowBlast(GameState s, Pos centre, IList<Pos> tiles, bool valid, IList<Pos> danger, IList<Pos> breached, bool fire = false)
        {
            build.Clear();
            var mid = new MeshBuilder();
            var frames = new MeshBuilder();
            var burns = new MeshBuilder();
            if (s != null && centre != null && fire)
            {
                var c = valid ? Fire : Off;
                MoveOverlay.Border(build, s, tiles, c, 0.5f, 0.95f);
                foreach (var t in tiles)
                {
                    var hot = danger != null && Contains(danger, t);
                    var a = Board.Corner(t.X, t.Y, Board.TileToWorld(s, t).y + 0.02f * T);
                    var wash = hot ? Enemy : c;
                    build.Flat(a.x, a.z, a.x + T, a.z - T, a.y, new Color32(wash.r, wash.g, wash.b, (byte)(hot ? 0x5c : 0x30)));
                    var at = Board.TileToWorld(s, t, 0.03f * T);
                    var e = 0.15f * T;
                    burns.Quad(at + new Vector3(-e, 0, -e), at + new Vector3(e, 0, -e), at + new Vector3(e, 0, e), at + new Vector3(-e, 0, e), new Color32(c.r, c.g, c.b, (byte)(valid ? 0xd8 : 0x70)));
                }
                mid.Arc(Board.TileToWorld(s, centre, 0.05f * T), 0.2f * T, 0.32f * T, 0, Mathf.PI * 2, 32, valid ? Fire : Enemy);
            }
            else if (s != null && centre != null)
            {
                var inset = 0.05f * T;
                foreach (var t in tiles)
                {
                    var hot = danger != null && Contains(danger, t);
                    var c = hot ? Enemy : valid ? Blast : Off;
                    var a = Board.Corner(t.X, t.Y, Board.TileToWorld(s, t).y + 0.03f * T);
                    build.Flat(a.x + inset, a.z - inset, a.x + T - inset, a.z - T + inset, a.y, new Color32(c.r, c.g, c.b, 0x66));
                }
                mid.Arc(Board.TileToWorld(s, centre, 0.05f * T), 0.2f * T, 0.32f * T, 0, Mathf.PI * 2, 32, valid ? Blast : Enemy);
                foreach (var w in breached ?? new List<Pos>())
                    Square(frames, Board.TileToWorld(s, w, 1f * T), 0.3f * T, 0.4f * T, new Color32(Breach.r, Breach.g, Breach.b, (byte)(valid ? 0xf2 : 0x66)));
            }
            area.sharedMesh = build.Build(area.sharedMesh);
            centreRing.sharedMesh = mid.Build(centreRing.sharedMesh);
            walls.sharedMesh = frames.Build(walls.sharedMesh);
            flames.sharedMesh = burns.Build(flames.sharedMesh);
        }

        /// <summary>How far a throw reaches from the thrower: a thin circle on the ground (tiles of `radius`); none at 0.</summary>
        public void ShowRange(GameState s, Pos from, double radius)
        {
            build.Clear();
            if (s != null && from != null && radius > 0)
            {
                var c = Board.TileToWorld(s, from, 0.06f * T);
                var r = (float)radius * T;
                for (var i = 0; i < 72; i++)
                {
                    var a0 = i * Mathf.PI * 2 / 72;
                    var a1 = (i + 1) * Mathf.PI * 2 / 72;
                    build.Line(c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r, 2, Reach);
                }
            }
            range.sharedMesh = build.Build(range.sharedMesh);
        }

        /// <summary>
        /// One enemy's field of view (overlays.ts setVision; Arturo, 17/10): the tiles it sees in its cone and its line of
        /// sight washed faintly in sight's red, those where it would notice a hidden soldier more; bordered as a soldier's
        /// reach, with its corners rounded (Ana's #14, Arturo 29/10; the web had dropped its square edge line, 18/10 #30).
        /// Null, none. Apart from what is armed (Clear leaves it). `many`: several enemies' at once (the sight's button, Arturo
        /// 5/11 #6), fainter, as it covers much of the ground.
        /// </summary>
        public void ShowVision(GameState s, IList<Pos> seen, IList<Pos> noticed, bool many = false)
        {
            build.Clear();
            if (s != null && seen != null)
            {
                var red = MoveOverlay.Hex(0xf0503c);
                void Wash(IList<Pos> tiles, byte alpha, float lift)
                {
                    foreach (var t in tiles)
                    {
                        var a = Board.Corner(t.X, t.Y, Board.TileToWorld(s, t).y + lift * T);
                        build.Flat(a.x, a.z, a.x + T, a.z - T, a.y, new Color32(red.r, red.g, red.b, alpha));
                    }
                }
                Wash(seen, (byte)(many ? 0x14 : 0x29), 0.015f);
                Wash(noticed, (byte)(many ? 0x24 : 0x38), 0.016f);
                // The line round its outside only (Ana, 7/11 #16): every tile it sees still washed red.
                MoveOverlay.Border(build, s, OuterOnly(seen), red, many ? 0.14f : 0.18f, 0.6f);
            }
            vision.sharedMesh = build.Build(vision.sharedMesh);
        }

        /// <summary>How far a guard's fan reaches (U28, «abanico»), in tiles: a sign of where it looks, not of how far it sees.</summary>
        public const float FanReach = 3f;

        /// <summary>
        /// Saqueadores' guards on watch (U28; Gameplay's Ai.KeepPost: what is behind them they don't see), in sight's red as
        /// ShowVision: each one's fan (`fans`: its tile and its facing, the engine's radians), as wide as the enemies see
        /// (Los.ViewCone) and FanReach long, strongest at its feet; or the tiles where they would notice one of ours
        /// (`watched`), washed and bordered as one enemy's sight is. Both empty or null, none. Apart from the pointer's sight
        /// and from what is armed (Clear leaves it).
        /// </summary>
        public void ShowPosts(GameState s, IList<(Pos at, double facing)> fans, IList<Pos> watched)
        {
            build.Clear();
            var red = MoveOverlay.Hex(0xf0503c);
            Color32 Alpha(byte a) => new Color32(red.r, red.g, red.b, a);
            if (s != null && fans != null)
                foreach (var (at, facing) in fans)
                {
                    var c = Board.TileToWorld(s, at);
                    c.y += 0.02f * T;
                    // The grid's y runs south and the world's z north: the engine's angle (atan2 of dy, dx) the other way round.
                    var half = Los.ViewCone / 2f * Mathf.Deg2Rad;
                    var a0 = (float)-facing - half;
                    var a1 = (float)-facing + half;
                    var r = FanReach * T;
                    const int segments = 24;
                    for (var k = 0; k < segments; k++)
                    {
                        var t0 = Mathf.Lerp(a0, a1, (float)k / segments);
                        var t1 = Mathf.Lerp(a0, a1, (float)(k + 1) / segments);
                        var d0 = new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0));
                        var d1 = new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1));
                        // From its feet out: strong, half way fainter, gone at the rim but for its line.
                        var inner = 0.25f * T;
                        build.Quad(c + d0 * inner, c + d1 * inner, c + d1 * (0.55f * r), c + d0 * (0.55f * r), Alpha(0x60), Alpha(0x60), Alpha(0x30), Alpha(0x30));
                        build.Quad(c + d0 * (0.55f * r), c + d1 * (0.55f * r), c + d1 * r, c + d0 * r, Alpha(0x30), Alpha(0x30), Alpha(0x0c), Alpha(0x0c));
                    }
                    build.Arc(c, r - 0.06f * T, r, a0, a1, segments, Alpha(0xb0));
                    var e0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                    var e1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                    build.Line(c + e0 * (0.25f * T), c + e0 * r, 2f, Alpha(0x90));
                    build.Line(c + e1 * (0.25f * T), c + e1 * r, 2f, Alpha(0x90));
                }
            if (s != null && watched != null && watched.Count > 0)
            {
                foreach (var t in watched)
                {
                    var a = Board.Corner(t.X, t.Y, Board.TileToWorld(s, t).y + 0.014f * T);
                    build.Flat(a.x, a.z, a.x + T, a.z - T, a.y, Alpha(0x1e));
                }
                MoveOverlay.Border(build, s, OuterOnly(watched), red, 0.16f, 0.6f);
            }
            posts.sharedMesh = build.Build(posts.sharedMesh);
        }

        /// <summary>A patch seen apart smaller than this has no line round it (Ana, 7/11 #16: the square between the bollards).</summary>
        const int MinIsland = 4;

        /// <summary>
        /// What the sight's line goes round (Ana, 7/11 #16: the outside only): the tiles seen, but the patches apart of fewer
        /// than MinIsland, and with what they ring filled in (a car, a crate, a room it doesn't see into), so no loop shows
        /// inside it. On the first tile's floor.
        /// </summary>
        static List<Pos> OuterOnly(IList<Pos> seen)
        {
            var result = new List<Pos>();
            if (seen == null || seen.Count == 0) return result;
            var z = seen[0].Z;
            var set = new HashSet<(int x, int y)>();
            foreach (var p in seen) set.Add((p.X, p.Y));
            // The patches, four ways round: the small ones go.
            var kept = new HashSet<(int x, int y)>();
            var done = new HashSet<(int x, int y)>();
            var queue = new Queue<(int x, int y)>();
            var patch = new List<(int x, int y)>();
            foreach (var start in set)
            {
                if (!done.Add(start)) continue;
                patch.Clear();
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    var at = queue.Dequeue();
                    patch.Add(at);
                    foreach (var d in Bastion.Engine.Grid.Dirs4)
                    {
                        var next = (at.x + d.X, at.y + d.Y);
                        if (set.Contains(next) && done.Add(next)) queue.Enqueue(next);
                    }
                }
                if (patch.Count >= MinIsland) kept.UnionWith(patch);
            }
            if (kept.Count == 0) return result;
            // The holes: what the rim of the box round it all (a tile out) doesn't reach without crossing it.
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            foreach (var (x, y) in kept)
            {
                x0 = Mathf.Min(x0, x - 1);
                y0 = Mathf.Min(y0, y - 1);
                x1 = Mathf.Max(x1, x + 1);
                y1 = Mathf.Max(y1, y + 1);
            }
            var outside = new HashSet<(int x, int y)>();
            for (var x = x0; x <= x1; x++)
            {
                queue.Enqueue((x, y0));
                queue.Enqueue((x, y1));
            }
            for (var y = y0; y <= y1; y++)
            {
                queue.Enqueue((x0, y));
                queue.Enqueue((x1, y));
            }
            while (queue.Count > 0)
            {
                var at = queue.Dequeue();
                if (at.x < x0 || at.x > x1 || at.y < y0 || at.y > y1 || kept.Contains(at) || !outside.Add(at)) continue;
                foreach (var d in Bastion.Engine.Grid.Dirs4) queue.Enqueue((at.x + d.X, at.y + d.Y));
            }
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                    if (kept.Contains((x, y)) || !outside.Contains((x, y))) result.Add(new Pos { X = x, Y = y, Z = z });
            return result;
        }

        /// <summary>
        /// The tiles the hand reaches (El herido's Dejar, U25): a square frame on each, white on the one it would act on
        /// (`pick`); those of `aboard` (La Lata's) in its green, the picked one lighter.
        /// </summary>
        public void ShowSpots(GameState s, IList<Pos> list, Pos pick, IList<Pos> aboard = null)
        {
            build.Clear();
            if (s != null && list != null)
                foreach (var p in list)
                {
                    var on = pick != null && p.X == pick.X && p.Y == pick.Y && p.Z == pick.Z;
                    var lata = aboard != null && Contains(aboard, p);
                    var colour = lata ? (on ? SpotLataPick : SpotLata) : on ? SpotPick : new Color32(SpotOpen.r, SpotOpen.g, SpotOpen.b, 0xf2);
                    Square(build, Board.TileToWorld(s, p, 0.04f * T), 0.62f * T, 0.74f * T, colour);
                }
            spots.sharedMesh = build.Build(spots.sharedMesh);
        }

        /// <summary>La Lata's tiles among those (U25): its open tiles' green (MissionMarks), lighter when picked.</summary>
        static readonly Color32 SpotLata = new Color32(0x4d, 0xff, 0x9a, 0xd8);
        static readonly Color32 SpotLataPick = new Color32(0xc8, 0xff, 0xe0, 0xff);

        /// <summary>A flat square frame round `c` (a four-sided ring turned 45°, radii `inner`–`outer` to its corners).</summary>
        static void Square(MeshBuilder into, Vector3 c, float inner, float outer, Color32 color)
        {
            var i = inner / Mathf.Sqrt(2);
            var o = outer / Mathf.Sqrt(2);
            into.Quad(c + new Vector3(-o, 0, o), c + new Vector3(o, 0, o), c + new Vector3(i, 0, i), c + new Vector3(-i, 0, i), color);
            into.Quad(c + new Vector3(o, 0, o), c + new Vector3(o, 0, -o), c + new Vector3(i, 0, -i), c + new Vector3(i, 0, i), color);
            into.Quad(c + new Vector3(o, 0, -o), c + new Vector3(-o, 0, -o), c + new Vector3(-i, 0, -i), c + new Vector3(i, 0, -i), color);
            into.Quad(c + new Vector3(-o, 0, -o), c + new Vector3(-o, 0, o), c + new Vector3(-i, 0, i), c + new Vector3(-i, 0, -i), color);
        }

        static bool Contains(IList<Pos> list, Pos p)
        {
            foreach (var q in list)
                if (q.X == p.X && q.Y == p.Y) return true;
            return false;
        }
    }
}
