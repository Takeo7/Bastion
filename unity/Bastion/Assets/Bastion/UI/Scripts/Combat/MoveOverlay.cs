using System;
using System.Collections.Generic;
using Bastion.Engine;
using UnityEngine;
using Grid = Bastion.Engine.Grid;

namespace Bastion.UI.Combat
{
    /// <summary>A tile the picked soldier can end its move on (game.ts reach): one of the second band, one where the squad would be noticed, one on fire.</summary>
    public sealed class MoveTile
    {
        public Pos Pos;
        /// <summary>
        /// The second band: since 16/11, a tile reached only with the hidden squad's extra movement, lost if the squad is
        /// found (Gameplay; the dash's before, Arturo 5/11 #13).
        /// </summary>
        public bool Dash;
        /// <summary>Only got to running: the whole turn's movement at once, in one stretch (Paths.IsRun; Arturo, 6/11), and heard.</summary>
        public bool Run;
        public bool Detected;
        public bool Fire;
        /// <summary>
        /// Just inside a door or window of a building not found (Gameplay, 14/11): its border over everything as the street's,
        /// for the roof that stays on it.
        /// </summary>
        public bool Entry;
    }

    /// <summary>
    /// The marks of a move on the map (overlays.ts, UI's, Gameplay 23/10), in the look Arturo chose (tileLooks.ts, 18/10:
    /// «Hueso y óxido», made clean), now sky blue for all the movement left, one band (Arturo, 5/11 #13, #14: no dash; the
    /// rust kept for a recording of before), no grid and no wash. Inside
    /// the range's edge one glow, bright at the edge and fading inwards, round the corners too (Glow; Arturo 5/11 #16),
    /// and on it a thin line with its corners rounded (Ana 22/10 #52), in its colour alone (#16: no dark stroke), unbroken:
    /// it goes round the outside of a thing in the way at the edge, never stops at it nor rings one inside (Ana 21/10
    /// #18, Arturo 01/11 #4: Outline). The way to
    /// the tile under the pointer, a ring on that tile, and over it a shield on each side with cover. Where the squad
    /// would be noticed, an eye in a soft red, no frame (Arturo, 31/10 #14); where the ground burns, a flame in orange
    /// (Arturo, 01/11: it burns whoever steps on it). Round the picked one's feet a wide ring in its player's colour over
    /// a dark band (Arturo, 15/11); round the partner's pick, a ring in their colour that breathes. Planning without the command, all of it fainter and grey (blue is the reach's now).
    /// Lines keep their width in pixels (Bastion/Marks). The shields are drawn over walls, as the web's; the way over
    /// everything but the figures, soldiers and the dead (Arturo, 31/10 #3: not cars, crates or walls), behind the legs
    /// standing over them (Ana, Arturo 31/10 #6: Pull); the range's border behind whatever stands in front of it, as
    /// inside a building (Arturo, 15/11, E6: InsidePull).
    /// Over a shoulder all but the rings go (Cinematic: #3).
    /// </summary>
    public sealed class MoveOverlay : MonoBehaviour
    {
        static readonly Color32 WalkFill = Hex(0x3aa8e6);
        /// <summary>The second band's: mint, the movement the hidden squad has more (Gameplay, 16/11; the dash's rust before).</summary>
        static readonly Color32 DashFill = Hex(0x2fa880);
        static readonly Color32 WalkEdge = Hex(0x7fd4fa);
        static readonly Color32 DashEdge = Hex(0x6fe8bc);
        static readonly Color32 PlanTint = Hex(0xb4bec6);
        /// <summary>The brightest the ground goes under a line (overlays.ts SHADE).</summary>
        static readonly Color32 Shade = Hex(0x56606a);
        /// <summary>The eye on a tile where the squad would be noticed: a soft red (Arturo, 31/10 #14; it was 0xf0503c with a frame).</summary>
        static readonly Color32 SoftSight = Hex(0xe58a80);
        /// <summary>The flame on a tile of the reach on fire.</summary>
        static readonly Color32 FireMark = Hex(0xff8a3c);

        /// <summary>The pointer's ring planning without the command (on a reachable tile only: Ana, Arturo 01/11 #1).</summary>
        public static readonly Color32 PlanRing = PlanTint;
        /// <summary>The pointer's ring on a tile of the first band, on one of the second (the hidden squad's extra).</summary>
        public static readonly Color32 WalkRing = WalkEdge;
        public static readonly Color32 DashRing = DashEdge;
        /// <summary>The pointer's ring on a tile where the squad would be noticed.</summary>
        public static readonly Color32 NoticedRing = Hex(0xff4a4a);
        /// <summary>The lit ring of a soldier pointed at from the list (#11), as its flag's arrow (Flags.uss .uflag__pointer).</summary>
        static readonly Color32 PointedRing = Hex(0xffffff);

        const float T = Board.Tile;
        const float FillAlpha = 0.45f;
        const float EdgeAlpha = 0.75f;
        const float EdgePx = 1.8f;
        const float EdgeShadePx = 1.8f + 2.2f;
        /// <summary>The way's glow, each side of its line, faded out (as the range's border's inside it: Arturo, 14/11).</summary>
        const float WayGlow = 0.2f * T;
        /// <summary>The pointer's ring: its line's radius, and how far in its glow goes (the range's border's look; Arturo, 14/11).</summary>
        const float RingRadius = 0.37f * T;
        const float RingGlowIn = 0.2f * T;
        /// <summary>How far in from the border its glow fades (overlays.ts FADE_DEPTH).</summary>
        const float FadeDepth = 0.55f * T;
        /// <summary>How far back from a corner of the range its border turns (overlays.ts CORNER_R).</summary>
        const float CornerR = 0.24f * T;
        /// <summary>
        /// How much nearer the camera the lines are tested against a figure's depth (Bastion/Marks _Pull, metres): short of
        /// a body standing over them (a line a tile's edge behind the feet is a metre behind the legs).
        /// </summary>
        const float Pull = 0.4f;
        /// <summary>
        /// The range's border, inside a building (EdgesIn) and out of doors, tested against what is in front, this much
        /// nearer the camera: on its floor, short of a rug, behind a wall that stands (Arturo, 11/11: the range into found
        /// houses; Ana, 7/11 #15), and behind a container, a car or a crate (Arturo, 15/11, E6: «que lo tapen los objetos,
        /// como dentro de las casas»; it was drawn over all but the figures).
        /// </summary>
        const float InsidePull = 0.1f;

        public static Color32 Hex(int rgb, byte alpha = 0xff) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, alpha);

        static Color32 Alpha(Color32 c, float a) => new Color32(c.r, c.g, c.b, (byte)Mathf.RoundToInt(255 * a));

        /// <summary>The camera the shields face; the main one if none.</summary>
        public Camera View;

        /// <summary>What a move shows (the reach, the way, the pointers, the shields): all of it off over a shoulder.</summary>
        Transform zone;
        readonly MeshBuilder build = new MeshBuilder();
        readonly MeshBuilder under = new MeshBuilder();
        MeshFilter strips;
        MeshFilter rangeShade;
        MeshFilter edges;
        /// <summary>
        /// The border of the range inside a building: over nothing, behind its walls that stand and its roof (the cutaway
        /// opens them), so from the street it stays on the floor inside, not on the front (Arturo, 11/11).
        /// </summary>
        MeshFilter edgesIn;
        MeshFilter wayShade;
        MeshFilter way;
        /// <summary>The way's glow on the floor (ShowPath).</summary>
        MeshFilter wayGlow;
        /// <summary>Where on the way an enemy would react (ShowReactions, T20): a red ring on the tile, a line from whoever.</summary>
        MeshFilter reactions;
        public static readonly Color32 ReactionRed = Hex(0xff4a3a);
        /// <summary>
        /// The islands of the range (holes in it round a car, a bollard…): their borders and glow, apart, shown only while
        /// the pointer is over one, all of them at once (PointIslands; Arturo, 14/11: the outer border alone otherwise).
        /// </summary>
        Transform isles;
        MeshFilter isleStrips;
        MeshFilter isleEdges;
        MeshFilter isleEdgesIn;
        /// <summary>The islands' tiles (Key) and their storey, for the pointer over one.</summary>
        readonly HashSet<int> isleTiles = new HashSet<int>();
        int isleZ = -1;
        MeshFilter hover;
        Material hoverMaterial;
        Transform picked;
        Transform partner;
        Material partnerMaterial;
        /// <summary>The soldier whose name is under the pointer in the list: a bigger ring, lit, that beats (Arturo, 31/10 #11).</summary>
        Transform pointed;
        Transform partnerHover;
        Material partnerHoverMaterial;
        /// <summary>The rings under the enemies in sight (ShowEnemies), as many as there have been at once.</summary>
        readonly List<Transform> enemyRings = new List<Transform>();
        Mesh enemyRing;
        readonly Transform[] shields = new Transform[4];
        readonly Material[] shieldMaterials = new Material[4];
        /// <summary>The shields' picture: Synty's (HudIcons «stat:armor»); none, no shields.</summary>
        Texture2D shieldPicture;
        MeshFilter eyes;
        MeshFilter flames;

        void Awake()
        {
            zone = new GameObject("Zona").transform;
            zone.SetParent(transform, false);
            strips = Layer("Alcance (franjas)", 3100, false, false, zone);
            eyes = Layer("Alcance (ojos)", 3101, false, false, zone);
            eyes.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = EyeTexture();
            flames = Layer("Alcance (fuego)", 3101, false, false, zone);
            flames.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = FlameTexture();
            rangeShade = Layer("Alcance (sombra)", 3103, false, true, zone, InsidePull);
            edges = Layer("Alcance (bordes)", 3104, false, false, zone, InsidePull);
            edgesIn = Layer("Alcance dentro (bordes)", 3104, false, false, zone, InsidePull);
            wayShade = Layer("Camino (sombra)", 3103, false, true, zone, Pull, true);
            way = Layer("Camino", 3105, false, false, zone, Pull, true);
            wayGlow = Layer("Camino (brillo)", 3100, false, false, zone);
            reactions = Layer("Camino (reacciones)", 3106, false, false, zone, Pull, true);
            isles = new GameObject("Islas").transform;
            isles.SetParent(zone, false);
            isleStrips = Layer("Islas (franjas)", 3100, false, false, isles);
            isleEdges = Layer("Islas (bordes)", 3104, false, false, isles, InsidePull);
            isleEdgesIn = Layer("Islas dentro (bordes)", 3104, false, false, isles, InsidePull);
            isles.gameObject.SetActive(false);

            // The pointer's ring (TileLook.ring: 0.33–0.41 of a tile), tinted by its material.
            hover = Layer("Puntero", 3102, false, false, zone);
            build.Clear();
            // As the range's border (Arturo, 14/11): a thin line, and a glow inside it fading in; its colour the material's.
            const int ringSteps = 48;
            var glowEdge = Hex(0xffffff, (byte)(255 * FillAlpha));
            var glowIn = Hex(0xffffff, 0);
            for (var k = 0; k < ringSteps; k++)
            {
                var t0 = Mathf.PI * 2 * k / ringSteps;
                var t1 = Mathf.PI * 2 * (k + 1) / ringSteps;
                var d0 = new Vector3(Mathf.Cos(t0), 0, Mathf.Sin(t0));
                var d1 = new Vector3(Mathf.Cos(t1), 0, Mathf.Sin(t1));
                build.Line(d0 * RingRadius, d1 * RingRadius, EdgePx, Hex(0xffffff, (byte)(255 * EdgeAlpha)));
                build.Quad(d0 * RingRadius, d1 * RingRadius, d1 * RingGlowIn, d0 * RingGlowIn, glowEdge, glowEdge, glowIn, glowIn);
            }
            hover.sharedMesh = build.Build(null);
            hoverMaterial = hover.GetComponent<MeshRenderer>().sharedMaterial;
            hover.gameObject.SetActive(false);

            // The picked one's: a wide ring in its player's colour over a dark band (Arturo, 15/11: on snow the white one
            // was hardly seen), made in that colour when shown (PickedRing).
            picked = Layer("Elegido", 3102, false, false).transform;
            picked.gameObject.SetActive(false);

            var other = Layer("Elegido del compañero", 3102, false, false);
            other.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = RingTexture();
            build.Clear();
            Ring(build, Vector3.zero, 0.54f * T, Hex(0xffffff, 0xbf));
            other.sharedMesh = build.Build(null);
            partner = other.transform;
            partnerMaterial = other.GetComponent<MeshRenderer>().sharedMaterial;
            partner.gameObject.SetActive(false);

            // The soldier pointed at from the list: the same ring, larger and in a warm light (#11).
            var lit = Layer("Señalado", 3102, false, false);
            lit.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = RingTexture();
            build.Clear();
            Ring(build, Vector3.zero, 0.62f * T, PointedRing);
            Ring(build, Vector3.zero, 0.52f * T, PointedRing);
            lit.sharedMesh = build.Build(null);
            pointed = lit.transform;
            pointed.gameObject.SetActive(false);

            // The partner's pointer (overlays.ts partnerHover: 0.22–0.3 of a tile), in their colour.
            var theirs = Layer("Puntero del compañero", 3102, false, false, zone);
            build.Clear();
            build.Arc(Vector3.zero, 0.22f * T, 0.3f * T, 0, Mathf.PI * 2, 32, Hex(0xffffff, 0xcc));
            theirs.sharedMesh = build.Build(null);
            partnerHover = theirs.transform;
            partnerHoverMaterial = theirs.GetComponent<MeshRenderer>().sharedMaterial;
            partnerHover.gameObject.SetActive(false);

            // Under each enemy in sight: the same thin ring, 0.42 of a tile, in ALIEN_COLOR at 0.95 (unitViews.ts drew a band 0.33–0.46);
            // the red line alone, without the dark threads, that looked a grey edge by it (Ana, Arturo 01/11 #7).
            build.Clear();
            Ring(build, Vector3.zero, 0.42f * T, Hex(0xff4d4d, 0xf2), false);
            enemyRing = build.Build(null);

            // A shield on each side (0.62 of a tile), facing the camera, over everything: Synty INTERFACE Apocalypse HUD's
            // (Image_Apocalypse_Icon's sprite, ICON_Apocalpyse_Status_Armor_01: Ana, 7/11 #2) in the cover's colour, over a
            // dark copy of itself a little larger, that keeps it apart from snow and light floors.
            shieldPicture = Resources.Load<Bastion.UI.Hud.HudIconTable>("HudIcons")?.Get("stat:armor")?.texture;
            build.Clear();
            var h = 0.31f * T;
            build.Quad(new Vector3(-h, -h, 0), new Vector3(h, -h, 0), new Vector3(h, h, 0), new Vector3(-h, h, 0), Hex(0xffffff));
            var quad = build.Build(null);
            for (var i = 0; i < 4; i++)
            {
                var s = Layer("Cobertura " + i, 3110, true, false, zone);
                s.sharedMesh = quad;
                shields[i] = s.transform;
                shieldMaterials[i] = s.GetComponent<MeshRenderer>().sharedMaterial;
                shieldMaterials[i].mainTexture = shieldPicture;
                var back = Layer("Sombra", 3109, true, false, s.transform);
                back.sharedMesh = quad;
                back.transform.localScale = Vector3.one * 1.16f;
                var dark = back.GetComponent<MeshRenderer>().sharedMaterial;
                dark.mainTexture = shieldPicture;
                dark.color = new Color(0.02f, 0.03f, 0.04f, 0.72f);
                s.gameObject.SetActive(false);
            }
        }

        MeshFilter Layer(string name, int queue, bool overAll, bool shade, Transform parent = null, float pull = 0, bool figures = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : transform, false);
            go.AddComponent<MeshRenderer>().sharedMaterial = MeshBuilder.Material(queue, overAll, shade, pull, figures);
            return go.AddComponent<MeshFilter>();
        }

        /// <summary>
        /// Over a shoulder (the aim's, an attack's): as a cutscene, none of a move's marks, this player's or the partner's
        /// (Ana, Arturo 31/10 #3); back as it ends. The rings under the units stay.
        /// </summary>
        public void Cinematic(bool on)
        {
            if (zone != null && zone.gameObject.activeSelf == on) zone.gameObject.SetActive(!on);
        }

        void Update()
        {
            // The partner's pick breathes.
            var time = Time.time;
            partner.localScale = Vector3.one * (1 - Mathf.Sin(time * 5) * 0.06f);
            pointed.localScale = Vector3.one * (1 + Mathf.Sin(time * 7) * 0.08f);
        }

        void LateUpdate()
        {
            var cam = View != null ? View : Camera.main;
            if (cam == null) return;
            foreach (var s in shields) s.rotation = cam.transform.rotation;
        }

        public void Clear()
        {
            ShowRange(null, null);
            ShowPath(null, null, null);
            ShowHover(null, null, default);
            ShowCover(null, null);
            ShowPicked(null, Color.white);
            ShowPartner(null, Color.white);
            ShowEnemies(null);
        }

        /// <summary>
        /// The tiles the picked one can end its move on, on the floor shown (game.ts refreshInteractive): the strips and
        /// lines round each band, a red frame where it would be noticed. `planning`: without the command, fainter and
        /// in the planning blue. `soft(x, y, z)`: someone in the way the border goes round the outside of (Outline).
        /// </summary>
        public void ShowRange(GameState s, IList<MoveTile> tiles, bool planning = false, Func<int, int, int, bool> soft = null)
        {
            build.Clear();
            under.Clear();
            var lines = new MeshBuilder();
            var linesIn = new MeshBuilder();
            var isleBuild = new MeshBuilder();
            var isleLines = new MeshBuilder();
            var isleLinesIn = new MeshBuilder();
            var eye = new MeshBuilder();
            var flame = new MeshBuilder();
            isleTiles.Clear();
            isleZ = -1;
            if (s != null && tiles != null)
            {
                var walkSegs = new List<Vector3[]>();
                var dashSegs = new List<Vector3[]>();
                var walkIsle = new List<Vector3[]>();
                var dashIsle = new List<Vector3[]>();
                var walkFloors = new Dictionary<int, float>();
                var dashFloors = new Dictionary<int, float>();
                // The steps in it (cuadro 189): their border and their glow lie on the treads' slope.
                var slopes = new Dictionary<int, (float low, float high, int up)>();
                var fill = FillAlpha * (planning ? 0.5f : 1);
                var bands = Outline(tiles, soft);
                var entries = new HashSet<int>();
                foreach (var t in tiles)
                    if (t.Entry) entries.Add(Key(t.Pos.X, t.Pos.Y));
                // The islands: what is left out inside the range, not reached from round it.
                Islands(bands, isleTiles);
                // (The storey in view: its tiles', over the steps that come up to it from the one below, cuadro 189.)
                foreach (var t in tiles) isleZ = Mathf.Max(isleZ, t.Pos.Z);
                foreach (var (p, dash) in bands.Values)
                {
                    // (A step of a flight at its treads' height, cuadro 189: Board.WayPoint.)
                    var floor = Board.WayPoint(s, p).y;
                    (dash ? dashFloors : walkFloors)[Key(p.X, p.Y)] = floor;
                    var sloped = Board.Treads(s, p, out var low, out var high, out var up);
                    if (sloped) slopes[Key(p.X, p.Y)] = (low, high, up);
                    for (var side = 0; side < 4; side++)
                    {
                        var d = Grid.Dirs4[side];
                        var has = bands.TryGetValue(Key(p.X + d.X, p.Y + d.Y), out var n);
                        var outside = dash ? !has : !has || n.dash;
                        if (!outside) continue;
                        Side(p.X, p.Y, side, floor + 0.06f * T, out var a, out var b);
                        if (sloped)
                        {
                            a.y = Board.TreadAt(p.X, p.Y, low, high, up, a) + 0.06f * T;
                            b.y = Board.TreadAt(p.X, p.Y, low, high, up, b) + 0.06f * T;
                        }
                        var isle = !has && isleTiles.Contains(Key(p.X + d.X, p.Y + d.Y));
                        (isle ? dash ? dashIsle : walkIsle : dash ? dashSegs : walkSegs).Add(new[] { a, b });
                    }
                }
                foreach (var t in tiles)
                {
                    var p = t.Pos;
                    // Both on one tile, side by side.
                    var apart = t.Detected && t.Fire ? new Vector3(0.14f * T, 0, 0) : Vector3.zero;
                    if (t.Detected)
                    {
                        // An eye (a pattern besides colour: UX-REVISION-2 #49), in a soft red and with no frame round it (#14).
                        var c = Board.WayPoint(s, p, 0.03f * T) - apart;
                        var e = 0.17f * T;
                        eye.Quad(c + new Vector3(-e, 0, -e), c + new Vector3(e, 0, -e), c + new Vector3(e, 0, e), c + new Vector3(-e, 0, e), Alpha(SoftSight, 0.85f));
                    }
                    if (t.Fire)
                    {
                        var c = Board.WayPoint(s, p, 0.03f * T) + apart;
                        var e = 0.17f * T;
                        flame.Quad(c + new Vector3(-e, 0, -e), c + new Vector3(e, 0, -e), c + new Vector3(e, 0, e), c + new Vector3(-e, 0, e), Alpha(FireMark, 0.9f));
                    }
                }
                // Each band's line alone in its colour, no dark stroke under it (Arturo, 5/11 #16), and inside it one glow.
                var edge = EdgeAlpha * (planning ? 0.55f : 1);
                var walkBends = new List<Bend>();
                var dashBends = new List<Bend>();
                var walkLine = RoundCorners(walkSegs, CornerR, walkBends);
                var dashLine = RoundCorners(dashSegs, CornerR, dashBends);
                foreach (var seg in walkLine) (Indoor(s, bands, entries, seg) ? linesIn : lines).Line(seg[0], seg[1], EdgePx, Alpha(planning ? PlanTint : WalkEdge, edge));
                foreach (var seg in dashLine) (Indoor(s, bands, entries, seg) ? linesIn : lines).Line(seg[0], seg[1], EdgePx, Alpha(planning ? PlanTint : DashEdge, edge));
                Glow(build, walkFloors, walkLine, walkBends, planning ? PlanTint : WalkFill, fill, slopes);
                Glow(build, dashFloors, dashLine, dashBends, planning ? PlanTint : DashFill, fill, slopes);
                // The islands' the same, apart (PointIslands).
                var walkIsleBends = new List<Bend>();
                var dashIsleBends = new List<Bend>();
                var walkIsleLine = RoundCorners(walkIsle, CornerR, walkIsleBends);
                var dashIsleLine = RoundCorners(dashIsle, CornerR, dashIsleBends);
                foreach (var seg in walkIsleLine) (Indoor(s, bands, entries, seg) ? isleLinesIn : isleLines).Line(seg[0], seg[1], EdgePx, Alpha(planning ? PlanTint : WalkEdge, edge));
                foreach (var seg in dashIsleLine) (Indoor(s, bands, entries, seg) ? isleLinesIn : isleLines).Line(seg[0], seg[1], EdgePx, Alpha(planning ? PlanTint : DashEdge, edge));
                Glow(isleBuild, walkFloors, walkIsleLine, walkIsleBends, planning ? PlanTint : WalkFill, fill, slopes);
                Glow(isleBuild, dashFloors, dashIsleLine, dashIsleBends, planning ? PlanTint : DashFill, fill, slopes);
            }
            strips.sharedMesh = build.Build(strips.sharedMesh);
            rangeShade.sharedMesh = under.Build(rangeShade.sharedMesh);
            edges.sharedMesh = lines.Build(edges.sharedMesh);
            edgesIn.sharedMesh = linesIn.Build(edgesIn.sharedMesh);
            isleStrips.sharedMesh = isleBuild.Build(isleStrips.sharedMesh);
            isleEdges.sharedMesh = isleLines.Build(isleEdges.sharedMesh);
            isleEdgesIn.sharedMesh = isleLinesIn.Build(isleEdgesIn.sharedMesh);
            if (isleTiles.Count == 0) isles.gameObject.SetActive(false);
            eyes.sharedMesh = eye.Build(eyes.sharedMesh);
            flames.sharedMesh = flame.Build(flames.sharedMesh);
        }

        static int Key(int x, int y) => x * 1024 + y;

        /// <summary>
        /// The islands' borders shown while the pointer is on one of their tiles (`tile`, the pointer's; null, none), all of
        /// them at once, and hidden as it leaves (Arturo, 14/11: «Mostrar el perímetro exterior por defecto»).
        /// </summary>
        public void PointIslands(Pos tile)
        {
            var on = tile != null && tile.Z == isleZ && isleTiles.Contains(Key(tile.X, tile.Y));
            if (isles.gameObject.activeSelf != on) isles.gameObject.SetActive(on);
        }

        /// <summary>
        /// The tiles inside the range that aren't in it and can't be reached from round it without crossing it: what its
        /// islands are made of (a car, a bollard, a hole of nothing), into `into`.
        /// </summary>
        static void Islands(Dictionary<int, (Pos pos, bool dash)> bands, HashSet<int> into)
        {
            if (bands.Count == 0) return;
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            foreach (var (p, _) in bands.Values)
            {
                x0 = Mathf.Min(x0, p.X);
                y0 = Mathf.Min(y0, p.Y);
                x1 = Mathf.Max(x1, p.X);
                y1 = Mathf.Max(y1, p.Y);
            }
            x0--;
            y0--;
            x1++;
            y1++;
            var outside = new HashSet<int>();
            var queue = new Queue<(int x, int y)>();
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
                var (x, y) = queue.Dequeue();
                if (x < x0 || x > x1 || y < y0 || y > y1 || bands.ContainsKey(Key(x, y)) || !outside.Add(Key(x, y))) continue;
                foreach (var d in Grid.Dirs4) queue.Enqueue((x + d.X, y + d.Y));
            }
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                    if (!bands.ContainsKey(Key(x, y)) && !outside.Contains(Key(x, y))) into.Add(Key(x, y));
        }

        /// <summary>
        /// Whether a piece of the range's border is the edge of a tile inside a building (Interior): the band's tile on either
        /// side of it, or under it at a rounded corner; not one just inside a building not found (`entries`), drawn as the
        /// street's.
        /// </summary>
        static bool Indoor(GameState s, Dictionary<int, (Pos pos, bool dash)> bands, HashSet<int> entries, Vector3[] seg)
        {
            var middle = (seg[0] + seg[1]) * 0.5f;
            var along = seg[1] - seg[0];
            along.y = 0;
            var side = along.sqrMagnitude > 1e-8f ? new Vector3(-along.z, 0, along.x).normalized * (0.1f * T) : Vector3.zero;
            for (var k = 0; k < 3; k++)
            {
                var tile = Board.TileOf(k == 0 ? middle + side : k == 1 ? middle - side : middle);
                if (bands.TryGetValue(Key(tile.x, tile.y), out var band)) return Interior(s, band.pos) && !entries.Contains(Key(tile.x, tile.y));
            }
            return false;
        }

        /// <summary>Whether `p` is inside a building, under a storey of it (GameState.Storeys), as CombatController's.</summary>
        static bool Interior(GameState s, Pos p)
        {
            if (s.Storeys == null || !Grid.InBounds(s, p.X, p.Y)) return false;
            var storeys = s.Storeys[Grid.TileIndex(s, p.X, p.Y)];
            return storeys > 0 && p.Z < storeys;
        }

        /// <summary>
        /// What the reach's border goes round, each tile in its band (dash or not): the reach; those in the way beside it
        /// (`soft`: someone standing), in the walk's band if they touch it; and any hole left inside of nothing but them. So
        /// the line goes on round the outside of one at its edge (Arturo, 01/11 #4) and never rings one inside (Ana, 21/10
        /// #18); things, walls and holes with either in them it goes round (Arturo, 7/11, Ana's #16: a car stays out of the
        /// ground one walks).
        /// </summary>
        static Dictionary<int, (Pos pos, bool dash)> Outline(IList<MoveTile> tiles, Func<int, int, int, bool> soft)
        {
            var bands = new Dictionary<int, (Pos pos, bool dash)>();
            foreach (var t in tiles) bands[Key(t.Pos.X, t.Pos.Y)] = (t.Pos, t.Dash);
            if (soft == null || tiles.Count == 0) return bands;
            var reach = new HashSet<int>(bands.Keys);
            var z = 0;
            foreach (var t in tiles) z = Mathf.Max(z, t.Pos.Z);
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
            foreach (var t in tiles)
            {
                x0 = Mathf.Min(x0, t.Pos.X);
                y0 = Mathf.Min(y0, t.Pos.Y);
                x1 = Mathf.Max(x1, t.Pos.X);
                y1 = Mathf.Max(y1, t.Pos.Y);
                for (var side = 0; side < 4; side++)
                {
                    var d = Grid.Dirs4[side];
                    int x = t.Pos.X + d.X, y = t.Pos.Y + d.Y;
                    var k = Key(x, y);
                    if (reach.Contains(k)) continue;
                    // A thing taken in already: in the walk's band once any of the walk touches it.
                    if (bands.ContainsKey(k))
                    {
                        if (!t.Dash) bands[k] = (bands[k].pos, false);
                        continue;
                    }
                    if (soft(x, y, z)) bands[k] = (new Pos { X = x, Y = y, Z = z }, t.Dash);
                }
            }
            // The holes: what the rim of the box round it all (two tiles out: the things beside are one) doesn't reach.
            x0 -= 2;
            y0 -= 2;
            x1 += 2;
            y1 += 2;
            var outside = new HashSet<int>();
            var queue = new Queue<(int x, int y)>();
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
                var (x, y) = queue.Dequeue();
                if (x < x0 || x > x1 || y < y0 || y > y1 || bands.ContainsKey(Key(x, y)) || !outside.Add(Key(x, y))) continue;
                foreach (var d in Grid.Dirs4) queue.Enqueue((x + d.X, y + d.Y));
            }
            var hole = new List<(int x, int y)>();
            var seen = new HashSet<int>();
            for (var x = x0; x <= x1; x++)
                for (var y = y0; y <= y1; y++)
                {
                    if (bands.ContainsKey(Key(x, y)) || outside.Contains(Key(x, y)) || seen.Contains(Key(x, y))) continue;
                    hole.Clear();
                    var things = true;
                    var walk = false;
                    queue.Enqueue((x, y));
                    while (queue.Count > 0)
                    {
                        var (a, b) = queue.Dequeue();
                        var k = Key(a, b);
                        if (bands.TryGetValue(k, out var by))
                        {
                            walk |= !by.dash;
                            continue;
                        }
                        if (outside.Contains(k) || !seen.Add(k)) continue;
                        hole.Add((a, b));
                        things &= soft(a, b, z);
                        foreach (var d in Grid.Dirs4) queue.Enqueue((a + d.X, b + d.Y));
                    }
                    if (!things) continue;
                    foreach (var (a, b) in hole) bands[Key(a, b)] = (new Pos { X = a, Y = b, Z = z }, !walk);
                }
            return bands;
        }

        /// <summary>A tile's side (DIRS4: 0 north, 1 east, 2 south, 3 west), its ends going round the tile clockwise.</summary>
        static void Side(int x, int y, int side, float h, out Vector3 from, out Vector3 to)
        {
            var nw = Board.Corner(x, y, h);
            var ne = nw + new Vector3(T, 0, 0);
            var se = nw + new Vector3(T, 0, -T);
            var sw = nw + new Vector3(0, 0, -T);
            switch (side)
            {
                case 0: from = nw; to = ne; break;
                case 1: from = ne; to = se; break;
                case 2: from = se; to = sw; break;
                default: from = sw; to = nw; break;
            }
        }

        static Texture2D ringTexture;

        /// <summary>
        /// The units' ring: Synty INTERFACE Apocalypse HUD's SPR_HUD_Apocalypse_Ring_Large_02_Clean (Ana's #2, Arturo 29/10), a
        /// thin white line round 0.887 of the picture's half, tinted by the mark's colour.
        /// </summary>
        internal static Texture2D RingTexture()
        {
            if (ringTexture != null) return ringTexture;
            ringTexture = Resources.Load<Texture2D>("Combat/Aro");
            if (ringTexture != null) ringTexture.wrapMode = TextureWrapMode.Clamp;
            return ringTexture;
        }

        /// <summary>
        /// A flat ring of `radius` round `c` in `color` (RingTexture's picture, sized so its line falls there), with two dark
        /// threads just outside and two just inside it that keep it apart from snow and light floors (`threads`: the
        /// enemies' go without them).
        /// </summary>
        internal static void Ring(MeshBuilder into, Vector3 c, float radius, Color32 color, bool threads = true)
        {
            void Square(float r, Vector3 at, Color32 tint)
            {
                var h = r / 0.887f;
                into.Quad(at + new Vector3(-h, 0, -h), at + new Vector3(h, 0, -h), at + new Vector3(h, 0, h), at + new Vector3(-h, 0, h), tint);
            }
            var dark = Hex(0, (byte)(color.a * 0.6f));
            if (threads)
                foreach (var k in new[] { 1.06f, 1.035f, 0.965f, 0.94f }) Square(radius * k, c, dark);
            Square(radius, c + Vector3.up * 0.002f, color);
        }

        /// <summary>A corner RoundCorners bent: where it was, the two ways its sides go from it, and how far back they turn.</summary>
        struct Bend
        {
            public Vector2 At;
            public Vector2 A;
            public Vector2 B;
            public float R;
        }

        /// <summary>How many steps a tile is cut into each way for the glow (Glow): enough for the fade to look smooth.</summary>
        const int GlowSteps = 8;

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>The tile a point of the ground (x, z) lies on, as Key's.</summary>
        static int TileKey(Vector2 p) => Key(Mathf.FloorToInt(p.x / T), Mathf.FloorToInt(-p.y / T));

        /// <summary>
        /// The glow inside a band's border (Arturo, 5/11 #16: it went tile by tile, square at the corners and broken where
        /// the border turned in): one glow along all of it, strongest at the line and gone FadeDepth in (overlays.ts's fade:
        /// 0.45 at a third), round its rounded corners too. Each tile near the line is cut into GlowSteps × GlowSteps, each
        /// point lit by how far it is from the line as drawn (`line`, RoundCorners'), if it is on the line's inside: a tile of
        /// the band (`floors`, by Key, with its floor's height) but past a bend's curve at a corner that sticks out, or within
        /// one at a corner that turns in (`bends`).
        /// </summary>
        static void Glow(MeshBuilder into, Dictionary<int, float> floors, List<Vector3[]> line, List<Bend> bends, Color32 color, float alpha, Dictionary<int, (float low, float high, int up)> slopes = null)
        {
            if (floors.Count == 0 || line.Count == 0) return;
            // Each tile with the pieces of the line near enough to light it.
            var near = new Dictionary<int, List<int>>();
            for (var i = 0; i < line.Count; i++)
            {
                var a = Flat(line[i][0]);
                var b = Flat(line[i][1]);
                int x0 = Mathf.FloorToInt((Mathf.Min(a.x, b.x) - FadeDepth) / T), x1 = Mathf.FloorToInt((Mathf.Max(a.x, b.x) + FadeDepth) / T);
                int y0 = Mathf.FloorToInt((-Mathf.Max(a.y, b.y) - FadeDepth) / T), y1 = Mathf.FloorToInt((-Mathf.Min(a.y, b.y) + FadeDepth) / T);
                for (var y = y0; y <= y1; y++)
                    for (var x = x0; x <= x1; x++)
                    {
                        var k = Key(x, y);
                        if (!near.TryGetValue(k, out var list)) near[k] = list = new List<int>();
                        list.Add(i);
                    }
            }
            // The bends by the tile their curve's corner lies in; a corner turning in lies on a tile out of the band, lit
            // at the height of a tile of the band beside it.
            var bent = new Dictionary<int, List<Bend>>();
            var heights = new Dictionary<int, float>(floors);
            foreach (var bend in bends)
            {
                var k = TileKey(bend.At + (bend.A + bend.B) * (bend.R / 2));
                if (!bent.TryGetValue(k, out var list)) bent[k] = list = new List<Bend>();
                list.Add(bend);
                if (heights.ContainsKey(k)) continue;
                int tx = Mathf.FloorToInt((bend.At + (bend.A + bend.B) * (bend.R / 2)).x / T), ty = Mathf.FloorToInt(-(bend.At + (bend.A + bend.B) * (bend.R / 2)).y / T);
                foreach (var d in Grid.Dirs4)
                    if (floors.TryGetValue(Key(tx + d.X, ty + d.Y), out var h))
                    {
                        heights[k] = h;
                        break;
                    }
            }
            var light = new float[GlowSteps + 1, GlowSteps + 1];
            var at = new Vector3[GlowSteps + 1, GlowSteps + 1];
            foreach (var pair in heights)
            {
                if (!near.TryGetValue(pair.Key, out var pieces)) continue;
                var inBand = floors.ContainsKey(pair.Key);
                bent.TryGetValue(pair.Key, out var curves);
                if (!inBand && curves == null) continue;
                int tx = pair.Key / 1024, ty = pair.Key % 1024;
                // (Key packs x * 1024 + y; the reach never reaches a negative tile.)
                var lit = false;
                for (var j = 0; j <= GlowSteps; j++)
                    for (var i = 0; i <= GlowSteps; i++)
                    {
                        var p = new Vector2(T * (tx + (float)i / GlowSteps), -T * (ty + (float)j / GlowSteps));
                        at[i, j] = new Vector3(p.x, pair.Value + 0.03f * T, p.y);
                        // (A step's, on its treads' slope: cuadro 189.)
                        if (slopes != null && slopes.TryGetValue(pair.Key, out var slope)) at[i, j].y = Board.TreadAt(tx, ty, slope.low, slope.high, slope.up, at[i, j]) + 0.03f * T;
                        var inside = inBand;
                        if (curves != null)
                            foreach (var c in curves)
                            {
                                // Within the square a bend cut off (or took in) and on its corner's side of the curve
                                // (a quadratic one with its control on the corner: √u + √w = 1).
                                var u = Vector2.Dot(p - c.At, c.A) / c.R;
                                var w = Vector2.Dot(p - c.At, c.B) / c.R;
                                if (u >= 0 && w >= 0 && u <= 1 && w <= 1 && Mathf.Sqrt(u) + Mathf.Sqrt(w) < 1) inside = !inside;
                            }
                        var v = 0f;
                        if (inside)
                        {
                            var d = float.MaxValue;
                            foreach (var n in pieces) d = Mathf.Min(d, DistanceTo(p, Flat(line[n][0]), Flat(line[n][1])));
                            var t = 1 - d / FadeDepth;
                            if (t > 0) v = t * t;
                        }
                        light[i, j] = v;
                        lit |= v > 0;
                    }
                if (!lit) continue;
                for (var j = 0; j < GlowSteps; j++)
                    for (var i = 0; i < GlowSteps; i++)
                    {
                        float a = light[i, j], b = light[i + 1, j], c = light[i + 1, j + 1], d = light[i, j + 1];
                        if (a <= 0 && b <= 0 && c <= 0 && d <= 0) continue;
                        into.Quad(at[i, j], at[i + 1, j], at[i + 1, j + 1], at[i, j + 1], Alpha(color, alpha * a), Alpha(color, alpha * b), Alpha(color, alpha * c), Alpha(color, alpha * d));
                    }
            }
        }

        static float DistanceTo(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var len = ab.sqrMagnitude;
            var t = len > 0 ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len) : 0;
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>
        /// An area of tiles bordered as the reach is: one glow fading in from its edge (Glow), and the edge with its corners
        /// rounded over a dark stroke, all into `into` in `color` (an enemy's field of view: Ana's #14, Arturo 29/10).
        /// </summary>
        internal static void Border(MeshBuilder into, GameState s, IList<Pos> tiles, Color32 color, float fill, float edge)
        {
            var floors = new Dictionary<int, float>();
            foreach (var t in tiles) floors[Key(t.X, t.Y)] = Board.TileToWorld(s, t).y;
            var segs = new List<Vector3[]>();
            foreach (var p in tiles)
            {
                var floor = floors[Key(p.X, p.Y)];
                for (var side = 0; side < 4; side++)
                {
                    var d = Grid.Dirs4[side];
                    if (floors.ContainsKey(Key(p.X + d.X, p.Y + d.Y))) continue;
                    Side(p.X, p.Y, side, floor + 0.06f * T, out var a, out var b);
                    segs.Add(new[] { a, b });
                }
            }
            var bends = new List<Bend>();
            var rounded = RoundCorners(segs, CornerR, bends);
            // The glow as the reach's, one along all the border (#16); the line over its dark stroke, as before.
            Glow(into, floors, rounded, bends, color, fill);
            foreach (var seg in rounded) into.Line(seg[0], seg[1], EdgeShadePx, Shade);
            foreach (var seg in rounded) into.Line(seg[0], seg[1], EdgePx, Alpha(color, edge));
        }

        /// <summary>
        /// A border's segments with their right-angled corners rounded (overlays.ts roundCorners): where exactly two meet
        /// square, each stops `r` short of the corner and a curve joins them (a quadratic one, its control the corner,
        /// in four steps). Straight joins, loose ends and crossings stay as they are.
        /// </summary>
        static List<Vector3[]> RoundCorners(List<Vector3[]> segs, float r, List<Bend> bends = null)
        {
            var at = new Dictionary<Vector3Int, List<(int seg, int end)>>();
            Vector3Int Key(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x * 1000), Mathf.RoundToInt(v.y * 1000), Mathf.RoundToInt(v.z * 1000));
            for (var i = 0; i < segs.Count; i++)
                for (var end = 0; end < 2; end++)
                {
                    var k = Key(segs[i][end]);
                    if (!at.TryGetValue(k, out var list)) at[k] = list = new List<(int, int)>();
                    list.Add((i, end));
                }
            var trimmed = segs.ConvertAll(sg => new[] { sg[0], sg[1] });
            var result = new List<Vector3[]>();
            foreach (var list in at.Values)
            {
                if (list.Count != 2) continue;
                var (sa, ea) = list[0];
                var (sb, eb) = list[1];
                var v = segs[sa][ea];
                var da = segs[sa][1 - ea] - v;
                var db = segs[sb][1 - eb] - v;
                da.y = db.y = 0;
                var la = da.magnitude;
                var lb = db.magnitude;
                // Square corners only (a straight join stays), and room on both for the bend.
                if (la == 0 || lb == 0 || Mathf.Abs(Vector3.Dot(da, db)) > 1e-4f || la < r * 2 || lb < r * 2) continue;
                var p1 = v + da / la * r;
                var p2 = v + db / lb * r;
                trimmed[sa][ea] = p1;
                trimmed[sb][eb] = p2;
                bends?.Add(new Bend { At = Flat(v), A = Flat(da / la), B = Flat(db / lb), R = r });
                var prev = p1;
                for (var k = 1; k <= 4; k++)
                {
                    var t = k / 4f;
                    var q = (1 - t) * (1 - t) * p1 + 2 * (1 - t) * t * v + t * t * p2;
                    result.Add(new[] { prev, q });
                    prev = q;
                }
            }
            result.AddRange(trimmed);
            return result;
        }

        /// <summary>
        /// The way from where the soldier stands (`from`) along `path` (BuildPath's places), in the walk's colour or the
        /// dash's (or planning's blue), a little over the floor; null clears it.
        /// </summary>
        public void ShowPath(GameState s, Pos from, IList<Pos> path, bool dash = false, bool planning = false)
        {
            build.Clear();
            under.Clear();
            var glow = new MeshBuilder();
            if (s != null && from != null && path != null && path.Count > 0)
            {
                // The range's border's look (Arturo, 14/11): its line, thin and in its colour, no dark stroke, and its glow
                // each side of it on the floor.
                var color = Alpha(planning ? PlanTint : dash ? DashEdge : WalkEdge, EdgeAlpha * (planning ? 0.55f : 1));
                var lit = Alpha(planning ? PlanTint : dash ? DashFill : WalkFill, FillAlpha * (planning ? 0.5f : 1));
                var none = Alpha(lit, 0);
                // Up a flight of stairs it rides the treads, not the floor under them.
                var prev = Board.WayPoint(s, from, 0.08f * T);
                foreach (var p in path)
                {
                    var at = Board.WayPoint(s, p, 0.08f * T);
                    build.Line(prev, at, EdgePx, color);
                    var along = at - prev;
                    along.y = 0;
                    if (along.sqrMagnitude > 1e-6f)
                    {
                        var side = new Vector3(-along.z, 0, along.x).normalized * WayGlow;
                        var low = Vector3.down * (0.05f * T);
                        glow.Quad(prev + low, at + low, at + low + side, prev + low + side, lit, lit, none, none);
                        glow.Quad(prev + low, at + low, at + low - side, prev + low - side, lit, lit, none, none);
                    }
                    prev = at;
                }
            }
            way.sharedMesh = build.Build(way.sharedMesh);
            wayShade.sharedMesh = under.Build(wayShade.sharedMesh);
            wayGlow.sharedMesh = glow.Build(wayGlow.sharedMesh);
            // A way gone or another: its reactions with it (ShowReactions comes after).
            ShowReactions(null, null);
        }

        /// <summary>
        /// Where on the way drawn an enemy in sight would react before the soldier moves (Arturo, 18/11 T20: «que haya
        /// feedback visual antes de hacer el movimiento de que ahí va a haber un ataque de reacción»; Rules.ReactionsAlong):
        /// a red ring on each tile it would, and a thin red line from whoever to it. Null or empty clears them.
        /// </summary>
        public void ShowReactions(GameState s, IList<(Pos tile, Pos from)> at)
        {
            var mesh = new MeshBuilder();
            if (s != null && at != null)
                foreach (var (tile, from) in at)
                {
                    var p = Board.WayPoint(s, tile, 0.1f * T);
                    mesh.Arc(p, 0.3f * T, 0.42f * T, 0, Mathf.PI * 2, 32, Alpha(ReactionRed, 0.95f));
                    mesh.Arc(p, 0.12f * T, 0.2f * T, 0, Mathf.PI * 2, 20, Alpha(ReactionRed, 0.95f));
                    if (from != null) mesh.Line(Board.WayPoint(s, from, 0.1f * T), p, EdgePx, Alpha(ReactionRed, 0.7f));
                }
            reactions.sharedMesh = mesh.Build(reactions.sharedMesh);
        }

        /// <summary>The pointer's ring on `tile` in `color` (PlanRing, WalkRing, DashRing, NoticedRing); null: none.</summary>
        public void ShowHover(GameState s, Pos tile, Color32 color)
        {
            hover.gameObject.SetActive(s != null && tile != null);
            if (s == null || tile == null) return;
            hover.transform.localPosition = Board.WayPoint(s, tile, 0.04f * T);
            // On a step (cuadro 189), tilted as its treads climb.
            hover.transform.localRotation = Board.Treads(s, tile, out var low, out var high, out var up)
                ? Quaternion.FromToRotation(new Vector3(Grid.Dirs4[up].X, 0, -Grid.Dirs4[up].Y), new Vector3(Grid.Dirs4[up].X * T, high - low, -Grid.Dirs4[up].Y * T).normalized)
                : Quaternion.identity;
            hoverMaterial.color = color;
        }

        /// <summary>
        /// Over `tile`, a shield on each side with cover (Cover.CoverSides: 1 low, in yellow; 2 high, in blue: the soldier's
        /// panel's colours, CoverShield); null clears them.
        /// </summary>
        public void ShowCover(GameState s, Pos tile)
        {
            var sides = s != null && tile != null ? Cover.CoverSides(s, tile) : null;
            for (var i = 0; i < 4; i++)
            {
                var level = sides != null && i < sides.Length && shieldPicture != null ? sides[i] : 0;
                shields[i].gameObject.SetActive(level > 0);
                if (level <= 0) continue;
                var d = Grid.Dirs4[i];
                shields[i].localPosition = Board.WayPoint(s, tile, 1.25f * T) + new Vector3(d.X, 0, -d.Y) * (0.45f * T);
                shieldMaterials[i].color = Bastion.UI.Hud.CoverShield.Colours[level >= 2 ? 2 : 1];
            }
        }

        /// <summary>The lit ring round the soldier pointed at from the list, at its feet (null: none; Arturo, 31/10 #11).</summary>
        public void ShowPointed(Vector3? feet)
        {
            pointed.gameObject.SetActive(feet != null);
            if (feet != null) pointed.localPosition = feet.Value + Vector3.up * (0.04f * T);
        }

        /// <summary>The colour the picked one's ring was made in last.</summary>
        Color32 pickedColour;

        /// <summary>The ring round the picked soldier, at its feet (null: none), in its player's colour.</summary>
        public void ShowPicked(Vector3? feet, Color colour)
        {
            picked.gameObject.SetActive(feet != null);
            if (feet == null) return;
            picked.localPosition = feet.Value + Vector3.up * (0.035f * T);
            Color32 c = colour;
            var mesh = picked.GetComponent<MeshFilter>();
            if (pickedColour.Equals(c) && mesh.sharedMesh != null) return;
            pickedColour = c;
            PickedRing(mesh, c);
        }

        /// <summary>
        /// The picked one's ring (Arturo's choice, 15/11): a band of its colour 0.13 of a tile wide at 0.47–0.6, between a
        /// dark band inside and one outside that fades, so it reads on snow and asphalt, by day and by night.
        /// </summary>
        void PickedRing(MeshFilter into, Color32 colour)
        {
            build.Clear();
            const int n = 48;
            var dark = Hex(0, 0x9c);
            var clear = Hex(0, 0);
            var lit = new Color32(colour.r, colour.g, colour.b, 0xf0);
            for (var i = 0; i < n; i++)
            {
                var a0 = i * Mathf.PI * 2 / n;
                var a1 = (i + 1) * Mathf.PI * 2 / n;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                void Band(float r0, float r1, Color32 inner, Color32 outer) => build.Quad(d0 * r0 * T, d1 * r0 * T, d1 * r1 * T, d0 * r1 * T, inner, inner, outer, outer);
                Band(0.42f, 0.47f, clear, dark);
                Band(0.47f, 0.6f, lit, lit);
                Band(0.6f, 0.68f, dark, clear);
            }
            into.sharedMesh = build.Build(into.sharedMesh);
        }

        /// <summary>
        /// A red ring under each enemy in sight, at its feet as it walks (unitViews.ts: the squad's own go without, 18/10
        /// #28; null or none, none).
        /// </summary>
        public void ShowEnemies(IList<Vector3> feet)
        {
            var n = feet?.Count ?? 0;
            while (enemyRings.Count < n)
            {
                var ring = Layer("Enemigo", 3102, false, false);
                ring.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = RingTexture();
                ring.sharedMesh = enemyRing;
                enemyRings.Add(ring.transform);
            }
            for (var i = 0; i < enemyRings.Count; i++)
            {
                var on = i < n;
                if (enemyRings[i].gameObject.activeSelf != on) enemyRings[i].gameObject.SetActive(on);
                if (on) enemyRings[i].localPosition = feet[i] + Vector3.up * (0.03f * T);
            }
        }

        /// <summary>The ring round the soldier the partner has picked, in their colour (null: none).</summary>
        public void ShowPartner(Vector3? feet, Color color)
        {
            partner.gameObject.SetActive(feet != null);
            if (feet == null) return;
            partner.localPosition = feet.Value + Vector3.up * (0.033f * T);
            partnerMaterial.color = color;
        }

        /// <summary>The tile under the partner's pointer (their presence), a small ring in their colour; null, none.</summary>
        public void ShowPartnerHover(GameState s, Pos tile, Color color)
        {
            partnerHover.gameObject.SetActive(s != null && tile != null);
            if (s == null || tile == null) return;
            partnerHover.localPosition = Board.WayPoint(s, tile, 0.045f * T);
            partnerHoverMaterial.color = color;
        }

        /// <summary>An eye (styles.css's mask, 16 × 10 in a 64 square), white: tinted by the quad's colour.</summary>
        static Texture2D EyeTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            for (var py = 0; py < size; py++)
            for (var px = 0; px < size; px++)
            {
                var a = 0f;
                for (var sy = 0; sy < 2; sy++)
                for (var sx = 0; sx < 2; sx++)
                {
                    // In the drawing's 16 × 10 units, centred.
                    var x = (px + 0.25f + sx * 0.5f) / size * 16;
                    var y = (py + 0.25f + sy * 0.5f) / size * 16 - 3;
                    var dx = (x - 8) / 8;
                    var dy = (y - 5) / 5;
                    var almond = Mathf.Abs(dy) <= Mathf.Sqrt(Mathf.Max(0, 1 - dx * dx)) * (1 - 0.15f * dx * dx);
                    var d = Mathf.Sqrt((x - 8) * (x - 8) + (y - 5) * (y - 5));
                    if (almond && (d > 3.2f || d <= 1.6f)) a += 0.25f;
                }
                pixels[py * size + px] = new Color(1, 1, 1, a);
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// A flame, as the eye is drawn (supersampled, white for its tint): a drop with its tip up, leaning a little, and a
        /// smaller one cut out of its foot.
        /// </summary>
        internal static Texture2D FlameTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            // In 16 × 16 units, y up: a round foot (cx, foot, r) narrowing to a tip at `tip`.
            bool Drop(float x, float y, float cx, float foot, float r, float tip, float lean)
            {
                if ((x - cx) * (x - cx) + (y - foot) * (y - foot) <= r * r) return true;
                if (y < foot || y > tip) return false;
                var k = (y - foot) / (tip - foot);
                var half = r * Mathf.Pow(1 - k, 1.4f);
                return Mathf.Abs(x - (cx + lean * k * k)) <= half;
            }
            for (var py = 0; py < size; py++)
            for (var px = 0; px < size; px++)
            {
                var a = 0f;
                for (var sy = 0; sy < 2; sy++)
                for (var sx = 0; sx < 2; sx++)
                {
                    var x = (px + 0.25f + sx * 0.5f) / size * 16;
                    var y = (py + 0.25f + sy * 0.5f) / size * 16;
                    if (Drop(x, y, 8, 5.6f, 4.6f, 15.2f, 1.2f) && !Drop(x, y, 8.2f, 4.4f, 2.1f, 9.6f, 0.6f)) a += 0.25f;
                }
                pixels[py * size + px] = new Color(1, 1, 1, a);
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
