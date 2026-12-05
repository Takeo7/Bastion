#nullable enable
// N18, the red (Arturo, 5/12: «rojo (Único)»; cuadro 240: «Sí, estos seis»): six weapons and a vest of their own, each with
// a rule of its own besides a yellow's numbers (Tiers.Red). Each comes out once in a game at most (CampaignState.Uniques):
// the boss of each chapter leaves one, La llave's armoury holds one 1 time in 4, the Trade offers one 1 time in 6 at five
// times the price; never sold. Their ids are their own ("unique-widow"), not the campaign's counter: nothing else's moves.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Engine
{
    /// <summary>Gear.Unique: which of the six.</summary>
    public static class UniqueIds
    {
        /// <summary>«La Viuda», a hunting rifle: +10 crit, and its crits make no noise.</summary>
        public const string Widow = "widow";
        /// <summary>«La Abuela», a sawn-off: both barrels, +2 damage for two shells (with one left, one barrel).</summary>
        public const string Granny = "granny";
        /// <summary>«La Callada», a crossbow: +2 damage, and reloading it takes no action.</summary>
        public const string Quiet = "quiet";
        /// <summary>«La Chivata», a pistol: a kill with it gives the action back, once a turn.</summary>
        public const string Snitch = "snitch";
        /// <summary>«El Carnicero», a machete: +15 aim and +1 damage.</summary>
        public const string Butcher = "butcher";
        /// <summary>«El chaleco del cabo», a vest with plates: +1 health, and the first wound of each fight does 1 less.</summary>
        public const string Corporal = "corporal";

        public static readonly IReadOnlyList<string> All = new[] { Widow, Granny, Quiet, Snitch, Butcher, Corporal };
    }

    public sealed class UniqueDef
    {
        public string Id { get; set; } = "";
        /// <summary>Its name. Lore: provisional.</summary>
        public string Name { get; set; } = "";
        public string Kind { get; set; } = ""; // GearKinds
        public string Type { get; set; } = ""; // FoundWeaponIds, VestIds
        /// <summary>What it does besides a yellow's numbers, for its card. Lore: provisional.</summary>
        public string Line { get; set; } = "";
        public int Aim { get; set; }
        public int Crit { get; set; }
        /// <summary>Damage more; the Abuela's only with both barrels (Uniques.DamageOf).</summary>
        public int Damage { get; set; }
        /// <summary>A vest's health more.</summary>
        public int Hp { get; set; }
    }

    public static class Uniques
    {
        public static readonly IReadOnlyDictionary<string, UniqueDef> Defs = new Dictionary<string, UniqueDef>
        {
            [UniqueIds.Widow] = new UniqueDef { Id = UniqueIds.Widow, Name = "La Viuda", Kind = GearKinds.Weapon, Type = FoundWeaponIds.HuntingRifle, Crit = 10, Line = "+10 de crítico. Sus críticos no hacen ruido." },
            [UniqueIds.Granny] = new UniqueDef { Id = UniqueIds.Granny, Name = "La Abuela", Kind = GearKinds.Weapon, Type = FoundWeaponIds.SawnOff, Damage = 2, Line = "Con dos cartuchos o más, dispara los dos cañones: +2 de daño, y gasta dos." },
            [UniqueIds.Quiet] = new UniqueDef { Id = UniqueIds.Quiet, Name = "La Callada", Kind = GearKinds.Weapon, Type = FoundWeaponIds.Crossbow, Damage = 2, Line = "+2 de daño. Recargarla no gasta acción." },
            [UniqueIds.Snitch] = new UniqueDef { Id = UniqueIds.Snitch, Name = "La Chivata", Kind = GearKinds.Weapon, Type = FoundWeaponIds.Pistol, Line = "Abatir con ella devuelve una acción, una vez por turno." },
            [UniqueIds.Butcher] = new UniqueDef { Id = UniqueIds.Butcher, Name = "El Carnicero", Kind = GearKinds.Weapon, Type = FoundWeaponIds.Machete, Aim = 15, Damage = 1, Line = "+15 de puntería y +1 de daño." },
            [UniqueIds.Corporal] = new UniqueDef { Id = UniqueIds.Corporal, Name = "El chaleco del cabo", Kind = GearKinds.Vest, Type = VestIds.HeavyVest, Hp = 1, Line = "+1 de salud, y {+−1 de daño} al primer golpe que te llega en cada combate." },
        };

        /// <summary>La llave's armoury holds one 1 time in so many.</summary>
        public const int ArmoryIn = 4;
        /// <summary>The Trade offers one 1 time in so many.</summary>
        public const int TradeIn = 6;
        /// <summary>The Abuela's shells a shot with both barrels spends.</summary>
        public const int BothBarrelsRounds = 2;

        /// <summary>A gear's unique, or null.</summary>
        public static string? Of(Gear? g)
        {
            return g?.Unique != null && Defs.ContainsKey(g.Unique) ? g.Unique : null;
        }

        /// <summary>The unique `id`'s gear: red, mounted as its weapon is found (FoundWeaponDef.Mod).</summary>
        public static Gear Make(string id)
        {
            var def = Defs[id];
            var mod = def.Kind == GearKinds.Weapon ? Content.FoundWeapons[def.Type].Mod : null;
            return new Gear { Id = $"unique-{id}", Kind = def.Kind, Type = def.Type, Count = 1, Mods = mod != null ? new List<string> { mod } : null, Tier = Tiers.Red, Unique = id };
        }

        /// <summary>
        /// The unique to come out at `key` (a stop's, a fight's) by the run's seed, among those not out in the game yet nor on
        /// offer now; null with none left.
        /// </summary>
        public static string? Next(CampaignState c, string key)
        {
            var offered = c.Run?.Stop?.Wares?.Select((w) => w.Gear.Unique).Where((u) => u != null).ToList() ?? new List<string?>();
            var left = UniqueIds.All.Where((id) => !(c.Uniques?.Contains(id) ?? false) && !offered.Contains(id)).ToList();
            if (left.Count == 0) return null;
            return left[Draw(c.Run?.Seed ?? 0, key, 0x0e1au) % left.Count];
        }

        /// <summary>Whether a 1 in `n` comes out at `key`, by the run's seed.</summary>
        public static bool OneIn(CampaignState c, string key, int n) => Draw(c.Run?.Seed ?? 0, key, 0x1a2bu) % n == 0;

        /// <summary>`id` out in the game: it doesn't come out again.</summary>
        public static void Out(CampaignState c, string? id)
        {
            if (id == null) return;
            c.Uniques ??= new List<string>();
            if (!c.Uniques.Contains(id)) c.Uniques.Add(id);
        }

        /// <summary>A number from `seed`, `key` and `salt` (FNV-1a over the key), as Tiers'.</summary>
        private static int Draw(int seed, string key, uint salt)
        {
            unchecked
            {
                var h = 2166136261u ^ salt;
                foreach (var ch in key)
                {
                    h ^= ch;
                    h *= 16777619u;
                }
                h ^= (uint)seed;
                h *= 2654435761u;
                return (int)((h >> 8) & 0x7fffff);
            }
        }

        // ------------------------------------------------------------------ in a fight

        /// <summary>The unique `ability` fires or strikes with (Tiers.Firing), or null.</summary>
        public static string? Firing(Unit u, string ability) => Of(Tiers.Firing(u, ability));

        /// <summary>The aim more the unique gives (El Carnicero's).</summary>
        public static int AimOf(Unit u, string ability) => Firing(u, ability) is string id ? Defs[id].Aim : 0;

        /// <summary>The crit more the unique gives (La Viuda's).</summary>
        public static int CritOf(Unit u, string ability) => Firing(u, ability) is string id ? Defs[id].Crit : 0;

        /// <summary>The damage more the unique gives: the Abuela's with both barrels only.</summary>
        public static int DamageOf(Unit u, string ability)
        {
            var id = Firing(u, ability);
            if (id == null) return 0;
            if (id == UniqueIds.Granny && !BothBarrels(u, ability)) return 0;
            return Defs[id].Damage;
        }

        /// <summary>Whether La Abuela fires both barrels now: two shells in it at least.</summary>
        public static bool BothBarrels(Unit u, string ability)
        {
            return Firing(u, ability) == UniqueIds.Granny && Content.RoundsOf(u, ability) >= BothBarrelsRounds;
        }

        /// <summary>Whether a crit of `ability` makes no noise (La Viuda).</summary>
        public static bool SilentCrit(Unit u, string ability) => Firing(u, ability) == UniqueIds.Widow;

        /// <summary>Whether a kill with `ability` gives the action back (La Chivata), once a turn as Implacable's.</summary>
        public static bool Refunds(Unit u, string ability) => Firing(u, ability) == UniqueIds.Snitch;

        /// <summary>Whether a reload now fills La Callada (Content.ReloadsMain's choice): no action for it.</summary>
        public static bool FreeReload(Unit u)
        {
            var kit = u.Kit;
            if (kit == null) return false;
            return Of(Content.ReloadsMain(u) ? kit.Primary : kit.Pistol) == UniqueIds.Quiet;
        }

        /// <summary>Whether the vest takes 1 off this wound: El chaleco del cabo's first of the fight.</summary>
        public static bool Braces(Unit u) => u.Braced != true && Of(u.Kit?.Vest) == UniqueIds.Corporal;
    }
}
