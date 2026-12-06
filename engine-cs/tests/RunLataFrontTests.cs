using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using Xunit.Abstractions;
using static Bastion.Engine.Tests.RunsHelpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// Cuadro 249 (Arturo, 6/12: «Tenemos que aparecer delante del coche no detrás»): with La Lata come in with the squad
    /// (N19), which side of it the squad starts on (EvacBus.Heading, its nose: it backs in nose out, LaLata.Arrive). Measured on
    /// every place, 8 seeds each, a run's first vehicle; BASTION_LATA=1 (numbers for Producto, not a rule yet).
    /// </summary>
    public class RunLataFrontTests
    {
        private readonly ITestOutputHelper output;

        public RunLataFrontTests(ITestOutputHelper output)
        {
            this.output = output;
        }

        /// <summary>Where the squad starts from La Lata: «delante» past its nose, «detrás» past its back, «lado» beside it; null without its place.</summary>
        public static string? SideOf(GameState s)
        {
            var bus = s.Mission.EvacBus;
            if (bus == null || bus.Tiles.Count == 0) return null;
            var d = Grid.Dirs4[((bus.Heading % 4) + 4) % 4];
            double Along(double x, double y) => x * d.X + y * d.Y;
            var lo = bus.Tiles.Min((t) => Along(t.X, t.Y));
            var hi = bus.Tiles.Max((t) => Along(t.X, t.Y));
            var squad = Squad(s);
            var at = squad.Average((u) => Along(u.Pos.X, u.Pos.Y));
            return at > hi ? "delante" : at < lo ? "detrás" : "lado";
        }

        private static List<Unit> Squad(GameState s) => s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Alive).ToList();

        /// <summary>
        /// Cuadro 250: every one of the squad ahead of La Lata's nose and none past it towards the map's nearest edge (between
        /// it and the edge): «bien»; else «delante, hacia el borde», «detrás» or «lado» (SideOf, its middle).
        /// </summary>
        public static string? WhereOf(GameState s)
        {
            var bus = s.Mission.EvacBus;
            if (bus == null || bus.Tiles.Count == 0) return null;
            var d = Grid.Dirs4[((bus.Heading % 4) + 4) % 4];
            var nose = bus.Tiles.Max((t) => t.X * d.X + t.Y * d.Y);
            double cx = bus.Tiles.Average((t) => t.X), cy = bus.Tiles.Average((t) => t.Y);
            var gaps = new[] { cy, s.Width - 1 - cx, s.Height - 1 - cy, cx };
            var e = Grid.Dirs4[Array.IndexOf(gaps, gaps.Min())];
            var reach = bus.Tiles.Max((t) => t.X * e.X + t.Y * e.Y);
            var squad = Squad(s);
            // Cuadro 253: where it leaves ahead, nobody in its way out.
            var forward = !LaneClear(s, -1) && LaneClear(s, 1);
            var o = (X: -d.Y, Y: d.X);
            int left = bus.Tiles.Min((t) => t.X * o.X + t.Y * o.Y), right = bus.Tiles.Max((t) => t.X * o.X + t.Y * o.Y);
            bool InLane(Unit u) => forward && u.Pos.X * o.X + u.Pos.Y * o.Y >= left && u.Pos.X * o.X + u.Pos.Y * o.Y <= right;
            if (squad.Any(InLane)) return "en el carril";
            if (squad.All((u) => u.Pos.X * d.X + u.Pos.Y * d.Y > nose && u.Pos.X * e.X + u.Pos.Y * e.Y <= reach)) return "bien";
            var side = SideOf(s);
            return side == "delante" ? "delante, hacia el borde" : side;
        }

        /// <summary>The nearest of the dead to any of the squad at the start, in tiles (the larger of the two ways).</summary>
        public static int NearestDead(GameState s)
        {
            var dead = s.Units.Where((u) => u.Alive && u.Team == Teams.Alien).ToList();
            if (dead.Count == 0) return -1;
            return Squad(s).Min((u) => dead.Min((z) => Math.Max(Math.Abs(z.Pos.X - u.Pos.X), Math.Abs(z.Pos.Y - u.Pos.Y))));
        }

        public static readonly IReadOnlyList<(string Site, int[] Seeds)> Places_ = RunNearEvacTests.Sites.Concat(new[]
        {
            (Places.Hospital, new[] { 501, 502, 503, 504, 505, 506, 507, 508 }),
            (Places.Offices, new[] { 601, 602, 603, 604, 605, 606, 607, 608 }),
            (Places.Shed, new[] { 701, 702, 703, 704, 705, 706, 707, 708 }),
            (Places.Police, new[] { 801, 802, 803, 804, 805, 806, 807, 808 }),
            (Places.Plaza, new[] { 901, 902, 903, 904, 905, 906, 907, 908 }),
            (Places.Camping, new[] { 1001, 1002, 1003, 1004, 1005, 1006, 1007, 1008 }),
        }).ToList();

        [Fact(DisplayName = "0.14.29: no mark on La Lata's place nor on its way out; a Saqueadores' camp whole, its guards on its chairs")]
        public void NoMarkOnItsWayOut()
        {
            // The camping 1002 of Pruebas' pass of the 0.14.28 (a folding chair on its way out ahead), and a Saqueadores' there
            // that had a chair and a clothesline on its.
            foreach (var (kind, site, seed) in new[] { (NodeKinds.Normal, Places.Camping, 1002), (NodeKinds.Raiders, Places.Camping, 30) })
            {
                var (_, s) = LaunchAt(kind, kind == NodeKinds.Raiders ? seed : 1, node: (n) =>
                {
                    n.Site = site;
                    n.Seed = seed;
                    if (kind == NodeKinds.Raiders)
                    {
                        n.Modifier = null;
                        n.Difficulty = 2;
                    }
                });
                Assert.Equal(1, ExitOf(s));
                var m = MarksInTheWay(s);
                Assert.True(m.Place == 0 && m.Exit == 0, $"{kind} {site} {seed}: {string.Join(", ", m.Kinds)}");
                if (kind != NodeKinds.Raiders) continue;
                var chairs = s.Interiors!.SelectMany((x) => x.Dressing).Where((d) => d.Kind == CampDetailKinds.CampChair).Select((d) => d.Y * s.Width + d.X).ToHashSet();
                var fire = s.Units.Where((u) => u.Guard == GuardPosts.Fire).ToList();
                Assert.NotEmpty(fire);
                Assert.All(fire, (u) => Assert.Contains(u.Pos.Y * s.Width + u.Pos.X, chairs));
            }
        }

        [Fact(DisplayName = "cuadro 250: La Lata come in with the squad stands nose in, the squad ahead of it, none between it and the edge")]
        public void TheSquadAheadOfLaLata()
        {
            foreach (var (site, seed) in new[] { (Places.Town, 0), (Places.Hospital, 501), (Places.Camping, 1001) })
            {
                var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
                {
                    n.Site = site;
                    n.Seed = seed;
                });
                Assert.Equal("bien", WhereOf(s));
                // Its nose to the side with more map.
                var bus = s.Mission.EvacBus!;
                var d = Grid.Dirs4[bus.Heading];
                double cx = bus.Tiles.Average((t) => t.X), cy = bus.Tiles.Average((t) => t.Y);
                double Room(int sign) => d.X * sign > 0 ? s.Width - 1 - cx : d.X * sign < 0 ? cx : d.Y * sign > 0 ? s.Height - 1 - cy : cy;
                Assert.True(Room(1) >= Room(-1), $"{site} {seed}");
            }
        }

        [Fact]
        public void Walks()
        {
            if (Environment.GetEnvironmentVariable("BASTION_LATA") != "1") return;
            foreach (var (site, seeds) in Places_)
            {
                var walks = new List<int>();
                foreach (var seed in seeds.Concat(new[] { 101, 202, 303, 404, 505 }))
                {
                    var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
                    {
                        n.Site = site;
                        n.Seed = seed;
                    });
                    walks.Add(RunNearEvacTests.Walk(s));
                    if (RunNearEvacTests.Walk(s) > 12)
                    {
                        var bus = s.Mission.EvacBus!;
                        output.WriteLine($"  {site} {seed}: andar {RunNearEvacTests.Walk(s)}; morro ({Grid.Dirs4[bus.Heading].X},{Grid.Dirs4[bus.Heading].Y}) La Lata {string.Join(" ", bus.Tiles.Select((t) => $"{t.X},{t.Y}"))}; zona {string.Join(" ", s.Mission.EvacZone.Select((t) => $"{t.X},{t.Y}"))}; escuadra {string.Join(" ", Squad(s).Select((u) => $"{u.Pos.X},{u.Pos.Y}"))}");
                    }
                }
                output.WriteLine($"{site}: andar {string.Join(", ", walks)}");
            }
        }

        /// <summary>
        /// Whether La Lata's line is clear to the map's edge on the side `sign` (+1 its nose's, −1 behind it): every tile from
        /// its place on, by each of its tiles, stood on at the ground and in no building (Arte's MapBuilder.BusWayOut).
        /// </summary>
        public static bool LaneClear(GameState s, int sign)
        {
            var bay = s.Mission.EvacBus!;
            var d = Grid.Dirs4[((bay.Heading % 4) + 4) % 4];
            var own = new HashSet<int>(bay.Tiles.Select((t) => t.Y * s.Width + t.X));
            foreach (var t in bay.Tiles)
            {
                for (int x = t.X + d.X * sign, y = t.Y + d.Y * sign; x >= 0 && y >= 0 && x < s.Width && y < s.Height; x += d.X * sign, y += d.Y * sign)
                {
                    var i = y * s.Width + x;
                    if (own.Contains(i)) continue;
                    if (!Grid.CanStandOn(s.Tiles[i]) || (s.Storeys != null && i < s.Storeys.Count && s.Storeys[i] > 0)) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// The bus's (8 seats): how far its zone is from its nearer door at most, in tiles (RunFights.DoorPointsOf's, on the
        /// side the zone is on).
        /// </summary>
        public static double ZoneToDoor(GameState s)
        {
            var bay = s.Mission.EvacBus!;
            var d = Grid.Dirs4[((bay.Heading % 4) + 4) % 4];
            var o = (X: -d.Y, Y: d.X);
            double cx = bay.Tiles.Average((t) => t.X), cy = bay.Tiles.Average((t) => t.Y);
            var lean = s.Mission.EvacZone.Average((t) => (t.X - cx) * o.X + (t.Y - cy) * o.Y);
            var side = lean < 0 ? -1 : 1;
            var doors = new[] { (2.96, 0.86), (-0.38, 0.86) }.Select((p) => (X: cx + d.X * p.Item1 + o.X * p.Item2 * side, Y: cy + d.Y * p.Item1 + o.Y * p.Item2 * side)).ToList();
            return s.Mission.EvacZone.Max((z) => doors.Min((q) => Js.Hypot(z.X - q.X, z.Y - q.Y)));
        }

        /// <summary>What stands in La Lata's line behind it (LaneClear −1): «edificio», its decor's kind, or the tile's.</summary>
        public static List<string> InLane(GameState s, int sign)
        {
            var bay = s.Mission.EvacBus!;
            var d = Grid.Dirs4[((bay.Heading % 4) + 4) % 4];
            var own = new HashSet<int>(bay.Tiles.Select((t) => t.Y * s.Width + t.X));
            var seen = new HashSet<int>();
            var out_ = new List<string>();
            foreach (var t in bay.Tiles)
            {
                for (int x = t.X + d.X * sign, y = t.Y + d.Y * sign; x >= 0 && y >= 0 && x < s.Width && y < s.Height; x += d.X * sign, y += d.Y * sign)
                {
                    var i = y * s.Width + x;
                    if (own.Contains(i) || !seen.Add(i)) continue;
                    if (s.Storeys != null && i < s.Storeys.Count && s.Storeys[i] > 0) out_.Add("edificio");
                    else if (!Grid.CanStandOn(s.Tiles[i])) out_.Add(Decor.KindOf(s.Decor, s.Width, i) ?? s.Tiles[i]);
                }
            }
            return out_;
        }

        [Fact]
        public void WhatIsInTheLane()
        {
            if (Environment.GetEnvironmentVariable("BASTION_LATA") != "1") return;
            var all = new Dictionary<string, int>();
            foreach (var (site, seeds) in Places_)
            {
                foreach (var seed in seeds)
                {
                    var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
                    {
                        n.Site = site;
                        n.Seed = seed;
                    });
                    if (LaneClear(s, -1)) continue;
                    var what = InLane(s, -1);
                    var bay = s.Mission.EvacBus!;
                    var d = Grid.Dirs4[bay.Heading];
                    double cx = bay.Tiles.Average((t) => t.X), cy = bay.Tiles.Average((t) => t.Y);
                    var room = d.X < 0 ? s.Width - 1 - cx : d.X > 0 ? cx : d.Y < 0 ? s.Height - 1 - cy : cy;
                    output.WriteLine($"{site} {seed}: delante {(LaneClear(s, 1) ? "libre" : "no")}; detrás, {room:0} casillas al borde: " + string.Join(", ", what.GroupBy((x) => x).Select((g) => $"{g.Key} {g.Count()}")));
                    foreach (var g in what.GroupBy((x) => x)) all[g.Key] = (all.TryGetValue(g.Key, out var n) ? n : 0) + 1;
                }
            }
            output.WriteLine("en cuántos casos: " + string.Join(", ", all.OrderByDescending((x) => x.Value).Select((x) => $"{x.Key} {x.Value}")));
        }

        [Fact]
        public void LanesAndDoors()
        {
            if (Environment.GetEnvironmentVariable("BASTION_LATA") != "1") return;
            int ahead = 0, behind = 0, neither = 0, total = 0;
            var ways = new Dictionary<string, int> { ["morro dentro, sale marcha atrás"] = 0, ["sale de frente por un hueco"] = 0, ["sin hueco"] = 0 };
            foreach (var (site, seeds) in Places_)
            {
                var notes = new List<string>();
                foreach (var seed in seeds)
                {
                    var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
                    {
                        n.Site = site;
                        n.Seed = seed;
                    });
                    total++;
                    bool a = LaneClear(s, 1), b = LaneClear(s, -1);
                    if (a) ahead++;
                    if (b) behind++;
                    if (!a && !b) neither++;
                    notes.Add($"{seed}:{(a ? "d" : "-")}{(b ? "a" : "-")}");
                    ways[b ? "morro dentro, sale marcha atrás" : a ? "sale de frente por un hueco" : "sin hueco"]++;
                }
                // The bus, 8 seats (RunLataArrivalTests.LaLatasHoleClear's).
                var far = new List<string>();
                foreach (var seed in seeds)
                {
                    var (_, s) = LaunchAt(NodeKinds.Normal, 1, (c) =>
                    {
                        c.Upgrades![UpgradeIds.Squad] = 3;
                        c.Squad = Runs.DefaultSquad(c, c.Players);
                    }, (n) =>
                    {
                        n.Site = site;
                        n.Seed = seed;
                    });
                    far.Add($"{ZoneToDoor(s):0.0}");
                }
                output.WriteLine($"{site}: carril (d delante libre, a atrás libre) {string.Join(" ", notes)}; autobús, zona a la puerta como mucho {string.Join(" ", far)}");
            }
            output.WriteLine($"carril libre delante {ahead}, detrás {behind}, ninguno {neither}, de {total}; " + string.Join(", ", ways.Select((x) => $"{x.Key} {x.Value}")));
        }

        [Fact]
        public void Geometry()
        {
            if (Environment.GetEnvironmentVariable("BASTION_LATA") != "1") return;
            foreach (var (site, seeds) in Places_)
            {
                foreach (var seed in seeds.Take(3))
                {
                    var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
                    {
                        n.Site = site;
                        n.Seed = seed;
                    });
                    var bus = s.Mission.EvacBus;
                    if (bus == null || bus.Tiles.Count == 0) continue;
                    var d = Grid.Dirs4[((bus.Heading % 4) + 4) % 4];
                    var squad = s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Alive).ToList();
                    double sx = squad.Average((u) => u.Pos.X), sy = squad.Average((u) => u.Pos.Y);
                    double bx = bus.Tiles.Average((t) => t.X), by = bus.Tiles.Average((t) => t.Y);
                    // Tiles from the bus's middle to the map's edge ahead of it and behind it.
                    double Ahead(int sign) => d.X * sign > 0 ? s.Width - 1 - bx : d.X * sign < 0 ? bx : d.Y * sign > 0 ? s.Height - 1 - by : by;
                    output.WriteLine($"{site} {seed}: mapa {s.Width}x{s.Height} vehículo {s.Vehicle} largo {bus.Tiles.Count} morro ({d.X},{d.Y}) La Lata ({bx:0.#},{by:0.#}) escuadra ({sx:0.#},{sy:0.#}) {SideOf(s)}; borde delante {Ahead(1):0} detrás {Ahead(-1):0}");
                }
            }
        }

        /// <summary>La Lata's line to the edge on the side `sign` (+1 its nose's, −1 behind it), by each of its tiles (LaneClear's).</summary>
        public static List<Vec2> LaneTiles(GameState s, int sign)
        {
            var bay = s.Mission.EvacBus!;
            var d = Grid.Dirs4[((bay.Heading % 4) + 4) % 4];
            var own = new HashSet<int>(bay.Tiles.Select((t) => t.Y * s.Width + t.X));
            var seen = new HashSet<int>();
            var out_ = new List<Vec2>();
            foreach (var t in bay.Tiles)
            {
                for (int x = t.X + d.X * sign, y = t.Y + d.Y * sign; x >= 0 && y >= 0 && x < s.Width && y < s.Height; x += d.X * sign, y += d.Y * sign)
                {
                    var i = y * s.Width + x;
                    if (own.Contains(i) || !seen.Add(i)) continue;
                    out_.Add(new Vec2 { X = x, Y = y });
                }
            }
            return out_;
        }

        /// <summary>The way La Lata leaves by (1 ahead, −1 backing out, 0 none: LaneClear), backing out where both are clear.</summary>
        public static int ExitOf(GameState s) => LaneClear(s, -1) ? -1 : LaneClear(s, 1) ? 1 : 0;

        /// <summary>Every mark on the ground (InteriorSite.Dressing, a house's and a medical centre's): its kind and the tiles it covers.</summary>
        public static List<(string Kind, List<int> Tiles, InteriorSite? Site, InteriorDetail? Detail)> MarksOf(GameState s)
        {
            var out_ = new List<(string Kind, List<int> Tiles, InteriorSite? Site, InteriorDetail? Detail)>();
            foreach (var site in s.Interiors ?? new List<InteriorSite>())
            {
                foreach (var d in site.Dressing.Where((d) => d.Z == 0))
                {
                    var tiles = new List<int>();
                    if (d.Block != null)
                    {
                        for (var y = d.Block.Y; y < d.Block.Y + d.Block.H; y++) for (var x = d.Block.X; x < d.Block.X + d.Block.W; x++) tiles.Add(y * s.Width + x);
                    }
                    var across = Grid.Dirs4[(d.Facing + 1) % 4];
                    for (var k = 0; k < (d.Length ?? 1); k++) tiles.Add((d.Y + k * Math.Abs(across.Y)) * s.Width + d.X + k * Math.Abs(across.X));
                    out_.Add((d.Kind, tiles.Distinct().ToList(), site, d));
                }
            }
            foreach (var d in (s.Medical ?? new List<MedicalSite>()).SelectMany((m) => m.Dressing ?? new List<MedicalDetail>()).Concat((s.Homes ?? new List<HomeSite>()).SelectMany((h) => h.Dressing ?? new List<MedicalDetail>())).Where((d) => d.Z == 0))
                out_.Add((d.Kind, new List<int> { d.Y * s.Width + d.X }, null, null));
            return out_;
        }

        /// <summary>
        /// 0.14.29 (Producto, 6/12: chairs in La Lata's way out, camping 1002): the marks on its place, on the way it leaves by
        /// (ExitOf), on its other line, and beside its place or its way out (8 round). Per stop: the counts and the kinds.
        /// </summary>
        public static (int Place, int Exit, int Other, int Beside, List<string> Kinds, bool RaidersHit) MarksInTheWay(GameState s)
        {
            var bay = s.Mission.EvacBus!;
            var place = new HashSet<int>(bay.Tiles.Select((t) => t.Y * s.Width + t.X));
            var exit = ExitOf(s);
            var exitTiles = new HashSet<int>(exit == 0 ? new List<int>() : LaneTiles(s, exit).Select((p) => p.Y * s.Width + p.X));
            var otherTiles = new HashSet<int>(LaneTiles(s, exit == 0 ? 1 : -exit).Concat(exit == 0 ? LaneTiles(s, -1) : new List<Vec2>()).Select((p) => p.Y * s.Width + p.X));
            var way = new HashSet<int>(place.Concat(exitTiles));
            var beside = new HashSet<int>();
            foreach (var i in way)
            {
                foreach (var d in Grid.Dirs8)
                {
                    int x = i % s.Width + d.X, y = i / s.Width + d.Y;
                    if (x >= 0 && y >= 0 && x < s.Width && y < s.Height && !way.Contains(y * s.Width + x)) beside.Add(y * s.Width + x);
                }
            }
            int p = 0, e = 0, o = 0, b = 0;
            var kinds = new List<string>();
            var raiders = false;
            foreach (var m in MarksOf(s))
            {
                var room = m.Site?.Rooms.FirstOrDefault((r) => r.Use == CampUses.Raiders);
                bool InRaiders() => room != null && m.Detail != null && m.Detail.X >= room.X && m.Detail.Y >= room.Y && m.Detail.X < room.X + room.W && m.Detail.Y < room.Y + room.H;
                if (m.Tiles.Any(place.Contains))
                {
                    p++;
                    kinds.Add("hueco: " + m.Kind + (InRaiders() ? " (Saqueadores)" : ""));
                }
                else if (m.Tiles.Any(exitTiles.Contains))
                {
                    e++;
                    kinds.Add("carril: " + m.Kind + (InRaiders() ? " (Saqueadores)" : ""));
                }
                else if (m.Tiles.Any(beside.Contains))
                {
                    b++;
                    kinds.Add("pegada: " + m.Kind + (InRaiders() ? " (Saqueadores)" : ""));
                }
                if (m.Tiles.Any(otherTiles.Contains))
                {
                    o++;
                    if (InRaiders()) kinds.Add("otra línea: " + m.Kind + " (Saqueadores)");
                }
                if ((m.Tiles.Any(way.Contains) || m.Tiles.Any(otherTiles.Contains)) && InRaiders()) raiders = true;
            }
            return (p, e, o, b, kinds, raiders);
        }

        [Fact]
        public void MarksOnTheWayOut()
        {
            if (Environment.GetEnvironmentVariable("BASTION_LATA") != "1") return;
            // The run's first vehicle; the bus (8 seats), the longest, as LanesAndDoors.
            Action<CampaignState>? bus = (c) =>
            {
                c.Upgrades![UpgradeIds.Squad] = 3;
                c.Squad = Runs.DefaultSquad(c, c.Players);
            };
            foreach (var (label, kind, places, before) in new[]
            {
                ("normales", NodeKinds.Normal, Places_, (Action<CampaignState>?)null),
                ("normales, autobús", NodeKinds.Normal, Places_, bus),
                ("Saqueadores", NodeKinds.Raiders, (IReadOnlyList<(string Site, int[] Seeds)>)RunMap.RaidersSites.Select((x) => (x, Enumerable.Range(1, 32).ToArray())).ToList(), null),
            })
            {
                int stops = 0, inPlace = 0, inExit = 0, inOther = 0, beside = 0, raidersHit = 0, chairsShort = 0, fenceOpen = 0, campMarks = 0, fireGuards = 0, all = 0;
                var kinds = new Dictionary<string, int>();
                foreach (var (site, seeds) in places)
                {
                    var notes = new List<string>();
                    foreach (var seed in seeds)
                    {
                        var (_, s) = LaunchAt(kind, kind == NodeKinds.Raiders ? seed : 1, before, (n) =>
                        {
                            n.Site = site;
                            n.Seed = seed;
                            if (kind == NodeKinds.Raiders)
                            {
                                n.Modifier = null;
                                n.Difficulty = 2;
                            }
                        });
                        if (s.Mission.EvacBus == null || s.Mission.EvacBus.Tiles.Count == 0) continue;
                        stops++;
                        all += MarksOf(s).Count;
                        var m = MarksInTheWay(s);
                        if (m.Place > 0) inPlace++;
                        if (m.Exit > 0) inExit++;
                        if (m.Other > 0) inOther++;
                        if (m.Beside > 0) beside++;
                        if (m.RaidersHit) raidersHit++;
                        foreach (var k in m.Kinds) kinds[k] = (kinds.TryGetValue(k, out var n) ? n : 0) + 1;
                        if (m.Place + m.Exit + m.Beside > 0) notes.Add($"{seed} ({string.Join(", ", m.Kinds)}; sale {(ExitOf(s) < 0 ? "marcha atrás" : ExitOf(s) > 0 ? "de frente" : "sin hueco")})");
                        if (kind == NodeKinds.Raiders && s.Mission.Raiders != null)
                        {
                            // Each one by the fire on a chair of the camp's.
                            var chairs = (s.Interiors ?? new List<InteriorSite>()).SelectMany((x) => x.Dressing).Where((d) => d.Kind == CampDetailKinds.CampChair).Select((d) => d.Y * s.Width + d.X).ToHashSet();
                            if (s.Units.Any((u) => u.Guard == GuardPosts.Fire && !chairs.Contains(u.Pos.Y * s.Width + u.Pos.X))) chairsShort++;
                            // Its fence as it was drawn: no piece of it on open ground, and how many marks it has.
                            var camp = s.Mission.Raiders;
                            var own = (s.Interiors ?? new List<InteriorSite>()).SelectMany((x) => x.Dressing).Where((d) => d.Z == 0 && d.X >= camp.X && d.Y >= camp.Y && d.X < camp.X + camp.W && d.Y < camp.Y + camp.H).ToList();
                            if (own.Any((d) => (d.Kind == CampDetailKinds.Barricade || d.Kind == CampDetailKinds.BarricadeCorner) && Grid.CanStandOn(s.Tiles[d.Y * s.Width + d.X]))) fenceOpen++;
                            campMarks += own.Count;
                            fireGuards += s.Units.Count((u) => u.Guard == GuardPosts.Fire);
                        }
                    }
                    if (notes.Count > 0) output.WriteLine($"  {label} {site}: " + string.Join("; ", notes));
                }
                output.WriteLine($"{label}: {stops} paradas, {all} marcas en el suelo; con alguna marca en el hueco {inPlace}, en el carril por el que sale {inExit}, en su otra línea {inOther}, pegada al hueco o al carril {beside}; del campamento de Saqueadores en el camino {raidersHit}; centinelas del fuego sin silla en {chairsShort}" + (kind == NodeKinds.Raiders ? $"; valla abierta en {fenceOpen}; marcas del campamento {campMarks}, centinelas del fuego {fireGuards}" : ""));
                output.WriteLine($"{label}, marcas: " + string.Join(", ", kinds.OrderByDescending((x) => x.Value).Select((x) => $"{x.Key} {x.Value}")));
            }
        }

        [Fact]
        public void Measure()
        {
            if (Environment.GetEnvironmentVariable("BASTION_LATA") != "1") return;
            var total = 0;
            var good = 0;
            foreach (var (site, seeds) in Places_)
            {
                var wheres = new List<string>();
                var nearest = new List<int>();
                foreach (var seed in seeds)
                {
                    var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
                    {
                        n.Site = site;
                        n.Seed = seed;
                    });
                    var where = WhereOf(s) ?? "sin La Lata";
                    wheres.Add(where);
                    nearest.Add(NearestDead(s));
                    if (where != "bien") output.WriteLine($"  {site} {seed}: {where}");
                }
                total += wheres.Count;
                good += wheres.Count((x) => x == "bien");
                nearest.Sort();
                output.WriteLine($"{site}: " + string.Join(", ", wheres.GroupBy((x) => x).OrderBy((g) => g.Key).Select((g) => $"{g.Key} {g.Count()}")) + $"; muerto más cerca {nearest.First()} (mediana {nearest[nearest.Count / 2]})");
            }
            output.WriteLine($"bien {good} de {total}");
        }
    }
}
