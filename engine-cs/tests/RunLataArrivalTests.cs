using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// N19 (Arturo, 5/12: «donde apareces ahí está la lata también… según apareces en el mapa hace ruido y atrae zombies. Si
    /// tienes motor silencioso no hace ruido al llegar»): La Lata where the squad comes in (Mapgen.EntryWalk), but in a
    /// Travesía and Separados; its noise coming in (Runs.ArrivalNoise, Setup.ArrivalHeard), the dead only; an Asedio's when
    /// it comes (Sim.LataComes). ENTREGA-0.14.26-lata-gameplay.md.
    /// </summary>
    public class RunLataArrivalTests
    {
        private static void Up(CampaignState c, string id, int level) => (c.Upgrades ??= new Dictionary<string, int>())[id] = level;

        /// <summary>The places a normal node is drawn in, the one-building ones too, with a map seed each.</summary>
        private static readonly IReadOnlyList<(string Site, int Seed)> Sites = new[]
        {
            (Places.Town, 1), (Places.City, 4), (Places.Estate, 102), (Places.Factory, 203), (Places.Roadside, 304), (Places.Country, 405),
            (Places.Plaza, 506), (Places.Camping, 607), (Places.Hospital, 708), (Places.Offices, 809), (Places.Shed, 910), (Places.Police, 1011),
        };

        [Fact]
        public void LaLataWhereTheSquadComesIn()
        {
            // Every stage but a Travesía and Separados: a few steps from the squad, where it was some 30 or 50.
            var kinds = new[] { NodeKinds.Normal, NodeKinds.Elimination, NodeKinds.Recovery, NodeKinds.Rescue, NodeKinds.Hold, NodeKinds.Raiders, NodeKinds.Evacuation, NodeKinds.Charges };
            var walks = new List<int>();
            foreach (var kind in kinds)
            {
                foreach (var (site, seed) in Sites)
                {
                    var (_, s) = LaunchAt(kind, node: (n) =>
                    {
                        n.Site = site;
                        n.Seed = seed;
                    });
                    Assert.NotEmpty(s.Mission.EvacZone);
                    var w = RunNearEvacTests.Walk(s);
                    Assert.True(w >= 0, $"{kind} {site}: La Lata out of reach");
                    // Where nothing fits so near, near as before (Mapgen.NearWalk).
                    Assert.True(w <= Mapgen.NearWalk[1] + 12, $"{kind} {site}: {w}");
                    walks.Add(w);
                }
            }
            Assert.True(walks.Count((w) => w <= Mapgen.EntryWalk[1] + 6) >= walks.Count * 3 / 4, string.Join(", ", walks));
        }

        [Fact]
        public void ATravesiaAndSeparadosAsTheyWere()
        {
            // 2A: a Travesía's La Lata at the other end, Separados' between the two groups (Setup.Split).
            void Map(RunNode n)
            {
                n.Site = Places.Roadside;
                n.Seed = 301;
            }
            var (_, crossing) = LaunchAt(NodeKinds.Crossing, node: Map);
            var (_, normal) = LaunchAt(NodeKinds.Normal, node: Map);
            Assert.True(RunNearEvacTests.Walk(crossing) > Mapgen.NearWalk[1], $"{RunNearEvacTests.Walk(crossing)}");
            Assert.True(RunNearEvacTests.Walk(normal) <= Mapgen.EntryWalk[1] + 6, $"{RunNearEvacTests.Walk(normal)}");
            Assert.Null(crossing.Mission.ArrivalNoise);
            var (_, split) = LaunchAt(NodeKinds.Split, 2, node: Map);
            Assert.NotNull(split.Mission.Split);
        }

        /// <summary>
        /// La Lata's hole as Arte draws it (LaLata.Hole: the middle of its place, as long as the bus or the place, 2,4 across)
        /// and a tile round it, by the tiles' centres: what stands in it but La Lata (a fixed light too), and the trees, rocks,
        /// bushes and hills round it.
        /// </summary>
        private static (int Length, List<string> In, List<string> Round, int Road) Hole(GameState s)
        {
            var bus = s.Mission.EvacBus!;
            var length = bus.Tiles.Count / 2;
            var drawn = Math.Max(9, length);
            var cx = bus.Tiles.Average((t) => t.X + 0.5);
            var cy = bus.Tiles.Average((t) => t.Y + 0.5);
            var alongX = bus.Heading == 1 || bus.Heading == 3;
            var (hx, hy) = alongX ? (drawn / 2.0, 1.2) : (1.2, drawn / 2.0);
            bool Within(double x, double y, double more) => Math.Abs(x - cx) < hx + more && Math.Abs(y - cy) < hy + more;
            bool Bus(int x, int y) => bus.Tiles.Any((t) => t.X == x && t.Y == y);
            var @in = new List<string>();
            var round = new List<string>();
            for (var y = 0; y < s.Height; y++)
            {
                for (var x = 0; x < s.Width; x++)
                {
                    if (Bus(x, y) || !Within(x + 0.5, y + 0.5, 1)) continue;
                    var i = y * s.Width + x;
                    var kind = Grid.KindAt(s, new Pos { X = x, Y = y, Z = 0 });
                    var look = s.Decor != null ? Decor.DecorOf(s.Decor[i]) : null;
                    if (Within(x + 0.5, y + 0.5, 0) && kind != TileKinds.Floor) @in.Add($"{x},{y} {kind} {look?.Kind}");
                    if (look != null && new[] { DecorKinds.Tree, DecorKinds.StreetTree, DecorKinds.Rock, DecorKinds.Bush }.Contains(look.Kind)) round.Add($"{x},{y} {look.Kind}");
                    if (s.Elev.Count > i && s.Elev[i] != 0) round.Add($"{x},{y} cerro");
                }
            }
            foreach (var l in (s.Lights ?? new List<Light>()).Where((l) => l.Turns == null && Within(l.Tile.X + 0.5, l.Tile.Y + 0.5, 0))) @in.Add($"{l.Tile.X},{l.Tile.Y} luz");
            var road = s.Ground == null ? 0 : bus.Tiles.Count((t) => s.Ground[t.Y * s.Width + t.X] == 1);
            return (length, @in, round, road);
        }

        [Fact]
        public void LaLatasHoleClear()
        {
            // Producto and Arte, 5/12 (MENSAJE-DE-PRODUCTO-0.14.26-lata-hueco.md): at the entry its place as long as the bus,
            // whatever La Lata comes; nothing in it, nor a tree, a rock or a hill round it; on the road or track where there is
            // one. The bus's here (8 seats).
            var sites = new[] { Places.Town, Places.City, Places.Estate, Places.Factory, Places.Roadside, Places.Country, Places.Plaza, Places.Camping, Places.Hospital, Places.Offices, Places.Shed, Places.Police };
            var (onRoad, ways) = (0, 0);
            foreach (var site in sites)
            {
                foreach (var seed in new[] { 101, 202, 303, 404, 505 })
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
                    Assert.Equal(3, s.Vehicle);
                    var h = Hole(s);
                    // (The hospital's strip as before: a place of 5, the bus drawn over open ground: Mapgen.HospitalEvac.)
                    if (site != Places.Hospital) Assert.True(h.Length >= 9, $"{site} {seed}: {h.Length}");
                    Assert.True(h.In.Count == 0, $"{site} {seed}: {string.Join("; ", h.In)}");
                    Assert.True(h.Round.Count == 0, $"{site} {seed}: {string.Join("; ", h.Round)}");
                    Assert.True(RunNearEvacTests.Walk(s) <= 12, $"{site} {seed}: {RunNearEvacTests.Walk(s)}");
                    if (site == Places.Camping || site == Places.Plaza || Bastion.Engine.Sites.IsInside(site)) continue;
                    ways++;
                    if (h.Road * 2 >= s.Mission.EvacBus!.Tiles.Count) onRoad++;
                }
            }
            Assert.True(onRoad >= ways * 3 / 4, $"{onRoad} of {ways}");
        }

        [Fact]
        public void TheDeadNearHearItComeIn()
        {
            var heardSome = 0;
            foreach (var (site, seed) in Sites)
            {
                var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
                {
                    n.Site = site;
                    n.Seed = seed;
                });
                var at = Setup.LataTile(s)!;
                var radius = Rules.SquadNoiseRadius(s, Runs.ArrivalNoise, null);
                Assert.Equal(radius, s.Mission.ArrivalNoise);
                var near = Setup.DeadHearing(s, at, radius).Select((u) => u.Id).ToHashSet();
                foreach (var u in s.Units.Where((u) => u.Team == Teams.Alien && u.Alive))
                {
                    if (near.Contains(u.Id))
                    {
                        Assert.True(u.Heard != null && u.Heard.X == at.X && u.Heard.Y == at.Y, $"{site} {u.Id}");
                        Assert.Equal(Los.FacingTo(u.Pos, at) ?? u.Facing, u.Facing);
                    }
                    else Assert.Null(u.Heard);
                }
                if (near.Count > 0) heardSome++;
                // Concealment holds, the horde's clock as it was.
                Assert.True(s.Concealed);
                Assert.Equal(0, s.Mission.Noise ?? 0);
            }
            Assert.True(heardSome >= 3, $"{heardSome}");
        }

        [Fact]
        public void TheLivingDontComeForIt()
        {
            // Saqueadores: the camp asleep as it was («atrae zombies»).
            var (_, s) = LaunchAt(NodeKinds.Raiders, node: (n) =>
            {
                n.Site = Places.Camping;
                n.Seed = 607;
            });
            var living = s.Units.Where((u) => u.Team == Teams.Alien && !Content.Templates[u.Template].Undead).ToList();
            Assert.NotEmpty(living);
            Assert.All(living, (u) => Assert.Null(u.Heard));
            Assert.NotNull(s.Mission.ArrivalNoise);
        }

        [Fact]
        public void NoneWithTheMotorSilencioso()
        {
            foreach (var level in new[] { 1, 2 })
            {
                var (_, s) = LaunchAt(NodeKinds.Normal, 1, (c) => Up(c, UpgradeIds.Engine, level), (n) =>
                {
                    n.Site = Places.Town;
                    n.Seed = 1;
                });
                Assert.Null(s.Mission.ArrivalNoise);
                Assert.All(s.Units.Where((u) => u.Team == Teams.Alien), (u) => Assert.Null(u.Heard));
                // And the horde later, as before (3A).
                Assert.Equal(Runs.EngineHordeFrom[level - 1], s.Mission.HordeFrom);
            }
        }

        [Fact]
        public void LaLataNotBeforeTurnThree()
        {
            // Cuadro 236, 4A: a call to go refused till turn 3; everyone in it before then waits, nobody wiped; it goes by itself
            // as turn 3 begins.
            var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
            {
                n.Site = Places.Town;
                n.Seed = 1;
            });
            Assert.Equal(1, s.Turn);
            Assert.Equal(Runs.LataLeavesFrom, Rules.LataLeavesOn(s));
            var squad = s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Alive).ToList();
            foreach (var u in squad) Events.ApplyEvent(s, new BoardedEvent { Unit = u.Id });
            Assert.True(Rules.AllAboard(s));
            var r = Step2Helpers.Exec(s, new EvacCommand { Unit = squad[0].Id });
            Assert.False(r.Ok);
            Assert.Equal($"{Lore.Bus.Name} no sale hasta el turno {Runs.LataLeavesFrom}.", r.Error);
            Step2Helpers.NewSim(s).CheckOutcome();
            Assert.Null(s.Outcome);
            Assert.NotEqual(true, s.Mission.EvacDone);
            // Turn 2, still waiting.
            var end = Step2Helpers.Exec(s, new EndTurnCommand { Ready = true });
            Assert.True(end.Ok, end.Error);
            Assert.Equal(2, s.Turn);
            Assert.Null(s.Outcome);
            Assert.Empty(end.Events!.OfType<EvacDepartedEvent>());
            Assert.Equal(Runs.LataLeavesFrom, Rules.LataLeavesOn(s));
            Assert.False(Step2Helpers.Exec(s, new EvacCommand { Unit = squad[0].Id }).Ok);
            // Turn 3: it goes, a Saqueo won.
            end = Step2Helpers.Exec(s, new EndTurnCommand { Ready = true });
            Assert.True(end.Ok, end.Error);
            Assert.Equal(Runs.LataLeavesFrom, s.Turn);
            Assert.Null(Rules.LataLeavesOn(s));
            Assert.Single(end.Events!.OfType<EvacDepartedEvent>());
            Assert.Equal(Outcomes.Victory, s.Outcome);
        }

        [Fact]
        public void FromTurnThreeCalledAsEver()
        {
            // One in, on turn 3: the call goes as it did (alone, it leaves now).
            var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
            {
                n.Site = Places.Town;
                n.Seed = 1;
            });
            var u = s.Units.First((x) => x.Team == Teams.Xcom && x.CampaignId != null && x.Alive);
            Events.ApplyEvent(s, new BoardedEvent { Unit = u.Id });
            s.Turn = Runs.LataLeavesFrom - 1;
            Assert.False(Step2Helpers.Exec(s, new EvacCommand { Unit = u.Id }).Ok);
            s.Turn = Runs.LataLeavesFrom;
            var r = Step2Helpers.Exec(s, new EvacCommand { Unit = u.Id });
            Assert.True(r.Ok, r.Error);
            Assert.Equal(Outcomes.Victory, s.Outcome);
        }

        [Fact]
        public void AnAsediosTurnAsEverAndNoneOutsideTheRuns()
        {
            var (_, s) = LaunchAt(NodeKinds.Hold, node: (n) =>
            {
                n.Site = Places.Town;
                n.Seed = 1;
            });
            Assert.Equal(Setup.HoldTurns, s.Mission.HoldUntil);
            Assert.Equal(Setup.HoldTurns, Rules.LataLeavesOn(s));
            s.Turn = Setup.HoldTurns;
            Assert.Null(Rules.LataLeavesOn(s));
            s.Turn = 1;
            s.Run = null;
            s.Mission.HoldUntil = null;
            Assert.Null(Rules.LataLeavesOn(s));
        }

        [Fact]
        public void AnAsediosWhenItComes()
        {
            var (_, s) = LaunchAt(NodeKinds.Hold, node: (n) =>
            {
                n.Site = Places.Town;
                n.Seed = 1;
            });
            Assert.NotNull(s.Mission.ArrivalNoise);
            // Not there yet: nobody heard it.
            Assert.All(s.Units.Where((u) => u.Team == Teams.Alien), (u) => Assert.Null(u.Heard));
            var at = Setup.LataTile(s)!;
            s.Turn = s.Mission.HoldUntil!.Value - 1;
            var sim = Step2Helpers.NewSim(s);
            sim.RunAlienTurn();
            var noise = sim.Events.OfType<NoiseEvent>().LastOrDefault((e) => e.By == null && e.Tile.X == at.X && e.Tile.Y == at.Y);
            Assert.NotNull(noise);
            Assert.Equal(s.Mission.ArrivalNoise, noise!.Radius);
        }
    }
}
