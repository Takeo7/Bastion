using System.Collections.Generic;
using System.Linq;
using Bastion.Net;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// MissionBot with «Segunda arma» (N11, 0.14.27; Gameplay, 5/12): a long gun in the pistol's place has its own button
    /// (AbilityIds.SecondGun, not AbilityIds.Pistol), and the bot fires it.
    /// </summary>
    public class NetRunSecondGunBotTests
    {
        private static bool Free(GameState s, Pos p) => Grid.InBounds(s, p.X, p.Y) && Grid.IsWalkable(Grid.KindAt(s, p)) && Flights.CanStopAt(s, p) && Grid.UnitAt(s, p) == null;

        [Fact]
        public void WithTheRifleEmptyItFiresTheSecondGun()
        {
            var c = Solo(3);
            var run = Start(c, 3);
            var n = RunMap.Choices(run)[0];
            n.Kind = NodeKinds.Elimination;
            n.Modifier = null;
            n.Seed = 103;
            n.Site = Places.Country;
            n.Difficulty = 2;
            Assert.True(Ok(c, new ChooseNodeCommand { Node = n.Id }).Launch);
            var s = new EngineCampaignRules().LaunchMission(c, new Rng(93))!.Value.state;
            var u = s.Units.First((x) => x.Team == Teams.Xcom && x.CampaignId != null && x.Alive);
            foreach (var x in s.Units.Where((x) => x.Team == Teams.Xcom && x.CampaignId != null && x.Id != u.Id))
            {
                x.Ap = 0;
                x.Moves = 0;
            }
            // The rifle in the hands empty and no magazines; a loaded shotgun in the pistol's place, sure to hit.
            u.Arms = new Arms { Primary = FoundWeaponIds.AssaultRifle, Second = FoundWeaponIds.PumpShotgun, Pistol = false };
            u.Mods = new UnitMods { Aim = 300 };
            u.Mags = 0;
            u.Ammo = 0;
            u.PistolAmmo = Content.ClipOf(u, AbilityIds.SecondGun);
            u.Ap = 2;
            Assert.Contains(AbilityIds.SecondGun, Abilities.AbilitiesOf(u));
            // In the open, one of the dead awake 3 tiles east.
            u.Pos = Enumerable.Range(0, s.Width * s.Height).Select((i) => new Pos { X = i % s.Width, Y = i / s.Width, Z = 0 })
                .First((p) => Enumerable.Range(0, 4).All((k) => Free(s, new Pos { X = p.X + k, Y = p.Y, Z = 0 }) && Free(s, new Pos { X = p.X + k, Y = p.Y + 1, Z = 0 }) && Free(s, new Pos { X = p.X + k, Y = p.Y - 1, Z = 0 }))
                    && s.Units.All((x) => !x.Alive || x.Team == Teams.Xcom || Grid.Distance(x.Pos, p) > 12));
            s.Concealed = false;
            var z = s.Units.First((x) => x.Alive && x.Team == Teams.Alien && x.Template == TemplateIds.Zombie);
            z.Pos = new Pos { X = u.Pos.X + 3, Y = u.Pos.Y, Z = 0 };
            s.Pods.First((p) => p.Id == z.PodId).Active = true;
            var cmd = MissionBot.Next(s, 0, Zero);
            Assert.True(cmd is AbilityCommand { Ability: AbilityIds.SecondGun } a && a.Target == z.Id, Json.Write(cmd));
        }
    }
}
