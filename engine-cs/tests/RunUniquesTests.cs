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
    /// N18, the red (cuadro 240: «Sí, estos seis»): six uniques with a yellow's numbers and a rule of their own; once each in
    /// a game, from the bosses, La llave's armoury (1 in 4) and the Trade (1 in 6, five times the price); never sold. And the
    /// seventh ring (cuadro 240): Ojo de águila and Sin dudar kept off the board, their points back.
    /// </summary>
    public class RunUniquesTests
    {
        [Fact(DisplayName = "N18 red: the six, red, with their own ids; never sold, five times the price, kept by a clone")]
        public void TheSix()
        {
            Assert.Equal(6, UniqueIds.All.Count);
            foreach (var id in UniqueIds.All)
            {
                var g = Uniques.Make(id);
                Assert.Equal((Tiers.Red, id, $"unique-{id}"), (Tiers.Of(g), g.Unique, g.Id));
                Assert.Equal(Uniques.Defs[id].Type, g.Type);
                Assert.Equal(0, Content.SellPrice(g, false));
                Assert.Equal(500, Tiers.Priced(100, g));
                Assert.Equal(id, Gears.CloneGear(g).Unique);
                Assert.Null(Tiers.TraitOf(g));
            }
            Assert.Equal(GearKinds.Vest, Uniques.Make(UniqueIds.Corporal).Kind);
            // As found: the sawn-off with its magazine.
            Assert.Equal(Content.FoundWeapons[FoundWeaponIds.SawnOff].Mod, Uniques.Make(UniqueIds.Granny).Mods!.Single());
        }

        [Fact(DisplayName = "N18 red: one not out yet, by the seed; none with all six out or on offer")]
        public void NoneTwice()
        {
            var c = Solo(5);
            Start(c);
            var picked = new HashSet<string>();
            for (var n = 0; n < 60; n++) picked.Add(Uniques.Next(c, $"k{n}")!);
            Assert.Equal(6, picked.Count);
            Assert.Equal(Uniques.Next(c, "k1"), Uniques.Next(c, "k1"));
            c.Uniques = UniqueIds.All.Where((id) => id != UniqueIds.Snitch).ToList();
            Assert.Equal(UniqueIds.Snitch, Uniques.Next(c, "k1"));
            Uniques.Out(c, UniqueIds.Snitch);
            Uniques.Out(c, UniqueIds.Snitch);
            Assert.Equal(6, c.Uniques.Count);
            Assert.Null(Uniques.Next(c, "k1"));
            // 1 in 4 and 1 in 6, by the key.
            var four = Enumerable.Range(0, 4000).Count((n) => Uniques.OneIn(c, $"armory:{n}", Uniques.ArmoryIn));
            var six = Enumerable.Range(0, 4000).Count((n) => Uniques.OneIn(c, $"trade:{n}", Uniques.TradeIn));
            Assert.InRange(four, 900, 1100);
            Assert.InRange(six, 580, 760);
        }

        [Fact(DisplayName = "N18 red: La llave's armoury holds one 1 time in 4, in its first piece searched; found, out")]
        public void TheArmoury()
        {
            var held = 0;
            for (var seed = 1; seed <= 24; seed++)
            {
                // As LaunchAt, with the run's seed `seed` (its draws are by it).
                var c = Solo(seed);
                var n = RunMap.Choices(Start(c, seed))[0];
                n.Kind = NodeKinds.Key;
                n.Modifier = null;
                // A police station's, as RunKeyTests'.
                n.Site = Places.Police;
                n.Seed = 12;
                Assert.True(Ok(c, new ChooseNodeCommand { Node = n.Id }).Launch);
                var s = new Bastion.Net.EngineCampaignRules().LaunchMission(c, new Rng(seed + 100))!.Value.state;
                if (s.Run!.Unique == null) continue;
                held++;
                Assert.Equal(Tiers.Red, Tiers.Of(s.Run.Unique));
                Assert.Null(RunLoot.ArmoryUnique(s, SearchPieces.AmmoCase));
                var got = RunLoot.ArmoryUnique(s, SearchPieces.WeaponRack);
                Assert.Equal(s.Run.Unique.Id, got!.Id);
                // Taken (Events.SearchedEvent): not in another piece; out at the fight's end.
                var u = s.Units.First((x) => x.CampaignId != null);
                Events.ApplyEvent(s, new SearchedEvent { Unit = u.Id, Tile = u.Pos, Floor = new List<Gear> { got }, NextGear = s.Run.NextGear });
                Assert.True(s.Run.UniqueTaken);
                Assert.Null(RunLoot.ArmoryUnique(s, SearchPieces.GunCase));
                var copy = Events.CloneState(s);
                Assert.Equal((got.Id, true), (copy.Run!.Unique!.Id, copy.Run.UniqueTaken));
                EndFight(c, s, Outcomes.Defeat, EndReasons.Wiped);
                Assert.Contains(got.Unique!, c.Uniques!);
            }
            Assert.InRange(held, 2, 12);
        }

        [Fact(DisplayName = "N18 red: the Trade offers one 1 time in 6, at five times its price; bought, out; none if all are out")]
        public void TheTrade()
        {
            var offered = 0;
            for (var seed = 1; seed <= 60; seed++)
            {
                var c = Solo(seed);
                Start(c, seed);
                GoTo(c, NodeKinds.Trade);
                var wares = c.Run!.Stop!.Wares!;
                var unique = wares.SingleOrDefault((w) => w.Gear.Unique != null);
                if (unique == null) continue;
                offered++;
                Assert.Equal(Content.TradeCount + 1, wares.Count);
                Assert.Equal(Tiers.Priced((int)Content.ListPrice(unique.Gear.Kind, unique.Gear.Type), unique.Gear), unique.Price);
                Assert.Null(c.Uniques);
                // Bought (the room's paying apart): out.
                c.Run.Stop.Wares!.Remove(unique);
                Uniques.Out(c, unique.Gear.Unique);
                Assert.Equal(new[] { unique.Gear.Unique }, c.Uniques);
                // With all six out, none.
                var d = Solo(seed);
                d.Uniques = UniqueIds.All.ToList();
                Start(d, seed);
                GoTo(d, NodeKinds.Trade);
                Assert.DoesNotContain(d.Run!.Stop!.Wares!, (w) => w.Gear.Unique != null);
            }
            Assert.InRange(offered, 4, 20);
        }

        // ------------------------------------------------------------- in a fight

        private static Unit UnitOf(GameState s, CampaignSoldier soldier) => s.Units.First((u) => u.CampaignId == soldier.Id);

        /// <summary>A fight with the first soldier's `slot` holding unique `id`, the rest as `primary` and a machete say.</summary>
        private static (GameState S, Unit U, Unit Enemy) With(string id, string? primary = FoundWeaponIds.AssaultRifle, int seed = 3)
        {
            CampaignSoldier? soldier = null;
            var def = Uniques.Defs[id];
            var (_, s) = LaunchAt(NodeKinds.Normal, seed, (c0) =>
            {
                soldier = Soldier(c0);
                soldier.Kit!.Pack.Items.Clear();
                var slot = def.Kind == GearKinds.Vest ? KitSlots.Vest : Aim.SlotOf(Content.FoundWeapons[def.Type]);
                if (primary != null && slot != KitSlots.Primary) InSlot(c0, soldier, KitSlots.Primary, GearKinds.Weapon, primary);
                if (slot != KitSlots.Melee) InSlot(c0, soldier, KitSlots.Melee, GearKinds.Weapon, FoundWeaponIds.Machete);
                var g = InSlot(c0, soldier, slot, def.Kind, def.Type);
                g.Tier = Tiers.Red;
                g.Unique = id;
                InPack(c0, soldier, GearKinds.Mags, null, 0, 0, 2);
                InPack(c0, soldier, GearKinds.Arrows, null, 2, 0, 5);
            });
            var u = UnitOf(s, soldier!);
            var enemy = s.Units.First((x) => x.Alive && x.Team == Teams.Alien);
            enemy.Pos = new Pos { X = u.Pos.X, Y = u.Pos.Y + 1, Z = u.Pos.Z };
            if (!Flights.CanStopAt(s, enemy.Pos)) enemy.Pos = new Pos { X = u.Pos.X + 1, Y = u.Pos.Y, Z = u.Pos.Z };
            return (s, u, enemy);
        }

        /// <summary>The same with the weapon white, to compare.</summary>
        private static (GameState S, Unit U, Unit Enemy) Plain(string id, string? primary = FoundWeaponIds.AssaultRifle)
        {
            var (s, u, e) = With(id, primary);
            foreach (var g in new[] { u.Kit!.Primary, u.Kit.Pistol, u.Kit.Melee, u.Kit.Vest })
            {
                if (g == null) continue;
                g.Tier = null;
                g.Unique = null;
            }
            return (s, u, e);
        }

        [Fact(DisplayName = "N18 red: El Carnicero, +15 aim by its name and +1 damage, besides the red's +10 and +1")]
        public void TheButcher()
        {
            var (s, u, e) = With(UniqueIds.Butcher);
            var (_, u0, _) = Plain(UniqueIds.Butcher);
            var p = Aim.PreviewShot(s, u, e, new ShotOptions { Ability = AbilityIds.Slash })!;
            Assert.Contains(p.Mods, (m) => m.Label == "El Carnicero" && m.Value == 15);
            Assert.Contains(p.Mods, (m) => m.Label == Tiers.Names[Tiers.Red] && m.Value == 10);
            Assert.Equal(Aim.ShotDamageModsOf(u0, AbilityIds.Slash, false).Bonus + 2, Aim.ShotDamageModsOf(u, AbilityIds.Slash, false).Bonus);
            // Its card.
            var card = Aim.CardFor(u, u.Kit!.Melee!)!;
            var plain = Aim.CardFor(u0, u0.Kit!.Melee!)!;
            Assert.Equal(plain.Aim + 25, card.Aim);
            Assert.Equal((UniqueIds.Butcher, "El Carnicero"), (card.Weapon.Unique, card.Weapon.Name));
            Assert.Equal(plain.Weapon.Damage.Max + 2, card.Weapon.Damage.Max);
        }

        [Fact(DisplayName = "N18 red: La Viuda, +10 crit by its name; its crits make no noise")]
        public void TheWidow()
        {
            var (s, u, e) = With(UniqueIds.Widow, FoundWeaponIds.HuntingRifle);
            var (s0, u0, e0) = Plain(UniqueIds.Widow, FoundWeaponIds.HuntingRifle);
            var p = Aim.PreviewShot(s, u, e, new ShotOptions { Ability = AbilityIds.Shoot })!;
            Assert.Equal(Aim.PreviewShot(s0, u0, e0, new ShotOptions { Ability = AbilityIds.Shoot })!.Crit + 10, p.Crit);
            Assert.Contains(p.CritMods, (m) => m.Label == "La Viuda" && m.Value == 10);
            // A crit, silent; anything else, heard as ever.
            bool crit = false, loud = false;
            for (var seed = 1; seed <= 200 && !(crit && loud); seed++)
            {
                var t = Events.CloneState(s);
                var r = Exec(t, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.Shoot, Target = e.Id }, seed: seed);
                Assert.True(r.Ok, r.Error);
                var shot = r.Events!.OfType<ShotEvent>().First();
                var heard = r.Events!.OfType<NoiseEvent>().Any((n) => n.By == u.Id);
                if (shot.Result == ShotResults.Crit)
                {
                    crit = true;
                    Assert.False(heard);
                }
                else if (shot.Result != ShotResults.Miss)
                {
                    loud = true;
                    Assert.True(heard);
                }
            }
            Assert.True(crit && loud);
        }

        [Fact(DisplayName = "N18 red: La Abuela, both barrels for two shells, +2 damage; with one, one barrel")]
        public void TheGranny()
        {
            var (s, u, e) = With(UniqueIds.Granny, null);
            Assert.Equal(FoundWeaponIds.SawnOff, u.Arms!.Primary);
            var bonus = Aim.ShotDamageModsOf(u, AbilityIds.Shoot, false).Bonus;
            u.Ammo = 1;
            Assert.Equal(bonus - 2, Aim.ShotDamageModsOf(u, AbilityIds.Shoot, false).Bonus);
            u.Ammo = 2;
            e.Hp = 99;
            var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.Shoot, Target = e.Id });
            Assert.True(r.Ok, r.Error);
            Assert.Equal(0, u.Ammo);
            var (t, v, f) = With(UniqueIds.Granny, null);
            v.Ammo = 1;
            f.Hp = 99;
            Assert.True(Exec(t, new AbilityCommand { Unit = v.Id, Ability = AbilityIds.Shoot, Target = f.Id }).Ok);
            Assert.Equal(0, v.Ammo);
        }

        [Fact(DisplayName = "N18 red: La Callada, +2 damage, and reloading it takes no action")]
        public void TheQuietOne()
        {
            var (s, u, e) = With(UniqueIds.Quiet, null);
            var (_, u0, _) = Plain(UniqueIds.Quiet, null);
            Assert.Equal(FoundWeaponIds.Crossbow, u.Arms!.Primary);
            Assert.Equal(Aim.ShotDamageModsOf(u0, AbilityIds.Shoot, false).Bonus + 3, Aim.ShotDamageModsOf(u, AbilityIds.Shoot, false).Bonus);
            u.Ammo = 0;
            Assert.Equal(0, Abilities.ApNeeded(u, AbilityIds.Reload));
            u0.Ammo = 0;
            Assert.Equal(1, Abilities.ApNeeded(u0, AbilityIds.Reload));
            var ap = u.Ap;
            var r = Exec(s, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.Reload });
            Assert.True(r.Ok, r.Error);
            Assert.Equal((ap, 1), (u.Ap, u.Ammo));
        }

        [Fact(DisplayName = "N18 red: La Chivata, a kill with it gives the action back, once a turn")]
        public void TheSnitch()
        {
            var (s, u, e) = With(UniqueIds.Snitch, null);
            Assert.Equal(UniqueIds.Snitch, Uniques.Firing(u, AbilityIds.Shoot));
            for (var seed = 1; seed <= 60; seed++)
            {
                var t = Events.CloneState(s);
                t.Units.First((x) => x.Id == e.Id).Hp = 1;
                var r = Exec(t, new AbilityCommand { Unit = u.Id, Ability = AbilityIds.Shoot, Target = e.Id }, seed: seed);
                Assert.True(r.Ok, r.Error);
                if (r.Events!.OfType<ShotEvent>().First().Result == ShotResults.Miss) continue;
                var refund = r.Events!.OfType<RefundEvent>().Single();
                Assert.Equal(RefundReasons.Snitch, refund.Reason);
                Assert.True(t.Units.First((x) => x.Id == u.Id).Refunded);
                return;
            }
            Assert.Fail("no hit in 60 seeds");
        }

        [Fact(DisplayName = "N18 red: El chaleco del cabo, +1 health more; the first wound of the fight, 1 less")]
        public void TheCorporal()
        {
            var g = Uniques.Make(UniqueIds.Corporal);
            var heavy = Content.Vests[VestIds.HeavyVest];
            Assert.Equal((heavy.Hp + 3, heavy.Armor + 1), RunPack.VestOf(g));
            var (s, u, e) = With(UniqueIds.Corporal);
            u.Armor = 0;
            u.Hp = 10;
            var sim = NewSim(s);
            sim.Damage(u, 3, 0);
            Assert.Equal((8, true), (u.Hp, u.Braced));
            sim.Damage(u, 3, 0);
            Assert.Equal(5, u.Hp);
            Assert.True(Events.CloneUnit(u).Braced);
        }

        // ------------------------------------------------------------- the seventh ring

        [Fact(DisplayName = "Cuadro 240: Segunda arma and Dos manos in ring 7, 3 points; Ojo de águila and Sin dudar kept apart")]
        public void TheSeventhRing()
        {
            foreach (var (id, line, perk) in new[] { ("secondGun", SkillIds.Shooting, PerkIds.SecondGun), ("twoHands", SkillIds.Melee, PerkIds.TwoHands) })
            {
                var cell = Board.BoardCells[id];
                Assert.Equal((7, line, perk, 3), (cell.Ring, cell.Line, cell.Perk, Board.CostOf(id)));
                Assert.Null(cell.Ability);
                Assert.Null(cell.Mods);
            }
            Assert.Equal(168, Board.Cells.Count((c) => c.Id != Board.Core));
            foreach (var id in new[] { "eagleEye", "killerInstinct" })
            {
                Assert.False(Board.BoardCells.ContainsKey(id));
                Assert.Equal(id, Board.Shelved[id].Id);
                Assert.Equal(0, Board.CostOf(id));
            }
            Assert.Equal((8, 5), (Board.Shelved["eagleEye"].Mods!.GunAim, Board.Shelved["eagleEye"].Mods!.GunCrit));
            Assert.Equal(15, Board.Shelved["killerInstinct"].Mods!.MeleeAim);
        }

        [Fact(DisplayName = "Cuadro 240: a soldier with Ojo de águila from before has its 3 points back")]
        public void PointsBack()
        {
            var c = Solo(2);
            var s = Soldier(c);
            s.SkillPoints = 20;
            s.Board.AddRange(new[] { "steadyHand", "eagleEye", "killerInstinct" });
            c.Version = 32;
            var spent = Board.CostOf("steadyHand");
            Campaign.MigrateRuns(c);
            Assert.Equal(Campaign.RunsCampaignVersion, c.Version);
            Assert.Equal(new[] { "steadyHand" }, s.Board);
            Assert.Equal(20 - spent, Characteristics.SkillPointsLeft(s));
        }
    }
}
