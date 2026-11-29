using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.Step1Helpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// Nota 2 del 29/11 (0.14.23, Arturo: «una zona de humo que bloquee la vision de un lado a otro y a quienes estan fuera de
    /// los de dentro y los que estan dentro de los de fuera»): smoke stops sight through it, in and out; side by side, not.
    /// </summary>
    public class SmokeSightTests
    {
        private static GameState Field()
        {
            return StateFrom(Enumerable.Range(0, 20).Select((_) => new string('.', 20)).ToArray());
        }

        private static void Smoke(GameState s, int x, int y)
        {
            s.Smoke.Add(new SmokeCloud { Pos = P(x, y), Radius = 2, Turns = Content.SmokeTurns });
        }

        [Fact(DisplayName = "smoke › nobody sees through a cloud, either way")]
        public void NobodySeesThroughACloud()
        {
            var s = Field();
            var soldier = AddUnit(s, "s1", TemplateIds.Rookie, 2, 10);
            var raider = AddUnit(s, "a1", TemplateIds.Trooper, 14, 10);
            Assert.True(Los.CanSee(s, soldier, raider));
            Assert.True(Los.SeesAround(s, raider, soldier));
            Smoke(s, 8, 10);
            Assert.False(Los.CanSee(s, soldier, raider));
            Assert.False(Los.SeesAround(s, raider, soldier));
            Assert.Null(Aim.PreviewShot(s, soldier, raider));
            Assert.Null(Aim.PreviewShot(s, raider, soldier));
        }

        [Fact(DisplayName = "smoke › who is outside doesn't see who is inside, nor the other way round")]
        public void OutsideAndInsideDontSeeEachOther()
        {
            var s = Field();
            var soldier = AddUnit(s, "s1", TemplateIds.Rookie, 2, 10);
            var raider = AddUnit(s, "a1", TemplateIds.Trooper, 14, 10);
            Smoke(s, 14, 10);
            Assert.True(Los.InSmoke(s, raider.Pos));
            Assert.False(Los.CanSee(s, soldier, raider));
            Assert.False(Los.SeesAround(s, raider, soldier));
            // Inside the same cloud, two tiles apart: neither.
            var other = AddUnit(s, "s2", TemplateIds.Rookie, 12, 10);
            Assert.False(Los.CanSee(s, other, raider));
        }

        [Fact(DisplayName = "smoke › side by side they see each other, and a shot at one inside has −20")]
        public void SideBySideTheySeeEachOther()
        {
            var s = Field();
            var soldier = AddUnit(s, "s1", TemplateIds.Rookie, 13, 10);
            var raider = AddUnit(s, "a1", TemplateIds.Trooper, 14, 10);
            Smoke(s, 14, 10);
            Assert.True(Los.CanSee(s, soldier, raider));
            Assert.True(Los.SeesAround(s, raider, soldier));
            var shot = Aim.PreviewShot(s, soldier, raider)!;
            Assert.Contains(shot.Mods, (m) => m.Label == "Humo" && m.Value == -Content.SmokeDefense);
        }

        [Fact(DisplayName = "smoke › Ojos en el humo sees and shoots through it, without the −20")]
        public void SmokeEyesSeeThroughIt()
        {
            var s = Field();
            var soldier = AddUnit(s, "s1", TemplateIds.Rookie, 2, 10, extra: (u) => u.Mods = Content.AddMods(u.Mods, new UnitMods { SmokeSight = 1 }));
            var raider = AddUnit(s, "a1", TemplateIds.Trooper, 14, 10);
            Smoke(s, 14, 10);
            Assert.True(Los.CanSee(s, soldier, raider));
            var shot = Aim.PreviewShot(s, soldier, raider)!;
            Assert.DoesNotContain(shot.Mods, (m) => m.Label == "Humo");
            Assert.True(Los.TeamVisibility(s, Teams.Xcom)[Grid.NodeOf(s, raider.Pos)]);
            // The raider in it still doesn't see out.
            Assert.False(Los.SeesAround(s, raider, soldier));
        }

        [Fact(DisplayName = "smoke › the squad's view stops at the cloud, and comes back when it clears")]
        public void TheSquadsViewStopsAtTheCloud()
        {
            var s = Field();
            AddUnit(s, "s1", TemplateIds.Rookie, 2, 10);
            var behind = Grid.NodeOf(s, P(14, 10));
            var inside = Grid.NodeOf(s, P(8, 10));
            var aside = Grid.NodeOf(s, P(2, 16));
            Assert.True(Los.TeamVisibility(s, Teams.Xcom)[behind]);
            Assert.True(Los.TeamView(s, Teams.Xcom)[behind]);
            Smoke(s, 8, 10);
            Assert.False(Los.TeamVisibility(s, Teams.Xcom)[behind]);
            Assert.False(Los.TeamVisibility(s, Teams.Xcom)[inside]);
            Assert.True(Los.TeamVisibility(s, Teams.Xcom)[aside]);
            Assert.False(Los.TeamView(s, Teams.Xcom)[behind]);
            // Two of the squad's turns and it is gone (Content.SmokeTurns).
            Events.ApplyEvent(s, new TurnBeganEvent { Team = Teams.Xcom, Turn = 2 });
            Assert.False(Los.TeamView(s, Teams.Xcom)[behind]);
            Events.ApplyEvent(s, new TurnBeganEvent { Team = Teams.Xcom, Turn = 3 });
            Assert.Empty(s.Smoke);
            Assert.True(Los.TeamView(s, Teams.Xcom)[behind]);
        }

        [Fact(DisplayName = "smoke › a grenade still goes into it, and over it")]
        public void AGrenadeStillGoesIntoIt()
        {
            var s = Field();
            var soldier = AddUnit(s, "s1", TemplateIds.Rookie, 2, 10, extra: (u) => u.Charges = new Dictionary<string, int> { [ChargeIds.Grenade] = 1 });
            Smoke(s, 6, 10);
            Assert.True(Abilities.CanTargetTile(s, soldier, AbilityIds.Grenade, P(6, 10)));
            Assert.True(Abilities.CanTargetTile(s, soldier, AbilityIds.Grenade, P(10, 10)));
        }
    }
}
