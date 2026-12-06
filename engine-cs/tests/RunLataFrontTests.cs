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
