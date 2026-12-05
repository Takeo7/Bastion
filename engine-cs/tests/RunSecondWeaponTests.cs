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
    /// N11 and N12 (Arturo, 5/12; cuadro 237, A): with «Segunda arma» a long gun in the pistol's place, fired with its own
    /// button and its own clip; with «Dos manos» a blade there, and each Tajo two blows, the second −10.
    /// </summary>
    public class RunSecondWeaponTests
    {
        private static Unit UnitOf(GameState s, CampaignSoldier soldier) => s.Units.First((u) => u.CampaignId == soldier.Id);

        /// <summary>A fight with the first soldier's `primary` in the hand, `melee` at the belt and `second` in the pistol's place, an enemy beside it.</summary>
        private static (GameState S, Unit U, Unit Enemy) Armed(string? primary, string melee, string second, int seed = 3)
        {
            CampaignSoldier? soldier = null;
            var (_, s) = LaunchAt(NodeKinds.Normal, seed, (c0) =>
            {
                soldier = Soldier(c0);
                soldier.Kit!.Pack.Items.Clear();
                if (primary != null) InSlot(c0, soldier, KitSlots.Primary, GearKinds.Weapon, primary);
                InSlot(c0, soldier, KitSlots.Melee, GearKinds.Weapon, melee);
                InSlot(c0, soldier, KitSlots.Pistol, GearKinds.Weapon, second);
                InPack(c0, soldier, GearKinds.Mags, null, 0, 0, 2);
            });
            var u = UnitOf(s, soldier!);
            var enemy = s.Units.First((x) => x.Alive && x.Team == Teams.Alien);
            enemy.Pos = new Pos { X = u.Pos.X, Y = u.Pos.Y + 1, Z = u.Pos.Z };
            if (!Flights.CanStopAt(s, enemy.Pos)) enemy.Pos = new Pos { X = u.Pos.X + 1, Y = u.Pos.Y, Z = u.Pos.Z };
            return (s, u, enemy);
        }

        // ---------------------------------------------------------------- N11

        [Fact(DisplayName = "N11: the second gun's card at the base is the fight's, its own shot and clip, not the main one's")]
        public void TheSecondsCardAtTheBase()
        {
            CampaignSoldier? soldier = null;
            var (c, s) = LaunchAt(NodeKinds.Normal, 3, (c0) =>
            {
                soldier = Soldier(c0);
                soldier.Board = new List<string>(soldier.Board) { "secondGun" };
                InSlot(c0, soldier, KitSlots.Primary, GearKinds.Weapon, FoundWeaponIds.AssaultRifle);
                InSlot(c0, soldier, KitSlots.Pistol, GearKinds.Weapon, FoundWeaponIds.PumpShotgun);
            });
            var u = UnitOf(s, soldier!);
            var second = soldier!.Kit!.Pistol!;
            var fight = Aim.CardFor(u, second, Runs.SourcesOf(soldier), KitSlots.Pistol)!;
            Assert.Equal(AbilityIds.SecondGun, fight.Ability);
            // The base finds its place in the kit by itself, or is told it.
            foreach (var base_ in new[] { Runs.CardFor(c, soldier, second)!, Runs.CardFor(c, soldier, Gears.CloneGear(second), KitSlots.Pistol)! })
            {
                Assert.Equal(AbilityIds.SecondGun, base_.Ability);
                Assert.Equal((fight.Damage.Min, fight.Damage.Max, fight.CritDamage.Min, fight.CritDamage.Max, fight.Aim, fight.Crit), (base_.Damage.Min, base_.Damage.Max, base_.CritDamage.Min, base_.CritDamage.Max, base_.Aim, base_.Crit));
            }
            // In the hand instead, the main one's shot.
            Assert.Equal(AbilityIds.Shoot, Runs.CardFor(c, soldier, second, KitSlots.Primary)!.Ability);
        }

        [Fact(DisplayName = "N11, cuadro 242: carrying someone, the second gun fires; the primary doesn't")]
        public void WhileCarrying()
        {
            var (s, u, enemy) = Armed(FoundWeaponIds.AssaultRifle, FoundWeaponIds.Machete, FoundWeaponIds.PumpShotgun);
            u.Carrying = "w1";
            Assert.Equal(Lore.WoundedText.NoLongArm, Abilities.AbilityBlocker(s, u, AbilityIds.Shoot));
            Assert.Null(Abilities.AbilityBlocker(s, u, AbilityIds.SecondGun));
            var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.SecondGun, Target = enemy.Id });
            Assert.True(r.Ok, r.Error);
            Assert.Contains(r.Events!, (e) => e is ShotEvent shot && shot.Ability == AbilityIds.SecondGun);
        }

        [Fact(DisplayName = "N11: a long gun in the pistol's place is the second, with its own button and clip")]
        public void TheSecondGun()
        {
            var (s, u, enemy) = Armed(FoundWeaponIds.AssaultRifle, FoundWeaponIds.Machete, FoundWeaponIds.PumpShotgun);
            Assert.Equal(FoundWeaponIds.PumpShotgun, u.Arms!.Second);
            Assert.False(u.Arms.Pistol);
            Assert.True(Content.SecondGun(u));
            Assert.False(Content.Offhand(u));
            var list = Abilities.AbilitiesOf(u);
            Assert.Contains(AbilityIds.SecondGun, list);
            Assert.DoesNotContain(AbilityIds.Pistol, list);
            Assert.Equal(WeaponIds.Shotgun, Content.AttackWeapon(u, AbilityIds.SecondGun).Id);
            Assert.Equal(WeaponIds.Rifle, Content.AttackWeapon(u, AbilityIds.Shoot).Id);
            var shotgun = Content.Weapons[WeaponIds.Shotgun].Clip;
            Assert.Equal(shotgun, Content.ClipOf(u, AbilityIds.SecondGun));
            Assert.Equal(shotgun, u.PistolAmmo);
            Assert.Equal(Content.Weapons[WeaponIds.Rifle].Clip, u.Ammo);
            // Its shot spends its own rounds, not the rifle's.
            var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.SecondGun, Target = enemy.Id });
            Assert.True(r.Ok, r.Error);
            Assert.Contains(r.Events!, (e) => e is ShotEvent shot && shot.Ability == AbilityIds.SecondGun);
            Assert.Equal(shotgun - 1, u.PistolAmmo);
            Assert.Equal(Content.Weapons[WeaponIds.Rifle].Clip, u.Ammo);
            // Reloaded as the pistol is, a magazine from the pack.
            Assert.False(Content.FullyLoaded(u));
            Assert.False(Content.ReloadsMain(u));
            Content.ReloadWeapon(u);
            Assert.Equal(shotgun, u.PistolAmmo);
        }

        [Fact(DisplayName = "N11: the pistol's own (Pistolero, Gatillo fino, Calibre gordo, Manos rápidas, Cara a cara) don't go with a second long gun")]
        public void NotThePistols()
        {
            var (s, u, enemy) = Armed(FoundWeaponIds.AssaultRifle, FoundWeaponIds.Machete, FoundWeaponIds.PumpShotgun);
            u.Mods.PistolAim = 5;
            u.Mods.PistolCrit = 10;
            u.Mods.PistolDamage = 1;
            u.Perks = u.Perks.Concat(new[] { PerkIds.LightningHands, PerkIds.Faceoff }).ToList();
            var p = Aim.PreviewShot(s, u, enemy, new ShotOptions { Ability = AbilityIds.SecondGun })!;
            Assert.DoesNotContain(p.Mods, (m) => m.Label == "Pistolero");
            Assert.DoesNotContain(p.CritMods, (m) => m.Label == "Gatillo fino");
            Assert.Equal(0, Aim.ShotDamageModsOf(u, AbilityIds.SecondGun, false).Bonus);
            var list = Abilities.AbilitiesOf(u);
            Assert.DoesNotContain(AbilityIds.LightningHands, list);
            Assert.DoesNotContain(AbilityIds.Faceoff, list);
            // With a pistol, as ever.
            var (s2, v, e2) = Armed(FoundWeaponIds.AssaultRifle, FoundWeaponIds.Machete, FoundWeaponIds.Pistol);
            v.Mods.PistolAim = 5;
            Assert.Contains(Aim.PreviewShot(s2, v, e2, new ShotOptions { Ability = AbilityIds.Pistol })!.Mods, (m) => m.Label == "Pistolero");
            Assert.Null(v.Arms!.Second);
            Assert.Contains(AbilityIds.Pistol, Abilities.AbilitiesOf(v));
            Assert.DoesNotContain(AbilityIds.SecondGun, Abilities.AbilitiesOf(v));
        }

        [Fact(DisplayName = "N11: without a weapon in the hand, the second long gun is the main one")]
        public void TheSecondAlone()
        {
            var (_, u, _) = Armed(null, FoundWeaponIds.Machete, FoundWeaponIds.PumpShotgun);
            Assert.Equal(WeaponIds.Shotgun, Content.AttackWeapon(u, AbilityIds.Shoot).Id);
            Assert.Equal(Content.Weapons[WeaponIds.Shotgun].Clip, u.Ammo);
            Assert.True(Content.HasGun(u));
            Assert.DoesNotContain(AbilityIds.SecondGun, Abilities.AbilitiesOf(u));
        }

        // ---------------------------------------------------------------- N12

        [Fact(DisplayName = "N12: with a blade in the other hand, each Tajo is two blows at the same one, the second −10 and its blade's")]
        public void TwoBlows()
        {
            var (s, u, enemy) = Armed(FoundWeaponIds.AssaultRifle, FoundWeaponIds.Machete, FoundWeaponIds.Bat);
            Assert.True(Content.Offhand(u));
            Assert.Null(u.PistolAmmo);
            Assert.Equal(WeaponIds.Bat, Content.AttackWeapon(u, AbilityIds.Offhand).Id);
            Assert.Equal(WeaponIds.Sword, Content.AttackWeapon(u, AbilityIds.Slash).Id);
            Assert.DoesNotContain(AbilityIds.Offhand, Abilities.AbilitiesOf(u));
            var first = Aim.PreviewShot(s, u, enemy, new ShotOptions { Ability = AbilityIds.Slash })!;
            var second = Aim.PreviewShot(s, u, enemy, new ShotOptions { Ability = AbilityIds.Offhand })!;
            Assert.Contains(second.Mods, (m) => m.Value == -10 && m.Label == Content.Abilities[AbilityIds.Offhand].Name);
            enemy.Hp = enemy.MaxHp = 99;
            var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.Slash, Target = enemy.Id });
            Assert.True(r.Ok, r.Error);
            var blows = r.Events!.OfType<ShotEvent>().Where((e) => e.Unit == u.Id).Select((e) => e.Ability).ToList();
            Assert.Equal(new[] { AbilityIds.Slash, AbilityIds.Offhand }, blows);
        }

        [Fact(DisplayName = "N12: one felled by the first blow takes no second")]
        public void NoSecondOnTheFallen()
        {
            var felled = 0;
            for (var seed = 1; seed <= 40 && felled == 0; seed++)
            {
                var (s, u, enemy) = Armed(FoundWeaponIds.AssaultRifle, FoundWeaponIds.Machete, FoundWeaponIds.Bat);
                enemy.Hp = 1;
                var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.Slash, Target = enemy.Id }, seed: seed);
                Assert.True(r.Ok, r.Error);
                var blows = r.Events!.OfType<ShotEvent>().Where((e) => e.Unit == u.Id).ToList();
                if (blows[0].Result == ShotResults.Miss) continue;
                felled++;
                Assert.Single(blows);
            }
            Assert.True(felled > 0);
        }

        [Fact(DisplayName = "N12: Hacerse sitio and the blade's watch strike once")]
        public void OnceElsewhere()
        {
            var (s, u, enemy) = Armed(FoundWeaponIds.AssaultRifle, FoundWeaponIds.Machete, FoundWeaponIds.Bat);
            enemy.Hp = enemy.MaxHp = 99;
            u.Perks = u.Perks.Concat(new[] { PerkIds.ElbowRoom }).ToList();
            var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.ElbowRoom });
            Assert.True(r.Ok, r.Error);
            Assert.DoesNotContain(r.Events!, (e) => e is ShotEvent shot && shot.Ability == AbilityIds.Offhand);
        }

        // ---------------------------------------------------------------- the places

        [Fact(DisplayName = "N11/N12: the pistol's place takes a long gun with «Segunda arma», a blade with «Dos manos»; never a bow, a crossbow, the knife nor the chainsaw")]
        public void WhatThePlaceTakes()
        {
            Gear G(string type) => new Gear { Kind = GearKinds.Weapon, Type = type };
            Assert.True(Content.SecondTakes(G(FoundWeaponIds.AssaultRifle), true, false));
            Assert.False(Content.SecondTakes(G(FoundWeaponIds.AssaultRifle), false, true));
            Assert.True(Content.SecondTakes(G(FoundWeaponIds.Katana), false, true));
            Assert.False(Content.SecondTakes(G(FoundWeaponIds.Katana), true, false));
            Assert.False(Content.SecondTakes(G(FoundWeaponIds.Bow), true, true));
            Assert.False(Content.SecondTakes(G(FoundWeaponIds.Crossbow), true, true));
            Assert.False(Content.SecondTakes(G(FoundWeaponIds.Knife), true, true));
            Assert.False(Content.SecondTakes(G(FoundWeaponIds.Chainsaw), true, true));
            Assert.False(Content.SecondTakes(G(FoundWeaponIds.Pistol), true, true));
            Assert.False(Content.SecondTakes(new Gear { Kind = GearKinds.Vest, Type = VestIds.Vest }, true, true));
            // At the base, by the soldier's board; in a fight, by its perks.
            var c = Solo();
            var soldier = Soldier(c);
            Assert.False(Gears.Takes(soldier, KitSlots.Pistol, G(FoundWeaponIds.AssaultRifle)));
            Assert.True(Gears.Takes(soldier, KitSlots.Pistol, G(FoundWeaponIds.Pistol)));
            var (_, u, _) = Armed(FoundWeaponIds.AssaultRifle, FoundWeaponIds.Machete, FoundWeaponIds.Pistol);
            Assert.False(RunPack.Takes(u, KitSlots.Pistol, G(FoundWeaponIds.PumpShotgun)));
            u.Perks = u.Perks.Concat(new[] { PerkIds.SecondGun }).ToList();
            Assert.True(RunPack.Takes(u, KitSlots.Pistol, G(FoundWeaponIds.PumpShotgun)));
            Assert.Equal(KitSlots.Pistol, RunPack.SlotFor(u, G(FoundWeaponIds.PumpShotgun), KitSlots.Pistol));
            Assert.Equal(KitSlots.Primary, RunPack.SlotFor(u, G(FoundWeaponIds.PumpShotgun), null));
        }

        [Fact(DisplayName = "N11/N12 with N18: the second's tier is its own")]
        public void TheSecondsTier()
        {
            CampaignSoldier? soldier = null;
            var (_, s) = LaunchAt(NodeKinds.Normal, 3, (c0) =>
            {
                soldier = Soldier(c0);
                InSlot(c0, soldier, KitSlots.Primary, GearKinds.Weapon, FoundWeaponIds.AssaultRifle);
                InSlot(c0, soldier, KitSlots.Melee, GearKinds.Weapon, FoundWeaponIds.Machete);
                InSlot(c0, soldier, KitSlots.Pistol, GearKinds.Weapon, FoundWeaponIds.Bat).Tier = Tiers.Blue;
            });
            var u = UnitOf(s, soldier!);
            Assert.Equal(Tiers.Blue, Tiers.Of(Tiers.Firing(u, AbilityIds.Offhand)));
            Assert.Equal(Tiers.White, Tiers.Of(Tiers.Firing(u, AbilityIds.Slash)));
        }
    }
}
