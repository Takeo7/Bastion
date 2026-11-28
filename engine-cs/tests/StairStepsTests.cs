using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.Step1Helpers;
using static Bastion.Engine.Tests.Step2Helpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// Cuadro 189 (Arturo, 28/11: «Que la escalera sean casillas tambien»; cuadro 195, P1: «Todos»;
    /// .dev-snapshots/gameplay/notas-28-11/CONTRATO-0.14.16.md §5): a flight's tiles are tiles to stop on, for the squad and the
    /// dead: a walk ends on one, a blow or a bite reaches along it (its top and its landing too), and only along it (cuadro
    /// 196, Arturo: «Solo a lo largo»: not from the side over the banister, either way), and a step has no cover. As
    /// before, a flight is gone up and down only along it, nobody passes anyone on it, and nobody is put on one without
    /// walking there (Flights.CanPlaceAt).
    /// </summary>
    public class StairStepsTests
    {
        /// <summary>
        /// FlightsStep2Tests' hall: two storeys (x 1–12, y 1–5), a flight of three up its middle row climbing east, its tiles
        /// (4,3), (5,3) and (6,3), its foot (3,3), its landing (7,3) on the first floor, the stairwell over it.
        /// </summary>
        private static GameState Hall()
        {
            var s = StateFrom(new[]
            {
                "..............",
                ".############.",
                ".#..........#.",
                ".#..........+.",
                ".#..........#.",
                ".############.",
                "..............",
            });
            WithLevels(s, new[]
            {
                new[]
                {
                    "              ",
                    " ############ ",
                    " #..........# ",
                    " #..........# ",
                    " #..........# ",
                    " ############ ",
                    "              ",
                },
            });
            s.Decor = Enumerable.Repeat(0, s.Width * s.Height).ToList();
            for (var n = 0; n < 3; n++)
            {
                var i = Grid.TileIndex(s, 6 - n, 3);
                s.Tiles[i] = TileKinds.Ladder;
                s.Decor[i] = Decor.DecorCode(n == 0 ? DecorKinds.Stairs : DecorKinds.Part, 1);
                s.Levels![0].Tiles[i] = null;
            }
            return s;
        }

        private static readonly Pos Foot = P(3, 3), Low = P(4, 3), Mid = P(5, 3), Top = P(6, 3), Landing = new Pos { X = 7, Y = 3, Z = 1 };

        [Fact(DisplayName = "cuadro 189: a walk ends on a step; nobody is put on one without walking there")]
        public void AWalkEndsOnAStep()
        {
            var s = Hall();
            var u = AddUnit(s, "s1", TemplateIds.Assault, 2, 3);
            AddUnit(s, "a1", TemplateIds.Zombie, 11, 2, 1);
            foreach (var p in new[] { Low, Mid, Top })
            {
                Assert.True(Flights.CanStopAt(s, p));
                Assert.False(Flights.CanPlaceAt(s, p));
            }
            var reach = Paths.ComputeReach(s, u, Paths.MoveBudget(s, u));
            Assert.Contains(Paths.Destinations(s, u, reach), (d) => Grid.SamePos(d.Pos, Mid));
            var r = Exec(s, new MoveCommand { Unit = "s1", To = Mid });
            Assert.True(r.Ok, r.Error);
            Assert.True(Grid.SamePos(Mid, u.Pos));
            // Off it only along it: not to the side.
            var from = Paths.ComputeReach(s, u, 2 * Paths.CostOrtho + 1);
            Assert.False(from.Cost.Has(Grid.NodeOf(s, P(5, 2))));
            Assert.False(from.Cost.Has(Grid.NodeOf(s, P(5, 4))));
        }

        [Fact(DisplayName = "cuadro 189: nobody passes anyone on a flight: one of the dead on a step shuts it")]
        public void OneOnAStepShutsIt()
        {
            var s = Hall();
            var u = AddUnit(s, "s1", TemplateIds.Assault, 2, 3);
            var z = AddUnit(s, "a1", TemplateIds.Zombie, Mid.X, Mid.Y);
            Pod(s, "p1", new[] { z });
            var reach = Paths.ComputeReach(s, u, 1000);
            Assert.False(reach.Cost.Has(Grid.NodeOf(s, Landing)));
            Assert.False(reach.Cost.Has(Grid.NodeOf(s, Top)));
            Assert.True(reach.Cost.Has(Grid.NodeOf(s, Low)));
        }

        [Fact(DisplayName = "cuadro 189: a blow or a bite reaches along the flight, its top to its landing too")]
        public void BlowsAlongIt()
        {
            var s = Hall();
            Assert.True(Aim.InMeleeReach(s, Foot, Low));
            Assert.True(Aim.InMeleeReach(s, Low, Mid));
            Assert.True(Aim.InMeleeReach(s, Top, Landing));
            Assert.True(Aim.InMeleeReach(s, Landing, Top));
            // Not a storey apart anywhere else.
            Assert.False(Aim.InMeleeReach(s, Mid, Landing));
            Assert.False(Aim.InMeleeReach(s, Top, new Pos { X = 7, Y = 2, Z = 1 }));
            // And a soldier on the top step strikes one of the dead on the landing.
            var u = AddUnit(s, "s1", TemplateIds.Assault, Top.X, Top.Y);
            var z = AddUnit(s, "a1", TemplateIds.Zombie, Landing.X, Landing.Y, Landing.Z);
            Pod(s, "p1", new[] { z });
            u.Ap = 2;
            Assert.Contains(Abilities.MeleeTargets(s, u, AbilityIds.Slash), (o) => o.Target.Id == z.Id);
        }

        [Fact(DisplayName = "cuadro 196: «Solo a lo largo»: nobody reaches one on a step from the side over the banister, nor it them")]
        public void NotFromTheSide()
        {
            var s = Hall();
            // Beside the flight in the hall, straight and diagonal, both ways.
            foreach (var side in new[] { P(5, 2), P(5, 4), P(4, 2), P(6, 4) })
            {
                Assert.False(Aim.InMeleeReach(s, side, Mid));
                Assert.False(Aim.InMeleeReach(s, Mid, side));
            }
            // Beside the foot and the landing, off the flight, as ever.
            Assert.True(Aim.InMeleeReach(s, P(3, 2), Foot));
            // A soldier in the hall beside one of the dead on a step: no blow either way.
            var u = AddUnit(s, "s1", TemplateIds.Assault, 5, 2);
            var z = AddUnit(s, "a1", TemplateIds.Zombie, Mid.X, Mid.Y);
            Pod(s, "p1", new[] { z });
            u.Ap = 2;
            z.Ap = 1;
            Assert.DoesNotContain(Abilities.MeleeTargets(s, u, AbilityIds.Slash), (o) => o.Target.Id == z.Id);
            Assert.DoesNotContain(Abilities.MeleeTargets(s, z, AbilityIds.Claw), (o) => o.Target.Id == u.Id);
            // From the next step, yes.
            u.Pos = Events.CopyPos(Low);
            Assert.Contains(Abilities.MeleeTargets(s, u, AbilityIds.Slash), (o) => o.Target.Id == z.Id);
            Assert.Contains(Abilities.MeleeTargets(s, z, AbilityIds.Claw), (o) => o.Target.Id == u.Id);
        }

        [Fact(DisplayName = "cuadro 189: a step has no cover, though a wall stands beside it")]
        public void NoCoverOnAStep()
        {
            var s = Hall();
            s.Tiles[Grid.TileIndex(s, Mid.X, 2)] = TileKinds.High;
            s.Tiles[Grid.TileIndex(s, Foot.X, 2)] = TileKinds.High;
            Assert.Equal(new int[4], Cover.CoverSides(s, Mid));
            Assert.False(Cover.HasAnyCover(s, Mid));
            Assert.True(Cover.HasAnyCover(s, Foot));
        }

        [Fact(DisplayName = "cuadro 195, P1 «Todos»: one of the dead whose movement runs out on the flight stops on it")]
        public void TheDeadStopOnItToo()
        {
            var s = Hall();
            s.ActiveTeam = Teams.Alien;
            var soldier = AddUnit(s, "s1", TemplateIds.Assault, 10, 3, 1);
            var z = AddUnit(s, "a1", TemplateIds.Zombie, Foot.X, Foot.Y);
            Pod(s, "p1", new[] { z });
            z.Heard = Events.CopyPos(soldier.Pos);
            z.Ap = 1;
            // Its movement for two tiles of the flight.
            z.Moves = Paths.CostAlong(s, z, Foot, new List<Pos> { Low, Mid });
            Ai.TakeAlienTurn(NewSim(s), z);
            Assert.True(Flights.MidFlight(s, z.Pos), $"{z.Pos.X},{z.Pos.Y},{z.Pos.Z}");
        }
    }
}
