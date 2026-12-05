#nullable enable
// N18 (Arturo, 5/12: «Quiero que los objetos tengan tier igual que en baldurs por ejemplo, Blanco-normal, verde, azul,
// amarillo/naranja y rojo (Único)»; cuadro 237, A: «+1, +2, +3» with a trait on yellow): a weapon's or a vest's level,
// what it adds, how often it comes out by chapter, and what it costs. Everything from before is white. The draws are by
// the gear's id and a seed, never the fight's dice, so nothing else found or rolled changes. The uniques (red, cuadro
// 238) are Red: their own rules in Uniques.
using System;
using System.Collections.Generic;

namespace Bastion.Engine
{
    /// <summary>Gear.Trait: a yellow's trait (N18), one of those its weapon takes (Tiers.TraitsFor).</summary>
    public static class GearTraits
    {
        /// <summary>A round more in each clip: a firearm's with clips (not the bow nor the crossbow).</summary>
        public const string ExtraRound = "extraRound";
        /// <summary>+10 crit.</summary>
        public const string Crit = "crit";
        /// <summary>Half the noise: a firearm's (the bow and the crossbow make none).</summary>
        public const string Quiet = "quiet";
        /// <summary>
        /// Ignores 1 armour. In the place of proposal A's «no se desgasta»: nothing wears in the runs (Events, `s.Run == null`),
        /// so it would do nothing.
        /// </summary>
        public const string Pierce = "pierce";

        public static readonly IReadOnlyList<string> All = new[] { ExtraRound, Crit, Quiet, Pierce };
    }

    public static class Tiers
    {
        public const int White = 0;
        public const int Green = 1;
        public const int Blue = 2;
        public const int Yellow = 3;
        /// <summary>The uniques' (cuadro 240): a yellow's numbers and a rule of their own (Uniques); never drawn here.</summary>
        public const int Red = 4;

        /// <summary>How each comes out, out of 100, by chapter (index 0 the first): white, green, blue, yellow.</summary>
        public static readonly IReadOnlyList<IReadOnlyList<int>> Odds = new[]
        {
            new[] { 70, 25, 5, 0 },
            new[] { 50, 30, 15, 5 },
            new[] { 35, 35, 20, 10 },
        };

        /// <summary>A weapon's aim, by tier (white to red).</summary>
        public static readonly IReadOnlyList<int> AimBy = new[] { 0, 5, 5, 10, 10 };
        /// <summary>A weapon's damage, by tier.</summary>
        public static readonly IReadOnlyList<int> DamageBy = new[] { 0, 0, 1, 1, 1 };
        /// <summary>A vest's health more, by tier.</summary>
        public static readonly IReadOnlyList<int> VestHpBy = new[] { 0, 1, 2, 2, 2 };
        /// <summary>A vest's armour more, by tier.</summary>
        public static readonly IReadOnlyList<int> VestArmorBy = new[] { 0, 0, 0, 1, 1 };
        /// <summary>The price, by tier, times the list's: buying, and selling (still the half of it; a unique's, never).</summary>
        public static readonly IReadOnlyList<double> PriceBy = new[] { 1.0, 1.5, 2.0, 3.0, 5.0 };

        public const int TraitCrit = 10;
        public const int TraitPierce = 1;
        public const int TraitRounds = 1;

        /// <summary>The tiers' names, white to red. Lore: provisional.</summary>
        public static readonly IReadOnlyList<string> Names = new[] { "Corriente", "Buena", "Fina", "Rara", "Única" };

        /// <summary>A trait's line for the card. Lore: provisional.</summary>
        public static readonly IReadOnlyDictionary<string, string> TraitLines = new Dictionary<string, string>
        {
            [GearTraits.ExtraRound] = "Una bala más en cada cargador.",
            [GearTraits.Crit] = "+10 de crítico.",
            [GearTraits.Quiet] = "Hace la mitad de ruido.",
            [GearTraits.Pierce] = "Ignora 1 de blindaje.",
        };

        /// <summary>A gear's tier, White to Red; white without one.</summary>
        public static int Of(Gear? g)
        {
            return g?.Tier is int t ? Math.Max(White, Math.Min(Red, t)) : White;
        }

        /// <summary>A gear's trait, a yellow's only.</summary>
        public static string? TraitOf(Gear? g)
        {
            return Of(g) == Yellow ? g!.Trait : null;
        }

        /// <summary>
        /// Whether a gear of `kind` and `type` has a tier: a weapon found or bought (firearms, the pistol, the blades; not the
        /// knife, everyone's) and a vest. Not what is spent (the belt's things, medicines, magazines, arrows) nor the mods.
        /// </summary>
        public static bool Graded(string kind, string? type)
        {
            if (kind == GearKinds.Vest) return type != null && Content.Vests.ContainsKey(type);
            return kind == GearKinds.Weapon && type != null && type != FoundWeaponIds.Knife && Content.FoundWeapons.ContainsKey(type);
        }

        /// <summary>The traits a yellow of `g` may have: a blade's and a bow's, crit and pierce; a firearm's, the four; a vest, none.</summary>
        public static IReadOnlyList<string> TraitsFor(Gear g)
        {
            var def = Content.GearWeapon(g);
            if (def == null) return new string[0];
            if (def.Slot == FoundWeaponSlots.Melee || Content.Weapons[def.Weapon].Arrows) return new[] { GearTraits.Crit, GearTraits.Pierce };
            return GearTraits.All;
        }

        /// <summary>
        /// Gives a new gear its tier by `chapter`'s odds, `up` tiers higher (La llave's armoury, the Saqueadores' cache, a
        /// military shop: one), yellow at most; a yellow its trait. By `seed` and the gear's id, not the fight's dice. A gear
        /// with a tier already, or one not graded, is left as it is.
        /// </summary>
        public static void Grade(Gear g, int chapter, int seed, int up = 0)
        {
            if (g.Tier != null || !Graded(g.Kind, g.Type)) return;
            var odds = Odds[Math.Max(0, Math.Min(Odds.Count - 1, chapter - 1))];
            var roll = Draw(seed, g.Id, 0x71e5u) % 100;
            var tier = White;
            for (var sum = 0; tier < odds.Count; tier++)
            {
                sum += odds[tier];
                if (roll < sum) break;
            }
            tier = Math.Min(Yellow, Math.Min(odds.Count - 1, tier) + up);
            if (tier == White) return;
            g.Tier = tier;
            var traits = TraitsFor(g);
            if (tier == Yellow && traits.Count > 0) g.Trait = traits[Draw(seed, g.Id, 0x7a17u) % traits.Count];
        }

        /// <summary>A number from `seed`, a gear's id and `salt` (FNV-1a over the id).</summary>
        private static int Draw(int seed, string id, uint salt)
        {
            unchecked
            {
                var h = 2166136261u ^ salt;
                foreach (var ch in id)
                {
                    h ^= ch;
                    h *= 16777619u;
                }
                h ^= (uint)seed;
                h *= 2654435761u;
                return (int)((h >> 8) & 0x7fffff);
            }
        }

        /// <summary>What a gear of the list's `price` costs with its tier, rounded down to 5 above the list's.</summary>
        public static int Priced(int price, Gear? g)
        {
            var t = Of(g);
            return t == White ? price : (int)Math.Floor(price * PriceBy[t] / 5) * 5;
        }

        // ------------------------------------------------------------------ in a fight

        /// <summary>
        /// The gear `ability` fires or strikes with, in a run's fight (Unit.Kit): the blade at the belt, the weapon in the hand,
        /// or the pistol (with nothing in the hand, the main one). Null outside the runs, or for what fires nothing of the kit.
        /// </summary>
        public static Gear? Firing(Unit u, string ability)
        {
            var kit = u.Kit;
            if (kit == null || u.Arms == null) return null;
            var weapon = Content.AttackWeapon(u, ability);
            if (weapon.Melee) return ability == AbilityIds.Offhand ? kit.Pistol : kit.Melee;
            if (Content.FiresPrimary(u, ability)) return kit.Primary;
            if (Content.FiresPistolSlot(u, ability)) return kit.Pistol;
            return null;
        }

        /// <summary>The aim the tier of what `ability` fires gives.</summary>
        public static int AimOf(Unit u, string ability) => AimBy[Of(Firing(u, ability))];

        /// <summary>The damage the tier of what `ability` fires gives.</summary>
        public static int DamageOf(Unit u, string ability) => DamageBy[Of(Firing(u, ability))];

        /// <summary>Whether what `ability` fires is a yellow with `trait`.</summary>
        public static bool Has(Unit u, string ability, string trait) => TraitOf(Firing(u, ability)) == trait;

        /// <summary>A vest's health and armour more by its tier (and El chaleco del cabo's own).</summary>
        public static (int Hp, int Armor) VestOf(Gear? g)
        {
            var t = g?.Kind == GearKinds.Vest ? Of(g) : White;
            var own = t == Red && Uniques.Of(g) is string id ? Uniques.Defs[id].Hp : 0;
            return (VestHpBy[t] + own, VestArmorBy[t]);
        }
    }
}
