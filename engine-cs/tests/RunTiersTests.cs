using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// N18 (Arturo, 5/12; cuadro 237, A: «+1, +2, +3» with a trait on yellow): the tiers of the weapons and the vests, how
    /// often each comes out by chapter, what each adds in a fight, and their prices.
    /// </summary>
    public class RunTiersTests
    {
        private static Gear Rifle(int n) => new Gear { Id = $"g{n}", Kind = GearKinds.Weapon, Type = FoundWeaponIds.AssaultRifle };

        private static int[] Share(int chapter, int up = 0, int seed = 12345)
        {
            var counts = new int[4];
            for (var n = 1; n <= 20000; n++)
            {
                var g = Rifle(n);
                Tiers.Grade(g, chapter, seed, up);
                counts[Tiers.Of(g)]++;
            }
            return counts.Select((k) => (int)Math.Round(k * 100.0 / 20000)).ToArray();
        }

        [Fact(DisplayName = "N18: by chapter, white, green, blue and yellow come out as the table says")]
        public void ByTheTable()
        {
            for (var chapter = 1; chapter <= 3; chapter++)
            {
                var got = Share(chapter);
                var want = Tiers.Odds[chapter - 1];
                for (var t = 0; t < 4; t++) Assert.InRange(got[t], want[t] - 2, want[t] + 2);
            }
            // A tier up (La llave's armoury, the Saqueadores' stash, a military tent): chapter 1's white as green, and so on.
            var up = Share(1, 1);
            Assert.Equal(0, up[Tiers.White]);
            Assert.InRange(up[Tiers.Green], 68, 72);
            Assert.InRange(up[Tiers.Yellow], 3, 7);
        }

        [Fact(DisplayName = "N18: the same gear, the same tier; another seed, another draw")]
        public void ByTheSeedAndTheId()
        {
            var a = Rifle(7);
            var b = Rifle(7);
            Tiers.Grade(a, 3, 99);
            Tiers.Grade(b, 3, 99);
            Assert.Equal((a.Tier, a.Trait), (b.Tier, b.Trait));
            var tiers = Enumerable.Range(1, 200).Select((seed) => { var g = Rifle(7); Tiers.Grade(g, 3, seed); return Tiers.Of(g); }).Distinct().Count();
            Assert.Equal(4, tiers);
            // Graded once: a tier stays.
            var c = Rifle(8);
            c.Tier = Tiers.Blue;
            Tiers.Grade(c, 3, 1, 1);
            Assert.Equal(Tiers.Blue, c.Tier);
        }

        [Fact(DisplayName = "N18: only the weapons (not the knife) and the vests have tiers; a yellow its trait, by its weapon")]
        public void WhatHasTiers()
        {
            Assert.True(Tiers.Graded(GearKinds.Weapon, FoundWeaponIds.Machete));
            Assert.True(Tiers.Graded(GearKinds.Weapon, FoundWeaponIds.Pistol));
            Assert.True(Tiers.Graded(GearKinds.Vest, VestIds.HeavyVest));
            Assert.False(Tiers.Graded(GearKinds.Weapon, FoundWeaponIds.Knife));
            Assert.False(Tiers.Graded(GearKinds.Mags, null));
            Assert.False(Tiers.Graded(GearKinds.Item, ItemIds.FragGrenade));
            Assert.False(Tiers.Graded(GearKinds.Mod, WeaponModIds.Scope));
            var mags = new Gear { Id = "g1", Kind = GearKinds.Mags, Count = 3 };
            Tiers.Grade(mags, 3, 1, 3);
            Assert.Null(mags.Tier);
            foreach (var (type, traits) in new[] { (FoundWeaponIds.AssaultRifle, GearTraits.All), (FoundWeaponIds.Machete, new[] { GearTraits.Crit, GearTraits.Pierce }), (FoundWeaponIds.Bow, new[] { GearTraits.Crit, GearTraits.Pierce }) })
            {
                var seen = new HashSet<string>();
                for (var n = 1; n <= 400; n++)
                {
                    var g = new Gear { Id = $"g{n}", Kind = GearKinds.Weapon, Type = type };
                    Tiers.Grade(g, 3, 5, 3);
                    Assert.Equal(Tiers.Yellow, g.Tier);
                    seen.Add(g.Trait!);
                }
                Assert.Equal(traits.OrderBy((t) => t), seen.OrderBy((t) => t));
            }
            var vest = new Gear { Id = "g9", Kind = GearKinds.Vest, Type = VestIds.Vest };
            Tiers.Grade(vest, 3, 5, 3);
            Assert.Equal(Tiers.Yellow, vest.Tier);
            Assert.Null(vest.Trait);
        }

        [Fact(DisplayName = "N18: prices by tier, buying and selling; a clone keeps its tier, and only the same tier piles")]
        public void PricesAndCopies()
        {
            var list = Content.ListPrice(GearKinds.Weapon, FoundWeaponIds.AssaultRifle);
            var g = Rifle(1);
            var white = Content.SellPrice(g, false);
            g.Tier = Tiers.Blue;
            Assert.Equal((int)Math.Floor(list * 2 / 2 / 5) * 5, Content.SellPrice(g, false));
            Assert.True(Content.SellPrice(g, false) > white);
            Assert.Equal(90, Tiers.Priced(90, new Gear()));
            Assert.Equal(135, Tiers.Priced(90, new Gear { Tier = Tiers.Green }));
            Assert.Equal(270, Tiers.Priced(90, new Gear { Tier = Tiers.Yellow }));
            g.Tier = Tiers.Yellow;
            g.Trait = GearTraits.Quiet;
            var copy = Gears.CloneGear(g);
            Assert.Equal((Tiers.Yellow, GearTraits.Quiet), (copy.Tier, copy.Trait));
        }

        [Fact(DisplayName = "N18: what the Trade sets out has its tier and its price by it")]
        public void TheTradesWares()
        {
            var tiers = new HashSet<int>();
            for (var seed = 1; seed <= 30; seed++)
            {
                var c = Solo(seed);
                GoTo(c, NodeKinds.Trade);
                foreach (var w in c.Run!.Stop!.Wares!.Where((w) => w.Gear.Unique == null))
                {
                    var def = Content.TradeWares.First((x) => x.Kind == w.Gear.Kind && x.Type == w.Gear.Type);
                    Assert.Equal(Tiers.Priced(def.Price, w.Gear), w.Price);
                    if (!Tiers.Graded(w.Gear.Kind, w.Gear.Type)) Assert.Null(w.Gear.Tier);
                    else tiers.Add(Tiers.Of(w.Gear));
                }
            }
            // Chapter 1: white, green and blue; never yellow.
            Assert.Contains(Tiers.White, tiers);
            Assert.Contains(Tiers.Green, tiers);
            Assert.DoesNotContain(Tiers.Yellow, tiers);
        }

        // ------------------------------------------------------------- in a fight

        private static Unit UnitOf(GameState s, CampaignSoldier soldier) => s.Units.First((u) => u.CampaignId == soldier.Id);

        /// <summary>A fight with the first soldier's rifle, pistol, machete and vest at `tier`, a yellow with `trait`.</summary>
        private static (GameState S, Unit U, Unit Enemy) Armed(int tier, string? trait = null, string vest = VestIds.Vest)
        {
            CampaignSoldier? soldier = null;
            var (_, s) = LaunchAt(NodeKinds.Normal, 3, (c0) =>
            {
                soldier = Soldier(c0);
                soldier.Kit!.Pack.Items.Clear();
                foreach (var (slot, kind, type) in new[] { (KitSlots.Primary, GearKinds.Weapon, FoundWeaponIds.AssaultRifle), (KitSlots.Pistol, GearKinds.Weapon, FoundWeaponIds.Pistol), (KitSlots.Melee, GearKinds.Weapon, FoundWeaponIds.Machete), (KitSlots.Vest, GearKinds.Vest, vest) })
                {
                    var g = InSlot(c0, soldier, slot, kind, type);
                    g.Tier = tier == Tiers.White ? (int?)null : tier;
                    g.Trait = slot == KitSlots.Vest ? null : trait;
                }
            });
            var u = UnitOf(s, soldier!);
            var enemy = s.Units.First((x) => x.Alive && x.Team == Teams.Alien);
            enemy.Pos = new Pos { X = u.Pos.X, Y = u.Pos.Y + 1, Z = u.Pos.Z };
            if (!Flights.CanStopAt(s, enemy.Pos)) enemy.Pos = new Pos { X = u.Pos.X + 1, Y = u.Pos.Y, Z = u.Pos.Z };
            return (s, u, enemy);
        }

        [Fact(DisplayName = "N18: in a fight, a tier's aim by its name and its damage, with the rifle, the pistol and the blade")]
        public void AimAndDamage()
        {
            var (s0, u0, e0) = Armed(Tiers.White);
            foreach (var tier in new[] { Tiers.Green, Tiers.Blue, Tiers.Yellow })
            {
                var (s, u, e) = Armed(tier);
                foreach (var ability in new[] { AbilityIds.Shoot, AbilityIds.Pistol, AbilityIds.Slash })
                {
                    var p = Aim.PreviewShot(s, u, e, new ShotOptions { Ability = ability });
                    Assert.NotNull(p);
                    Assert.Contains(p!.Mods, (m) => m.Label == Tiers.Names[tier] && m.Value == Tiers.AimBy[tier]);
                    Assert.Equal(Aim.ShotDamageModsOf(u0, ability, false).Bonus + Tiers.DamageBy[tier], Aim.ShotDamageModsOf(u, ability, false).Bonus);
                }
            }
            var white = Aim.PreviewShot(s0, u0, e0, new ShotOptions { Ability = AbilityIds.Shoot })!;
            Assert.DoesNotContain(white.Mods, (m) => Tiers.Names.Contains(m.Label));
        }

        [Fact(DisplayName = "N18: a yellow's traits: +10 crit, a round more, half the noise, 1 armour ignored")]
        public void Traits()
        {
            var (s0, u0, e0) = Armed(Tiers.White);
            var (s, u, e) = Armed(Tiers.Yellow, GearTraits.Crit);
            Assert.Equal(Aim.PreviewShot(s0, u0, e0, new ShotOptions { Ability = AbilityIds.Shoot })!.Crit + Tiers.TraitCrit, Aim.PreviewShot(s, u, e, new ShotOptions { Ability = AbilityIds.Shoot })!.Crit);
            (s, u, _) = Armed(Tiers.Yellow, GearTraits.ExtraRound);
            Assert.Equal(Content.ClipOf(u0, AbilityIds.Shoot) + 1, Content.ClipOf(u, AbilityIds.Shoot));
            Assert.Equal(Content.ClipOf(u0, AbilityIds.Pistol) + 1, Content.ClipOf(u, AbilityIds.Pistol));
            Assert.Equal(Content.ClipOf(u, AbilityIds.Shoot), u.Ammo);
            (s, u, _) = Armed(Tiers.Yellow, GearTraits.Quiet);
            Assert.Equal(Abilities.NoiseOf(s0, u0, AbilityIds.Shoot) / 2, Abilities.NoiseOf(s, u, AbilityIds.Shoot));
            (s, u, _) = Armed(Tiers.Yellow, GearTraits.Pierce);
            Assert.Equal(Aim.ShotDamageModsOf(u0, AbilityIds.Shoot, false).Pierce + 1, Aim.ShotDamageModsOf(u, AbilityIds.Shoot, false).Pierce);
            Assert.Equal(Aim.ShotDamageModsOf(u0, AbilityIds.Slash, false).Pierce + 1, Aim.ShotDamageModsOf(u, AbilityIds.Slash, false).Pierce);
        }

        [Fact(DisplayName = "N18: a vest's tier, its health and armour more")]
        public void Vests()
        {
            var (_, u0, _) = Armed(Tiers.White, vest: VestIds.HeavyVest);
            foreach (var tier in new[] { Tiers.Green, Tiers.Blue, Tiers.Yellow })
            {
                var (_, u, _) = Armed(tier, vest: VestIds.HeavyVest);
                Assert.Equal(u0.MaxHp + Tiers.VestHpBy[tier], u.MaxHp);
                Assert.Equal(u0.Armor + Tiers.VestArmorBy[tier], u.Armor);
            }
            var g = new Gear { Kind = GearKinds.Vest, Type = VestIds.Vest, Tier = Tiers.Blue };
            Assert.Equal((Content.Vests[VestIds.Vest].Hp + 2, Content.Vests[VestIds.Vest].Armor), RunPack.VestOf(g));
        }

        [Fact(DisplayName = "N18: a weapon's card has its tier's numbers and its trait")]
        public void TheCard()
        {
            var (_, u, _) = Armed(Tiers.White);
            var plain = Aim.CardFor(u, Rifle(1))!;
            var g = Rifle(2);
            g.Tier = Tiers.Yellow;
            g.Trait = GearTraits.ExtraRound;
            var card = Aim.CardFor(u, g)!;
            Assert.Equal((Tiers.Yellow, GearTraits.ExtraRound), (card.Weapon.Tier, card.Weapon.Trait));
            Assert.Equal(plain.Aim + 10, card.Aim);
            Assert.Equal((plain.Damage.Min + 1, plain.Damage.Max + 1), (card.Damage.Min, card.Damage.Max));
            Assert.Equal(plain.Weapon.Clip + 1, card.Weapon.Clip);
            Assert.Equal(plain.BaseAim, card.BaseAim);
        }

        [Fact(DisplayName = "N18: what a fight turns up is graded by the run's chapter; a tier higher in a military tent")]
        public void Finds()
        {
            var (_, s) = LaunchAt(NodeKinds.Normal, 3);
            Assert.Equal(1, s.Run!.Chapter);
            var maker = RunLoot.Finds(s);
            var made = Enumerable.Range(0, 2000).Select((_) => maker.Make(GearKinds.Weapon, FoundWeaponIds.Machete)[0]).ToList();
            Assert.DoesNotContain(made, (g) => Tiers.Of(g) == Tiers.Yellow);
            Assert.Contains(made, (g) => Tiers.Of(g) == Tiers.Blue);
            Assert.Equal(1, RunLoot.GradedUp(s, SearchPieces.TentMilitary));
            Assert.Equal(0, RunLoot.GradedUp(s, SearchPieces.StashCrate));
            var up = RunLoot.Finds(s, 1);
            Assert.DoesNotContain(Enumerable.Range(0, 500).Select((_) => up.Make(GearKinds.Vest, VestIds.Vest)[0]), (g) => Tiers.Of(g) == Tiers.White);
            Assert.Null(maker.Make(GearKinds.Mags, null)[0].Tier);
        }
    }
}
