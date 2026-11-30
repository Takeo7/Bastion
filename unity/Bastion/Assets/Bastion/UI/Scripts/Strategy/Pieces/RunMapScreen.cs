using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Bastion.UI.Gear;
using Bastion.UI.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Strategy
{
    /// <summary>
    /// The map of an expedition as Arturo's mockup of 29/11 (0.14.20; producto/notas-2026-11-29-a, cuadros 208 and 211):
    /// the whole screen a sheet of contour lines from a real ground (Resources/Strategy/mapa-curvas: USGS 3DEP, The National Map, public domain;
    /// the Ozark Plateau in northern Arkansas, 92.90° W to 92.74° W and 35.950° N to 36.084° N, a line every 14 m, fetched
    /// on 29/11/2026 with Arturo's leave, cuadro 208), taller than the window and scrolled, open at the foot with the base in sight. On it the ways, grey, with
    /// bends and corners; the stops as filled symbols with no ring nor name (the mockup's atlas for the base, the four of
    /// a Saqueo, the first-aid box, the Trueque and the Refugio; our own, in the events' grey-green, for the rest; the
    /// boss in red); what isn't seen yet a grey disc. The game's map changes each game, so nothing is at the mockup's
    /// places: the stops stand in their rows, shifted on both axes by the expedition's seed, and each way has guides from
    /// the same seed, drawn by the mockup's rule (a clip of up to 3 px keeps the corner; else a quadratic curve, the clip
    /// no more than 36 % of the two segments beside it). The same expedition is always the same drawing.
    /// An expedition half way (cuadro 211): La Lata drawn on the stop the squad is at; the way done, lighter; the stops one
    /// can go to now at full light and the rest dimmed; the picked one in a white ring. A stop's name, its notes and «Ir a
    /// esta parada» are on a small card beside it, under the pointer or picked. Bottom left, «Volver a la base»; bottom
    /// right, fixed, the squad's kit and under it La Lata's trunk. A stop's plate over the sheet, dimmed under it.
    /// </summary>
    public sealed class RunMapScreen
    {
        /// <summary>The mockup's sheet (pixels): everything is laid out there and scaled to the screen's width.</summary>
        const float SheetW = 1920, SheetH = 1987;
        /// <summary>Where the stops go on it: the base at the foot, the last row at the top, between the two sides (the right is the panel's).</summary>
        const float Left = 150, Right = 1180, Top = 116, Foot = 1929;
        /// <summary>A symbol's box and an unseen stop's disc (the mockup's 80 px cells and 30 px discs); a way's width.</summary>
        const float SymbolSide = 80, DiscSide = 30, WayWidth = 4.74f;

        static readonly Color WayColour = new Color32(0x5B, 0x5B, 0x50, 0xff), WayDone = new Color32(0xC9, 0xCA, 0xBE, 0xff);
        static readonly Color Unknown = new Color32(0x8C, 0x8C, 0x8C, 0xff), Event = new Color32(0x97, 0x9D, 0x93, 0xff);
        static readonly Color Ink = new Color32(0xEC, 0xEE, 0xE7, 0xff), BossInk = new Color(1f, 0.416f, 0.333f), Marker = new Color(0.94f, 0.31f, 0.24f);
        /// <summary>The trunk's rows in view on the panel; a taller trunk scrolls.</summary>
        const int TrunkRows = 2;
        /// <summary>A stop one can't go to now, and the ways to it: this much of their light.</summary>
        const float Dim = 0.45f;

        readonly VisualElement backdrop;
        readonly ScrollView scroll;
        readonly VisualElement field;
        readonly VisualElement sheet;
        readonly VisualElement ink;
        readonly VisualElement marks;
        readonly Label head;
        readonly Button back;
        /// <summary>Where the button went (G22, U21): «Se vuelve a la base desde un Refugio…».</summary>
        readonly Label homeNote;
        readonly VisualElement side;
        readonly KitPanel squad;
        /// <summary>The squad's tabs and kits on the right (their busts: StrategyRoot).</summary>
        public KitPanel Kits => squad;
        readonly VisualElement card;
        /// <summary>
        /// A stop proposed with two (Arturo, 29/11, cuadro 223): beside it, whose it is and the keys to answer (Aceptar and
        /// Rechazar; Retirar for one's own), with what is left of the clock. No plate in the middle of the screen.
        /// </summary>
        /// (Two at once, one a player: a plate each, each in its player's colour. 0.14.23.)
        readonly VisualElement[] votes = new VisualElement[2];
        Label voteClock;
        string voteKey;
        /// <summary>The ways to the stops proposed, as drawn: each in its proposer's colour over the grey.</summary>
        readonly List<(List<Vector2> line, int row, string colour)> proposedWays = new List<(List<Vector2>, int, string)>();
        /// <summary>La Lata's trunk (cuadro 165), under the kit: its head and its grid.</summary>
        readonly VisualElement trunk;
        readonly Label trunkHead;
        readonly VisualElement trunkGrid;
        readonly GearBoard board;
        readonly StopPlate stop;
        readonly TooltipLayer tips;
        readonly Func<string, Sprite> icon;
        readonly IStrategyHandlers handlers;

        /// <summary>Where each mark is on the sheet as last laid out («start»: the base), and the ways as drawn.</summary>
        readonly Dictionary<string, Vector2> at = new Dictionary<string, Vector2>();
        readonly List<(List<Vector2> line, int kind, int row)> ways = new List<(List<Vector2>, int, int)>();
        Vector2 laidFor;
        float scale = 1;

        /// <summary>The stage under the pointer, and the one picked with a click (the card shows the first of them that is there).</summary>
        string hovered;
        string picked;

        static string built;
        float buildAt = -1;
        int buildRows;
        IVisualElementScheduledItem building;
        readonly List<(VisualElement e, int row)> rising = new List<(VisualElement, int)>();
        const float RowFirst = 0.25f, RowGap = 0.2f, Pop = 0.3f, WayTime = 0.22f;
        static float RowAt(int row) => RowFirst + row * RowGap;
        string key;
        bool shown;
        RunMapView view;

        public RunMapScreen(VisualElement view, TooltipLayer tips, Func<string, Sprite> icon, IStrategyHandlers handlers, GearBoard board)
        {
            this.tips = tips;
            this.icon = icon;
            this.handlers = handlers;
            this.board = board;
            backdrop = Ui.El("runmap", view);
            var plate = Ui.El("runmap-plate", backdrop);
            scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("runmap-scroll");
            plate.Add(scroll);
            field = Ui.El("runmap-field", scroll.contentContainer);
            sheet = new Ground(Resources.Load<Texture2D>("Strategy/mapa-curvas")) { pickingMode = PickingMode.Ignore };
            sheet.AddToClassList("runmap-sheet");
            field.Add(sheet);
            ink = Ui.El("runmap-ink", field);
            ink.pickingMode = PickingMode.Ignore;
            ink.generateVisualContent += DrawInk;
            marks = Ui.El("runmap-marks", field);
            marks.pickingMode = PickingMode.Ignore;
            card = Ui.El("panel runmap-card", field);
            // Its whole height on the sheet (Arturo's Duo, 30/11: beside a stop of the first row its foot, «Ir a esta parada»,
            // was under the screen's): once laid out, lifted until it ends over the foot's line.
            card.RegisterCallback<GeometryChangedEvent>(_ => KeepCardIn());
            for (var i = 0; i < votes.Length; i++)
            {
                votes[i] = Ui.El("panel runmap-vote", field);
                var plateOf = i;
                votes[i].RegisterCallback<GeometryChangedEvent>(_ => KeepVoteIn(plateOf));
                Ui.Show(votes[i], false);
            }
            scroll.RegisterCallback<GeometryChangedEvent>(_ => Lay());
            // (The panel's width decides the map's room: laid out again when it is known or changes.)
            scroll.schedule.Execute(Lay).Every(250);
            var top = Ui.El("runmap-top", plate);
            top.pickingMode = PickingMode.Ignore;
            head = Ui.Text("", "runmap-head font-title", top);
            head.pickingMode = PickingMode.Ignore;
            // At the foot, left: «Volver a la base» and where one goes back from.
            var foot = Ui.El("runmap-foot", plate);
            foot.pickingMode = PickingMode.Ignore;
            back = new Button(() => handlers.OnEndRun());
            Ui.AddClasses(back, "runmap-back font-title");
            foot.Add(back);
            homeNote = Ui.Text("", "runmap-home muted", foot);
            stop = new StopPlate(plate, tips, icon, handlers) { Floor = () => float.NaN };
            // Bottom right, fixed while the sheet scrolls under it: the chosen one's kit, and under it La Lata's trunk.
            // (gear-anchor: a kit place's list opens to its left, over the map; U4, cuadro 163.)
            side = Ui.El("runmap-side gear-anchor", view);
            // (As tall as the screen since the Duo's pass, its plates at its foot: the empty room over them lets the finger through.)
            side.pickingMode = PickingMode.Ignore;
            squad = new KitPanel(side, "panel runmap-squad", tips, handlers, board, true) { Icon = icon };
            trunk = Ui.El("panel runmap-trunk", side);
            trunkHead = Ui.Text("", "stash-label muted font-title runmap-trunk__head", trunk);
            trunkGrid = Ui.El("stash-pack", trunk);
            Show(false);
        }

        public void Show(bool on)
        {
            shown = on;
            Ui.Show(backdrop, on);
            Ui.Show(side, on && view != null);
        }

        public void Set(RunMapView v)
        {
            view = v;
            Ui.Show(side, shown && v != null);
            if (v == null) return;
            head.text = (v.Head ?? "").ToUpperInvariant();
            Ui.Show(back, !string.IsNullOrEmpty(v.Back));
            back.text = (v.Back ?? "").ToUpperInvariant();
            back.SetEnabled(v.BackWhy == null);
            tips.Attach(back, v.BackWhy ?? v.BackTip);
            homeNote.text = v.HomeNote ?? "";
            Ui.Show(homeNote, !string.IsNullOrEmpty(v.HomeNote));
            squad.Set(v.Squad, v.Kit, v.SquadHead);
            Ui.Show(trunk, v.Trunk != null);
            if (v.Trunk != null)
            {
                trunkHead.text = (v.TrunkHead ?? "").ToUpperInvariant();
                // Two rows in view and the rest scrolled within the panel (Producto, 29/11): with the trunk of four rows the
                // panel didn't fit at 1280 × 800, and the squad, the tiles and the pack must always be in sight.
                if (v.Trunk.H > TrunkRows) v.Trunk.Rows = TrunkRows;
                board.SetGrid(trunkGrid, v.Trunk);
            }
            // A stop over the map, the sheet dimmed under it; its plate is what to look at, not a stage's card.
            stop.Set(v.Stop);
            field.EnableInClassList("runmap-field--under", v.Stop != null);
            // The map anew only if it changed (the kits change more often).
            var k = v.Run + Ui.Key(v.Nodes) + Ui.Key(v.Links) + v.AtStart + v.Start + Ui.Key(v.Proposals);
            if (k != key)
            {
                key = k;
                if (picked != null && !v.Nodes.Any(n => n.Id == picked && n.Open)) picked = null;
                hovered = null;
                // (The labs' captures: BASTION_MAPA_ELIGE=n3-0, that stop picked, for its card.)
                if (Application.isEditor && Environment.GetEnvironmentVariable("BASTION_MAPA_ELIGE") is string lab && v.Nodes.Any(n => n.Id == lab)) picked = lab;
                // A new expedition's map, the first time it is seen: built (T9).
                if (v.Fresh && v.Run != null && v.Run != built)
                {
                    built = v.Run;
                    buildAt = Time.time;
                    buildRows = v.Nodes.Count > 0 ? v.Nodes.Max(n => n.Row) : 0;
                }
                else if (!Building) buildAt = -1;
                laidFor = Vector2.zero;
                Lay();
            }
            ShowCard();
            ShowVote();
        }

        // ------------------------------------------------------------ the plan (stops and ways, in the mockup's pixels)

        /// <summary>
        /// Where the stops stand and how the ways run, from the expedition's seed alone and in the mockup's pixels (the screen
        /// scales them): apart from the screen so that it can be checked over many maps (Lab/RunMapCheck: no two ways cross).
        /// </summary>
        public static class Plan
        {
            /// <summary>A number from 0 to 1 for an expedition and `what`: the same each time.</summary>
            public static float Chance(string run, string what)
            {
                // (FNV-1a and a last stir: two names that differ in their last letter must not give neighbouring numbers, or a
                // way's guides, named by their order, all lean the same and it comes out one smooth arc.)
                unchecked
                {
                    var h = 2166136261u;
                    foreach (var ch in (run ?? "") + "/" + what) h = (h ^ ch) * 16777619u;
                    h ^= h >> 15;
                    h *= 2246822519u;
                    h ^= h >> 13;
                    h *= 3266489917u;
                    h ^= h >> 16;
                    return (h & 0xffffff) / (float)0x1000000;
                }
            }

            static float Shift(string run, string what) => Chance(run, what) * 2 - 1;

            /// <summary>
            /// The base («start») at `foot` and each stop in its row up from it, `rows` rows to the top: a row's stops spread
            /// between the two sides, each shifted on both axes (the mockup's staggering; never past its neighbours: a fifth
            /// of the room between them), a stop alone in its row about the middle; the last row's keep their height.
            /// </summary>
            public static Dictionary<string, Vector2> Places(string run, IEnumerable<(string id, int row, int col, int cols)> stops, int rows, float foot, List<(string from, string to)> links)
            {
                // As staggered as it can be with no two ways crossing even drawn straight (3 maps of 1200 did, 29/11): the
                // whole shift, then less of it, then none (the rows straight: the engine's links never cross there).
                var all = stops.ToList();
                foreach (var stagger in new[] { 1f, 0.6f, 0.3f })
                {
                    var tried = Places(run, all, rows, foot, stagger);
                    var straight = links.Where(l => tried.ContainsKey(l.from) && tried.ContainsKey(l.to)).ToList();
                    if (Crossed(tried, straight, straight.Select(l => new List<Vector2> { tried[l.from], tried[l.to] }).ToList()).Count == 0) return tried;
                }
                return Places(run, all, rows, foot, 0);
            }

            static Dictionary<string, Vector2> Places(string run, List<(string id, int row, int col, int cols)> stops, int rows, float foot, float stagger)
            {
                var at = new Dictionary<string, Vector2> { ["start"] = new Vector2((Left + Right) / 2 - 57, foot) };
                var step = (Foot - Top) / Mathf.Max(1, rows);
                foreach (var (id, row, col, cols) in stops)
                {
                    var x = cols <= 1 ? (Left + Right) / 2 + Shift(run, id + "x") * 110 * stagger : Left + (Right - Left) * col / (cols - 1) + Shift(run, id + "x") * Mathf.Min(70, (Right - Left) / (cols - 1) * 0.22f) * stagger;
                    var y = foot - step * row + (row < rows ? Shift(run, id + "y") * Mathf.Min(75, step * 0.3f) * stagger : 0);
                    at[id] = new Vector2(Mathf.Clamp(x, 90, Right + 60), y);
                }
                return at;
            }

            /// <summary>
            /// A way from `a` to `b` as the mockup's: guides along it pushed to a side by a wander that keeps its side a while
            /// (no further than `most`, and `calm` of that: 1 as drawn, 0 straight), corners kept (a clip of 2 to 4 px) and
            /// bends (18 to 35) by turns; then the mockup's rule: a clip of up to 3 px keeps the corner, else a quadratic
            /// curve cut `clip` before and after it, no more than 36 % of either segment.
            /// </summary>
            public static List<Vector2> Road(string run, Vector2 a, Vector2 b, string id, float most, float calm, IReadOnlyList<Vector2> others = null)
            {
                var length = Vector2.Distance(a, b);
                var guides = new List<(Vector2 p, float clip)> { (a, 0) };
                if (length > 1)
                {
                    var count = Mathf.Clamp(Mathf.RoundToInt(length / 75), 3, 8);
                    var normal = new Vector2(-(b.y - a.y), b.x - a.x) / length;
                    var far = Mathf.Min(46, length * 0.13f, Mathf.Max(8, most)) * calm;
                    var drift = Shift(run, id + "d");
                    for (var g = 1; g <= count; g++)
                    {
                        var t = (g + Shift(run, id + "t" + g) * 0.25f) / (count + 1);
                        drift = Mathf.Clamp(drift + Shift(run, id + "w" + g) * 0.8f, -1, 1);
                        var aside = drift * far * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.6f);
                        var sharp = (g % 2 == 0) != (Chance(run, id + "s" + g) < 0.2f);
                        guides.Add((Vector2.Lerp(a, b, t) + normal * aside, sharp ? 2 + Mathf.Floor(Chance(run, id + "c" + g) * 3) : 18 + Chance(run, id + "c" + g) * 17));
                    }
                }
                // Clear of the stops that aren't its own (Arturo's capture of the 0.14.20: a long way ran under another
                // stop's symbol and read as going to it): a guide nearer than Clear to one is pushed off it, to the side it
                // already is on; and bent there softly, not in a corner.
                if (others != null)
                    for (var g = 1; g < guides.Count; g++)
                        foreach (var o in others)
                        {
                            var away = guides[g].p - o;
                            var d = away.magnitude;
                            if (d >= Clear) continue;
                            var normal = length > 1 ? new Vector2(-(b.y - a.y), b.x - a.x) / length : Vector2.right;
                            var way = d > 1 ? away / d : normal;
                            // (Sideways of the way, not along it: along it the guide would only slide past the stop.)
                            var aside = Vector2.Dot(way, normal) >= 0 ? normal : -normal;
                            guides[g] = (guides[g].p + aside * (Clear - d), Mathf.Max(guides[g].clip, 24));
                        }
                guides.Add((b, 0));
                var line = new List<Vector2> { a };
                for (var i = 1; i < guides.Count - 1; i++)
                {
                    var (p, clip) = guides[i];
                    var before = guides[i - 1].p;
                    var after = guides[i + 1].p;
                    var la = Vector2.Distance(p, before);
                    var lb = Vector2.Distance(p, after);
                    if (clip <= 3 || la <= 0 || lb <= 0)
                    {
                        line.Add(p);
                        continue;
                    }
                    var c = Mathf.Min(clip, 0.36f * la, 0.36f * lb);
                    var from = p + (before - p) / la * c;
                    var to = p + (after - p) / lb * c;
                    for (var k = 0; k <= 6; k++)
                    {
                        var u = k / 6f;
                        line.Add((1 - u) * (1 - u) * from + 2 * u * (1 - u) * p + u * u * to);
                    }
                }
                line.Add(b);
                return line;
            }

            /// <summary>How far a way keeps from a stop that isn't one of its ends (the mockup's pixels: a symbol and a little).</summary>
            public const float Clear = 70;

            /// <summary>The ways that pass over a stop that isn't one of their ends (within a symbol's half of it): how many.</summary>
            public static int Over(Dictionary<string, Vector2> at, List<(string from, string to)> links, List<List<Vector2>> roads)
            {
                var count = 0;
                for (var i = 0; i < roads.Count; i++)
                {
                    var over = false;
                    foreach (var o in at)
                    {
                        if (o.Key == links[i].from || o.Key == links[i].to) continue;
                        for (var k = 1; k < roads[i].Count && !over; k++)
                        {
                            var p = roads[i][k - 1];
                            var q = roads[i][k];
                            var t = (q - p).sqrMagnitude > 0 ? Mathf.Clamp01(Vector2.Dot(o.Value - p, q - p) / (q - p).sqrMagnitude) : 0;
                            over = Vector2.Distance(o.Value, p + (q - p) * t) < SymbolSide * 0.5f;
                        }
                    }
                    if (over) count++;
                }
                return count;
            }

            /// <summary>
            /// Every way of `links` (from, to; «start» the base), in their order. A way wanders no more than a fifth of the
            /// room to the nearest stop of its ends' rows; and where two ways still cross, both are made again calmer (half
            /// the wander, then a quarter… then straight), till none does or they are straight.
            /// </summary>
            public static List<List<Vector2>> Roads(string run, Dictionary<string, Vector2> at, Dictionary<string, int> rowOf, List<(string from, string to)> links)
            {
                float RoomOf(string id)
                {
                    if (id == "start" || !rowOf.TryGetValue(id, out var row)) return 400;
                    var near = 400f;
                    foreach (var o in rowOf)
                        if (o.Value == row && o.Key != id && at.ContainsKey(o.Key)) near = Mathf.Min(near, Mathf.Abs(at[o.Key].x - at[id].x));
                    return near;
                }
                List<Vector2> Others(int i)
                {
                    var list = new List<Vector2>();
                    foreach (var o in at)
                        if (o.Key != links[i].from && o.Key != links[i].to) list.Add(o.Value);
                    return list;
                }
                var calm = new float[links.Count];
                var roads = new List<List<Vector2>>();
                for (var i = 0; i < links.Count; i++)
                {
                    calm[i] = 1;
                    roads.Add(Road(run, at[links[i].from], at[links[i].to], links[i].from + ">" + links[i].to, Mathf.Min(RoomOf(links[i].from), RoomOf(links[i].to)) * 0.2f, 1, Others(i)));
                }
                for (var round = 0; round < 5; round++)
                {
                    var crossed = Crossed(at, links, roads);
                    if (crossed.Count == 0) break;
                    foreach (var i in crossed)
                    {
                        calm[i] = round >= 3 ? 0 : calm[i] / 2;
                        roads[i] = Road(run, at[links[i].from], at[links[i].to], links[i].from + ">" + links[i].to, Mathf.Min(RoomOf(links[i].from), RoomOf(links[i].to)) * 0.2f, calm[i], Others(i));
                    }
                }
                return roads;
            }

            /// <summary>
            /// The ways that cross another (their indices): two segments of two ways meeting, but for where two ways come
            /// together at a stop they share (within a symbol's half of it).
            /// </summary>
            public static HashSet<int> Crossed(Dictionary<string, Vector2> at, List<(string from, string to)> links, List<List<Vector2>> roads)
            {
                var crossed = new HashSet<int>();
                for (var i = 0; i < roads.Count; i++)
                    for (var j = i + 1; j < roads.Count; j++)
                    {
                        var shared = new List<Vector2>();
                        foreach (var end in new[] { links[i].from, links[i].to })
                            if (end == links[j].from || end == links[j].to) shared.Add(at[end]);
                        var a = roads[i];
                        var b = roads[j];
                        var hit = false;
                        for (var m = 1; m < a.Count && !hit; m++)
                            for (var n = 1; n < b.Count && !hit; n++)
                            {
                                if (!Meet(a[m - 1], a[m], b[n - 1], b[n], out var where)) continue;
                                var near = false;
                                foreach (var s in shared) near |= Vector2.Distance(s, where) < SymbolSide * 0.5f;
                                hit = !near;
                            }
                        if (!hit) continue;
                        crossed.Add(i);
                        crossed.Add(j);
                    }
                return crossed;
            }

            static bool Meet(Vector2 p, Vector2 p2, Vector2 q, Vector2 q2, out Vector2 where)
            {
                where = default;
                var r = p2 - p;
                var s = q2 - q;
                var d = r.x * s.y - r.y * s.x;
                if (Mathf.Abs(d) < 1e-6f) return false;
                var t = ((q.x - p.x) * s.y - (q.y - p.y) * s.x) / d;
                var u = ((q.x - p.x) * r.y - (q.y - p.y) * r.x) / d;
                if (t < 0 || t > 1 || u < 0 || u > 1) return false;
                where = p + r * t;
                return true;
            }
        }

        // ------------------------------------------------------------ the ground

        /// <summary>
        /// Whether the contour lines move (Arturo, 29/11: «quiero que se muevan un poco, como el background de Balatro pero más
        /// suave»). There is no setting for less movement yet: off with BASTION_FONDO_QUIETO=1, and the one place to hang a
        /// setting from when there is one.
        /// </summary>
        public static bool GroundMoves = Environment.GetEnvironmentVariable("BASTION_FONDO_QUIETO") != "1";

        /// <summary>
        /// The sheet's ground: the picture of the contour lines on a mesh of 28 × 28 squares whose corners take the picture
        /// from a little aside of their own place, the aside turning slowly and differently across the sheet. The lines sway
        /// and bend a few pixels, never the sheet's edges nor anything drawn over it (the ways, the stops, the panel are other
        /// elements). 841 corners worked out thirty times a second: no shader, no texture drawn to.
        /// </summary>
        sealed class Ground : VisualElement
        {
            const int Cells = 28;
            /// <summary>
            /// How far a line strays (a share of the sheet's width), and how long a sway takes (seconds). (0.6 % and 26 s at
            /// first; Arturo, cuadro 213 of 29/11: «Más movimiento», nearer Balatro's: three times as far, twice as quick.)
            /// </summary>
            const float Stray = 0.018f, Slow = 13f;
            readonly Texture2D picture;

            public Ground(Texture2D picture)
            {
                this.picture = picture;
                generateVisualContent += Draw;
                schedule.Execute(() =>
                {
                    if (GroundMoves && panel != null && resolvedStyle.display != DisplayStyle.None) MarkDirtyRepaint();
                }).Every(33);
            }

            void Draw(MeshGenerationContext ctx)
            {
                var r = contentRect;
                if (picture == null || r.width <= 0 || r.height <= 0) return;
                var mesh = ctx.Allocate((Cells + 1) * (Cells + 1), Cells * Cells * 6, picture);
                var region = mesh.uvRegion;
                var t = GroundMoves ? Time.time * (2 * Mathf.PI / Slow) : 0;
                for (var j = 0; j <= Cells; j++)
                    for (var i = 0; i <= Cells; i++)
                    {
                        var u = i / (float)Cells;
                        var v = j / (float)Cells;
                        // Two slow turns out of step, their phase running across the sheet: neighbours lean nearly alike, far
                        // corners differently; nothing at the sheet's edge, so no line is pulled in from outside the picture.
                        var hold = Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v);
                        var a = t + u * 5.1f + Mathf.Sin(v * 4.3f + t * 0.6f) * 1.4f;
                        var b = t * 0.73f + v * 4.6f + Mathf.Cos(u * 3.7f - t * 0.4f) * 1.6f;
                        var du = GroundMoves ? Stray * hold * (Mathf.Sin(a) + 0.6f * Mathf.Sin(b * 1.7f)) : 0;
                        var dv = GroundMoves ? Stray * hold * (Mathf.Cos(b) + 0.6f * Mathf.Cos(a * 1.3f)) : 0;
                        mesh.SetNextVertex(new Vertex
                        {
                            position = new Vector3(r.x + u * r.width, r.y + v * r.height, Vertex.nearZ),
                            tint = Color.white,
                            // (The picture's v goes up.)
                            uv = new Vector2(region.x + (u + du) * region.width, region.y + (1 - v - dv) * region.height),
                        });
                    }
                for (var j = 0; j < Cells; j++)
                    for (var i = 0; i < Cells; i++)
                    {
                        var k = j * (Cells + 1) + i;
                        mesh.SetNextIndex((ushort)k);
                        mesh.SetNextIndex((ushort)(k + 1));
                        mesh.SetNextIndex((ushort)(k + Cells + 1));
                        mesh.SetNextIndex((ushort)(k + 1));
                        mesh.SetNextIndex((ushort)(k + Cells + 2));
                        mesh.SetNextIndex((ushort)(k + Cells + 1));
                    }
            }
        }

        // ------------------------------------------------------------ where each goes

        /// <summary>A number from 0 to 1 for this expedition and `what`: the same each time (Plan.Chance).</summary>
        float Chance(string what) => Plan.Chance(view?.Run, what);

        /// <summary>From −1 to 1.</summary>
        float Shift(string what) => Chance(what) * 2 - 1;

        /// <summary>
        /// The stops on the sheet, as wide as the window and as tall as the mockup's is to its width: the base at the foot,
        /// the rows up to the last; a row's stops spread between the two sides, each shifted on both axes by the
        /// expedition's seed (the mockup's staggering), a stop alone in its row about the middle. Then the ways.
        /// </summary>
        void Lay()
        {
            var size = scroll.contentViewport.layout.size;
            if (view == null || float.IsNaN(size.x) || size.x <= 0 || size.y <= 0) return;
            // The room left of the squad's panel (fixed at the right): the map never runs under it.
            var panel = side.resolvedStyle.display != DisplayStyle.None && !float.IsNaN(side.layout.width) && side.layout.width > 1 ? side.layout.width + 24 : 0;
            var room = new Vector2(Mathf.Max(200, size.x - panel), size.y);
            if (room == laidFor) return;
            laidFor = room;
            // The whole map on the screen at any size, from the base to the boss (Arturo, 29/11: «el mapa se ve zoomeado, que
            // ocupe toda la pantalla todo el rato»): no scrolling. The stops' box (the mockup's, with a symbol's room round
            // it) is fitted to the room on each axis by itself, so that a wide window spreads the columns and a low one
            // brings the rows together; the symbols, the discs and the ways' width go by the rows' gap, no bigger than the
            // mockup's nor so small that they can't be told apart.
            field.style.width = size.x;
            field.style.height = size.y;
            // (One scale for both axes since the 0.14.22, the mockup's proportions, taller than wide: fitted by itself on
            // each axis the map came out flattened; Arturo, 29/11: «parece achatado… que entre en pantalla pero que se vea
            // bien». What room is left over stays at its sides, the map in its middle.)
            var boxW = Right - Left + 2 * Around;
            var boxH = Foot - Top + 2 * Around;
            var both = Mathf.Min((room.x - 2 * Edge) / boxW, (room.y - HeadRoom - Edge) / boxH);
            fit = new Vector2(both, both);
            origin = new Vector2(Edge + (room.x - 2 * Edge - boxW * both) / 2 - (Left - Around) * both, HeadRoom + (room.y - HeadRoom - Edge - boxH * both) / 2 - (Top - Around) * both);
            scale = Mathf.Clamp(both * 1.5f, 0.3f, 1f);
            var rows = Math.Max(1, view.Nodes.Count > 0 ? view.Nodes.Max(n => n.Row) : RunMap.Rows);
            unit.Clear();
            at.Clear();
            foreach (var place in Plan.Places(view.Run, view.Nodes.Select(n => (n.Id, n.Row, n.Col, n.Cols)), rows, Foot, view.Links.Select(l => (l.From ?? "start", l.To)).ToList()))
            {
                unit[place.Key] = place.Value;
                at[place.Key] = OnScreen(place.Value);
            }
            Draw(view);
            ShowVote();
            stop?.Refit();
        }

        /// <summary>The sheet's margin, the room the title takes at the top (screen pixels), and the room round the stops' box (the mockup's pixels: a symbol's).</summary>
        const float Edge = 14, HeadRoom = 46, Around = 90;
        /// <summary>Screen pixels per mockup's pixel on each axis, and where the mockup's origin falls: OnScreen.</summary>
        Vector2 fit = Vector2.one, origin;
        /// <summary>The stops' places in the mockup's pixels (the ways are planned there).</summary>
        readonly Dictionary<string, Vector2> unit = new Dictionary<string, Vector2>();

        /// <summary>The proposal's clock, as the plate had it («Sin respuesta, se acepta sola en 0:30»).</summary>
        public void TickVote(string text)
        {
            if (voteClock == null) return;
            voteClock.text = text ?? "";
            Ui.Show(voteClock, !string.IsNullOrEmpty(text));
        }

        /// <summary>
        /// The keys of the stop proposed, on a small plate just over it.
        /// </summary>
        void ShowVote()
        {
            var list = view != null && view.Stop == null ? view.Proposals.Where(x => at.ContainsKey(x.Node)).Take(votes.Length).ToList() : new List<RunProposalView>();
            for (var i = 0; i < votes.Length; i++) Ui.Show(votes[i], i < list.Count);
            if (list.Count == 0)
            {
                voteKey = null;
                voteClock = null;
                return;
            }
            var k = Ui.Key(list);
            if (k != voteKey)
            {
                voteKey = k;
                voteClock = null;
                for (var i = 0; i < list.Count; i++)
                {
                    var x = list[i];
                    var vote = votes[i];
                    vote.Clear();
                    var colour = Ui.Hex(x.Color, Marker);
                    vote.style.borderLeftColor = vote.style.borderRightColor = vote.style.borderTopColor = vote.style.borderBottomColor = colour;
                    var whose = Ui.Text((x.Line ?? "").ToUpperInvariant(), "runmap-vote__whose font-title", vote);
                    whose.style.color = colour;
                    // The clock, on the one alone: with two open, neither is taken by the clock (Producto, 29/11).
                    if (list.Count == 1)
                    {
                        voteClock = Ui.Text("", "runmap-vote__clock", vote);
                        Ui.Show(voteClock, false);
                    }
                    var row = Ui.El("runmap-vote__row", vote);
                    if (x.Mine) row.Add(new Button(handlers.OnWithdraw) { text = StrategyText.Proposal.Withdraw.ToUpperInvariant() });
                    else
                    {
                        // (A vote is always on the other's: the engine's VoteCommand.)
                        var yes = new Button(() => handlers.OnVote(true)) { text = StrategyText.Proposal.Accept.ToUpperInvariant() };
                        yes.AddToClassList("btn-primary");
                        row.Add(yes);
                        var no = new Button(() => handlers.OnVote(false)) { text = StrategyText.Proposal.Reject.ToUpperInvariant() };
                        no.AddToClassList("strat-btn-bad");
                        row.Add(no);
                    }
                    foreach (var b in row.Children()) b.AddToClassList("font-title");
                }
            }
            for (var i = 0; i < list.Count; i++)
            {
                // Over the stop, centred on it (the way comes to it from below, and its card stands to one side): its foot a
                // little above the lit ring.
                var node = view.Nodes.FirstOrDefault(n => n.Id == list[i].Node);
                var p = at[list[i].Node];
                var gap = (node != null && node.Hidden ? DiscSide : SymbolSide * 0.78f) * scale / 2 + 14;
                votes[i].style.left = p.x;
                votes[i].style.top = p.y - gap;
                votes[i].style.translate = new Translate(Length.Percent(-50), Length.Percent(-100));
                votes[i].BringToFront();
            }
            for (var i = 0; i < list.Count; i++) voteLeft[i] = at[list[i].Node].x;
            // Two stops side by side, both proposed (the Duo, 30/11: with the finger's keys one plate lay over the other's
            // «Rechazar»): each plate to its own side, the left one ending and the right one starting just past its stop.
            if (list.Count == 2)
            {
                var a = at[list[0].Node];
                var b = at[list[1].Node];
                if (Mathf.Abs(a.x - b.x) < Apart.x && Mathf.Abs(a.y - b.y) < Apart.y)
                {
                    var left = a.x <= b.x ? 0 : 1;
                    voteLeft[left] = (left == 0 ? a : b).x + Lap;
                    voteLeft[1 - left] = (left == 0 ? b : a).x - Lap + 6;
                    votes[left].style.left = (left == 0 ? a : b).x + Lap;
                    votes[left].style.translate = new Translate(Length.Percent(-100), Length.Percent(-100));
                    votes[1 - left].style.left = (left == 0 ? b : a).x - Lap + 6;
                    votes[1 - left].style.translate = new Translate(Length.Percent(0), Length.Percent(-100));
                }
            }
            for (var i = 0; i < list.Count; i++) KeepVoteIn(i);
        }

        /// <summary>Where each proposal's plate wants its left (ShowVote), before it is kept on the sheet.</summary>
        readonly float[] voteLeft = new float[2];

        /// <summary>A proposal's plate whole on the sheet (the Duo, 30/11: the one of a stop near the left edge ran off it): pushed in by what is over the edge.</summary>
        void KeepVoteIn(int i)
        {
            var plate = votes[i];
            if (plate.resolvedStyle.display == DisplayStyle.None || float.IsNaN(plate.layout.width) || plate.layout.width <= 0) return;
            var box = field.WorldToLocal(plate.worldBound);
            var wanted = box.xMin + (voteLeft[i] - plate.resolvedStyle.left);
            var room = laidFor.x > 0 ? laidFor.x : field.layout.width;
            var shift = wanted < 8 ? 8 - wanted : wanted + box.width > room - 8 ? room - 8 - wanted - box.width : 0;
            var left = voteLeft[i] + shift;
            if (Mathf.Abs(plate.resolvedStyle.left - left) > 0.5f) plate.style.left = left;
        }

        /// <summary>How near two proposed stops are for their plates to meet (a plate's width and height with the finger's keys), and how far past its stop each then reaches.</summary>
        static readonly Vector2 Apart = new Vector2(250, 120);
        const float Lap = 22;

        Vector2 OnScreen(Vector2 p) => new Vector2(origin.x + p.x * fit.x, origin.y + p.y * fit.y);

        void Draw(RunMapView v)
        {
            marks.Clear();
            marks.Add(card);
            proposedWays.Clear();
            rising.Clear();
            var byId = v.Nodes.ToDictionary(n => n.Id);
            ways.Clear();
            var links = v.Links.Where(l => at.ContainsKey(l.From ?? "start") && at.ContainsKey(l.To)).ToList();
            var rowOf = v.Nodes.ToDictionary(n => n.Id, n => n.Row);
            var roads = Plan.Roads(v.Run, unit, rowOf, links.Select(l => (l.From ?? "start", l.To)).ToList());
            for (var i = 0; i < links.Count; i++)
            {
                ways.Add((roads[i].Select(OnScreen).ToList(), links[i].Taken ? 3 : links[i].Open ? 2 : links[i].Dim ? 0 : 1, byId[links[i].To].Row));
                // The way that would be taken to the stop proposed: the one open now that ends there.
                if (links[i].Open && v.Proposals.Find(x => x.Node == links[i].To) is RunProposalView asked) proposedWays.Add((ways[ways.Count - 1].line, byId[links[i].To].Row, asked.Color));
            }
            // The far ones under, then the ones open now, the way done on top.
            ways.Sort((x, y) => x.kind.CompareTo(y.kind));

            // The base: La Lata; the squad there, nothing more to say (no «AQUÍ»).
            Mark(at["start"], Atlas(0, 0), SymbolSide, Color.white, 1, null);

            foreach (var n in v.Nodes)
            {
                var p = at[n.Id];
                var id = n.Id;
                var open = n.Open && n.Why == null;
                var lit = open || n.At || n.Done || n.Boss;
                var r = (n.Hidden ? DiscSide : SymbolSide * 0.7f) * scale / 2 + 6;
                // (A finger's 44 points across at the least: Red's probe on the Duo measured 36, 30/11.)
                if (Bastion.Client.GameInput.Touch) r = Mathf.Max(r, 22);
                VisualElement hit;
                if (open) hit = new Button(() => Pick(id));
                else hit = new VisualElement();
                Ui.AddClasses(hit, "rnode");
                // By its id, for the labs (BaseRun «pasa:rnode-n4-0», «pulsa:rnode-n4-0»).
                hit.name = "rnode-" + id;
                hit.EnableInClassList("rnode--open", open);
                hit.style.left = p.x - r;
                hit.style.top = p.y - r;
                hit.style.width = hit.style.height = 2 * r;
                hit.RegisterCallback<PointerEnterEvent>(_ => Hover(id, true));
                hit.RegisterCallback<PointerLeaveEvent>(_ => Hover(id, false));
                marks.Add(hit);
                Rise(hit, n.Row);
                var light = lit ? 1 : Dim;
                if (n.Hidden)
                {
                    var disc = Ui.El("rnode__disc", hit);
                    disc.pickingMode = PickingMode.Ignore;
                    disc.style.width = disc.style.height = DiscSide * scale;
                    disc.style.left = disc.style.top = r - DiscSide * scale / 2;
                    disc.style.backgroundColor = Unknown;
                    disc.style.opacity = light;
                    continue;
                }
                var cell = CellOf(n);
                // The mockup's own; else Arte's five, filled as those, white to be tinted (the events' grey-green, the boss
                // in red: cuadro 211); a kind with neither, its small symbol of always.
                if (cell != null) Mark(p, cell, SymbolSide, Color.white, light, hit, r);
                else if (OursOf(n) is Sprite ours) Mark(p, ours, SymbolSide, n.Boss ? BossInk : Event, light, hit, r);
                else Symbol(p, n.Icon, SymbolSide * 0.62f, n.Boss ? BossInk : Event, light, hit, r);
                // La Lata on the stop the squad is at (cuadro 211), at its symbol's left.
                if (n.At) Mark(p + new Vector2(-SymbolSide * 0.72f, SymbolSide * 0.12f) * scale, Atlas(0, 0), SymbolSide * 0.8f, Color.white, 1, null);
            }
            marks.Add(card);
            ink.MarkDirtyRepaint();
            // (The card is beside its stop: only now is there a place for it.)
            ShowCard();
        }

        // ------------------------------------------------------------ the symbols

        static Texture2D atlas;
        static readonly Dictionary<int, Sprite> cells = new Dictionary<int, Sprite>();

        /// <summary>A cell of the mockup's atlas (Resources/Strategy/mapa-iconos: 4 × 2 cells, the base first), its colours its own.</summary>
        static Sprite Atlas(int column, int row)
        {
            if (atlas == null) atlas = Resources.Load<Texture2D>("Strategy/mapa-iconos");
            if (atlas == null) return null;
            var k = row * 4 + column;
            if (cells.TryGetValue(k, out var s) && s != null && s.texture != null) return s;
            var w = atlas.width / 4f;
            var h = atlas.height / 2f;
            return cells[k] = Sprite.Create(atlas, new Rect(column * w, atlas.height - (row + 1) * h, w, h), Vector2.one * 0.5f);
        }

        /// <summary>
        /// The atlas's cell for a stop: the Trueque's sack, the Refugio's tower, the first-aid box for a rescue (the bitten
        /// and the wounded too); a Saqueo's by its place: the factory, the garage for the city and the roadside, a shed for
        /// the rest (one of the two, by the seed). Null, a kind with none: its own symbol.
        /// </summary>
        Sprite CellOf(RunNodeView n)
        {
            switch (n.Icon)
            {
                case "node:trade": return Atlas(2, 1);
                case "node:refuge": return Atlas(3, 1);
                case "kind:rescue": case "node:bitten": case "node:wounded": return Atlas(1, 1);
                case "kind:scavenge":
                    if (n.PlaceIcon == "place:factory") return Atlas(0, 1);
                    if (n.PlaceIcon == "place:city" || n.PlaceIcon == "place:roadside") return Atlas(3, 0);
                    return Atlas(Chance(n.Id + "shed") < 0.5f ? 1 : 2, 0);
                default: return null;
            }
        }

        static Texture2D arte;
        static readonly Dictionary<int, Sprite> arteCells = new Dictionary<int, Sprite>();

        /// <summary>
        /// Arte's symbol for a kind the mockup's atlas has none for (Resources/Strategy/mapa-iconos-arte, 29/11: five cells
        /// in a row, white on clear: Limpieza, Sigilo, Asedio, Guarida, the chapter's boss); null, none.
        /// </summary>
        static Sprite OursOf(RunNodeView n)
        {
            var k = n.Boss ? 4 : n.Icon == "kind:elimination" ? 0 : n.Icon == "hide" ? 1 : n.Icon == "node:hold" ? 2 : n.Icon == "node:elite" ? 3 : -1;
            if (k < 0) return null;
            if (arte == null) arte = Resources.Load<Texture2D>("Strategy/mapa-iconos-arte");
            if (arte == null) return null;
            if (arteCells.TryGetValue(k, out var s) && s != null && s.texture != null) return s;
            var w = arte.width / 5f;
            return arteCells[k] = Sprite.Create(arte, new Rect(k * w, 0, w, arte.height), Vector2.one * 0.5f);
        }

        /// <summary>A sprite `side` wide (the mockup's pixels) centred on `p`, or in a stop's hit area of radius `r`.</summary>
        void Mark(Vector2 p, Sprite sprite, float side, Color tint, float light, VisualElement into, float r = 0)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList("runmap-symbol");
            var px = side * scale;
            e.style.width = e.style.height = px;
            e.style.backgroundImage = new StyleBackground(sprite);
            // (Over the whole square: Unity brings a 400 × 80 picture to powers of two, and its cells stop being square.)
            e.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            e.style.unityBackgroundImageTintColor = tint;
            e.style.opacity = light;
            if (into != null)
            {
                e.style.position = Position.Absolute;
                e.style.left = e.style.top = r - px / 2;
                into.Add(e);
            }
            else
            {
                e.style.left = p.x - px / 2;
                e.style.top = p.y - px / 2;
                marks.Add(e);
            }
        }

        /// <summary>One of our own symbols (a line drawing, or the HUD's icon) in a colour, in a stop's hit area.</summary>
        void Symbol(Vector2 p, string id, float side, Color colour, float light, VisualElement into, float r)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList("runmap-symbol");
            var px = side * scale;
            e.style.width = e.style.height = px;
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = r - px / 2;
            e.style.unityBackgroundImageTintColor = colour;
            e.style.color = colour;
            e.style.opacity = light;
            if (!string.IsNullOrEmpty(id))
            {
                if (LineIcon.Has(id)) e.Add(new LineIcon(id) { pickingMode = PickingMode.Ignore });
                else if (icon?.Invoke(id) is Sprite sprite) e.style.backgroundImage = new StyleBackground(sprite);
            }
            into.Add(e);
        }

        // ------------------------------------------------------------ the pointer, the pick, the card

        void Hover(string id, bool over)
        {
            if (over) hovered = id;
            else if (hovered == id) hovered = null;
            ink.MarkDirtyRepaint();
            ShowCard();
        }

        /// <summary>A click on a stage that can be taken: picked, its card kept (the way goes with «Ir a esta parada»).</summary>
        void Pick(string id)
        {
            picked = id;
            ink.MarkDirtyRepaint();
            ShowCard();
        }

        /// <summary>
        /// The stage the card is about: under the pointer, picked, proposed to the vote; with none to choose now, where the squad
        /// is. Null, a choice to make and none picked: the card asks for one (cuadro 135: never a stage the player didn't mark).
        /// </summary>
        RunNodeView Shown()
        {
            if (view == null) return null;
            RunNodeView By(string id) => id == null ? null : view.Nodes.FirstOrDefault(n => n.Id == id);
            // (Not the stop proposed by itself any more: its keys are beside it, ShowVote; its card, under the pointer as any other's.)
            return By(hovered) ?? By(picked) ?? (view.Nodes.Any(n => n.Open) ? null : view.Nodes.FirstOrDefault(n => n.At));
        }

        /// <summary>
        /// The stop's card (cuadro 211, 2), small, beside it on the sheet: its name, its danger and modifiers, what to do in a
        /// line, its notes, a warning, why it can't be taken; «Ir a esta parada» on the one picked (with two, the vote is
        /// the proposal's plate's, and the card says whose it is). None with no stop under the pointer nor picked; not at a stop.
        /// </summary>
        void ShowCard()
        {
            var n = Shown();
            var on = view != null && view.Stop == null && n != null && at.ContainsKey(n.Id);
            Ui.Show(card, on);
            card.Clear();
            if (!on) return;
            Ui.Text(n.Hidden ? "?" : (n.Name ?? "").ToUpperInvariant(), "rcard__name font-title", card);
            var chips = Ui.El("rcard__chips", card);
            if (n.Danger > 0) Ui.Text(StrategyText.Runs.Danger(n.Danger).ToUpperInvariant(), "rcard__chip rcard__chip--danger" + Math.Min(3, n.Danger) + " font-title", chips);
            foreach (var m in new[] { n.ModifierId, n.AddedId }.Where(x => x != null))
                Ui.Text(Lore.ModifierName(m).ToUpperInvariant() + (m == n.AddedId && m != n.ModifierId ? " · SUCESO" : ""), "rcard__chip rcard__chip--" + m + " font-title", chips);
            if (chips.childCount == 0) chips.RemoveFromHierarchy();
            if (!string.IsNullOrEmpty(n.What)) Ui.Text(n.What, "rcard__body", card);
            if (!string.IsNullOrEmpty(n.Place)) Ui.Text(n.Place, "rcard__place font-title", card);
            foreach (var note in n.Notes) Ui.Text(note, "rcard__body rcard__note", card);
            if (!string.IsNullOrEmpty(n.WarnLine)) Ui.Text(n.WarnLine, "rcard__warn", card);
            var asking = view.Proposals.Find(x => x.Node == n.Id);
            if (asking != null && !string.IsNullOrEmpty(asking.Line))
            {
                var whose = Ui.Text(asking.Line, "rcard__whose font-title", card);
                whose.style.borderLeftColor = Ui.Hex(asking.Color, Marker);
            }
            if (n.Open && asking == null)
            {
                if (n.Why != null) Ui.Text(n.Why, "rcard__warn", card);
                // Only the one marked goes (cuadro 135): under the pointer, a click marks it.
                if (n.Id == picked)
                {
                    var id = n.Id;
                    var go = new Button(() => handlers.OnNode(id)) { text = (view.Go ?? "").ToUpperInvariant() };
                    Ui.AddClasses(go, "rcard__go btn-primary font-title");
                    go.SetEnabled(n.Why == null);
                    card.Add(go);
                }
            }
            // Beside its stop: to its right, or to its left on the sheet's right half (the panel's side); a card only looked
            // at lets the pointer through, so that leaving its stop isn't coming onto it.
            var p = at[n.Id];
            var gap = (n.Hidden ? DiscSide : SymbolSide * 0.7f) * scale / 2 + 12;
            var leftwards = p.x > laidFor.x / 2;
            card.style.left = leftwards ? StyleKeyword.Auto : p.x + gap;
            card.style.right = leftwards ? field.layout.width - p.x + gap : StyleKeyword.Auto;
            cardTop = Mathf.Max(4, p.y - 26);
            card.style.top = cardTop;
            KeepCardIn();
            var mine = n.Id == picked;
            card.pickingMode = mine ? PickingMode.Position : PickingMode.Ignore;
            card.Query<VisualElement>().ForEach(e => { if (!(e is Button)) e.pickingMode = PickingMode.Ignore; });
            card.BringToFront();
        }

        /// <summary>Where the card wants its top (beside its stop), and the room kept under it: the foot's line («Volver a la base»).</summary>
        float cardTop;
        const float CardFoot = 50;

        /// <summary>The card no lower than the sheet's foot: its top lifted by what its height runs over.</summary>
        void KeepCardIn()
        {
            var h = card.layout.height;
            var room = field.layout.height;
            if (float.IsNaN(h) || h <= 0 || float.IsNaN(room) || room <= 0) return;
            var top = Mathf.Max(4, Mathf.Min(cardTop, room - CardFoot - h));
            if (Mathf.Abs(card.resolvedStyle.top - top) > 0.5f) card.style.top = top;
        }

        // ------------------------------------------------------------ the ink

        /// <summary>The ways (the far ones dimmed, the way done lighter) and the picked stop's white ring.</summary>
        void DrawInk(MeshGenerationContext ctx)
        {
            if (view == null || !at.ContainsKey("start")) return;
            var g = ctx.painter2D;
            g.lineCap = LineCap.Round;
            g.lineJoin = LineJoin.Round;
            var t = Time.time - buildAt;
            float Up(int row) => buildAt < 0 ? 1 : Mathf.Clamp01((t - RowAt(row) + WayTime) / WayTime);
            foreach (var (line, kind, row) in ways)
            {
                var f = Up(row);
                if (f <= 0) continue;
                var count = f < 1 ? Mathf.Max(2, Mathf.CeilToInt(line.Count * f)) : line.Count;
                // (All in the mockup's grey, whether they can be taken now or not: what is dimmed is the stops. The way done, lighter.)
                var colour = kind == 3 ? WayDone : WayColour;
                // Its worn edge, faint (the mockup's «desgaste tenue»): under the way, a little wider, in stretches of
                // uneven strength, so that its sides aren't two ruled lines.
                for (var i = 1; i < count; i++)
                {
                    var worn = Plan.Chance(view.Run, "wear" + (int)(line[0].x * 7 + line[0].y) + "/" + (i / 3));
                    if (worn < 0.35f) continue;
                    g.strokeColor = new Color(colour.r, colour.g, colour.b, 0.1f + 0.22f * worn);
                    g.lineWidth = Mathf.Max(1.5f, WayWidth * scale) + (1.2f + 1.8f * worn) * Mathf.Max(0.7f, scale);
                    g.BeginPath();
                    g.MoveTo(line[i - 1]);
                    g.LineTo(line[i]);
                    g.Stroke();
                }
                g.strokeColor = colour;
                g.lineWidth = Mathf.Max(1.5f, WayWidth * scale);
                g.BeginPath();
                g.MoveTo(line[0]);
                for (var i = 1; i < count; i++) g.LineTo(line[i]);
                g.Stroke();
            }
            // The way proposed, in the colour of whoever proposes it (cuadro 223), over the grey one.
            foreach (var (line, row, colour) in proposedWays)
            {
                if (Up(row) < 1) continue;
                g.strokeColor = Ui.Hex(colour, Marker);
                g.lineWidth = Mathf.Max(3f, WayWidth * scale * 1.5f);
                g.BeginPath();
                g.MoveTo(line[0]);
                for (var i = 1; i < line.Count; i++) g.LineTo(line[i]);
                g.Stroke();
            }
            foreach (var n in view.Nodes)
            {
                if (!at.TryGetValue(n.Id, out var p) || Up(n.Row) < 1) continue;
                var r = (n.Hidden ? DiscSide : SymbolSide * 0.78f) * scale / 2 + 5;
                if (n.Id == picked || (n.Id == hovered && n.Open && n.Why == null))
                {
                    g.strokeColor = new Color(1, 1, 1, n.Id == picked ? 1 : 0.55f);
                    g.lineWidth = n.Id == picked ? 2 : 1.4f;
                    g.BeginPath();
                    g.Arc(p, r, 0, 360);
                    g.Stroke();
                }
                if (view.Proposals.Find(x => x.Node == n.Id) is RunProposalView mark)
                {
                    // Lit steadily in their colour: a disc under the symbol and a thick ring round it (no blinking).
                    var lit = Ui.Hex(mark.Color, Marker);
                    g.fillColor = new Color(lit.r, lit.g, lit.b, 0.28f);
                    g.BeginPath();
                    g.Arc(p, r + 4, 0, 360);
                    g.Fill();
                    g.strokeColor = lit;
                    g.lineWidth = 3.2f;
                    g.BeginPath();
                    g.Arc(p, r + 4, 0, 360);
                    g.Stroke();
                }
            }
        }

        /// <summary>A steady number from an id (string.GetHashCode isn't steady from one run to the next).</summary>
        static float Seed(string id)
        {
            var h = 17;
            foreach (var ch in id ?? "") h = unchecked(h * 31 + ch);
            return (h & 0xffff) / 6553.5f;
        }


        // ------------------------------------------------------------ building (T9)

        bool Building => buildAt >= 0 && Time.time - buildAt < RowAt(buildRows) + Pop;

        /// <summary>A stage's mark (or its words) of `row`, to come up as the map builds: hidden till its time (Grow).</summary>
        void Rise(VisualElement e, int row)
        {
            if (e == null || buildAt < 0) return;
            rising.Add((e, row));
            Grow(e, row, Time.time - buildAt);
            building ??= field.schedule.Execute(Tick).Every(16);
            building.Resume();
        }

        static void Grow(VisualElement e, int row, float t)
        {
            var f = Mathf.Clamp01((t - RowAt(row)) / Pop);
            var eased = 1 - (1 - f) * (1 - f);
            e.style.opacity = f;
            var s = Mathf.Lerp(0.4f, 1, eased);
            e.style.scale = new Scale(new Vector3(s, s, 1));
        }

        /// <summary>The build's frame: each mark as far as its row has come, the ink redrawn; done, all as they are.</summary>
        void Tick()
        {
            var t = Time.time - buildAt;
            foreach (var (e, row) in rising) Grow(e, row, t);
            ink.MarkDirtyRepaint();
            if (Building) return;
            foreach (var (e, _) in rising)
            {
                e.style.opacity = StyleKeyword.Null;
                e.style.scale = StyleKeyword.Null;
            }
            rising.Clear();
            buildAt = -1;
            building?.Pause();
        }
    }
}
