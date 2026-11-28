using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.Step2Helpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// Cuadro 188 (Arturo, 28/11: «Que se registren»; .dev-snapshots/gameplay/notas-28-11/CONTRATO-0.14.16.md §2): a camping's
    /// tents are pieces searched once (G19), from beside any of their tiles (InteriorDetail.Block, Looting.TentAt): the
    /// campers' a box's supplies, a first-aid kit or nothing, one in Looting.TentEmpty empty from the start; the military and
    /// the quarantine one always something (a long gun, a vest, a medicine). The raiders' stay theirs (G23.5).
    /// </summary>
    public class TentsTests
    {
        private static readonly int[] Seeds = Enumerable.Range(1, 12).ToArray();

        private static List<InteriorDetail> Tents(GameState s) => (s.Interiors ?? new List<InteriorSite>()).Where((x) => x.Kind == InteriorKinds.Camping)
            .SelectMany((x) => x.Dressing).Where((d) => SearchPieces.Tents.Contains(d.Kind)).ToList();

        private static IEnumerable<Pos> TilesOf(InteriorDetail d) => Enumerable.Range(d.Block!.Y, d.Block.H).SelectMany((y) => Enumerable.Range(d.Block.X, d.Block.W).Select((x) => new Pos { X = x, Y = y }));

        private static Pos Mark(InteriorDetail d) => new Pos { X = d.X, Y = d.Y, Z = d.Z };

        private static bool Held(GameState s, InteriorDetail d) => s.Mission.Pieces?.Contains(Grid.NodeOf(s, Mark(d))) == true;

        [Fact(DisplayName = "cuadro 188: each tent has its block, as its model, its mark on it, all its tiles its cover")]
        public void EachTentHasItsBlock()
        {
            foreach (var seed in Seeds)
            {
                var (_, s) = RunInteriorTests.At(Places.Camping, NodeKinds.Normal, seed);
                var tents = Tents(s);
                Assert.True(tents.Count >= 5, $"{seed}: {tents.Count} tents");
                foreach (var d in tents)
                {
                    Assert.NotNull(d.Block);
                    var size = (d.Block!.W, d.Block.H);
                    var sizes = d.Kind == SearchPieces.TentDome ? new[] { (2, 2) } : d.Kind == SearchPieces.TentLong ? new[] { (2, 3), (3, 2) }
                        : d.Variant == 1 ? new[] { (5, 4), (4, 5) } : new[] { (4, 4), (6, 6) };
                    Assert.Contains(size, sizes);
                    Assert.True(d.Block.Holds(d.X, d.Y), $"{seed} {d.Kind}: its mark off its block");
                    var cover = d.Kind == SearchPieces.TentMilitary ? TileKinds.High : TileKinds.Low;
                    Assert.All(TilesOf(d), (p) => Assert.Equal(cover, Grid.KindAt(s, p)));
                    // Any of its tiles is the tent's; the mark's alone is its piece.
                    Assert.All(TilesOf(d), (p) => Assert.Same(d, Looting.TentAt(s, p)));
                    Assert.All(TilesOf(d), (p) => Assert.Equal(d.Kind, Looting.PieceAt(s, p, anyTile: true)));
                    Assert.Equal(d.Kind, Looting.PieceAt(s, Mark(d)));
                }
                // The military and the quarantine one always hold something; of the campers', most.
                Assert.All(tents.Where((d) => d.Kind == SearchPieces.TentMilitary), (d) => Assert.True(Held(s, d)));
            }
        }

        [Fact(DisplayName = "cuadro 188: of the campers' tents, one in three or so empty from the start; the rest hold something")]
        public void SomeOfTheCampersAreEmpty()
        {
            var (held, all) = (0, 0);
            foreach (var seed in Enumerable.Range(1, 40))
            {
                var (_, s) = RunInteriorTests.At(Places.Camping, NodeKinds.Normal, seed);
                foreach (var d in Tents(s).Where((d) => d.Kind != SearchPieces.TentMilitary))
                {
                    all++;
                    if (Held(s, d)) held++;
                }
            }
            Assert.InRange((double)held / all, 0.5, 0.85);
        }

        /// <summary>A free tile beside tile `p` of tent `d`, beside none of the tent's mark's tile: off its mark.</summary>
        private static Pos? FarSide(GameState s, InteriorDetail d)
        {
            var mark = Mark(d);
            foreach (var p in TilesOf(d))
                foreach (var dir in Grid.Dirs4)
                {
                    var q = new Pos { X = p.X + dir.X, Y = p.Y + dir.Y };
                    if (!Grid.InBounds(s, q.X, q.Y) || d.Block!.Holds(q.X, q.Y) || !Grid.IsWalkable(Grid.KindAt(s, q)) || Grid.UnitAt(s, q) != null) continue;
                    if (Math.Max(Math.Abs(q.X - mark.X), Math.Abs(q.Y - mark.Y)) <= 2) continue;
                    if (Looting.ReachesToSearch(s, q, p)) return q;
                }
            return null;
        }

        [Fact(DisplayName = "cuadro 188: searched from beside any of its tiles, at its mark, once; then not from any side")]
        public void SearchedFromAnySideOnce()
        {
            foreach (var seed in Seeds)
            {
                var (_, s) = RunInteriorTests.At(Places.Camping, NodeKinds.Normal, seed);
                var d = Tents(s).FirstOrDefault((x) => x.Kind == SearchPieces.TentMilitary && Held(s, x) && FarSide(s, x) != null);
                if (d == null) continue;
                var u = s.Units.First((x) => x.Team == Teams.Xcom && x.CampaignId != null && x.Alive);
                u.Pos = FarSide(s, d)!;
                var mark = Mark(d);
                Assert.Contains(Looting.SearchableTiles(s, u), (p) => Grid.SamePos(p, mark));
                Assert.True(Abilities.CanTargetTile(s, u, AbilityIds.Search, mark));
                u.Ap = Math.Max(u.Ap, 2);
                var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.Search, Tile = mark });
                Assert.True(r.Ok, r.Error);
                var e = r.Events!.OfType<SearchedEvent>().Single();
                Assert.True(Grid.SamePos(mark, e.Tile));
                // Always something in the army's: a gun, a medicine, or a vest.
                Assert.True((e.Packed?.Count ?? 0) + (e.Floor?.Count ?? 0) > 0, $"{seed}: nothing in the military tent");
                Assert.False(Looting.IsSearchable(s, mark));
                Assert.DoesNotContain(Looting.SearchableTiles(s, u), (p) => Looting.TentAt(s, p) == d);
                return;
            }
            Assert.Fail("no military tent with a side off its mark");
        }

        [Fact(DisplayName = "cuadro 188: what the tents give: the campers' a box's supplies, a first-aid kit or nothing; the army's always something")]
        public void WhatTheyGive()
        {
            var rng = new Rng(7);
            var (supplies, kits, nothing) = (0, 0, 0);
            for (var k = 0; k < 400; k++)
            {
                var (loot, vest) = Looting.RollPiece(SearchPieces.TentDome, rng, true);
                Assert.Equal(0, vest);
                if (loot?.Supplies > 0) supplies++;
                else if (loot?.Item == ItemIds.FirstAid) kits++;
                else nothing++;
            }
            Assert.InRange(supplies, 180, 260);
            Assert.InRange(kits, 50, 110);
            Assert.InRange(nothing, 50, 110);
            for (var k = 0; k < 200; k++)
            {
                var (loot, vest) = Looting.RollPiece(SearchPieces.TentMilitary, rng, true);
                Assert.True(vest == 100 || loot?.Weapon != null && loot.Mags == 1 || loot?.Medicines == 1);
            }
        }

        [Fact(DisplayName = "cuadro 188: the raiders' tents stay theirs (G23.5): their crates are their stash")]
        public void NotTheRaiders()
        {
            var seen = 0;
            foreach (var seed in Seeds)
            {
                var (_, s) = RunInteriorTests.At(Places.Camping, NodeKinds.Raiders, seed);
                var camp = s.Mission.Raiders;
                if (camp == null) continue;
                foreach (var d in Tents(s).Where((x) => x.X >= camp.X && x.Y >= camp.Y && x.X < camp.X + camp.W && x.Y < camp.Y + camp.H))
                {
                    seen++;
                    Assert.False(Held(s, d));
                    Assert.Null(Looting.SearchSpot(s, Mark(d)));
                }
            }
            Assert.True(seen > 0);
        }
    }
}
