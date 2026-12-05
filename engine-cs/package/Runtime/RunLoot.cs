#nullable enable
// What a run's fight turns up (H3; new in C#): today's rolls (Looting) as gear, and where it goes, the searcher's pack
// or the floor at its feet. Supplies grow a quarter a row and half as much again with a modifier; nothing else does.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Engine
{
    public static class RunLoot
    {
        /// <summary>A vest on a policeman's or a soldier's body, or in a police car's boot: one time in so many out of 100.</summary>
        public const int VestChance = 15;
        /// <summary>One vest in so many is a heavy one.</summary>
        public const int HeavyIn = 5;

        /// <summary>What a row and a modifier make the supplies: ×(1 + 0.25·(row − 1)), ×1.5 with any modifier (an event's too).</summary>
        /// <remarks>A bench's multiplier too (Runs.Tuning.SuppliesScale), when one is set.</remarks>
        public static double SuppliesScale(RunFight run)
        {
            // N9: and the game's level's share (RunFight.Loot).
            var scale = (1 + 0.25 * (run.Row - 1)) * (run.Modifier != null || run.Added != null ? 1.5 : 1) * (run.Loot ?? 1);
            return Runs.Tuning.IsSet ? scale * Runs.Tuning.Current.SuppliesScale : scale;
        }

        /// <summary>New gear for a fight: its ids go on from the fight's counter (RunFight.NextGear), which `Next` keeps.</summary>
        public sealed class Maker
        {
            public int Next { get; set; }
            /// <summary>N18: whether a weapon or a vest made gets its tier (Tiers.Grade), by Chapter and Seed, Up tiers higher.</summary>
            public bool Grades { get; set; }
            public int Chapter { get; set; } = 1;
            public int Seed { get; set; }
            public int Up { get; set; }

            public Maker(int next)
            {
                Next = next;
            }

            /// <summary>`count` of it, in piles of Content.PileOf at most.</summary>
            public List<Gear> Make(string kind, string? type, int count = 1, List<string>? mods = null)
            {
                var pile = Content.PileOf(kind, type);
                var out_ = new List<Gear>();
                for (var left = count; left > 0; left -= pile)
                {
                    var g = new Gear { Id = $"g{++Next}", Kind = kind, Type = type, Count = Math.Min(pile, left), Mods = mods != null && mods.Count > 0 ? new List<string>(mods) : null };
                    if (Grades) Tiers.Grade(g, Chapter, Seed, Up);
                    out_.Add(g);
                }
                return out_;
            }
        }

        /// <summary>
        /// N18: a maker for what a run's fight turns up, with its tiers: the run's chapter and seed, `up` tiers higher
        /// (La llave's armoury, the Saqueadores' stash, a military tent: GradedUp).
        /// </summary>
        public static Maker Finds(GameState s, int up = 0)
        {
            return new Maker(s.Run!.NextGear) { Grades = true, Chapter = s.Run.Chapter ?? 1, Seed = s.Run.Seed ?? 0, Up = up };
        }

        /// <summary>
        /// N18 (cuadro 237): the places whose weapons and vests come a tier higher: La llave's armoury (its racks, lockers and
        /// cases in a fight with the armoury), the Saqueadores' stash, a military tent.
        /// </summary>
        public static int GradedUp(GameState s, string? box)
        {
            if (box == null || s.Run == null) return 0;
            if (box == SearchPieces.TentMilitary) return 1;
            if (box == SearchPieces.StashCrate && s.Run.NodeKind == NodeKinds.Raiders) return 1;
            if (ArmoryPiece(s, box)) return 1;
            return 0;
        }

        /// <summary>Whether `box` is one of La llave's armoury's pieces: a rack, a locker or a case, in a fight with the armoury.</summary>
        public static bool ArmoryPiece(GameState s, string? box)
        {
            return s.Mission.KeyArmory == true && (box == SearchPieces.WeaponRack || box == SearchPieces.WeaponLocker || box == SearchPieces.GunCase);
        }

        /// <summary>
        /// N18, the red: the unique La llave's armoury holds (RunFight.Unique), in the first of its pieces searched; null for
        /// another box, or with none or taken.
        /// </summary>
        public static Gear? ArmoryUnique(GameState s, string? box)
        {
            var unique = s.Run?.Unique;
            return unique != null && s.Run!.UniqueTaken != true && ArmoryPiece(s, box) ? Gears.CloneGear(unique) : null;
        }

        /// <summary>
        /// Today's find (Looting) as gear: supplies as supplies, scaled; only the runs' belt things (Content.BeltItems);
        /// medicines; rations as a few supplies; parts as a magazine half the time; a weapon as found, with its improvement and
        /// no wear; an improvement; magazines.
        /// </summary>
        public static List<Gear> GearOf(Loot? l, RunFight run, Rng rng, Maker maker)
        {
            var out_ = new List<Gear>();
            if (l == null) return out_;
            var scale = SuppliesScale(run);
            int Scaled(int n) => Math.Max(1, (int)Js.Round(n * scale));
            if ((l.Supplies ?? 0) > 0) out_.AddRange(maker.Make(GearKinds.Supplies, null, Scaled(l.Supplies!.Value)));
            if (!string.IsNullOrEmpty(l.Item) && Content.BeltItems.Contains(l.Item!)) out_.AddRange(maker.Make(GearKinds.Item, l.Item, l.Count ?? 1));
            if ((l.Medicines ?? 0) > 0) out_.AddRange(maker.Make(GearKinds.Medicine, null, l.Medicines!.Value));
            if ((l.Food ?? 0) > 0) out_.AddRange(maker.Make(GearKinds.Supplies, null, Scaled(l.Food!.Value)));
            if ((l.Parts ?? 0) > 0 && rng.Int(2) == 0) out_.AddRange(maker.Make(GearKinds.Mags, null));
            if (!string.IsNullOrEmpty(l.Weapon) && Content.IsGear(GearKinds.Weapon, l.Weapon)) out_.AddRange(maker.Make(GearKinds.Weapon, l.Weapon, 1, l.Mods));
            if (!string.IsNullOrEmpty(l.Mod)) out_.AddRange(maker.Make(GearKinds.Mod, l.Mod, l.Count ?? 1));
            if ((l.Mags ?? 0) > 0) out_.AddRange(maker.Make(GearKinds.Mags, null, l.Mags!.Value));
            // Arco y ballesta (cuadro 102): arrows, ArrowsPile to a cell.
            if ((l.Arrows ?? 0) > 0) out_.AddRange(maker.Make(GearKinds.Arrows, null, l.Arrows!.Value));
            return out_;
        }

        /// <summary>
        /// What a map that is one building gives more when a search finds something (H9-INTERIORES.md, «lo que más da cada
        /// uno»): half the time, one of its own: the offices, supplies or a weapon's improvement; the shed, a magazine, an
        /// improvement or supplies; the plaza, supplies or a belt's thing; the camping, a little of everything. Nothing
        /// anywhere else: the police station's and the pharmacy's are their furniture's now, searched piece by piece (G19,
        /// cuadro 67: its armoury, its lockers; the pharmacy's shelves), as the hospital's are. Never on a piece's search.
        /// </summary>
        public static List<Gear> SiteExtra(string? site, RunFight run, Rng rng, Maker maker)
        {
            var out_ = new List<Gear>();
            if (site != Sites.Offices && site != Sites.Shed && site != Sites.Plaza && site != Sites.Camping) return out_;
            if (rng.Int(2) != 0) return out_;
            // The camping: a little of everything (its food is supplies, GearOf).
            if (site == Sites.Camping)
            {
                var roll = rng.Int(5);
                if (roll == 0) out_.AddRange(maker.Make(GearKinds.Supplies, null, Math.Max(1, (int)Js.Round(rng.Range(5, 12) * SuppliesScale(run)))));
                else if (roll == 1) out_.AddRange(maker.Make(GearKinds.Medicine, null));
                else if (roll == 2) out_.AddRange(maker.Make(GearKinds.Item, rng.Pick(Content.BeltItems)));
                else if (roll == 3) out_.AddRange(maker.Make(GearKinds.Mags, null));
                else out_.AddRange(maker.Make(GearKinds.Mod, rng.Pick(WeaponModIds.All)));
                return out_;
            }
            if (site == Sites.Plaza)
            {
                if (rng.Int(2) == 0) out_.AddRange(maker.Make(GearKinds.Supplies, null, Math.Max(1, (int)Js.Round(rng.Range(5, 12) * SuppliesScale(run)))));
                else out_.AddRange(maker.Make(GearKinds.Item, rng.Pick(Content.BeltItems)));
                return out_;
            }
            var pick = rng.Int(site == Sites.Offices ? 2 : 3);
            var what = site == Sites.Offices ? (pick == 0 ? GearKinds.Supplies : GearKinds.Mod) : pick == 0 ? GearKinds.Mags : pick == 1 ? GearKinds.Mod : GearKinds.Supplies;
            if (what == GearKinds.Supplies) out_.AddRange(maker.Make(GearKinds.Supplies, null, Math.Max(1, (int)Js.Round(rng.Range(5, 12) * SuppliesScale(run)))));
            else if (what == GearKinds.Mod) out_.AddRange(maker.Make(GearKinds.Mod, rng.Pick(WeaponModIds.All)));
            else out_.AddRange(maker.Make(GearKinds.Mags, null));
            return out_;
        }

        /// <summary>The good weapons a Guarida's box and a boss give (H5, H6): one of these, with its improvement.</summary>
        public static readonly IReadOnlyList<string> GoodWeapons = new[] { FoundWeaponIds.ScopedRifle, FoundWeaponIds.HuntingRifle };

        /// <summary>One of GoodWeapons at random, mounted as found (FoundWeaponDef.Mod).</summary>
        public static List<Gear> GoodWeapon(Rng rng, Maker maker)
        {
            var kind = rng.Pick(GoodWeapons);
            var mod = Content.FoundWeapons[kind].Mod;
            return maker.Make(GearKinds.Weapon, kind, 1, mod != null ? new List<string> { mod } : null);
        }

        /// <summary>A Guarida's box (H5): 80–120 § and a good weapon.</summary>
        public const int LairMin = 80;
        public const int LairMax = 120;

        public static List<Gear> LairOf(Rng rng, Maker maker)
        {
            var found = maker.Make(GearKinds.Supplies, null, rng.Range(LairMin, LairMax));
            found.AddRange(GoodWeapon(rng, maker));
            return found;
        }

        /// <summary>A vest now and then (VestChance; a heavy one in HeavyIn), where the police or the army left one; `chance` in 100 (a locker's, G19: 100).</summary>
        public static List<Gear> VestOf(Rng rng, Maker maker, int chance = VestChance)
        {
            if (chance < 100 && rng.Int(100) >= chance) return new List<Gear>();
            return maker.Make(GearKinds.Vest, rng.Int(HeavyIn) == 0 ? VestIds.HeavyVest : VestIds.Vest);
        }

        /// <summary>
        /// Where what was found goes: onto the equal piles in `pack` as far as they take, the rest where it first fits; what
        /// doesn't, at the searcher's feet. Each entry of `packed` is laid where it says, or poured onto the pile lying there.
        /// </summary>
        public static (List<Placed> Packed, List<Gear> Floor) Stow(GearGrid pack, IReadOnlyList<Gear> found)
        {
            var trial = Gears.CloneGrid(pack);
            var packed = new List<Placed>();
            var floor = new List<Gear>();
            foreach (var g in found)
            {
                var left = g.Count;
                foreach (var p in trial.Items)
                {
                    if (left == 0) break;
                    if (!Gears.SamePile(p.Gear, g)) continue;
                    var n = Math.Min(Gears.Room(p.Gear), left);
                    if (n == 0) continue;
                    p.Gear.Count += n;
                    left -= n;
                    packed.Add(new Placed { Gear = new Gear { Id = g.Id, Kind = g.Kind, Type = g.Type, Count = n }, X = p.X, Y = p.Y, Turned = p.Turned });
                }
                if (left == 0) continue;
                var rest = Gears.CloneGear(g);
                rest.Count = left;
                var at = Gears.FirstFit(trial, rest);
                if (at == null)
                {
                    floor.Add(rest);
                    continue;
                }
                trial.Items.Add(new Placed { Gear = Gears.CloneGear(rest), X = at.X, Y = at.Y, Turned = at.Turned });
                packed.Add(new Placed { Gear = rest, X = at.X, Y = at.Y, Turned = at.Turned });
            }
            return (packed, floor);
        }

        /// <summary>
        /// A search's gear arrives (SearchedEvent, RoomSearchedEvent): into `u`'s pack as `packed` says, the rest on the floor
        /// at its feet, and the counter where the host left it.
        /// </summary>
        public static void Receive(GameState s, Unit u, List<Placed>? packed, List<Gear>? floor, int? next)
        {
            if (u.Pack != null)
            {
                foreach (var p in packed ?? new List<Placed>())
                {
                    var there = Gears.At(u.Pack, p.X, p.Y);
                    if (there != null && there.X == p.X && there.Y == p.Y && Gears.SamePile(there.Gear, p.Gear)) there.Gear.Count += p.Gear.Count;
                    else u.Pack.Items.Add(new Placed { Gear = Gears.CloneGear(p.Gear), X = p.X, Y = p.Y, Turned = p.Turned });
                }
            }
            foreach (var g in floor ?? new List<Gear>()) (s.FloorGear ??= new List<DroppedGear>()).Add(new DroppedGear { Gear = Gears.CloneGear(g), Pos = Events.CopyPos(u.Pos) });
            if (s.Run != null && next != null) s.Run.NextGear = Math.Max(s.Run.NextGear, next.Value);
            RunPack.SyncMags(u);
        }
    }
}
