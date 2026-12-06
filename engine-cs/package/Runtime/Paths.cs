#nullable enable
// path.ts: steps, their costs and the Dijkstra of a move. The class is Paths, not Path: System.IO.Path is in every
// file that reads one, the tests' too.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Engine
{
    /// <summary>A step stepsFrom allows: `{ to: Pos; cost: number }`.</summary>
    public sealed class PathStep
    {
        public Pos To { get; set; } = new Pos();
        public int Cost { get; set; }
    }

    /// <summary>A place destinations offers: `{ pos: Pos; cost: number }`.</summary>
    public sealed class Destination
    {
        public Pos Pos { get; set; } = new Pos();
        public int Cost { get; set; }
    }

    public sealed class Reach
    {
        public Pos Origin { get; set; } = new Pos();
        /// <summary>node (grid.ts nodeOf; on the ground, the tile index) -> accumulated cost</summary>
        public JsMap<int, int> Cost { get; set; } = new JsMap<int, int>();
        /// <summary>node -> previous node</summary>
        public JsMap<int, int> Prev { get; set; } = new JsMap<int, int>();
        /// <summary>
        /// N2 (cuadro 122): a soldier's places reached only jumping off a storey this turn (the stairs don't get there), whose
        /// way back is LeapPrev's all along; the rest go by the stairs (Prev). Null for anyone else, or with none.
        /// </summary>
        public HashSet<int>? Leapt { get; set; }
        public JsMap<int, int>? LeapPrev { get; set; }
    }

    public static class Paths
    {
        /// <summary>Movement costs in half-tiles so diagonals (1.5 tiles) stay integral.</summary>
        public const int CostOrtho = 2;
        public const int CostDiag = 3;
        /// <summary>Extra cost to climb a ladder one storey up (or down it).</summary>
        public const int CostClimb = 2;
        /// <summary>Extra cost per storey when dropping off an edge.</summary>
        public const int CostDrop = 2;
        /// <summary>Extra cost to vault through a window.</summary>
        public const int CostVault = 2;
        /// <summary>
        /// Deepest drop off the ground's own heights (a hill), in levels. Off a storey there is none (N2, Arturo 22/11, cuadro 119:
        /// «sin tope de pisos»): the fall hurts instead (FallOf).
        /// </summary>
        private const int MaxDrop = 2;

        /// <summary>
        /// N2 (Arturo, 22/11, cuadro 119): the storeys fallen stepping from `from` to `to`: off a storey (a window, a roof's or a
        /// floor's edge) down to a lower floor, not by stairs nor a ladder; 0 otherwise, and off a hill too (the ground's own
        /// heights don't hurt). A point of damage each, through armour, and it may kill (Rules.MoveAlong).
        /// </summary>
        public static int FallOf(GameState s, Pos from, Pos to)
        {
            if (from.Z == 0) return 0;
            var drop = Math.Max(0, Grid.HeightAt(s, from) - Grid.HeightAt(s, to));
            // Down a flight or a ladder: its storey's step, no more (Producto's review of 23/11: two storeys or more onto
            // the foot of one, or off one into the air, is a fall).
            if (drop <= 1 && (Grid.KindAt(s, from) == TileKinds.Ladder || Grid.KindAt(s, to) == TileKinds.Ladder)) return 0;
            return drop;
        }

        /// <summary>N2: the storeys fallen along `path` from `from`, for UI and the bots (the health it will cost: FallDamageAlong).</summary>
        public static int FallAlong(GameState s, Pos from, IReadOnlyList<Pos> path)
        {
            var total = 0;
            var at = from;
            foreach (var p in path)
            {
                total += FallOf(s, at, p);
                at = p;
            }
            return total;
        }

        /// <summary>Cuadro 189 (Arturo, 28/11): a fall off `storeys` costs from storeys × Content.FallDamage to Content.FallExtra more.</summary>
        public static (int Min, int Max) FallDamageOf(int storeys) => (storeys * Content.FallDamage, storeys * Content.FallDamage + Content.FallExtra);

        /// <summary>Cuadro 189: the health a fall off `storeys` takes, rolled from the stage's dice when it falls (Rules.MoveAlong, BreakFloor).</summary>
        public static int RollFall(int storeys, Rng rng) => FallDamageOf(storeys).Min + rng.Int(Content.FallExtra + 1);

        /// <summary>
        /// Cuadro 189: the health the falls along `path` from `from` will take, at least and at most (each fall rolls its own,
        /// FallDamageOf), for UI's warning and the bots: it may kill when the most reaches its health. No fall, (0, 0).
        /// </summary>
        public static (int Min, int Max) FallDamageAlong(GameState s, Pos from, IReadOnlyList<Pos> path)
        {
            var (min, max) = (0, 0);
            var at = from;
            foreach (var p in path)
            {
                var fell = FallOf(s, at, p);
                if (fell > 0)
                {
                    var (lo, hi) = FallDamageOf(fell);
                    min += lo;
                    max += hi;
                }
                at = p;
            }
            return (min, max);
        }

        /// <summary>
        /// N2 (cuadro 119): who jumps down off a storey: the squad and the dead; never the living, who take the stairs, nor a
        /// civilian; nor a soldier carrying someone (cuadro 122).
        /// </summary>
        public static bool Leaps(Unit u) => Content.Templates[u.Template].Undead || (u.Team == Teams.Xcom && u.Automaton == null && u.Carrying == null);

        /// <summary>
        /// Cost of a single step between neighbouring tiles on the ground (without unit
        /// checks), or null if the step is impossible: walls, climbing without a ladder,
        /// cutting corners, or slipping diagonally between levels or through a window.
        /// Maps without storeys move by it; stepBetween is the same on any level.
        /// </summary>
        public static int? StepCost(GameState s, int x, int y, int dx, int dy)
        {
            var nx = x + dx;
            var ny = y + dy;
            if (!Grid.InBounds(s, nx, ny)) return null;
            var w = s.Width;
            var from = s.Tiles[y * w + x];
            var to = s.Tiles[ny * w + nx];
            if (!Grid.IsWalkable(to)) return null;
            var fromElev = Js.At(s.Elev, y * w + x, 0);
            var dz = Js.At(s.Elev, ny * w + nx, 0) - fromElev;
            var diagonal = dx != 0 && dy != 0;

            if (diagonal)
            {
                if (dz != 0 || Grid.IsWindow(from) || Grid.IsWindow(to)) return null;
                foreach (var (ox, oy) in new[] { (nx, y), (x, ny) })
                {
                    var side = s.Tiles[oy * w + ox];
                    if (!Grid.IsWalkable(side) || Grid.IsWindow(side) || Js.At(s.Elev, oy * w + ox, 0) != fromElev) return null;
                }
                return CostDiag;
            }

            var cost = CostOrtho + (Grid.IsWindow(to) ? CostVault : 0);
            if (dz > 0)
            {
                if (dz != 1 || from != TileKinds.Ladder) return null;
                cost += CostClimb;
            }
            else if (dz < 0)
            {
                if (-dz > MaxDrop) return null;
                cost += to == TileKinds.Ladder && dz == -1 ? CostClimb : CostDrop * -dz;
            }
            return cost;
        }

        /// <summary>The way a building's stairs on `p` climb (a DIRS4 index), or null for a ladder or anything else.</summary>
        private static int? StairsFacing(GameState s, Pos p)
        {
            var decor = p.Z != 0 ? Grid.LevelOf(s, p.Z - 1)?.Decor : s.Decor;
            var i = p.Y * s.Width + p.X;
            var look = Decor.DecorOf(decor != null && i >= 0 && i < decor.Count ? decor[i] : (int?)null);
            return look?.Kind == DecorKinds.Stairs ? look.Facing : (int?)null;
        }

        /// <summary>
        /// Cost of a step from `from` to `to`, on the next tile, on any level (without
        /// unit checks), or null if it can't be taken (docs/FASE6-PLAN.md): stepCost's
        /// rules by height instead of elevation. A ladder (or a building's stairs)
        /// climbs one storey onto the next tile, with nothing overhead (a stairwell);
        /// going down onto one costs the same. A building's stairs are left and taken
        /// at the top only by their landing, the tile they face (docs/FASE7.md); a
        /// ladder by any side. Any other way down is a drop off an edge, with no floor
        /// or roof in between, out of an upper window too (docs/FASE7.md). A flight of
        /// several tiles is flightStep's.
        /// </summary>
        public static int? StepBetween(GameState s, Pos from, Pos to)
        {
            var dx = to.X - from.X;
            var dy = to.Y - from.Y;
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1 || !Grid.InBounds(s, to.X, to.Y)) return null;
            var fromKind = Grid.KindAt(s, from);
            var toKind = Grid.KindAt(s, to);
            if (!Grid.IsWalkable(toKind)) return null;
            var on = fromKind == TileKinds.Ladder ? Flights.LongFlightAt(s, from) : null;
            var onto = toKind == TileKinds.Ladder ? Flights.LongFlightAt(s, to) : null;
            if (on != null || onto != null) return FlightStep(s, from, to, on, onto);
            var h = Grid.HeightAt(s, from);
            var landing = Grid.HeightAt(s, to);
            var dz = landing - h;

            if (dx != 0 && dy != 0)
            {
                if (dz != 0 || Grid.IsWindow(fromKind) || Grid.IsWindow(toKind)) return null;
                foreach (var (ox, oy) in new[] { (to.X, from.Y), (from.X, to.Y) })
                {
                    var side = Grid.SurfaceAt(s, ox, oy, h);
                    // Nor past the corner of a flight's banister.
                    if (side == null || Grid.IsWindow(Grid.KindAt(s, side)) || (Grid.KindAt(s, side) == TileKinds.Ladder && Flights.LongFlightAt(s, side) != null)) return null;
                }
                return CostDiag;
            }

            var cost = CostOrtho + (Grid.IsWindow(toKind) ? CostVault : 0);
            if (dz > 0)
            {
                if (dz != 1 || fromKind != TileKinds.Ladder || Grid.SlabAt(s, from.X, from.Y, h + 1)) return null;
                var up = StairsFacing(s, from);
                if (up != null && (Grid.Dirs4[up.Value].X != dx || Grid.Dirs4[up.Value].Y != dy)) return null;
                cost += CostClimb;
            }
            else if (dz < 0)
            {
                if (-dz > MaxDrop && from.Z == 0) return null;
                for (var k = landing + 1; k <= h; k++) if (Grid.SlabAt(s, to.X, to.Y, k)) return null;
                var up = toKind == TileKinds.Ladder && dz == -1 ? StairsFacing(s, to) : null;
                if (up != null && (Grid.Dirs4[up.Value].X != -dx || Grid.Dirs4[up.Value].Y != -dy)) return null;
                cost += toKind == TileKinds.Ladder && dz == -1 ? CostClimb : CostDrop * -dz;
            }
            return cost;
        }

        /// <summary>
        /// A step onto, along or off a flight of stairs of several tiles (docs/MAPAS.md,
        /// phase 2), `on` the one `from` is on and `onto` the one `to` is on: only
        /// along it, the way it climbs or back; on it from its foot, off it at the top
        /// onto its landing a storey up (and down the same way), off it at the bottom
        /// onto its foot. Never across its banisters, nor diagonally. Each step costs
        /// a tile's walk, the one up to the landing too (no climb on top): a flight of
        /// three, foot to landing, costs as four tiles.
        /// </summary>
        private static int? FlightStep(GameState s, Pos from, Pos to, FlightSpot? on, FlightSpot? onto)
        {
            var f = (on ?? onto)!.Flight;
            var u = Grid.Dirs4[f.Up];
            var dx = to.X - from.X;
            var dy = to.Y - from.Y;
            var along = dx == u.X && dy == u.Y ? 1 : dx == -u.X && dy == -u.Y ? -1 : 0;
            if (along == 0) return null;
            var top = f.Tiles.Count - 1;
            var rise = Grid.HeightAt(s, to) - Grid.HeightAt(s, from);
            var cost = CostOrtho + (Grid.IsWindow(Grid.KindAt(s, to)) ? CostVault : 0);
            if (on != null && onto != null) return from.Z == to.Z && on.Flight.Tiles[0].X == onto.Flight.Tiles[0].X && on.Flight.Tiles[0].Y == onto.Flight.Tiles[0].Y && onto.Step == on.Step + along ? cost : (int?)null;
            if (on != null)
            {
                // Off at the top onto the landing, or at the bottom onto the foot.
                if (along > 0) return on.Step == top && to.Z == f.Z + 1 && rise == 1 ? cost : (int?)null;
                return on.Step == 0 && to.Z == f.Z && rise == 0 ? cost : (int?)null;
            }
            // On from the foot, or down from the landing onto the top.
            if (along > 0) return onto!.Step == 0 && from.Z == f.Z && rise == 0 ? cost : (int?)null;
            return onto!.Step == top && from.Z == f.Z + 1 && rise == -1 ? cost : (int?)null;
        }

        /// <summary>
        /// Every step from `from` onto the tile (dx, dy) away, to each of its levels a
        /// unit can get to, with its cost. On a map without storeys, stepCost's one.
        /// With storeys there are three at most, each checked by stepBetween: the floor
        /// at the same height, the one a storey up (from a ladder or stairs), and the
        /// highest one below (going down, or a drop).
        /// </summary>
        public static List<PathStep> StepsFrom(GameState s, Pos from, int dx, int dy)
        {
            if (s.Levels == null)
            {
                var c = from.Z == 0 ? StepCost(s, from.X, from.Y, dx, dy) : null;
                return c == null ? new List<PathStep>() : new List<PathStep> { new PathStep { To = new Pos { X = from.X + dx, Y = from.Y + dy, Z = 0 }, Cost = c.Value } };
            }
            var out_ = new List<PathStep>();
            var nx = from.X + dx;
            var ny = from.Y + dy;
            if (!Grid.InBounds(s, nx, ny)) return out_;
            void Take(Pos? to)
            {
                var cost = to != null ? StepBetween(s, from, to) : null;
                if (to != null && cost != null) out_.Add(new PathStep { To = to, Cost = cost.Value });
            }
            var h = Grid.HeightAt(s, from);
            Take(Grid.SurfaceAt(s, nx, ny, h));
            if (dx != 0 && dy != 0) return out_;
            if (Grid.KindAt(s, from) == TileKinds.Ladder) Take(Grid.SurfaceAt(s, nx, ny, h + 1));
            for (var k = h - 1; k >= (from.Z > 0 ? 0 : Math.Max(0, h - MaxDrop)); k--)
            {
                var below = Grid.SurfaceAt(s, nx, ny, k);
                if (below != null)
                {
                    Take(below);
                    break;
                }
                if (Grid.SlabAt(s, nx, ny, k) || Grid.ElevAt(s, nx, ny) > k) break;
            }
            return out_;
        }

        /// <summary>
        /// A unit's movement a turn, in path cost (COST_ORTHO a tile): its template's and its perks' (Arturo, 5/11 #14:
        /// movement apart from the actions; 8 tiles a soldier, 5 one of the dead). What a free move (a patrol, a scamper)
        /// covers too.
        /// </summary>
        public static int FullMoves(Unit u)
        {
            // G23.3 El herido: never walks.
            if (u.Lame == true) return 0;
            return (int)Math.Round((Content.Templates[u.Template].Mobility + u.Mods.Mobility) * CostOrtho);
        }

        /// <summary>
        /// G23.3 El herido (Arturo, cuadro 92: «6 casillas»; 6/12, cuadro 249: «2 menos que su movimiento»): what whoever
        /// carries someone walks less than its movement a turn, in path cost (CarryMovesOf).
        /// </summary>
        public const int CarryLess = 2 * CostOrtho;

        /// <summary>
        /// The most `u` walks a turn with someone on its back, in path cost: its movement (FullMoves, its template's, its
        /// perks' and its kit's) less CarryLess. 6 tiles for a soldier of 8, as before cuadro 249.
        /// </summary>
        public static int CarryMovesOf(Unit u) => Math.Max(0, FullMoves(u) - CarryLess);

        /// <summary>CarryMovesOf with the hidden squad's extra (ConcealedBonus) counted in its movement.</summary>
        public static int CarryMovesOf(GameState s, Unit u) => Math.Max(0, FullMoves(s, u) - CarryLess);

        /// <summary>
        /// The movement `u` has left this turn as spent (Unit.moves, or all of it), before what carrying caps (MoveBudget):
        /// what a walk is taken off (Events, MovedEvent), so that what is left after setting the wounded down is still there.
        /// </summary>
        public static int MovesLeft(GameState s, Unit u)
        {
            return u.Moves ?? FullMoves(s, u);
        }

        /// <summary>
        /// `u`'s movement a turn as the rules count it now: FullMoves, and while the squad is hidden what it walks more
        /// (ConcealedBonus). What the squad's moves take and the reach it is shown come from it (MoveBudget, IsRun and
        /// SpendsAll with the state); FullMoves(u) alone is without it, as the dead's always are.
        /// </summary>
        public static int FullMoves(GameState s, Unit u)
        {
            return FullMoves(u) + ConcealedBonus(s, u);
        }

        /// <summary>
        /// What the hidden squad walks more a turn, in path cost (Arturo, 16/11: «Cuando estas oculto que tengas más movimiento
        /// y que cuando dejes de estarlo tengas lo normal»; Content.ConcealedMobility, 3 tiles): while GameState.concealed,
        /// for each of the squad's own that walks (Sneaks). 0 for anyone else, and once the squad is found: then each loses
        /// it from what it has left (Events, concealmentBroken).
        /// </summary>
        public static int ConcealedBonus(GameState s, Unit u)
        {
            return s.Concealed && Sneaks(u) ? Content.ConcealedMobility * CostOrtho : 0;
        }

        /// <summary>One of the squad's own that walks (ConcealedBonus): not a turret, a captive, the objective, nor anyone of the other side.</summary>
        public static bool Sneaks(Unit u)
        {
            return u.Team == Teams.Xcom && Content.Templates[u.Template].Team == Teams.Xcom && !u.Captive && !u.Objective && u.Automaton == null && FullMoves(u) > 0;
        }

        /// <summary>The movement `u` has left this turn, in path cost: Unit.moves, or all of it (null: none spent yet).</summary>
        /// <remarks>Without the hidden squad's extra (ConcealedBonus): for the squad, MoveBudget(s, u).</remarks>
        /// <remarks>G23.3: carrying the wounded (Unit.Carrying), what is left of CarryMovesOf this turn at most (Unit.Hauled).</remarks>
        public static int MoveBudget(Unit u)
        {
            return Carried(u, u.Moves ?? FullMoves(u), u.Carrying != null ? CarryMovesOf(u) : 0);
        }

        /// <summary>MoveBudget with the hidden squad's extra: all of FullMoves(s, u) while none is spent.</summary>
        public static int MoveBudget(GameState s, Unit u)
        {
            return Carried(u, MovesLeft(s, u), u.Carrying != null ? CarryMovesOf(s, u) : 0);
        }

        /// <summary>
        /// G23.3: `left`, or with the wounded on `u`'s back what it may still walk with them this turn (of `most`, its
        /// CarryMovesOf), if less.
        /// </summary>
        private static int Carried(Unit u, int left, int most)
        {
            return u.Carrying != null ? Math.Max(0, Math.Min(left, most - (u.Hauled ?? 0))) : left;
        }

        /// <summary>
        /// Whether a move of `cost` runs: the whole turn's movement at once, one stretch from all of it to less than a tile
        /// left (Arturo, 6/11: «correr solo si usas todos los puntos de movimiento de golpe»; on 5/11 it was past 5 tiles of
        /// the turn). It is heard, and the client draws it at a run. Spending it all in stretches doesn't run, but teaches
        /// Forma física all the same (SpendsAll).
        /// </summary>
        /// <remarks>Without the hidden squad's extra: for the squad, IsRun(s, u, cost).</remarks>
        /// <remarks>G23.3: never with the wounded on its back (Arturo, cuadro 71: «quien carga no corre»).</remarks>
        public static bool IsRun(Unit u, double cost)
        {
            return u.Carrying == null && MoveBudget(u) >= FullMoves(u) && SpendsAll(u, cost);
        }

        /// <summary>IsRun with the hidden squad's extra: hidden, a run is all of its 11 tiles at once.</summary>
        public static bool IsRun(GameState s, Unit u, double cost)
        {
            return u.Carrying == null && MoveBudget(s, u) >= FullMoves(s, u) && SpendsAll(s, u, cost);
        }

        /// <summary>Whether a move of `cost` spends the turn's movement, less than a tile of it left: that teaches Forma física (Arturo, 5/11).</summary>
        /// <remarks>Without the hidden squad's extra: for the squad, SpendsAll(s, u, cost).</remarks>
        public static bool SpendsAll(Unit u, double cost)
        {
            var left = MoveBudget(u);
            return FullMoves(u) > 0 && left >= CostOrtho && left - cost < CostOrtho;
        }

        /// <summary>SpendsAll with the hidden squad's extra.</summary>
        public static bool SpendsAll(GameState s, Unit u, double cost)
        {
            var left = MoveBudget(s, u);
            return FullMoves(s, u) > 0 && left >= CostOrtho && left - cost < CostOrtho;
        }

        /// <summary>
        /// Whether `u` has anything left this turn: an action, or movement for a step (Arturo, 5/11: the movement in
        /// stretches, before and after acting). Less than a tile of it is none, as in SpendsAll: a step over barbed wire
        /// (Content.Traps.Wire, 3) leaves an odd point, and that point kept the soldier in play and the turn open until
        /// «Hecho» (review of 10/11, #14).
        /// </summary>
        public static bool HasTurnLeft(Unit u)
        {
            return u.Ap > 0 || (MoveBudget(u) >= CostOrtho && FullMoves(u) > 0);
        }

        /// <summary>
        /// The cost of walking `path` from `from` (the reach's steps, the wire's and, for the enemies, the fire's): what a
        /// walk takes of the movement (Rules.moveAlong). A step no reach would take counts as a plain one.
        /// </summary>
        public static int CostAlong(GameState s, Unit u, Pos from, IReadOnlyList<Pos> path)
        {
            var slow = s.Slow != null && s.Slow.Count > 0 ? new HashSet<int>(s.Slow) : null;
            var fire = u.Team != Teams.Xcom ? Burning.Nodes(s) : null;
            var total = 0;
            var at = Grid.ToPos(from);
            foreach (var to in path)
            {
                var dx = Math.Sign(to.X - at.X);
                var dy = Math.Sign(to.Y - at.Y);
                var step = StepsFrom(s, at, dx, dy).FirstOrDefault((o) => o.To.X == to.X && o.To.Y == to.Y && o.To.Z == to.Z);
                var ni = Grid.NodeOf(s, to);
                total += (step != null ? step.Cost : dx != 0 && dy != 0 ? CostDiag : CostOrtho)
                    + (slow != null && slow.Contains(ni) ? Content.Traps.Wire : 0) + (fire != null && fire.Contains(ni) ? Content.Flames.Avoid : 0);
                at = to;
            }
            return total;
        }

        /// <summary>
        /// The movement a move may take (MoveBudget). It was a cost budget for one action point, when moving took them; kept
        /// by that name for the AI's walks and the client till they move on (5/11).
        /// </summary>
        public static double CostPerAp(Unit u)
        {
            return MoveBudget(u);
        }

        /// <summary>
        /// The actions a move of `cost` took: none now, moving has its own movement (Arturo, 5/11 #14); it was 1 for a blue
        /// move and 2 for a dash. Kept for the client till it moves on (5/11): 1, one stretch of what it has left.
        /// </summary>
        public static int ApForCost(Unit u, double cost)
        {
            return 1;
        }

        /// <summary>The furthest a move may go now: all the movement left (Arturo, 5/11 #14; it was two actions' worth).</summary>
        public static double MaxMoveCost(Unit u)
        {
            return MoveBudget(u);
        }

        /// <summary>path.ts MinHeap: [priority, value] pairs, the same sift up and down (equal priorities come out in its order).</summary>
        private sealed class MinHeap
        {
            private readonly List<KeyValuePair<int, int>> items = new List<KeyValuePair<int, int>>();

            public int Size => items.Count;

            public void Push(int priority, int value)
            {
                var a = items;
                a.Add(new KeyValuePair<int, int>(priority, value));
                var i = a.Count - 1;
                while (i > 0)
                {
                    var p = (i - 1) >> 1;
                    if (a[p].Key <= a[i].Key) break;
                    var t = a[p];
                    a[p] = a[i];
                    a[i] = t;
                    i = p;
                }
            }

            public KeyValuePair<int, int> Pop()
            {
                var a = items;
                var top = a[0];
                var last = a[a.Count - 1];
                a.RemoveAt(a.Count - 1);
                if (a.Count > 0)
                {
                    a[0] = last;
                    var i = 0;
                    for (;;)
                    {
                        var l = 2 * i + 1;
                        var r = l + 1;
                        var m = i;
                        if (l < a.Count && a[l].Key < a[m].Key) m = l;
                        if (r < a.Count && a[r].Key < a[m].Key) m = r;
                        if (m == i) break;
                        var t = a[m];
                        a[m] = a[i];
                        a[i] = t;
                        i = m;
                    }
                }
                return top;
            }
        }

        /// <summary>
        /// Cuadro 190 (Arturo, 28/11): whether `u` breaks a shut door it walks into (Rules.MoveAlong, DoorBrokenEvent): one of the
        /// dead, but in a siege, whose doors hold as they did (Breakables, Smash). The living open them.
        /// </summary>
        public static bool BreaksDoors(GameState s, Unit u) => s.Mission.Siege == null && Content.Templates[u.Template].Undead;

        /// <summary>
        /// Cuadro 190: what a shut door costs one of the dead on its way, as a turn's walk (it stops there to break it): a way
        /// open round it, up to a turn longer, first. Ai.PlanWalk walks up to it in a turn as if it cost none.
        /// </summary>
        public static int DoorCost(Unit u) => FullMoves(u);

        /// <summary>An alien whose pod is still on patrol: the squad hasn't run into it yet.</summary>
        public static bool OnPatrol(GameState s, Unit u)
        {
            return u.Team == Teams.Alien && !string.IsNullOrEmpty(u.PodId) && s.Pods.Any((p) => p.Id == u.PodId && !p.Active);
        }

        /// <summary>
        /// Dijkstra over the 4 directions of the grid, on every level (docs/FASE6-PLAN.md:
        /// up and down ladders and stairs, off edges): nobody walks a diagonal, the dead
        /// neither (Arturo, 7/11; a melee blow or a bite still reaches the corner tile,
        /// Aim.InMeleeReach). StepCost and StepBetween still give a diagonal its cost
        /// for the maps' own reckonings (Mapgen, Furnishing, StairAccess): those don't
        /// change. Every living unit but the walker blocks its
        /// place, whoever's side (Arturo, 19/10: «los compañeros se bloquean», as in
        /// XCOM): a soldier, one of the dead, a turret, the VIP; not the floor above or
        /// below. A pod on patrol
        /// keeps to doors and open ground (playtest: undiscovered aliens went into a
        /// building through a window): vaulting in is for aliens in the fight, or going
        /// to look where they heard something (14/11). In a
        /// siege the dead don't open doors: they break them down (docs/FASE12.md §4).
        /// `ignore`: units a plan may look past, as if gone (ai.ts breachPlan asks
        /// whether the ground leaves a way, its own crowd about to move); never for a
        /// walk. `avoid`: nodes not to step on at all (BuildPath's way round a fire).
        /// N2 (Arturo, 22/11, cuadro 122): a soldier goes by the stairs to wherever they get it with the movement given, and
        /// jumps off a storey only where nothing else gets there (Reach.Leapt); the dead fall the shortest way, without
        /// thinking; the living never jump (Leaps).
        /// </summary>
        public static Reach ComputeReach(GameState s, Unit u, double maxCost, Pos? from = null, Func<Unit, bool>? ignore = null, HashSet<int>? avoid = null)
        {
            if (u.Team != Teams.Xcom || !Leaps(u) || s.Levels == null) return Walk(s, u, maxCost, from, ignore, avoid, Leaps(u));
            var stairs = Walk(s, u, maxCost, from, ignore, avoid, false);
            var any = Walk(s, u, maxCost, from, ignore, avoid, true);
            if (any.Cost.Count == stairs.Cost.Count) return stairs;
            // In the order the shortest ways found them (as before): by the stairs where they get there, the rest jumping.
            var reach = new Reach { Origin = stairs.Origin, Leapt = new HashSet<int>(), LeapPrev = any.Prev };
            foreach (var e in any.Cost)
            {
                if (stairs.Cost.TryGetValue(e.Key, out var c))
                {
                    reach.Cost.Set(e.Key, c);
                    if (stairs.Prev.TryGetValue(e.Key, out var back)) reach.Prev.Set(e.Key, back);
                    continue;
                }
                reach.Cost.Set(e.Key, e.Value);
                if (any.Prev.TryGetValue(e.Key, out var leap)) reach.Prev.Set(e.Key, leap);
                reach.Leapt.Add(e.Key);
            }
            return reach;
        }

        /// <summary>
        /// Cuadro 122: the places a soldier gets to from the squad's starts (any movement, everyone standing aside, jumping
        /// off storeys and hills) with no way from them back to La Lata, pits left out (MissionState.Pits): a walk out
        /// along every step the rules allow, and one back from La Lata's places along the same steps turned round. Empty
        /// without La Lata.
        /// </summary>
        public static HashSet<int> NoWayOut(GameState s)
        {
            var (reached, home) = WaysOut(s);
            // La Lata out of everyone's reach: not the whole map a pit (Producto's review of 23/11); Cut says so, and a run's
            // fight is never launched so (RunFights.Launch).
            if (home.Count == 0) return new HashSet<int>();
            reached.ExceptWith(home);
            return reached;
        }

        /// <summary>
        /// Cuadro 122: the squad's soldiers with no way from where they stand to La Lata (none: all of them; pits left out), by
        /// id. A run's fight with one of them may be abandoned (Rules.AbandonAllowed).
        /// </summary>
        public static List<string> Cut(GameState s)
        {
            var (_, home) = WaysOut(s);
            return s.Units.Where((u) => u.Team == Teams.Xcom && u.Alive && !u.Evacuated && u.Aboard != true && !string.IsNullOrEmpty(u.CampaignId) && !home.Contains(Grid.NodeOf(s, u.Pos))).Select((u) => u.Id).ToList();
        }

        /// <summary>NoWayOut's walks: out from the squad, and back from La Lata's places along the same steps turned round.</summary>
        private static (HashSet<int> Reached, HashSet<int> Home) WaysOut(GameState s)
        {
            var pits = new HashSet<int>(s.Mission.Pits ?? new List<int>());
            var reached = new HashSet<int>();
            var back = new Dictionary<int, List<int>>();
            var queue = new Queue<int>();
            if (s.Mission.EvacZone.Count == 0) return (reached, new HashSet<int>());
            foreach (var u in s.Units.Where((o) => o.Team == Teams.Xcom && o.Alive && !o.Evacuated))
            {
                var n = Grid.NodeOf(s, u.Pos);
                if (reached.Add(n)) queue.Enqueue(n);
            }
            while (queue.Count > 0)
            {
                var n = queue.Dequeue();
                var p = Grid.PosOf(s, n);
                foreach (var d in Grid.Dirs4)
                    foreach (var step in StepsFrom(s, p, d.X, d.Y))
                    {
                        var m = Grid.NodeOf(s, step.To);
                        if (pits.Contains(m)) continue;
                        if (!back.TryGetValue(m, out var from)) back[m] = from = new List<int>();
                        from.Add(n);
                        if (reached.Add(m)) queue.Enqueue(m);
                    }
            }
            var home = new HashSet<int>();
            foreach (var z in s.Mission.EvacZone)
            {
                var n = Grid.NodeOf(s, new Pos { X = (int)z.X, Y = (int)z.Y, Z = 0 });
                if (reached.Contains(n) && home.Add(n)) queue.Enqueue(n);
            }
            while (queue.Count > 0)
            {
                var n = queue.Dequeue();
                if (!back.TryGetValue(n, out var from)) continue;
                foreach (var m in from) if (home.Add(m)) queue.Enqueue(m);
            }
            return (reached, home);
        }

        /// <summary>ComputeReach's Dijkstra; `falls`: whether it may jump down off a storey (N2).</summary>
        private static Reach Walk(GameState s, Unit u, double maxCost, Pos? from, Func<Unit, bool>? ignore, HashSet<int>? avoid, bool falls)
        {
            var origin = from ?? u.Pos;
            // On patrol, not through windows; going to look where it heard something, yes: something is in there (Arturo's
            // notes of 14/11, a shot inside a house and the dead outside never came in).
            var windows = !OnPatrol(s, u) || u.Heard != null;
            // A shut door: a wall to the dead in a siege, and to the dead on patrol (cuadro 190: they don't go through, as they
            // don't climb in by a window); the rest of the dead break it, at a turn's cost (DoorCost).
            var undead = Content.Templates[u.Template].Undead;
            var shut = undead && (s.Mission.Siege != null || !windows);
            var breaks = !shut && BreaksDoors(s, u) ? DoorCost(u) : 0;
            // Barbed wire (docs/FASE12.md §11.4): costlier to cross, for everyone.
            var slow = s.Slow != null && s.Slow.Count > 0 ? new HashSet<int>(s.Slow) : null;
            // Fire (Arturo, 1/11): the enemies go round it if they can, through it if not (Content.Flames.Avoid).
            var fire = u.Team != Teams.Xcom ? Burning.Nodes(s) : null;
            // A locked door (G23.1): a wall to everyone till the key opens it. A pit (cuadro 122): nobody goes in.
            var locked = s.Mission.Locked;
            var pits = s.Mission.Pits != null && s.Mission.Pits.Count > 0 ? new HashSet<int>(s.Mission.Pits) : null;
            var taken = new HashSet<int>();
            foreach (var o in s.Units)
            {
                if (o.Alive && o != u && !(ignore?.Invoke(o) ?? false)) taken.Add(Grid.NodeOf(s, o.Pos));
            }
            var start = Grid.NodeOf(s, origin);
            var cost = new JsMap<int, int>();
            cost.Set(start, 0);
            var prev = new JsMap<int, int>();
            var heap = new MinHeap();
            heap.Push(0, start);

            while (heap.Size > 0)
            {
                var popped = heap.Pop();
                var c = popped.Key;
                var i = popped.Value;
                if (cost.TryGetValue(i, out var known) && c > known) continue;
                var p = Grid.PosOf(s, i);
                foreach (var d in Grid.Dirs4)
                {
                    foreach (var step in StepsFrom(s, p, d.X, d.Y))
                    {
                        var to = step.To;
                        // N2: the living never jump down off a storey; a soldier, only where the stairs don't get it.
                        if (!falls && FallOf(s, p, to) > 0) continue;
                        var ni = Grid.NodeOf(s, to);
                        if (taken.Contains(ni) || (avoid != null && avoid.Contains(ni)) || (!windows && Grid.IsWindow(Grid.KindAt(s, to))) || (shut && Grid.KindAt(s, to) == TileKinds.Door) || (locked != null && locked.Contains(ni)) || (pits != null && pits.Contains(ni))) continue;
                        var nc = c + step.Cost + (slow != null && slow.Contains(ni) ? Content.Traps.Wire : 0) + (fire != null && fire.Contains(ni) ? Content.Flames.Avoid : 0)
                            + (breaks > 0 && Grid.KindAt(s, to) == TileKinds.Door ? breaks : 0);
                        if (nc > maxCost) continue;
                        if (!cost.TryGetValue(ni, out var old) || nc < old)
                        {
                            cost.Set(ni, nc);
                            prev.Set(ni, i);
                            heap.Push(nc, ni);
                        }
                    }
                }
            }
            return new Reach { Origin = origin, Cost = cost, Prev = prev };
        }

        private static bool Occupied(GameState s, int i, Unit ignore)
        {
            var p = Grid.PosOf(s, i);
            return s.Units.Any((o) => o != ignore && o.Alive && o.Pos.X == p.X && o.Pos.Y == p.Y && o.Pos.Z == p.Z);
        }

        /// <summary>Tiles the unit may end its move on (excludes origin, occupied tiles, window frames and flights of stairs: flights.ts canStopAt).</summary>
        public static List<Destination> Destinations(GameState s, Unit u, Reach reach)
        {
            var out_ = new List<Destination>();
            var start = Grid.NodeOf(s, reach.Origin);
            foreach (var e in reach.Cost)
            {
                var i = e.Key;
                var p = Grid.PosOf(s, i);
                if (i == start || Occupied(s, i, u) || !Flights.CanStopAt(s, p)) continue;
                out_.Add(new Destination { Pos = p, Cost = e.Value });
            }
            return out_;
        }

        /// <summary>
        /// Path from the reach origin to `to` (origin excluded), or null if unreachable / occupied. A soldier's goes round
        /// ground on fire when a way round costs no more actions than the shortest (RoundFire); the reach doesn't change.
        /// </summary>
        public static List<Pos>? BuildPath(GameState s, Unit u, Reach reach, Pos to)
        {
            if (!Grid.InBounds(s, to.X, to.Y)) return null;
            var end = Grid.NodeOf(s, Grid.ToPos(to));
            var start = Grid.NodeOf(s, reach.Origin);
            if (end == start || !reach.Cost.Has(end) || Occupied(s, end, u) || !Flights.CanStopAt(s, Grid.PosOf(s, end))) return null;
            var path = Trace(s, reach, start, end);
            return (u.Team == Teams.Xcom ? RoundFire(s, u, reach, start, end, path) : null) ?? path;
        }

        /// <summary>The way back from `end` to `start` along a reach's steps, `start` left out (a place reached only jumping, the jump's way all along).</summary>
        private static List<Pos> Trace(GameState s, Reach reach, int start, int end)
        {
            var path = new List<Pos>();
            var prev = reach.Leapt != null && reach.Leapt.Contains(end) ? reach.LeapPrev! : reach.Prev;
            int? i = end;
            while (i != null && i != start)
            {
                path.Add(Grid.PosOf(s, i.Value));
                i = prev.TryGetValue(i.Value, out var back) ? back : (int?)null;
            }
            path.Reverse();
            return path;
        }

        /// <summary>
        /// A soldier's way round ground on fire (Arturo, 1/11: «que lo rodee»): when the shortest `path` steps on a burning
        /// tile before its end, the cheapest way that steps on none, if the movement left covers it. Null to keep the shortest. The same for the preview and the order (both BuildPath).
        /// </summary>
        private static List<Pos>? RoundFire(GameState s, Unit u, Reach reach, int start, int end, List<Pos> path)
        {
            var fire = Burning.Nodes(s);
            if (fire == null || !path.Take(path.Count - 1).Any((p) => fire.Contains(Grid.NodeOf(s, p)))) return null;
            // The tile it was asked to go to stays allowed: whoever ends on a fire chose it.
            fire.Remove(end);
            var budget = MoveBudget(s, u);
            var round = ComputeReach(s, u, budget, reach.Origin, null, fire);
            if (!round.Cost.Has(end)) return null;
            var way = Trace(s, round, start, end);
            // Not by a jump the way shown didn't take (Producto's review of 23/11: what is walked is what was shown, and its
            // warning): through the fire then.
            return FallAlong(s, reach.Origin, way) > FallAlong(s, reach.Origin, path) ? null : way;
        }
    }
}
