using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;
using static Bastion.Engine.Tests.Step2Helpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// The notes of the night of 28/11 (0.14.19, cuadros 205 to 207; .dev-snapshots/gameplay/MENSAJE-DE-PRODUCTO-0.14.19.md):
    /// the board as a dartboard (nota 4), the survivor with no seat who trades and goes (nota 2), no events to choose on the
    /// maps (nota 12), the motorbike seen over (nota 19), the Radio as Mapa ampliado's second level (nota 20).
    /// </summary>
    public class NotesOf28NovNightTests
    {
        // ------------------------------------------------------------- nota 4

        [Fact(DisplayName = "nota 4: the board by rings, rings 1–2 a point, 3–5 two, 6–7 three; veterancy by the points spent")]
        public void TheBoardAsADartboard()
        {
            Assert.Equal(0, Board.CostOf(Board.Core));
            foreach (var cell in Board.Cells.Where((c) => c.Id != Board.Core))
                Assert.Equal(cell.Ring <= 2 ? 1 : cell.Ring <= 5 ? 2 : 3, Board.CostOf(cell.Id));
            // A soldier with 3 bars: a ring-1 cell (1), then a ring-2 one (1): 1 left; a ring-3 one costs 2, refused.
            var skills = Bars.NoSkills();
            skills[SkillIds.Shooting] = Bars.BarsCost(3);
            var one = Board.Cells.First((c) => c.Ring == 1);
            Assert.Null(Bars.UnlockBlocker(skills, new List<string>(), one.Id));
            var two = Board.Cells.First((c) => c.Ring == 2 && Board.WithinReach(new List<string> { one.Id }, c.Id));
            var board = new List<string> { one.Id, two.Id };
            Assert.Equal((2, 1), (Bars.Spent(board), Bars.PointsLeft(skills, board)));
            var three = Board.Cells.First((c) => c.Ring == 3 && Board.WithinReach(board, c.Id));
            Assert.Equal("Le faltan puntos de habilidad: cuesta 2 y le queda 1. Se gana uno cada vez que se llena una barra.", Bars.UnlockBlocker(skills, board, three.Id));
            // Veterancy by the points spent, not the cells: five ring-3 cells are 10 points, Fogueado (a rank every 10 since the 0.14.23).
            var five = Board.Cells.Where((c) => c.Ring == 3).Take(5).Select((c) => c.Id).ToList();
            Assert.Equal((10, 1), (Bars.Spent(five), Bars.VeterancyRank(Bars.Spent(five))));
            Assert.Equal(0, Bars.VeterancyRank(Bars.Spent(five.Take(4).ToList()) + 1));
        }

        // ------------------------------------------------------------ nota 12

        [Fact(DisplayName = "nota 12: no events on a map made now, their share to the normal fights")]
        public void NoEventsOnTheMaps()
        {
            var events = 0;
            var normal = 0;
            for (var seed = 1; seed <= 200; seed++)
            {
                var nodes = RunMap.Generate(1, seed);
                events += nodes.Count((n) => n.Kind == NodeKinds.Event);
                normal += nodes.Count((n) => n.Kind == NodeKinds.Normal);
            }
            Assert.Equal(0, events);
            Assert.True(normal > 0);
        }

        // ------------------------------------------------------------ nota 19

        [Fact(DisplayName = "nota 19: the motorbike is low, as a parked car: seen and shot over, half cover")]
        public void TheMotorbikeIsSeenOver()
        {
            var c = Campaign.CreateRunsCampaign(Zero, new Rng(2));
            Assert.True(Runs.Begin(c, Zero, new Rng(3)));
            Assert.True(Ok(c, new ChooseNodeCommand { Node = RunMap.Choices(c.Run!)[0].Id }).Launch);
            var s = new Bastion.Net.EngineCampaignRules().LaunchMission(c, new Rng(4))!.Value.state;
            Assert.Equal(Runs.Moto, s.Vehicle);
            var bike = s.Mission.EvacBus!.Tiles.Select((t) => Grid.KindAt(s, new Pos { X = t.X, Y = t.Y })).Where((k) => k != TileKinds.Floor).ToList();
            Assert.NotEmpty(bike);
            Assert.All(bike, (k) => Assert.Equal(TileKinds.Low, k));
        }

        // ------------------------------------------------------------ nota 20

        [Fact(DisplayName = "nota 20: the Radio is Mapa ampliado's second level; not on sale by itself; one bought before still counts")]
        public void TheRadioIsTheMapsSecondLevel()
        {
            var c = Solo();
            var run = Start(c);
            var far = run.Nodes.Where((n) => n.Row == 6 || n.Row == 5).First();
            Assert.False(RunMap.ModifierSeen(c, far));
            Assert.Null(Runs.NextPrice(c, UpgradeIds.Radio));
            c.Upgrades![UpgradeIds.Sight] = 1;
            Assert.False(RunMap.ModifierSeen(c, run.Nodes.Where((n) => n.Row == 7).First()));
            c.Upgrades[UpgradeIds.Sight] = 2;
            Assert.All(run.Nodes, (n) => Assert.True(RunMap.ModifierSeen(c, n)));
            c.Upgrades[UpgradeIds.Sight] = 0;
            c.Upgrades[UpgradeIds.Radio] = 1;
            Assert.All(run.Nodes, (n) => Assert.True(RunMap.ModifierSeen(c, n)));
        }

        // ------------------------------------------------------------- nota 2

        private static List<Unit> Squaddies(GameState s) => s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null && u.Alive).ToList();

        private static Pos Beside(GameState s, Unit vip)
        {
            foreach (var d in Grid.Dirs4)
            {
                var p = new Pos { X = vip.Pos.X + d.X, Y = vip.Pos.Y + d.Y, Z = vip.Pos.Z };
                if (Grid.InBounds(s, p.X, p.Y) && Flights.CanPlaceAt(s, p) && Grid.UnitAt(s, p) == null && Looting.ReachesToSearch(s, p, vip.Pos)) return p;
            }
            throw new InvalidOperationException("nowhere beside the survivor");
        }

        /// <summary>A Rescate with La Lata full (two seats, two soldiers out): the first soldier beside the survivor, a first-aid kit and a pistol in its pack.</summary>
        private static (CampaignState C, GameState S, Unit U, Unit Vip) Full()
        {
            var (c, s) = LaunchAt(NodeKinds.Rescue, 3, before: (x) =>
            {
                x.Upgrades![UpgradeIds.Squad] = 0;
                x.Squad = Runs.DefaultSquad(x, x.Players);
            });
            var vip = s.Units.Single((u) => u.Id == s.Mission.Survivor);
            var u = Squaddies(s)[0];
            u.Pos = Beside(s, vip);
            u.Ap = 2;
            Assert.NotNull(Gears.Place(u.Pack!, new Gear { Id = "gk", Kind = GearKinds.Item, Type = ItemIds.FirstAid, Count = 1 }, 0, 0, false));
            Assert.NotNull(Gears.Place(u.Pack!, new Gear { Id = "gp", Kind = GearKinds.Weapon, Type = FoundWeaponIds.Pistol, Count = 1 }, 0, 1, false));
            return (c, s, u, vip);
        }

        private static ItemCommand Item(Unit u, string action, string to, string? gear = null) => new ItemCommand { Unit = u.Id, Action = action, To = to, Gear = gear };

        [Fact(DisplayName = "nota 2: with no seat, the survivor talked to offers § for what the talker carries, at the Trade's prices, and goes")]
        public void NoSeatTheyTradeAndGo()
        {
            var (c, s, u, vip) = Full();
            Assert.True(Rules.NoSeatFor(s));
            var r = Exec(s, Ability(u.Id, AbilityIds.Talk));
            Assert.True(r.Ok, r.Error);
            var offer = Assert.Single(Of<SurvivorOffersEvent>(r.Events!));
            Assert.Equal((vip.Id, u.Id), (offer.Unit, offer.By));
            Assert.Empty(Of<VipRescuedEvent>(r.Events!));
            Assert.Equal((vip.Id, u.Id), (s.Mission.Trade!.Survivor, s.Mission.Trade.By));
            Assert.True(s.Mission.SurvivorFound);
            // Nobody to talk to again; another of the squad can't trade.
            Assert.Null(Abilities.TalkTarget(s, u));
            var other = Squaddies(s)[1];
            Assert.False(Exec(s, Item(other, ItemActions.Trade, vip.Id, "gk")).Ok);
            // The kit, for what the Trade pays; free, into the pack.
            var ap = u.Ap;
            var price = Content.SellPrice(RunPack.InPack(u, "gk")!.Gear, false);
            Assert.True(price > 0);
            // What is found is scaled (the row, a modifier, the level); what the trade pays isn't (0.14.20: it paid 19 for 15).
            s.Run!.Row = 2;
            s.Run.Loot = 1.25;
            Assert.NotEqual(1.0, RunLoot.SuppliesScale(s.Run));
            var before = Gears.Supplies(u.Pack!);
            r = Exec(s, Item(u, ItemActions.Trade, vip.Id, "gk"));
            Assert.True(r.Ok, r.Error);
            var traded = Assert.Single(Of<TradedEvent>(r.Events!));
            Assert.Equal(("gk", price), (traded.Gear, traded.Supplies));
            Assert.Null(RunPack.InPack(u, "gk"));
            Assert.Equal(before + price, Gears.Supplies(u.Pack!) + (s.FloorGear ?? new List<DroppedGear>()).Where((d) => d.Gear.Kind == GearKinds.Supplies).Sum((d) => d.Gear.Count));
            Assert.Equal(ap, u.Ap);
            // Goodbye: off the map, the trade over; La Lata goes as a Saqueo's, won.
            r = Exec(s, Item(u, ItemActions.Farewell, vip.Id));
            Assert.True(r.Ok, r.Error);
            Assert.Single(Of<SurvivorLeftEvent>(r.Events!));
            Assert.DoesNotContain(s.Units, (x) => x.Id == vip.Id);
            Assert.Null(s.Mission.Trade);
            Assert.True(Rules.RunsRescue(s));
        }

        [Fact(DisplayName = "nota 2: given nothing, they go anyway as the squad's turn ends; with a seat, they join as before")]
        public void NothingGivenTheyGoAnyway()
        {
            var (_, s, u, vip) = Full();
            Assert.True(Exec(s, Ability(u.Id, AbilityIds.Talk)).Ok);
            var sim = NewSim(s);
            s.ActiveTeam = Teams.Alien;
            sim.RunAlienTurn();
            Assert.Contains(Of<SurvivorLeftEvent>(sim.Events), (e) => e.Unit == vip.Id);
            Assert.Null(s.Mission.Trade);
            // A seat free (one of the two fell): they join.
            var (_, t, w, them) = Full();
            Squaddies(t)[1].Alive = false;
            Assert.False(Rules.NoSeatFor(t));
            var r = Exec(t, Ability(w.Id, AbilityIds.Talk));
            Assert.Single(Of<VipRescuedEvent>(r.Events!));
            Assert.Null(t.Mission.Trade);
        }
    }
}
