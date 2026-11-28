using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.Step1Helpers;
using static Bastion.Engine.Tests.Step2Helpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// Cuadro 190 (Arturo, 28/11: «Un turno siempre»; cuadro 195: «Frena al primero», rota para siempre;
    /// .dev-snapshots/gameplay/notas-28-11/CONTRATO-0.14.16.md §3): one of the dead walking into a shut door stops before it
    /// and breaks it, loud, and its turn is over; the door stays open for good, and whoever comes after goes through. The
    /// dead on patrol don't go through a shut door; the living open it as before; a siege's doors hold as they did.
    /// </summary>
    public class DoorsTests
    {
        /// <summary>
        /// A room 3 × 3 (x 5–7, y 2–4) with its door on the east (8, 3), the street round it: a soldier inside at (5, 3), one of
        /// the dead out in the street at (11, 3), awake and after him.
        /// </summary>
        private static (GameState S, Unit Soldier, Unit Dead) Room(bool awake = true)
        {
            var s = StateFrom(new[]
            {
                "............",
                "....#####...",
                "....#...#...",
                "....#...+...",
                "....#...#...",
                "....#####...",
                "............",
            });
            var soldier = AddUnit(s, "s1", TemplateIds.Assault, 5, 3);
            var dead = AddUnit(s, "a1", TemplateIds.Zombie, 11, 3);
            Pod(s, "p1", new[] { dead }, awake);
            return (s, soldier, dead);
        }

        private static readonly Pos Door = P(8, 3);

        [Fact(DisplayName = "cuadro 190: one of the dead stops before a shut door and breaks it, loud; its turn is over, the door open for good")]
        public void TheFirstStopsAndBreaksIt()
        {
            var (s, soldier, dead) = Room();
            var before = Events.CloneState(s);
            var sim = NewSim(s);
            var reach = Paths.ComputeReach(s, dead, Paths.FullMoves(dead) * 4);
            var path = Paths.BuildPath(s, dead, reach, P(6, 3))!;
            Assert.Contains(path, (p) => Grid.SamePos(p, Door));
            dead.Ap = 1;
            sim.MoveAlong(dead, path, 1);
            // Before the door, on the street; its turn over.
            Assert.True(Grid.SamePos(P(9, 3), dead.Pos));
            Assert.Equal((0, 0), (dead.Ap, Paths.MovesLeft(s, dead)));
            var broke = Of<DoorBrokenEvent>(sim.Events).Single();
            Assert.Equal(dead.Id, broke.Unit);
            Assert.True(Grid.SamePos(Door, broke.Pos));
            Assert.Equal(TileKinds.DoorOpen, Grid.KindAt(s, Door));
            Assert.Equal(new[] { Grid.NodeOf(s, Door) }, s.Mission.BrokenDoors);
            // As loud as a window broken.
            Assert.Contains(Of<NoiseEvent>(sim.Events), (n) => Grid.SamePos(n.Tile, Door) && n.Radius == Content.Noise.Breach);
            // The partner, replaying it, has the same.
            foreach (var e in sim.Events) Events.ApplyEvent(before, e);
            Assert.Equal(TileKinds.DoorOpen, Grid.KindAt(before, Door));
            Assert.Equal(s.Mission.BrokenDoors, before.Mission.BrokenDoors);
            var replayed = before.Units.Single((u) => u.Id == dead.Id);
            Assert.True(Grid.SamePos(dead.Pos, replayed.Pos));
            Assert.Equal((0, 0), (replayed.Ap, Paths.MovesLeft(before, replayed)));
        }

        [Fact(DisplayName = "cuadro 195: «Frena al primero»: broken, whoever comes after goes through it without stopping")]
        public void ThenTheyGoThrough()
        {
            var (s, soldier, dead) = Room();
            var sim = NewSim(s);
            dead.Ap = 1;
            sim.MoveAlong(dead, Paths.BuildPath(s, dead, Paths.ComputeReach(s, dead, Paths.FullMoves(dead) * 4), P(6, 3))!, 1);
            // The next turn, on through it.
            dead.Ap = 1;
            dead.Moves = null;
            var again = NewSim(s, 2);
            var way = Paths.BuildPath(s, dead, Paths.ComputeReach(s, dead, Paths.FullMoves(dead)), P(6, 3))!;
            again.MoveAlong(dead, way, 1);
            Assert.Empty(Of<DoorBrokenEvent>(again.Events));
            Assert.True(Grid.SamePos(P(6, 3), dead.Pos));
        }

        [Fact(DisplayName = "cuadro 190: the AI walks the dead up to a shut door in its turn and breaks it; a way open round it, hardly longer, first")]
        public void TheAiBreaksItOrGoesRound()
        {
            var (s, soldier, dead) = Room();
            s.ActiveTeam = Teams.Alien;
            dead.Heard = Events.CopyPos(soldier.Pos);
            dead.Ap = 2;
            var sim = NewSim(s);
            sim.RunAlienTurn();
            Assert.Single(Of<DoorBrokenEvent>(sim.Events));
            Assert.True(Grid.SamePos(P(9, 3), dead.Pos));
            // A gap in the wall beside the door as well: the way open round it, two tiles longer.
            var (r, inside, round) = Room();
            r.ActiveTeam = Teams.Alien;
            r.Tiles[Grid.TileIndex(r, 8, 2)] = TileKinds.Floor;
            round.Heard = Events.CopyPos(inside.Pos);
            var reach = Paths.ComputeReach(r, round, Paths.FullMoves(round) * 4);
            var path = Paths.BuildPath(r, round, reach, P(6, 3))!;
            Assert.DoesNotContain(path, (p) => Grid.SamePos(p, Door));
        }

        [Fact(DisplayName = "cuadro 190: the dead on patrol don't go through a shut door (as they don't climb in by a window)")]
        public void NotOnPatrol()
        {
            var (s, _, dead) = Room(awake: false);
            Assert.True(Paths.OnPatrol(s, dead));
            var reach = Paths.ComputeReach(s, dead, Paths.FullMoves(dead) * 10);
            Assert.False(reach.Cost.Has(Grid.NodeOf(s, P(7, 3))));
            Assert.False(reach.Cost.Has(Grid.NodeOf(s, Door)));
            // Going to look where it heard something, yes.
            dead.Heard = P(6, 3);
            Assert.True(Paths.ComputeReach(s, dead, Paths.FullMoves(dead) * 10).Cost.Has(Grid.NodeOf(s, P(7, 3))));
        }

        [Fact(DisplayName = "cuadro 190: the living open it as before, and a soldier closes it; not one the dead broke")]
        public void TheLivingOpenItAndABrokenOneStaysOpen()
        {
            var (s, soldier, dead) = Room();
            var raider = AddUnit(s, "a2", TemplateIds.Trooper, 11, 4);
            Pod(s, "p2", new[] { raider });
            var sim = NewSim(s);
            var reach = Paths.ComputeReach(s, raider, Paths.FullMoves(raider) * 4);
            sim.MoveAlong(raider, Paths.BuildPath(s, raider, reach, P(7, 4))!, 1);
            Assert.Empty(Of<DoorBrokenEvent>(sim.Events));
            Assert.True(Grid.SamePos(P(7, 4), raider.Pos));
            Assert.Equal(TileKinds.DoorOpen, Grid.KindAt(s, Door));
            // Closed again by the soldier beside it.
            soldier.Pos = P(7, 3);
            soldier.Ap = 2;
            raider.Pos = P(11, 5);
            Assert.True(Abilities.CanTargetTile(s, soldier, AbilityIds.CloseDoor, Door));
            Assert.True(Exec(s, new AbilityCommand { Unit = soldier.Id, Ability = AbilityIds.CloseDoor, Tile = Door }).Ok);
            Assert.Equal(TileKinds.Door, Grid.KindAt(s, Door));
            // Broken by the dead, it doesn't close.
            soldier.Pos = P(5, 3);
            var again = NewSim(s);
            dead.Ap = 1;
            again.MoveAlong(dead, Paths.BuildPath(s, dead, Paths.ComputeReach(s, dead, Paths.FullMoves(dead) * 4), P(6, 3))!, 1);
            soldier.Pos = P(7, 3);
            soldier.Ap = 2;
            Assert.False(Abilities.CanTargetTile(s, soldier, AbilityIds.CloseDoor, Door));
            Assert.Equal(Abilities.DoorBrokenRefusal, Abilities.AbilityBlocker(s, soldier, AbilityIds.CloseDoor));
            var r = Exec(s, new AbilityCommand { Unit = soldier.Id, Ability = AbilityIds.CloseDoor, Tile = Door });
            Assert.False(r.Ok);
            Assert.Equal(Abilities.DoorBrokenRefusal, r.Error);
        }

        [Fact(DisplayName = "cuadro 190: in a siege, the doors hold as they did: a wall to the dead, beaten down (Smash)")]
        public void NotInASiege()
        {
            var (s, _, dead) = Room();
            s.Mission.Siege = new Siege();
            Assert.False(Paths.BreaksDoors(s, dead));
            Assert.False(Paths.ComputeReach(s, dead, Paths.FullMoves(dead) * 10).Cost.Has(Grid.NodeOf(s, Door)));
        }
    }
}
