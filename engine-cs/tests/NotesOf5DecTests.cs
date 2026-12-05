using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;
using static Bastion.Engine.Tests.Step2Helpers;

namespace Bastion.Engine.Tests
{
    /// <summary>Arturo's second report of 5/12 (producto/notas-2026-12-05/PLAN.md, J01–J08): the engine's.</summary>
    public class NotesOf5DecTests
    {
        // ------------------------------------------------------------ J01

        [Fact(DisplayName = "J01: a first-aid kit of the belt heals its two uses between nodes, and goes")]
        public void AFirstAidKitBetweenNodes()
        {
            var c = Solo();
            var s = Soldier(c);
            var run = Start(c);
            var kit = InSlot(c, s, KitSlots.Belt0, GearKinds.Item, ItemIds.FirstAid, 2);
            var cmd = new UseGearCommand { Gear = kit.Id, Soldier = s.Id };
            Refused(RunTexts.FullHealth, c, cmd);
            var max = Runs.MaxHp(s);
            Assert.Equal(8, Gears.HealOf(kit));
            run.Hp[s.Id] = 1;
            Ok(c, cmd);
            Assert.Equal(Math.Min(max, 1 + 2 * Content.MedkitHeal), run.Hp[s.Id]);
            Assert.Equal(1, kit.Count);
            run.Hp[s.Id] = 1;
            Ok(c, cmd);
            Assert.Null(s.Kit!.Belt[0]);
            Refused(RunTexts.NoGear, c, cmd);
            // Nothing else of the belt.
            var nade = InSlot(c, s, KitSlots.Belt1, GearKinds.Item, ItemIds.FragGrenade);
            Refused(RunTexts.NotUsable, c, new UseGearCommand { Gear = nade.Id, Soldier = s.Id });
        }

        // ------------------------------------------------------------ J03

        /// <summary>The vending machines of a map: the street's (the kiosk's anchors) and a police station's (its marks).</summary>
        private static List<Pos> Machines(GameState s)
        {
            var all = new List<Pos>();
            foreach (var site in (s.Interiors ?? new List<InteriorSite>()).Where((x) => x.Kind == InteriorKinds.Police))
                all.AddRange(site.Dressing.Where((d) => d.Kind == SearchPieces.PoliceVending).Select((d) => new Pos { X = d.X, Y = d.Y, Z = d.Z }));
            for (var i = 0; i < s.Width * s.Height; i++)
            {
                var o = Decor.ObjectAt(s.Decor!, s.Width, i);
                if (o != null && o.Anchor == i && o.Kind == SearchPieces.Vending) all.Add(new Pos { X = i % s.Width, Y = i / s.Width, Z = 0 });
            }
            return all;
        }

        [Fact(DisplayName = "J03: one vending machine in three holds something, at least one; the rest can't be searched")]
        public void SomeVendingMachines()
        {
            var maps = 0;
            foreach (var (site, seed) in new[] { (Places.Town, 1), (Places.Town, 2), (Places.City, 4), (Places.City, 5), (Places.Police, 11), (Places.Police, 12), (Places.Plaza, 6) })
            {
                var (_, s) = LaunchAt(NodeKinds.Normal, node: (n) =>
                {
                    n.Site = site;
                    n.Seed = seed;
                });
                var machines = Machines(s);
                if (machines.Count == 0) continue;
                maps++;
                var standing = machines.Where((p) => SearchPieces.Standing(s, p, Looting.PieceAt(s, p)!)).ToList();
                Assert.All(machines, (p) => Assert.Contains(Looting.PieceAt(s, p), new[] { SearchPieces.Vending, SearchPieces.PoliceVending }));
                var held = standing.Where((p) => s.Mission.Pieces!.Contains(Grid.NodeOf(s, p))).ToList();
                Assert.Equal(standing.Count == 0 ? 0 : Math.Max(1, standing.Count / Setup.VendingShare), held.Count);
                Assert.All(held, (p) => Assert.Equal(Looting.PieceAt(s, p), Looting.SearchSpot(s, p)));
                Assert.All(machines.Where((p) => !held.Any((h) => Grid.SamePos(h, p))), (p) => Assert.Null(Looting.SearchSpot(s, p)));
            }
            Assert.True(maps >= 3, $"{maps}");
        }

        [Fact(DisplayName = "J03: a vending machine gives a box's supplies, once")]
        public void AVendingMachineSearched()
        {
            GameState? s = null;
            Pos? machine = null;
            foreach (var seed in new[] { 1, 2, 3, 4, 5, 6 })
            {
                s = LaunchAt(NodeKinds.Normal, node: (n) =>
                {
                    n.Site = Places.Town;
                    n.Seed = seed;
                }).S;
                var found = s.Mission.Pieces?.Select((n) => Grid.PosOf(s, n)).FirstOrDefault((p) => Looting.PieceAt(s, p) == SearchPieces.Vending);
                if (found == null) continue;
                var spot = Grid.Dirs4.Select((d) => new Pos { X = found.X + d.X, Y = found.Y + d.Y, Z = 0 }).FirstOrDefault((p) => Grid.InBounds(s, p.X, p.Y) && Flights.CanStopAt(s, p) && Grid.UnitAt(s, p) == null && Looting.ReachesToSearch(s, p, found));
                if (spot == null) continue;
                machine = found;
                var u = s.Units.First((x) => x.Team == Teams.Xcom && x.Alive && x.CampaignId != null);
                u.Pos = spot;
                var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.Search, Tile = found });
                Assert.True(r.Ok, r.Error);
                Assert.Single(Of<SearchedEvent>(r.Events!));
                Assert.False(Looting.IsSearchable(s, found));
                Assert.Contains(Grid.NodeOf(s, found), s.Searched!);
                break;
            }
            Assert.NotNull(machine);
            var rng = new Rng(5);
            for (var k = 0; k < 200; k++)
            {
                var (loot, vest) = Looting.RollPiece(SearchPieces.Vending, rng, true);
                Assert.Equal(0, vest);
                Assert.True(loot != null && loot.Supplies > 0 && loot.Weapon == null && loot.Item == null);
            }
        }

        // ------------------------------------------------------------ J07

        [Fact(DisplayName = "J07: with two, who opens the first turn goes by turns from one fight to the next")]
        public void TheFirstTurnByTurns()
        {
            var c = Two();
            var openers = new List<int?>();
            for (var k = 0; k < 3; k++)
            {
                GoTo(c, NodeKinds.Normal);
                var launched = new Bastion.Net.EngineCampaignRules().LaunchMission(c, new Rng(100 + k));
                Assert.NotNull(launched);
                var s = launched!.Value.state;
                openers.Add(s.Mission.Opener);
                Assert.Equal(s.Mission.Opener, s.Command);
                // And from there, by turns.
                var sim = NewSim(s, 1, 0, 1);
                Assert.Equal(s.Mission.Opener, sim.OpeningCommander(1));
                Assert.Equal(1 - s.Mission.Opener, sim.OpeningCommander(2));
                Assert.Equal(s.Mission.Opener, sim.OpeningCommander(3));
                EndFight(c, s, Outcomes.Victory, EndReasons.Objective);
            }
            Assert.Equal(new int?[] { 0, 1, 0 }, openers);
        }

        [Fact(DisplayName = "J07: alone, as ever")]
        public void AloneAsEver()
        {
            var (_, s) = LaunchAt(NodeKinds.Normal);
            Assert.Null(s.Mission.Opener);
            Assert.Equal(0, s.Command);
        }
    }
}
