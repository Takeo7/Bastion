#nullable enable
// content.ts: gameplay data. Combat numbers mirror XCOM 2's defaults (XComGameCore.ini /
// XComGameData_*.ini) converted to tiles (1 tile = 1.5 m), so the game "feels"
// like the original before we start tuning our own values.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Engine
{
    /// <summary>content.ts RangeTable: `keyof typeof RANGE_TABLES`.</summary>
    public static class RangeTableIds
    {
        public const string Short = "short";
        public const string Medium = "medium";
        public const string Long = "long";
        public const string None = "none";
        /// <summary>The same at any distance (M8, Arturo 23/11: only the precision rifle loses aim close): the crossbow's.</summary>
        public const string Flat = "flat";

        public static readonly IReadOnlyList<string> All = new[] { Short, Medium, Long, None, Flat };
    }

    /// <summary>content.ts WeaponId.</summary>
    public static class WeaponIds
    {
        public const string Rifle = "rifle";
        public const string Shotgun = "shotgun";
        public const string Cannon = "cannon";
        public const string Sniper = "sniper";
        public const string Pistol = "pistol";
        public const string Sword = "sword";
        public const string Knife = "knife";
        // Found in the field (Ana's notes, 29/10): a frying pan, a bat, a crowbar and a chainsaw.
        public const string Pan = "pan";
        public const string Bat = "bat";
        public const string Crowbar = "crowbar";
        public const string Chainsaw = "chainsaw";
        // And Ana's of 2/11 (#5 of her third report): a katana, a sword, a rake and a stick.
        public const string Katana = "katana";
        public const string Longsword = "longsword";
        public const string Rake = "rake";
        public const string Stick = "stick";
        public const string TrooperRifle = "trooperRifle";
        public const string TurretGun = "turretGun";
        public const string OfficerRifle = "officerRifle";
        public const string XenoPistol = "xenoPistol";
        public const string LancerRifle = "lancerRifle";
        public const string StunLance = "stunLance";
        public const string MecCannon = "mecCannon";
        public const string SectoidPistol = "sectoidPistol";
        public const string Claws = "claws";
        public const string FragGrenade = "fragGrenade";
        public const string MicroMissiles = "microMissiles";
        public const string BloaterBurst = "bloaterBurst";
        /// <summary>El Toro's fists (H6): the Mazazo.</summary>
        public const string BruteFists = "bruteFists";
        /// <summary>
        /// The bolt-action rifle's own (T14, Arturo 18/11: «solo tiene un disparo y sin embargo ataca como si fuese un rifle
        /// de asalto»): one round a shot, the assault rifle's figures otherwise (FoundWeaponIds.HuntingRifle).
        /// </summary>
        public const string HuntingRifle = "huntingRifle";
        /// <summary>
        /// Arco y ballesta (Arturo, cuadros 101–106; .dev-snapshots/gameplay/g23/ARCO-Y-BALLESTA.md): silent long arms that
        /// fire arrows (WeaponDef.Arrows, GearKinds.Arrows). The crossbow strong, a bolt loaded and an action to reload; the
        /// bow (the recurve) quick, never reloaded, an arrow from the pack each shot. The Cazador's is the crossbow.
        /// </summary>
        public const string Crossbow = "crossbow";
        public const string Bow = "bow";

        public static readonly IReadOnlyList<string> All = new[]
        {
            Rifle, Shotgun, Cannon, Sniper, Pistol, Sword, Knife, Pan, Bat, Crowbar, Chainsaw, TrooperRifle, TurretGun,
            OfficerRifle, XenoPistol, LancerRifle, StunLance, MecCannon, SectoidPistol, Claws, FragGrenade, MicroMissiles,
            BloaterBurst, Katana, Longsword, Rake, Stick, BruteFists, HuntingRifle, Crossbow, Bow,
        };
    }

    /// <summary>Content.ReachTiles (T23): the tiles a weapon is best at, From–To, and the most it reaches, Max.</summary>
    public sealed class WeaponReach
    {
        public int From { get; set; }
        public int To { get; set; }
        public int Max { get; set; }
    }

    public sealed class WeaponDef
    {
        public string Id { get; set; } = ""; // WeaponIds
        public string Name { get; set; } = "";
        public int Damage { get; set; }
        public int Spread { get; set; }
        /// <summary>Percent chance of +1 damage.</summary>
        public int PlusOne { get; set; }
        public int CritDamage { get; set; }
        /// <summary>0 means the weapon never needs ammo (pistols, blades, explosives).</summary>
        public int Clip { get; set; }
        public int Aim { get; set; }
        public int Crit { get; set; }
        public string Range { get; set; } = ""; // RangeTableIds
        /// <summary>Armour removed per hit.</summary>
        public int Shred { get; set; }
        /// <summary>Action points needed to fire (sniper rifles need both).</summary>
        public int ApCost { get; set; }
        public bool Melee { get; set; }
        /// <summary>Rounds shown per shot — purely visual.</summary>
        public int Burst { get; set; }
        /// <summary>Noise radius in tiles of an attack or a blast with it (docs/FASE2.md).</summary>
        public int Noise { get; set; }
        /// <summary>
        /// Arco y ballesta (cuadros 101–103): it fires arrows (GearKinds.Arrows). With a clip (the crossbow) reloading takes one
        /// from the pack instead of a magazine; without (the bow), every shot does. A hit leaves it in the body (Unit.ArrowsIn), and
        /// a kill nobody else sees keeps the squad hidden (Rules.Attack).
        /// </summary>
        public bool Arrows { get; set; }
    }

    // ---------------------------------------------------------------- abilities

    /// <summary>content.ts AbilityTarget.</summary>
    public static class AbilityTargets
    {
        public const string Enemy = "enemy";
        public const string Melee = "melee";
        public const string Ally = "ally";
        public const string Tile = "tile";
        public const string Self = "self";
        public const string Corpse = "corpse";

        public static readonly IReadOnlyList<string> All = new[] { Enemy, Melee, Ally, Tile, Self, Corpse };
    }

    /// <summary>AbilityDef.weapon: `'primary' | 'secondary' | 'melee'`.</summary>
    public static class AbilityWeapons
    {
        public const string Primary = "primary";
        public const string Secondary = "secondary";
        public const string Melee = "melee";

        public static readonly IReadOnlyList<string> All = new[] { Primary, Secondary, Melee };
    }

    public sealed class AbilityDef
    {
        public string Id { get; set; } = ""; // AbilityIds
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Target { get; set; } = ""; // AbilityTargets
        /// <summary>Action points it needs; 0 = free action (the unit still needs actions left).</summary>
        public int Ap { get; set; }
        public bool EndsTurn { get; set; }
        public string? Charge { get; set; } // ChargeIds
        /// <summary>Turns before it can be used again.</summary>
        public int? Cooldown { get; set; }
        /// <summary>Tiles, for tile, ally, corpse and psionic abilities.</summary>
        public double? Range { get; set; }
        /// <summary>Blast radius in tiles.</summary>
        public double? Radius { get; set; }
        /// <summary>Weapon whose damage an area ability uses.</summary>
        public string? Explosive { get; set; } // WeaponIds
        /// <summary>Attack variants: which weapon fires and how the shot changes.</summary>
        public string? Weapon { get; set; } // AbilityWeapons
        public int? Aim { get; set; }
        public double? DamageMult { get; set; }
        public int? DamageBonus { get; set; }
        /// <summary>Rounds it needs in the clip.</summary>
        public int? Ammo { get; set; }
        /// <summary>Psionic: the victim's will resists it.</summary>
        public bool? Psi { get; set; }
        /// <summary>
        /// Noise radius in tiles when it isn't its weapon's (docs/FASE2.md; see
        /// abilities.ts noiseOf). Heard where it lands for tile abilities, where the
        /// user stands for the rest.
        /// </summary>
        public int? Noise { get; set; }
    }

    // ------------------------------------------------------------------ items

    /// <summary>FoundWeaponDef.slot: `'primary' | 'melee'`.</summary>
    public static class FoundWeaponSlots
    {
        public const string Primary = "primary";
        public const string Melee = "melee";
        /// <summary>The pistol at the side (Arturo, 1/11), beside the weapon in the hand or as the only gun.</summary>
        public const string Sidearm = "sidearm";

        public static readonly IReadOnlyList<string> All = new[] { Primary, Melee, Sidearm };
    }

    public sealed class FoundWeaponDef
    {
        public string Id { get; set; } = ""; // FoundWeaponIds
        /// <summary>As the soldier's card reads it («Fusil de caza · nivel 3»).</summary>
        public string Name { get; set; } = "";
        /// <summary>As it reads when found, with its article.</summary>
        public string Find { get; set; } = "";
        /// <summary>The weapon it fires as.</summary>
        public string Weapon { get; set; } = ""; // WeaponIds
        /// <summary>In the hand (fusil, escopeta, fusil de precisión, ametralladora), at the belt (the machete) or at the side (the pistol).</summary>
        public string Slot { get; set; } = ""; // FoundWeaponSlots
        /// <summary>A good one: it comes with an improvement mounted (`mod`, docs/FASE9.md §5).</summary>
        public bool Better { get; set; }
        public string? Mod { get; set; } // WeaponModIds
        /// <summary>How often it turns up in a weapons box or a search, against the others (0: never).</summary>
        public int Weight { get; set; }
    }

    /// <summary>An element of WEAPON_MODS: `{ id: WeaponModId; name: string; line: string; none: string }`.</summary>
    public sealed class WeaponModDef
    {
        public string Id { get; set; } = ""; // WeaponModIds
        public string Name { get; set; } = "";
        public string Line { get; set; } = "";
        public string None { get; set; } = "";
    }

    public sealed class ItemDef
    {
        public string Id { get; set; } = ""; // ItemIds
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public string Slot { get; set; } = ""; // ItemSlots
        /// <summary>Price in credits.</summary>
        public int Cost { get; set; }
        /// <summary>Bastion level that unlocks it in the armoury.</summary>
        public int Level { get; set; }
        /// <summary>Uses it adds in a mission.</summary>
        public IReadOnlyDictionary<string, int>? Charges { get; set; } // ChargeIds → uses (Partial<Record>)
        /// <summary>Ability the item grants.</summary>
        public string? Ability { get; set; } // AbilityIds
        /// <summary>`Partial&lt;UnitMods&gt;`: the fields it doesn't name are 0, which adds the same (Content.AddMods).</summary>
        public UnitMods? Mods { get; set; }
        public int? Hp { get; set; }
    }

    // ---------------------------------------------------------------- templates

    public sealed class UnitTemplate
    {
        public string Id { get; set; } = ""; // TemplateIds
        public string Name { get; set; } = "";
        /// <summary>Short label for compact UI.</summary>
        public string Short { get; set; } = "";
        public string Team { get; set; } = ""; // Teams
        public int Hp { get; set; }
        public int Armor { get; set; }
        public int Aim { get; set; }
        public int Defense { get; set; }
        public int Dodge { get; set; }
        /// <summary>Tiles of movement a turn, apart from the actions (Arturo, 5/11 #14: 8 a soldier, 5 the dead).</summary>
        public double Mobility { get; set; }
        /// <summary>Sight radius in tiles (27 m / 1.5).</summary>
        public int Sight { get; set; }
        /// <summary>While XCOM is concealed, this unit only notices soldiers this close (12 m / 1.5).</summary>
        public int Detection { get; set; }
        public int Crit { get; set; }
        public int FlankCrit { get; set; }
        public string Weapon { get; set; } = ""; // WeaponIds
        /// <summary>Pistol for snipers.</summary>
        public string? Secondary { get; set; } // WeaponIds
        /// <summary>Blade, lance or claws.</summary>
        public string? MeleeWeapon { get; set; } // WeaponIds
        public IReadOnlyList<string> Abilities { get; set; } = new string[0]; // AbilityIds
        public IReadOnlyDictionary<string, int> Charges { get; set; } = new Dictionary<string, int>(); // ChargeIds → uses (Partial<Record>)
        public bool Squadsight { get; set; }
        public int Will { get; set; }
        /// <summary>Machines: immune to psionics, can't be raised.</summary>
        public bool Robotic { get; set; }
        /// <summary>Zombies (docs/FASE2.md): melee only, never take cover, the horde's AI (ai.ts).</summary>
        public bool Undead { get; set; }
    }

    /// <summary>An element of SOLDIER_NAMES: `{ name: string; sex: 'f' | 'm' }`.</summary>
    public sealed class SoldierName
    {
        public SoldierName(string name, string sex)
        {
            Name = name;
            Sex = sex;
        }

        public string Name { get; }
        public string Sex { get; } // Sexes
    }

    public static partial class Content
    {
        public const int ApPerTurn = 2;

        /// <summary>Unit.rank from which a soldier has a third action: Veterano (skills.ts VETERANCY, docs/FASE10.md §5).</summary>
        public const int ThirdActionRank = 3;

        /// <summary>The dead's actions a turn (Arturo, 5/11 #14): one; their movement is apart (Paths.FullMoves).</summary>
        public const int UndeadActions = 1;

        /// <summary>
        /// Actions a unit starts its turn with: two, three for a soldier from Veterano on; one for the dead (Arturo, 5/11
        /// #14). Moving takes none: it has its movement apart (Paths.FullMoves).
        /// </summary>
        public static int ApPerTurnOf(Unit u)
        {
            // G23.3 El herido: never acts.
            if (u.Lame == true) return 0;
            // El Toro, two (H6).
            if (Templates.TryGetValue(u.Template, out var t) && t.Undead) return u.Template == TemplateIds.Brute ? ApPerTurn : UndeadActions;
            return u.Team == Teams.Xcom && u.Rank >= ThirdActionRank ? ApPerTurn + 1 : ApPerTurn;
        }

        /// <summary>Spare magazines a soldier takes into a mission for the primary weapon (docs/FASE7.md): reloading spends one.</summary>
        public const int SpareMags = 3;

        /// <summary>
        /// Damage per storey to whoever falls, off a storey or through a floor a grenade broke (docs/FASE7.md §5); armour doesn't
        /// stop it. Cuadro 189 (Arturo, 28/11: «Entre 1-2 primer piso y entre 2-3 segundo piso»): and up to FallExtra more, rolled
        /// at the fall (Paths.RollFall).
        /// </summary>
        public const int FallDamage = 1;
        public const int FallExtra = 1;

        public const int LowCoverBonus = 20;
        public const int HighCoverBonus = 40;
        public const int HunkerDefense = 30;
        /// <summary>Cubrirse's Defensa, percent off the damage (0.14.23; +50 of grazes till then, worth half a blow each).</summary>
        public const int HunkerDodge = 25;
        /// <summary>Reaction shots lose this fraction of their hit chance (XCOM 2 REACTION_FINALMOD).</summary>
        public const double ReactionPenalty = 0.3;
        public const double GrazeDamageMult = 0.5;
        /// <summary>Squadsight: aim lost per tile beyond the shooter's own sight, and crit penalty.</summary>
        public const int SquadsightDistanceMod = -2;
        public const int SquadsightCritMod = -10;
        public const int MedkitHeal = 4;
        /// <summary>
        /// The dead in uniform (Unit.Outfit; Arturo, 2/11), in a hundred common zombies, and the chance in a hundred that
        /// searching a body turns up a gun (Looting.RollBody): one in four on a policeman or a soldier, hardly ever on anyone
        /// else.
        /// </summary>
        public static class Uniforms
        {
            public const int Police = 10;
            public const int Military = 5;
            public const int Gun = 25;
            public const int AnyGun = 1;
        }

        /// <summary>The stone's damage, before Canto afilado and the rest (docs/FASE10.md §4): none, only noise, until one of them (Arturo, 2/11).</summary>
        public const int StoneDamage = 0;

        /// <summary>What is thrown by hand: Lanzar fills with it and its reach reaches it all (docs/FASE10.md §2).</summary>
        public static readonly IReadOnlyCollection<string> Thrown = new HashSet<string>
        {
            AbilityIds.Grenade, AbilityIds.Launch, AbilityIds.Smoke, AbilityIds.Flashbang, AbilityIds.Stone, AbilityIds.Molotov,
        };

        /// <summary>Shooting down from a higher level (XCOM 2 height advantage).</summary>
        public const int HeightAdvantageAim = 20;
        /// <summary>
        /// Cover applies when the attacker is within this angle of the cover's facing.
        /// Wider angles mean fewer flanks. Tuning value, not taken from XCOM.
        /// </summary>
        public const int CoverMaxAngleDeg = 70;

        /// <summary>
        /// Noise (docs/FASE2.md): how far, in tiles, an action is heard. Every enemy
        /// within it that sees no soldier goes to look (`Unit.heard`); noise never
        /// wakes a pod nor breaks concealment by itself, being seen does. Weapons and
        /// abilities carry their own (`noise`); these are the actions that aren't one.
        /// </summary>
        public static class Noise
        {
            /// <summary>Opening a closed door: quiet.</summary>
            public const int Door = 1;
            /// <summary>Going through a window's glass.</summary>
            public const int Breach = 6;
            /// <summary>A move that spends both actions.</summary>
            public const int Dash = 3;
            /// <summary>A failed hack: the alarm blares at the terminal and draws a horde in by the edges.</summary>
            public const int Alarm = 16;
        }

        /// <summary>
        /// The base's traps (docs/FASE12.md §11.4): what a mine does to whoever is
        /// within its radius, the spikes to whoever falls in, and what crossing barbed
        /// wire adds to a step (path.ts costs, in half-tiles).
        /// </summary>
        /// <summary>
        /// What burns (Arturo, 1/11: «alumbra y quema»): a point of health, armour or not, on stepping on its ground and on
        /// ending a turn there; its light at night, lower and a little wider than a street light's; what the enemies count it
        /// as, in half-tiles of walk, to go round it if they can.
        /// </summary>
        public static class Flames
        {
            public const int Damage = 1;
            public const double Light = 3;
            public const double LightHeight = 1;
            public const int Avoid = 8;
        }

        public static class Traps
        {
            public const int Mine = 4;
            public const double MineRadius = 1.5;
            public const int Spikes = 2;
            public const int Wire = 3;
        }

        /// <summary>
        /// The siege of the base (docs/FASE12.md §4). What a door and a barricade
        /// hold, in damage of the dead's blows (a Zombi takes off 3, a Corredor 2, an
        /// Acorazado 4); how far a blow is heard; the spare magazines each soldier has
        /// at home; and the turns to hold.
        /// </summary>
        public static class Siege
        {
            public const int Door = 18;
            public const int Barricade = 9;
            public const int SmashNoise = 8;
            public const int Mags = 8;
            public const int Hold = 11;
        }

        /// <summary>
        /// The Saqueo's horde (docs/FASE2.md): every noise the squad makes winds its
        /// clock up by its radius / `perNoise` (hordePoints); every `wave` points a wave
        /// comes in by the edges. One a turn at most, and none while `cap` enemies are
        /// already on the field. A quiet squad sees none (Arturo, 2/11: the turns no
        /// longer wind it); a firefight (four rifle shots a turn) one every 3 turns or so.
        /// </summary>
        /// <remarks>`trickle`: the dead that come in every turn whatever happens (playtest 2026-10-15, #11), by difficulty (1–4); twice that while a sabotage's alarm sounds.</remarks>
        public static class Horde
        {
            public const int PerNoise = 5;
            public const int Wave = 50;
            public const int Cap = 60;
            public static readonly IReadOnlyList<int> Trickle = new[] { 0, 1, 2, 2, 3 };
        }

        /// <summary>
        /// Night missions (docs/ALTURA-Y-NOCHE.md). The living see `sightCut` tiles
        /// less (never under `minSight`) and the dead as ever, but whoever stands in
        /// the light is seen from as far as by day; the enemy detects the hidden squad
        /// at `detection` of its range, unless lit. Lights: the map's street lights
        /// and the base's floodlights. One more group of the dead, and `supplies` times
        /// the suministros found and paid. A light reaches only what it sees from its height (storeys above its
        /// floor): a street lamp from `lampHeight`.
        /// </summary>
        /// <summary>
        /// What the weather takes away (GameState.weather; Arturo, 1/11): in a storm or a blizzard sight and the detection
        /// ranges keep `Sight` of themselves, by day and by night (the smaller of the two then); in a downpour or a storm a
        /// noise carries `DownpourNoise` or `StormNoise` of its reach. A drizzle and a snowfall change nothing.
        /// </summary>
        public static class Weather
        {
            public const double Sight = 0.7;
            public const double DownpourNoise = 0.8;
            public const double StormNoise = 0.6;

            public static double SightOf(string? weather) => weather == Weathers.Storm || weather == Weathers.Blizzard ? Sight : 1;

            public static double NoiseOf(string? weather) => weather == Weathers.Downpour ? DownpourNoise : weather == Weathers.Storm ? StormNoise : 1;
        }

        public static class Night
        {
            public const int SightCut = 8;
            public const int MinSight = 6;
            public const double Detection = 0.5;
            public const int StreetLight = 2;
            /// <summary>A floodlight of the base (docs/FASE12.md §11.4; Arturo, 18/10: for the sieges by night) lights twice as far.</summary>
            public const int Floodlight = 4;
            public const int LampHeight = 2;
            public const double Supplies = 1.5;
        }

        /// <summary>What a noise of that radius made by the squad adds to the horde's clock.</summary>
        public static int HordePoints(double radius)
        {
            return (int)Math.Floor(radius / Horde.PerNoise);
        }

        /// <summary>XCOM turns available to recover the objective on a recovery mission.</summary>
        public const int RecoveryTurns = 12;

        /// <summary>Aim modifier by tile distance (index = floor(distance)); XCOM 2 conventional tables.</summary>
        public static readonly IReadOnlyDictionary<string, IReadOnlyList<int>> RangeTables = new Dictionary<string, IReadOnlyList<int>>
        {
            [RangeTableIds.Short] = new[] { 0, 40, 35, 32, 28, 23, 19, 16, 12, 6, 2, 0, -2, -4, -7, -10, -12, -15, -17, -18, -18, -19, -19, -21, -25, -30 },
            [RangeTableIds.Medium] = new[] { 0, 20, 19, 17, 16, 13, 11, 9, 7, 5, 4, 3, 2, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
            [RangeTableIds.Long] = new[] { 0, -30, -27, -24, -21, -18, -15, -12, -9, -6, -3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
            [RangeTableIds.None] = new[] { 0 },
            [RangeTableIds.Flat] = new[] { 0 },
        };

        public static int RangeModifier(string table, double distance)
        {
            var values = RangeTables[table];
            return values[(int)Math.Min(Math.Floor(distance), values.Count - 1)];
        }

        /// <summary>
        /// A weapon's reach in tiles, for its sheet (T23, Arturo 18/11: «el alcance tiene que ser el número de casillas que
        /// tiene de alcance»): where its range table takes nothing off the aim (From–To, the best), and the most it shoots
        /// at, a soldier's sight by day (Templates' 18: there is no other limit; at night or in a storm, less). A blade: its
        /// reach, the rake's two, anything else's one, all of it the best.
        /// </summary>
        public static WeaponReach ReachTiles(WeaponDef w)
        {
            if (w.Melee || w.Range == RangeTableIds.None)
            {
                var blade = w.Id == WeaponIds.Rake ? 2 : 1;
                return new WeaponReach { From = 1, To = blade, Max = blade };
            }
            var max = Templates[TemplateIds.Rookie].Sight;
            var good = Enumerable.Range(1, max).Where((d) => RangeModifier(w.Range, d) >= 0).ToList();
            return new WeaponReach { From = good.Count > 0 ? good.Min() : 0, To = good.Count > 0 ? good.Max() : 0, Max = max };
        }

        private static WeaponDef Weapon(
            string id,
            string name,
            int damage,
            int spread = 0,
            int plusOne = 0,
            int critDamage = 0,
            int clip = 0,
            int aim = 0,
            int crit = 0,
            string range = RangeTableIds.Medium,
            int shred = 0,
            int apCost = 1,
            bool melee = false,
            int burst = 3,
            int noise = 0,
            bool arrows = false)
        {
            return new WeaponDef
            {
                Id = id,
                Name = name,
                Damage = damage,
                Spread = spread,
                PlusOne = plusOne,
                CritDamage = critDamage,
                Clip = clip,
                Aim = aim,
                Crit = crit,
                Range = range,
                Shred = shred,
                ApCost = apCost,
                Melee = melee,
                Burst = burst,
                Noise = noise,
                Arrows = arrows,
            };
        }

        public static readonly IReadOnlyDictionary<string, WeaponDef> Weapons = new Dictionary<string, WeaponDef>
        {
            // The squad's guns are heard further (Arturo, 17/10: «disparar debería hacer más ruido»), and a grenade further still.
            [WeaponIds.Rifle] = Weapon(WeaponIds.Rifle, "Fusil de asalto", 4, spread: 1, critDamage: 2, clip: 4, noise: 18),
            [WeaponIds.Shotgun] = Weapon(WeaponIds.Shotgun, "Escopeta", 5, spread: 1, critDamage: 3, clip: 4, crit: 10, range: RangeTableIds.Short, burst: 1, noise: 16),
            [WeaponIds.Cannon] = Weapon(WeaponIds.Cannon, "Ametralladora", 5, spread: 1, critDamage: 2, clip: 3, burst: 5, noise: 20),
            [WeaponIds.Sniper] = Weapon(WeaponIds.Sniper, "Fusil de precisión", 5, spread: 1, critDamage: 2, clip: 3, crit: 10, range: RangeTableIds.Long, apCost: 2, burst: 1, noise: 22),
            [WeaponIds.Pistol] = Weapon(WeaponIds.Pistol, "Pistola", 2, plusOne: 50, critDamage: 1, burst: 1, noise: 12),
            [WeaponIds.Sword] = Weapon(WeaponIds.Sword, "Machete", 4, spread: 1, critDamage: 2, aim: 20, crit: 10, range: RangeTableIds.None, melee: true, burst: 1, noise: 1),
            // Everyone's blade in the campaign (docs/FASE8.md §A), until a machete.
            [WeaponIds.Knife] = Weapon(WeaponIds.Knife, "Cuchillo", 3, spread: 1, critDamage: 1, aim: 10, range: RangeTableIds.None, melee: true, burst: 1, noise: 1),
            // What turns up in the field (Ana's notes, 29/10): the pan sure and weak, the bat a machete less sure, the
            // crowbar through the Acorazado's plates, the chainsaw the strongest and the loudest, while its fuel lasts.
            [WeaponIds.Pan] = Weapon(WeaponIds.Pan, "Sartén", 3, spread: 1, critDamage: 1, aim: 15, crit: 5, range: RangeTableIds.None, melee: true, burst: 1, noise: 4),
            [WeaponIds.Bat] = Weapon(WeaponIds.Bat, "Bate", 4, spread: 1, critDamage: 2, aim: 10, crit: 10, range: RangeTableIds.None, melee: true, burst: 1, noise: 2),
            [WeaponIds.Crowbar] = Weapon(WeaponIds.Crowbar, "Palanca", 4, spread: 1, critDamage: 1, aim: 10, shred: 1, range: RangeTableIds.None, melee: true, burst: 1, noise: 2),
            [WeaponIds.Chainsaw] = Weapon(WeaponIds.Chainsaw, "Motosierra", 6, spread: 1, critDamage: 3, aim: 10, crit: 15, range: RangeTableIds.None, melee: true, burst: 1, noise: 20),
            // Ana's of 2/11: the long blades strike everyone alongside (Content.Sweeps), the katana the best of them and quiet;
            // the rake weak but a tile further (Content.ReachOf); the stick the weakest, and hardly ever misses.
            [WeaponIds.Katana] = Weapon(WeaponIds.Katana, "Katana", 5, spread: 1, critDamage: 2, aim: 20, crit: 15, range: RangeTableIds.None, melee: true, burst: 1, noise: 1),
            [WeaponIds.Longsword] = Weapon(WeaponIds.Longsword, "Espada", 4, spread: 1, critDamage: 2, aim: 15, crit: 10, range: RangeTableIds.None, melee: true, burst: 1, noise: 1),
            [WeaponIds.Rake] = Weapon(WeaponIds.Rake, "Rastrillo", 2, spread: 1, critDamage: 1, aim: 10, range: RangeTableIds.None, melee: true, burst: 1, noise: 2),
            [WeaponIds.Stick] = Weapon(WeaponIds.Stick, "Palo", 2, critDamage: 1, aim: 35, range: RangeTableIds.None, melee: true, burst: 1, noise: 1),
            [WeaponIds.TrooperRifle] = Weapon(WeaponIds.TrooperRifle, "Fusil de caza", 3, critDamage: 1, clip: 3, noise: 12),
            // The base's turret (docs/FASE12.md §11.4): its clip is its piece's charges (base.ts PIECES.turret), reloaded at home with piezas.
            [WeaponIds.TurretGun] = Weapon(WeaponIds.TurretGun, "Torreta", 3, critDamage: 1, clip: 6, aim: 5, noise: 16),
            [WeaponIds.OfficerRifle] = Weapon(WeaponIds.OfficerRifle, "Fusil automático", 3, plusOne: 50, critDamage: 2, clip: 3, noise: 14),
            [WeaponIds.LancerRifle] = Weapon(WeaponIds.LancerRifle, "Carabina", 3, plusOne: 50, critDamage: 2, clip: 3, noise: 12),
            [WeaponIds.StunLance] = Weapon(WeaponIds.StunLance, "Red y porra", 3, spread: 1, critDamage: 2, range: RangeTableIds.None, melee: true, burst: 1, noise: 1),
            // The zombies' bodies (docs/FASE2.md): no guns. The ids are the XCOM 2 ones they replaced.
            [WeaponIds.Claws] = Weapon(WeaponIds.Claws, "Mordisco", 3, spread: 1, critDamage: 2, aim: 10, range: RangeTableIds.None, melee: true, burst: 1),
            [WeaponIds.XenoPistol] = Weapon(WeaponIds.XenoPistol, "Zarpazo", 2, spread: 1, critDamage: 2, aim: 10, range: RangeTableIds.None, melee: true, burst: 1),
            [WeaponIds.MecCannon] = Weapon(WeaponIds.MecCannon, "Embestida", 4, spread: 1, critDamage: 2, shred: 1, range: RangeTableIds.None, melee: true, burst: 1),
            // The Chillón doesn't bite: it only screams (mindspin).
            [WeaponIds.SectoidPistol] = Weapon(WeaponIds.SectoidPistol, "Chillido", 0, range: RangeTableIds.None, burst: 0),
            [WeaponIds.BloaterBurst] = Weapon(WeaponIds.BloaterBurst, "Reventón", 3, burst: 0, noise: 6),
            [WeaponIds.FragGrenade] = Weapon(WeaponIds.FragGrenade, "Granada de fragmentación", 3, plusOne: 20, shred: 1, burst: 0, noise: 26),
            [WeaponIds.MicroMissiles] = Weapon(WeaponIds.MicroMissiles, "Micromisiles", 3, shred: 1, burst: 0, noise: 18),
            // El Toro's (H6): 6 a blow, with both fists.
            [WeaponIds.BruteFists] = Weapon(WeaponIds.BruteFists, "Mazazo", 6, critDamage: 2, aim: 10, range: RangeTableIds.None, melee: true, burst: 1, noise: 2),
            // T14 (18/11): the bolt-action rifle fires one round, not the assault rifle's three; its figures, the assault rifle's.
            [WeaponIds.HuntingRifle] = Weapon(WeaponIds.HuntingRifle, "Fusil de cerrojo", 4, spread: 1, critDamage: 2, clip: 4, burst: 1, noise: 18),
            // Arco y ballesta (cuadros 101–103; ARCO-Y-BALLESTA.md): quiet. The crossbow the precision rifle's reach, a bolt
            // loaded, an action to reload; the recurve the assault rifle's, never reloaded (Clip 0: an arrow a shot).
            [WeaponIds.Crossbow] = Weapon(WeaponIds.Crossbow, "Ballesta", 5, spread: 1, critDamage: 2, clip: 1, range: RangeTableIds.Flat, burst: 1, noise: 2, arrows: true),
            [WeaponIds.Bow] = Weapon(WeaponIds.Bow, "Arco", 3, spread: 1, critDamage: 1, burst: 1, noise: 1, arrows: true),
        };

        // ---------------------------------------------------------------- abilities

        public static readonly IReadOnlyDictionary<string, AbilityDef> Abilities = new Dictionary<string, AbilityDef>
        {
            [AbilityIds.Shoot] = new AbilityDef { Id = AbilityIds.Shoot, Name = "Disparar", Description = "Dispara el arma principal.", Target = AbilityTargets.Enemy, Ap = 1, EndsTurn = false, Weapon = AbilityWeapons.Primary },
            [AbilityIds.Pistol] = new AbilityDef { Id = AbilityIds.Pistol, Name = "Pistola", Description = "Dispara la pistola, sin gastar el cargador del arma principal.", Target = AbilityTargets.Enemy, Ap = 1, EndsTurn = false, Weapon = AbilityWeapons.Secondary },
            // N11 (cuadro 237, A): the pistol's button when a long gun is in its place (Arms.Second). Lore: provisional.
            [AbilityIds.SecondGun] = new AbilityDef { Id = AbilityIds.SecondGun, Name = "Segunda arma", Description = "Dispara la segunda arma, sin gastar el cargador de la principal.", Target = AbilityTargets.Enemy, Ap = 1, EndsTurn = false, Weapon = AbilityWeapons.Secondary },
            // N12 (cuadro 237, A): the Tajo's second blow, the other hand's blade, −10 (Rules.MeleeAttack); never a button. Lore: provisional.
            [AbilityIds.Offhand] = new AbilityDef { Id = AbilityIds.Offhand, Name = "Otra mano", Description = "El segundo golpe del Tajo, con el arma de la otra mano.", Target = AbilityTargets.Melee, Ap = 0, EndsTurn = false, Weapon = AbilityWeapons.Melee, Aim = -10 },
            // An action, like a shot (playtest 16/10): the turn goes on.
            [AbilityIds.Slash] = new AbilityDef { Id = AbilityIds.Slash, Name = "Tajo", Description = "Golpea a un enemigo que tengas al lado. Ignora la cobertura. La katana, la espada y la motosierra golpean a todos los que tengas al lado, y el rastrillo llega a dos casillas.", Target = AbilityTargets.Melee, Ap = 1, EndsTurn = false, Weapon = AbilityWeapons.Melee },
            // Arturo, 16/11: with a blade, from behind one of the dead that hasn't seen you, it always kills, silently; only a
            // Zombi or a Corredor, a Saqueador or a Cazador (cuadro 99), never with the chainsaw (Abilities.TakedownRefusal). No
            // roll, no noise (Rules.Takedown).
            [AbilityIds.Takedown] = new AbilityDef { Id = AbilityIds.Takedown, Name = "Golpe silencioso", Description = "Mata de un golpe y sin ruido a quien tengas al lado, si aún no está alerta y no te tiene delante. Sirve contra un Zombi, un Corredor, un Saqueador o un Cazador. No rompe la ocultación. No sirve con la motosierra.", Target = AbilityTargets.Melee, Ap = 1, EndsTurn = false, Weapon = AbilityWeapons.Melee, Noise = 0 },
            [AbilityIds.StunLance] = new AbilityDef { Id = AbilityIds.StunLance, Name = "Red y porra", Description = "Atrapa con la red y golpea con la porra: aturde.", Target = AbilityTargets.Melee, Ap = 1, EndsTurn = true, Weapon = AbilityWeapons.Melee },
            // An action, and the turn goes on: with two, a bite and a step, or two bites (playtest 16/10 #21).
            [AbilityIds.Claw] = new AbilityDef { Id = AbilityIds.Claw, Name = "Mordisco", Description = "Muerde a quien tiene al lado.", Target = AbilityTargets.Melee, Ap = 1, EndsTurn = false, Weapon = AbilityWeapons.Melee },
            // El Toro's (H6, H6-TORO.md; texts Lore: provisional).
            [AbilityIds.Pound] = new AbilityDef { Id = AbilityIds.Pound, Name = "Mazazo", Description = "Un golpe con los dos puños a quien tiene al lado: 6 de daño.", Target = AbilityTargets.Melee, Ap = 1, EndsTurn = false, Weapon = AbilityWeapons.Melee },
            [AbilityIds.Charge] = new AbilityDef { Id = AbilityIds.Charge, Name = "Embestida", Description = "Corre en línea recta, hasta 6 casillas, hacia un soldado que ve. Le hace 4 de daño y lo tumba: queda en el suelo hasta vuestro turno, y levantarse le cuesta una acción. Gasta sus dos acciones. Cada 3 turnos como mucho.", Target = AbilityTargets.Enemy, Ap = 2, EndsTurn = true, Cooldown = 3, Range = 6 },
            [AbilityIds.Roar] = new AbilityDef { Id = AbilityIds.Roar, Name = "Rugido", Description = "La primera vez que ve a la escuadra, ruge: todos los grupos del mapa despiertan y van hacia él. Una vez por combate.", Target = AbilityTargets.Self, Ap = 0, EndsTurn = false, Charge = ChargeIds.Roar },
            [AbilityIds.Overwatch] = new AbilityDef { Id = AbilityIds.Overwatch, Name = "Vigilancia", Description = "Dispara al primer enemigo que se mueva a la vista.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = true },
            // Fase 10 (docs/FASE10.md §4): the reach is the throw's (abilityRange), the noise grows with Señuelo and Reclamo.
            [AbilityIds.Stone] = new AbilityDef { Id = AbilityIds.Stone, Name = "Piedra", Description = "Lanza una piedra que suena donde cae: los zombis van a mirar. No hace daño, salvo con Canto afilado, Pedrusco, Pedrada u Honda.", Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Range = 10, Noise = 8 },
            [AbilityIds.OverwatchMelee] = new AbilityDef { Id = AbilityIds.OverwatchMelee, Name = "Vigilancia cuerpo a cuerpo", Description = "Golpea al primer enemigo que se le ponga al lado.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = true },
            [AbilityIds.Hunker] = new AbilityDef { Id = AbilityIds.Hunker, Name = "Cubrirse", Description = "+30 de esquiva y +25 % de defensa hasta tu próximo turno. No oculta: para eso, Esconderse.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = true },
            // Ana's #1 of 1/11 (Arturo: a new action, Cubrirse as it was).
            [AbilityIds.Hide] = new AbilityDef { Id = AbilityIds.Hide, Name = "Esconderse", Description = "Se agacha y se esconde hasta tu próximo turno: los enemigos tienen que estar a la mitad de la distancia de siempre para verlo o notarlo. No se suma a la cobertura: detrás de cobertura alta, no oculta más de los zombis. A diferencia de Cubrirse, no da defensa ni esquiva.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = true },
            [AbilityIds.Reload] = new AbilityDef { Id = AbilityIds.Reload, Name = "Recargar", Description = "Mete un cargador lleno y gasta uno de repuesto: primero en el arma principal y, si está llena, en la pistola. Los de repuesto los hace el Taller; registrando aparecen más.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = false },
            [AbilityIds.Grenade] = new AbilityDef { Id = AbilityIds.Grenade, Name = "Granada", Description = "Lanza una granada que daña a todos en el área. Destruye cobertura y abre boquetes en las paredes. Arriba hunde el suelo donde cae, y quien esté encima cae.", Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Charge = ChargeIds.Grenade, Range = 10, Radius = 2.5, Explosive = WeaponIds.FragGrenade },
            [AbilityIds.Launch] = new AbilityDef { Id = AbilityIds.Launch, Name = "Lanzagranadas", Description = "Dispara una granada más lejos y con más radio. También abre boquetes en las paredes y, arriba, hunde el suelo donde cae.", Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Charge = ChargeIds.Grenade, Range = 14, Radius = 3.5, Explosive = WeaponIds.FragGrenade },
            [AbilityIds.Missiles] = new AbilityDef { Id = AbilityIds.Missiles, Name = "Granada del chaleco", Description = "Le estalla una granada que aún cuelga del chaleco. También abre boquetes en las paredes y, arriba, hunde el suelo.", Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Charge = ChargeIds.Missiles, Range = 15, Radius = 2.5, Explosive = WeaponIds.MicroMissiles },
            // Lore's, N8 (17/11): who doesn't fit is lost too (N2).
            [AbilityIds.Evac] = new AbilityDef { Id = AbilityIds.Evac, Name = "Evacuar", Description = "Desde dentro de La Lata, pide que salga. Si el otro jugador acepta, sale con los que estén dentro, y los de fuera se pierden. Sin el objetivo cumplido, en una expedición la parada se supera sin la recompensa, salvo ante el jefe: entonces la expedición acaba. En una Escaramuza, la misión se pierde.", Target = AbilityTargets.Self, Ap = 0, EndsTurn = false },
            [AbilityIds.Hack] = new AbilityDef
            {
                Id = AbilityIds.Hack,
                Name = "Arreglar",
                Description = "Arregla el equipo (una radio, un repetidor…) desde una casilla de al lado. Si falla, salta la alarma: se oye lejos y atrae a los muertos por los bordes.",
                Target = AbilityTargets.Self,
                Ap = 1,
                EndsTurn = false,
                Noise = 2,
            },
            // Lore's texts (docs/FASE8.md §B).
            [AbilityIds.Search] = new AbilityDef
            {
                Id = AbilityIds.Search,
                Name = "Abrir o registrar",
                Description = "Abre o registra lo que tengas al lado: una caja marcada, el maletero de un coche, un mueble o el cuerpo de un enemigo caído. Hace un poco de ruido.",
                Target = AbilityTargets.Tile,
                Ap = 1,
                EndsTurn = false,
                Range = 1.5,
                Noise = 2,
            },
            [AbilityIds.SearchRoom] = new AbilityDef
            {
                Id = AbilityIds.SearchRoom,
                Name = "Registrar la habitación",
                Description = "Registra la habitación en la que estás. Sale lo que haya según el sitio: suministros, comida, piezas, medicinas, algún cargador y, a veces, un arma. Cada habitación se registra una vez, para toda la escuadra. Hace un poco de ruido.",
                Target = AbilityTargets.Self,
                Ap = 1,
                EndsTurn = false,
                Noise = 2,
            },
            // A door beside the soldier, without moving: free, and as quiet as walking through it (NOISE.door). Texts are placeholders for Lore.
            // The crowbar's (Arturo, 2/11): as loud as opening a box.
            [AbilityIds.Pry] = new AbilityDef { Id = AbilityIds.Pry, Name = "Quitar las tablas", Description = "Con la palanca, quita lo que tapia una ventana o una puerta que tengas al lado: las tablas y, en una ventana, también los muebles. Después, por la ventana se puede pasar y disparar, y la puerta se puede abrir. Hace un poco de ruido.", Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Range = 1.5, Noise = 2 },
            [AbilityIds.OpenDoor] = new AbilityDef { Id = AbilityIds.OpenDoor, Name = "Abrir la puerta", Description = "Abre una puerta cerrada que tengas al lado.", Target = AbilityTargets.Tile, Ap = 0, EndsTurn = false, Range = 1.5, Noise = 1 },
            [AbilityIds.CloseDoor] = new AbilityDef { Id = AbilityIds.CloseDoor, Name = "Cerrar la puerta", Description = Lore.DoorText.CloseHelp, Target = AbilityTargets.Tile, Ap = 0, EndsTurn = false, Range = 1.5, Noise = 1 },
            [AbilityIds.RunAndGun] = new AbilityDef { Id = AbilityIds.RunAndGun, Name = "Esfuerzo extra", Description = "Una acción más este turno, sin gastar ninguna.", Target = AbilityTargets.Self, Ap = 0, EndsTurn = false, Cooldown = 4 },
            [AbilityIds.RapidFire] = new AbilityDef { Id = AbilityIds.RapidFire, Name = "Ráfaga", Description = "Dos disparos seguidos, cada uno con −15 de puntería. Gasta dos disparos del cargador.", Target = AbilityTargets.Enemy, Ap = 1, EndsTurn = false, Cooldown = 3, Weapon = AbilityWeapons.Primary, Aim = -15, Ammo = 2 },
            [AbilityIds.Suppression] = new AbilityDef { Id = AbilityIds.Suppression, Name = "Supresión", Description = "Inmoviliza al objetivo: {+−50 de puntería} hasta tu próximo turno, y si se mueve, le disparas. Gasta dos disparos del cargador.", Target = AbilityTargets.Enemy, Ap = 1, EndsTurn = false, Ammo = 2 },
            [AbilityIds.ChainShot] = new AbilityDef { Id = AbilityIds.ChainShot, Name = "Disparo en cadena", Description = "Disparo con −15 de puntería; si acierta, vuelves a disparar.", Target = AbilityTargets.Enemy, Ap = 1, EndsTurn = false, Cooldown = 3, Weapon = AbilityWeapons.Primary, Aim = -15 },
            [AbilityIds.Rupture] = new AbilityDef { Id = AbilityIds.Rupture, Name = "Ruptura", Description = "Disparo con +3 de daño; el objetivo recibe +3 de daño de todos los ataques.", Target = AbilityTargets.Enemy, Ap = 1, EndsTurn = false, Cooldown = 4, Weapon = AbilityWeapons.Primary, DamageBonus = 3 },
            [AbilityIds.AimedShot] = new AbilityDef { Id = AbilityIds.AimedShot, Name = "A la cabeza", Description = "Un disparo con −25 de puntería que hace la mitad más de daño.", Target = AbilityTargets.Enemy, Ap = 1, EndsTurn = false, Cooldown = 3, Weapon = AbilityWeapons.Primary, Aim = -25, DamageMult = 1.5 },
            [AbilityIds.LightningHands] = new AbilityDef { Id = AbilityIds.LightningHands, Name = "Manos rápidas", Description = "Un disparo rápido con la pistola.", Target = AbilityTargets.Enemy, Ap = 0, EndsTurn = false, Cooldown = 4, Weapon = AbilityWeapons.Secondary },
            [AbilityIds.Faceoff] = new AbilityDef { Id = AbilityIds.Faceoff, Name = "Cara a cara", Description = "Un disparo de pistola a cada enemigo que veas.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = false, Cooldown = 4, Weapon = AbilityWeapons.Secondary },
            [AbilityIds.KillZone] = new AbilityDef { Id = AbilityIds.KillZone, Name = "Nadie pasa", Description = "Vigilancia que dispara a cada enemigo que se mueva a la vista, una vez a cada uno.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = true, Cooldown = 4 },
            // Fase 9 (skills.ts): Espabilar without a medkit, Pasar visita once a mission.
            [AbilityIds.Revival] = new AbilityDef { Id = AbilityIds.Revival, Name = "Espabilar", Description = "Quita a un compañero de al lado el aturdimiento, la desorientación o el pánico. Sin botiquín.", Target = AbilityTargets.Ally, Ap = 1, EndsTurn = false, Range = 1.5 },
            [AbilityIds.Restoration] = new AbilityDef { Id = AbilityIds.Restoration, Name = "Pasar visita", Description = "Cura 2 a cada compañero a 4 casillas o menos y les quita los estados alterados. Una vez por misión.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = false, Charge = ChargeIds.Restoration, Range = 4 },
            [AbilityIds.ElbowRoom] = new AbilityDef { Id = AbilityIds.ElbowRoom, Name = "Hacerse sitio", Description = "Un giro con el arma: golpea a la vez a todos los enemigos que tengas al lado.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = false, Cooldown = 3, Weapon = AbilityWeapons.Melee },
            // Rebuscar (Arturo, 16/11; Lore's names, .dev-snapshots/lore/runs/NOMBRES.md §7): Apaños till then, when weapons wore.
            [AbilityIds.PatchUp] = new AbilityDef { Id = AbilityIds.PatchUp, Name = "Rebuscar", Description = "Registra otra vez la habitación en la que estás, aunque ya esté registrada. Una vez por combate.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = false, Charge = ChargeIds.PatchUp, Noise = 2 },
            [AbilityIds.Mindspin] = new AbilityDef { Id = AbilityIds.Mindspin, Name = "Grito", Description = "El Chillón grita: desorienta o asusta a los soldados cercanos, y todo zombi a 16 casillas lo oye y viene.", Target = AbilityTargets.Enemy, Ap = 1, EndsTurn = true, Cooldown = 3, Range = 14, Psi = true, Noise = 16 },
            [AbilityIds.Reanimate] = new AbilityDef { Id = AbilityIds.Reanimate, Name = "Despertar a un muerto", Description = "El grito del Chillón despierta un cadáver, que se levanta como Zombi.", Target = AbilityTargets.Corpse, Ap = 1, EndsTurn = true, Cooldown = 4, Range = 12, Psi = true, Noise = 8 },
            [AbilityIds.Burst] = new AbilityDef { Id = AbilityIds.Burst, Name = "Reventón", Description = "Al morir o al llegar a un soldado revienta: 3 de daño a quien tenga al lado.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = true, Radius = 1.5, Explosive = WeaponIds.BloaterBurst },
            [AbilityIds.Smash] = new AbilityDef { Id = AbilityIds.Smash, Name = "Golpear", Description = "Golpea la puerta o la barricada que tiene al lado hasta tirarla. Se oye, y acuden más.", Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Range = 1.5, Noise = Siege.SmashNoise },
            [AbilityIds.Smoke] = new AbilityDef { Id = AbilityIds.Smoke, Name = "Granada de humo", Description = "Cubre una zona de humo durante 2 turnos. Nadie ve a través, ni desde fuera ni desde dentro, salvo a quien tiene al lado. Disparar a quien está dentro: −20 a la puntería.", Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Charge = ChargeIds.Smoke, Range = 10, Radius = 2, Noise = 4 },
            [AbilityIds.Flashbang] = new AbilityDef { Id = AbilityIds.Flashbang, Name = "Granada aturdidora", Description = "Desorienta a los enemigos de la zona ({+−20 de puntería}, sin explosivos). No hace daño.", Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Charge = ChargeIds.Flashbang, Range = 10, Radius = 2.5, Noise = 18 },
            // Arturo, 1/11: before the grenades, and the 3×3 for 2 turns. On whatever floor it lands since N4 (cuadro 120; Burning).
            [AbilityIds.Molotov] = new AbilityDef { Id = AbilityIds.Molotov, Name = "Cóctel molotov", Description = "Prende fuego a un cuadrado de 3×3 casillas durante 2 turnos. Quita 1 de salud a quien esté dentro al caer, a quien entre y a quien empiece el turno dentro, también a los tuyos. Arde solo en la planta donde cae.", Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Charge = ChargeIds.Molotov, Range = 10, Radius = 1.5, Noise = 10 },
            [AbilityIds.FirstAid] = new AbilityDef { Id = AbilityIds.FirstAid, Name = "Botiquín", Description = "Cura 4 de salud a uno mismo o a un compañero de al lado.", Target = AbilityTargets.Ally, Ap = 1, EndsTurn = false, Charge = ChargeIds.FirstAid, Range = 1.5 },
            // A run's Rescate (N2): one action, from beside the survivor; Lore's texts (N8).
            [AbilityIds.Talk] = new AbilityDef { Id = AbilityIds.Talk, Name = Lore.TalkText.Action, Description = Lore.TalkText.Help, Target = AbilityTargets.Self, Ap = 1, EndsTurn = false },
            // T24 (18/11): down out of La Lata, to the tile chosen of its zone; Lore's texts.
            [AbilityIds.Alight] = new AbilityDef { Id = AbilityIds.Alight, Name = Lore.BoardText.Alight, Description = Lore.BoardText.AlightHelp, Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false },
            // G23.3 El herido (Arturo, cuadros 71 and 92): an action each, from beside.
            [AbilityIds.Carry] = new AbilityDef { Id = AbilityIds.Carry, Name = Lore.WoundedText.CarryAction, Description = Lore.WoundedText.CarryHelp, Target = AbilityTargets.Self, Ap = 1, EndsTurn = false },
            [AbilityIds.SetDown] = new AbilityDef { Id = AbilityIds.SetDown, Name = Lore.WoundedText.SetDownAction, Description = Lore.WoundedText.SetDownHelp, Target = AbilityTargets.Tile, Ap = 1, EndsTurn = false, Range = 1.5 },
            [AbilityIds.Pass] = new AbilityDef { Id = AbilityIds.Pass, Name = Lore.WoundedText.PassAction, Description = Lore.WoundedText.PassHelp, Target = AbilityTargets.Ally, Ap = 1, EndsTurn = false, Range = 1.5 },
            // G23 Las cargas (cuadro 109): a charge from the pack set at a point of the nest beside; heard 2 tiles off (Lore's words, provisional).
            [AbilityIds.PlaceCharge] = new AbilityDef { Id = AbilityIds.PlaceCharge, Name = "Poner la carga", Description = "Pone una carga de la mochila en el punto que tienes al lado. Al poner la tercera empieza la cuenta: 4 turnos para estar en La Lata.", Target = AbilityTargets.Self, Ap = 1, EndsTurn = false, Noise = 2 },
        };

        /// <summary>Base chance of fixing the objective terminal (Arreglar); since T2 no bar adds to it.</summary>
        public const int HackBase = 55;

        /// <summary>
        /// «Suerte al registrar» before the bars (T2, Arturo 18/11): percent of finding something more on a run's search that
        /// found something; the Registrar bar grows it (Bars, UnitMods.SearchLuck).
        /// </summary>
        public const int SearchLuck = 10;

        /// <summary>Mindspin: success chance is PSI_BASE − (will − 40), then the effect is rolled.</summary>
        public const int PsiBase = 70;
        public const int DisorientedAim = 20;
        public const int SuppressedAim = 50;
        public const int HoloAim = 15;
        public const int RuptureDamage = 3;
        /// <summary>Turns a mind-controlled soldier fights for the aliens (ends early if the sectoid dies).</summary>
        public const int ControlTurns = 2;
        public const int RestorationHeal = 2;
        public const int SmokeDefense = 20;
        /// <summary>The share of their sight the enemies have on a soldier hiding (Esconderse; Arturo, 1/11: half).</summary>
        public const double HideSight = 0.5;

        /// <summary>
        /// How much of their sight and detection the dead have on an enemy behind cover (Arturo, 5/11 #4, in the box):
        /// three quarters behind half cover, half behind full cover, as Esconderse (HideSight). Los.CoverShare.
        /// </summary>
        public static class CoverSight
        {
            public const double Half = 0.75;
            public const double Full = 0.5;
        }
        public const int SmokeTurns = 2;
        /// <summary>The squad's turns a molotov's fire lasts (Arturo, 1/11: «Fuego 3×3, 2 turnos»).</summary>
        public const int MolotovTurns = 2;

        // ------------------------------------------------------------------ items

        /// <summary>Things a soldier can carry back from searching (docs/FASE2.md): a full backpack can't search.</summary>
        public const int BackpackSlots = 3;
        /// <summary>What a medicine heals (docs/FASE8.md §C): only health; stopping a bite's contagion is unlocked.</summary>
        public const int MedicineHeal = 3;

        /// <summary>Rounds in a pistol's clip when it counts them (docs/FASE8.md §A: the campaign's soldiers; in a skirmish it never runs out).</summary>
        public const int PistolClip = 6;

        /// <summary>
        /// The Armería's weapons (docs/FASE8.md §A): the campaign's soldiers start with a
        /// knife (and, in campaigns from before 1/11, a pistol), and these are found, made
        /// in the Taller or brought by the Bastion's level. Anyone may carry any of them.
        /// The good ones (docs/FASE4.md) fight a tier above. Names are placeholders for Lore.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, FoundWeaponDef> FoundWeapons = new Dictionary<string, FoundWeaponDef>
        {
            [FoundWeaponIds.AssaultRifle] = new FoundWeaponDef { Id = FoundWeaponIds.AssaultRifle, Name = "Fusil de asalto", Find = "un fusil de asalto", Weapon = WeaponIds.Rifle, Slot = FoundWeaponSlots.Primary, Better = false, Weight = 8 },
            [FoundWeaponIds.PumpShotgun] = new FoundWeaponDef { Id = FoundWeaponIds.PumpShotgun, Name = "Escopeta", Find = "una escopeta", Weapon = WeaponIds.Shotgun, Slot = FoundWeaponSlots.Primary, Better = false, Weight = 6 },
            [FoundWeaponIds.PrecisionRifle] = new FoundWeaponDef { Id = FoundWeaponIds.PrecisionRifle, Name = "Fusil de precisión", Find = "un fusil de precisión", Weapon = WeaponIds.Sniper, Slot = FoundWeaponSlots.Primary, Better = false, Weight = 3 },
            [FoundWeaponIds.MachineGun] = new FoundWeaponDef { Id = FoundWeaponIds.MachineGun, Name = "Ametralladora", Find = "una ametralladora", Weapon = WeaponIds.Cannon, Slot = FoundWeaponSlots.Primary, Better = false, Weight = 3 },
            [FoundWeaponIds.Machete] = new FoundWeaponDef { Id = FoundWeaponIds.Machete, Name = "Machete", Find = "un machete", Weapon = WeaponIds.Sword, Slot = FoundWeaponSlots.Melee, Better = false, Weight = 0 },
            [FoundWeaponIds.HuntingRifle] = new FoundWeaponDef { Id = FoundWeaponIds.HuntingRifle, Name = "Fusil de cerrojo", Find = "un fusil de cerrojo bien engrasado", Weapon = WeaponIds.HuntingRifle, Slot = FoundWeaponSlots.Primary, Better = true, Mod = WeaponModIds.Stock, Weight = 3 },
            [FoundWeaponIds.SawnOff] = new FoundWeaponDef { Id = FoundWeaponIds.SawnOff, Name = "Escopeta recortada", Find = "una escopeta recortada", Weapon = WeaponIds.Shotgun, Slot = FoundWeaponSlots.Primary, Better = true, Mod = WeaponModIds.ExtMag, Weight = 2 },
            [FoundWeaponIds.ScopedRifle] = new FoundWeaponDef { Id = FoundWeaponIds.ScopedRifle, Name = "Fusil con mira", Find = "un fusil con mira telescópica", Weapon = WeaponIds.Sniper, Slot = FoundWeaponSlots.Primary, Better = true, Mod = WeaponModIds.Scope, Weight = 1 },
            [FoundWeaponIds.LightMachineGun] = new FoundWeaponDef { Id = FoundWeaponIds.LightMachineGun, Name = "Ametralladora ligera", Find = "una ametralladora ligera con su cinta", Weapon = WeaponIds.Cannon, Slot = FoundWeaponSlots.Primary, Better = true, Mod = WeaponModIds.ExtMag, Weight = 1 },
            [FoundWeaponIds.Pan] = new FoundWeaponDef { Id = FoundWeaponIds.Pan, Name = "Sartén", Find = "una sartén de hierro", Weapon = WeaponIds.Pan, Slot = FoundWeaponSlots.Melee, Better = false, Weight = 3 },
            [FoundWeaponIds.Bat] = new FoundWeaponDef { Id = FoundWeaponIds.Bat, Name = "Bate", Find = "un bate", Weapon = WeaponIds.Bat, Slot = FoundWeaponSlots.Melee, Better = false, Weight = 3 },
            [FoundWeaponIds.Crowbar] = new FoundWeaponDef { Id = FoundWeaponIds.Crowbar, Name = "Palanca", Find = "una palanca", Weapon = WeaponIds.Crowbar, Slot = FoundWeaponSlots.Melee, Better = false, Weight = 2 },
            [FoundWeaponIds.Chainsaw] = new FoundWeaponDef { Id = FoundWeaponIds.Chainsaw, Name = "Motosierra", Find = "una motosierra con algo de gasolina", Weapon = WeaponIds.Chainsaw, Slot = FoundWeaponSlots.Melee, Better = false, Weight = 1 },
            [FoundWeaponIds.Katana] = new FoundWeaponDef { Id = FoundWeaponIds.Katana, Name = "Katana", Find = "una katana", Weapon = WeaponIds.Katana, Slot = FoundWeaponSlots.Melee, Better = false, Weight = 1 },
            [FoundWeaponIds.Longsword] = new FoundWeaponDef { Id = FoundWeaponIds.Longsword, Name = "Espada", Find = "una espada", Weapon = WeaponIds.Longsword, Slot = FoundWeaponSlots.Melee, Better = false, Weight = 1 },
            [FoundWeaponIds.Rake] = new FoundWeaponDef { Id = FoundWeaponIds.Rake, Name = "Rastrillo", Find = "un rastrillo", Weapon = WeaponIds.Rake, Slot = FoundWeaponSlots.Melee, Better = false, Weight = 2 },
            [FoundWeaponIds.Stick] = new FoundWeaponDef { Id = FoundWeaponIds.Stick, Name = "Palo", Find = "un palo", Weapon = WeaponIds.Stick, Slot = FoundWeaponSlots.Melee, Better = false, Weight = 3 },
            // The commonest find, but only where pistols are counted (MissionState.Pistols; Looting.FoundWeapon).
            [FoundWeaponIds.Pistol] = new FoundWeaponDef { Id = FoundWeaponIds.Pistol, Name = "Pistola", Find = "una pistola", Weapon = WeaponIds.Pistol, Slot = FoundWeaponSlots.Sidearm, Better = false, Weight = 12 },
            // Arco y ballesta (cuadro 105): never in the campaign of before's finds (Weight 0); a run's, rarely (Looting.RunsBow),
            // and off the Cazador's body. Names provisional (Lore's).
            [FoundWeaponIds.Crossbow] = new FoundWeaponDef { Id = FoundWeaponIds.Crossbow, Name = "Ballesta", Find = "una ballesta", Weapon = WeaponIds.Crossbow, Slot = FoundWeaponSlots.Primary, Better = false, Weight = 0 },
            [FoundWeaponIds.Bow] = new FoundWeaponDef { Id = FoundWeaponIds.Bow, Name = "Arco", Find = "un arco recurvo", Weapon = WeaponIds.Bow, Slot = FoundWeaponSlots.Primary, Better = false, Weight = 0 },
        };

        /// <summary>The chainsaw's fuel (ChargeIds.Fuel): the blows it has in each mission (Arturo, 29/10: «un límite de usos»).</summary>
        public const int ChainsawFuel = 3;

        // ------------------------------------------------------- condition and mods

        /// <summary>A weapon's improvements (docs/FASE9.md §5; names and lines, Lore's).</summary>
        public static readonly IReadOnlyDictionary<string, WeaponModDef> WeaponMods = new Dictionary<string, WeaponModDef>
        {
            [WeaponModIds.Scope] = new WeaponModDef { Id = WeaponModIds.Scope, Name = "Mira", Line = "+10 de puntería.", None = "ninguna mira" },
            [WeaponModIds.Stock] = new WeaponModDef { Id = WeaponModIds.Stock, Name = "Culata", Line = "+10 de puntería en vigilancia: el arma apoyada no tiembla.", None = "ninguna culata" },
            [WeaponModIds.ExtMag] = new WeaponModDef { Id = WeaponModIds.ExtMag, Name = "Cargador ampliado", Line = "Dos disparos más en cada cargador.", None = "ningún cargador ampliado" },
            [WeaponModIds.Silencer] = new WeaponModDef { Id = WeaponModIds.Silencer, Name = "Silenciador", Line = "El disparo no hace ruido. Casero: un tubo, arandelas y cinta.", None = "ningún silenciador" },
        };
        /// <summary>
        /// The mods a weapon takes: one of each kind (nota 8 del 29/11, cuadro 215: «un arma puede tener todos los accesorios que
        /// se quiera, uno de cada tipo»), the pistol fewer (TakesMod). Two till the 0.14.21.
        /// </summary>
        public static int ModSlots => WeaponMods.Count;
        public const int ModAim = 10;
        public const int ExtMag = 2;
        /// <summary>Below this a weapon is «Gastada»: −WORN_AIM aim. At 0, «Rota»: it doesn't fire.</summary>
        public const int WornBelow = 30;
        public const int WornAim = 10;
        /// <summary>The Armería mends this much condition for every part.</summary>
        public const int RepairPerPart = 25;
        /// <summary>What Apaños mends in the field (docs/FASE9.md).</summary>
        public const int PatchUp = 40;

        /// <summary>What a shot takes off a weapon's condition: the precision rifle two, the rest one (the machine gun, one per burst).</summary>
        public static int WearOf(string weapon)
        {
            return weapon == WeaponIds.Sniper ? 2 : 1;
        }

        /// <summary>The long blades (Ana's #5 of 2/11): a Tajo with one strikes every enemy alongside, not one.</summary>
        public static bool Sweeps(Unit u)
        {
            var melee = u.Arms?.Melee;
            return melee == FoundWeaponIds.Katana || melee == FoundWeaponIds.Longsword || melee == FoundWeaponIds.Chainsaw;
        }

        /// <summary>
        /// Whether a run's soldier has nothing at the belt (its knife moved to the pack or left on the floor, or none taken
        /// out of the base): «a mano», for the text (Producto, 24/11: the sheet said «Cuchillo» still). The blow is the knife's
        /// all the same (AttackWeapon): no rule apart. Outside the runs (no Unit.Kit), there is always the knife.
        /// </summary>
        public static bool BareHanded(Unit u)
        {
            return u.Kit != null && u.Kit.Melee == null;
        }

        /// <summary>How far a soldier's blade reaches, in tiles: the rake two (Ana's #5 of 2/11), anything else one.</summary>
        public static int ReachOf(Unit u)
        {
            return u.Arms?.Melee == FoundWeaponIds.Rake ? 2 : 1;
        }

        /// <summary>Whether `ability` swings a soldier's chainsaw: each blow, or each watch with it, burns a use of its fuel (ChargeIds.Fuel).</summary>
        public static bool RunsChainsaw(Unit u, string ability)
        {
            return u.Arms?.Melee == FoundWeaponIds.Chainsaw && (ability == AbilityIds.Slash || ability == AbilityIds.OverwatchMelee || ability == AbilityIds.ElbowRoom);
        }

        /// <summary>Whether `ability` fires the primary weapon a soldier carries (not the pistol beside it, not a blade).</summary>
        public static bool FiresPrimary(Unit u, string ability)
        {
            return u.Arms?.Primary != null && u.Arms.Primary != "" && (Abilities[ability].Weapon ?? AbilityWeapons.Primary) == AbilityWeapons.Primary && (IsAttack(ability) || ability == AbilityIds.Overwatch || ability == AbilityIds.KillZone || ability == AbilityIds.Suppression);
        }

        /// <summary>The condition of the primary weapon a soldier carries (100 for none, or none told).</summary>
        public static double ConditionOf(Unit u)
        {
            return !string.IsNullOrEmpty(u.Arms?.Primary) ? (u.Arms!.Condition ?? 100) : 100;
        }

        public static bool HasMod(Unit u, string mod)
        {
            return !string.IsNullOrEmpty(u.Arms?.Primary) && u.Arms!.Mods != null && u.Arms.Mods.Contains(mod);
        }

        /// <summary>
        /// Nota 5 (cuadro 215): whether the pistol fires with `ability` (its own shot, or the shot with nothing else in the
        /// hand) with mod `mod` on it (Arms.PistolMods).
        /// </summary>
        public static bool PistolHasMod(Unit u, string ability, string mod)
        {
            var arms = u.Arms;
            if (arms?.PistolMods == null || !arms.PistolMods.Contains(mod)) return false;
            return FiresPistolSlot(u, ability);
        }

        /// <summary>
        /// Whether `ability` fires the gun in the pistol's place: the pistol (Arms.Pistol) or, N11, a second long gun
        /// (Arms.Second); its own shot, or the shot with nothing else in the hand (N18: whose tier counts, Tiers.Firing).
        /// </summary>
        public static bool FiresPistolSlot(Unit u, string ability)
        {
            var arms = u.Arms;
            if (arms == null || arms.Pistol != true && !SecondGun(u)) return false;
            var weapon = Abilities[ability].Weapon ?? AbilityWeapons.Primary;
            var attack = IsAttack(ability) || ability == AbilityIds.Overwatch || ability == AbilityIds.KillZone || ability == AbilityIds.Suppression;
            return attack && (weapon == AbilityWeapons.Secondary || weapon == AbilityWeapons.Primary && string.IsNullOrEmpty(arms.Primary));
        }

        /// <summary>N11 (cuadro 237): whether the pistol's place holds a long gun (Arms.Second), fired with «Segunda arma».</summary>
        public static bool SecondGun(Unit u)
        {
            var second = u.Arms?.Second;
            return !string.IsNullOrEmpty(second) && FoundWeapons.TryGetValue(second!, out var def) && def.Slot == FoundWeaponSlots.Primary;
        }

        /// <summary>N12 (cuadro 237): whether the pistol's place holds a blade (Arms.Second), the Tajo's second blow.</summary>
        public static bool Offhand(Unit u)
        {
            var second = u.Arms?.Second;
            return !string.IsNullOrEmpty(second) && FoundWeapons.TryGetValue(second!, out var def) && def.Slot == FoundWeaponSlots.Melee;
        }

        /// <summary>
        /// N11/N12 (cuadro 237): whether the pistol's place takes `g` beside the pistol: a long gun with «Segunda arma» (not a
        /// bow nor a crossbow, whose arrows are the main one's), a blade with «Dos manos» (not the knife, nor the chainsaw,
        /// that takes both hands).
        /// </summary>
        public static bool SecondTakes(Gear g, bool secondGun, bool twoHands)
        {
            var def = GearWeapon(g);
            if (def == null) return false;
            if (def.Slot == FoundWeaponSlots.Primary) return secondGun && !Weapons[def.Weapon].Arrows;
            if (def.Slot == FoundWeaponSlots.Melee) return twoHands && def.Id != FoundWeaponIds.Knife && def.Id != FoundWeaponIds.Chainsaw;
            return false;
        }

        /// <summary>The Armería's plain weapon of each class weapon: what an older campaign's soldiers keep (docs/FASE8.md §A).</summary>
        public static readonly IReadOnlyDictionary<string, string> PlainWeapon = new Dictionary<string, string>
        {
            [WeaponIds.Rifle] = FoundWeaponIds.AssaultRifle,
            [WeaponIds.Shotgun] = FoundWeaponIds.PumpShotgun,
            [WeaponIds.Sniper] = FoundWeaponIds.PrecisionRifle,
            [WeaponIds.Cannon] = FoundWeaponIds.MachineGun,
            [WeaponIds.Sword] = FoundWeaponIds.Machete,
        };

        public static readonly IReadOnlyDictionary<string, ItemDef> Items = new Dictionary<string, ItemDef>
        {
            // The belt (docs/FASE9.md §4): two of these; ammunition goes into the weapons' mods instead.
            [ItemIds.Molotov] = new ItemDef { Id = ItemIds.Molotov, Name = "Cócteles molotov", Description = "Dos botellas con gasolina y un trapo, en el cinturón. Donde cae una, arde un cuadrado de 3×3 casillas durante 2 turnos.", Slot = ItemSlots.Utility, Cost = 10, Level = 1, Charges = new Dictionary<string, int> { [ChargeIds.Molotov] = 2 }, Ability = AbilityIds.Molotov },
            // From the Bastión's third level (Arturo, 1/11: the molotov comes first).
            [ItemIds.FragGrenade] = new ItemDef { Id = ItemIds.FragGrenade, Name = "Granadas", Description = "Dos granadas de fragmentación, en el cinturón. Quien no las lleva, no puede lanzar.", Slot = ItemSlots.Utility, Cost = 20, Level = 3, Charges = new Dictionary<string, int> { [ChargeIds.Grenade] = 2 } },
            [ItemIds.SmokeGrenade] = new ItemDef { Id = ItemIds.SmokeGrenade, Name = "Granada de humo", Description = "Humo durante 2 turnos. Nadie ve a través, ni desde fuera ni desde dentro, salvo a quien tiene al lado. Disparar a quien está dentro: −20 a la puntería.", Slot = ItemSlots.Utility, Cost = 25, Level = 1, Charges = new Dictionary<string, int> { [ChargeIds.Smoke] = 1 }, Ability = AbilityIds.Smoke },
            [ItemIds.FirstAid] = new ItemDef { Id = ItemIds.FirstAid, Name = "Botiquín", Description = "Dos usos: cura 4 a uno mismo o a un compañero de al lado.", Slot = ItemSlots.Utility, Cost = 25, Level = 1, Charges = new Dictionary<string, int> { [ChargeIds.FirstAid] = 2 }, Ability = AbilityIds.FirstAid },
            [ItemIds.Flashbang] = new ItemDef { Id = ItemIds.Flashbang, Name = "Granada aturdidora", Description = "Desorienta a los enemigos de la zona.", Slot = ItemSlots.Utility, Cost = 30, Level = 2, Charges = new Dictionary<string, int> { [ChargeIds.Flashbang] = 1 }, Ability = AbilityIds.Flashbang },
            [ItemIds.TracerRounds] = new ItemDef { Id = ItemIds.TracerRounds, Name = "Munición trazadora", Description = "+10 de puntería.", Slot = ItemSlots.Ammo, Cost = 35, Level = 2, Mods = new UnitMods { Aim = 10 } },
            [ItemIds.NanoVest] = new ItemDef { Id = ItemIds.NanoVest, Name = "Chaleco antibalas", Description = "+2 de salud.", Slot = ItemSlots.Utility, Cost = 50, Level = 4, Hp = 2 },
            [ItemIds.ApRounds] = new ItemDef { Id = ItemIds.ApRounds, Name = "Munición perforante", Description = "El arma principal ignora 1 punto de blindaje.", Slot = ItemSlots.Ammo, Cost = 55, Level = 4, Mods = new UnitMods { Pierce = 1 } },
            [ItemIds.MindShield] = new ItemDef { Id = ItemIds.MindShield, Name = "Tapones", Description = "Cera en los oídos: el grito del Chillón no te afecta.", Slot = ItemSlots.Utility, Cost = 75, Level = 6, Mods = new UnitMods { Will = 100 } },
        };

        // ---------------------------------------------------------------- templates

        /// <summary>
        /// A soldier's movement a turn, in tiles (Arturo, 5/11 #14: 8 points, a point a tile, apart from the actions; it was
        /// 8 tiles an action), and the dead's: 5 (it was 80 % of a soldier's an action, ZombiePace, Ana's playtest 28/10).
        /// </summary>
        public const int SoldierMobility = 8;
        public const int ZombieMobility = 5;
        /// <summary>
        /// El Toro's movement a turn, in tiles (Gameplay, 16/11: «6 por acción», as the dead's rule): a common zombie went from
        /// 6.4 tiles an action to ZombieMobility a turn, so 6 an action is 6 × 5 / 6.4 = 4.69 a turn, and a path counts half
        /// tiles (Paths.CostOrtho 2): 4.5, a little slower than a zombie, with his two actions (ApPerTurnOf).
        /// </summary>
        public const double BruteMobility = 4.5;
        /// <summary>
        /// What the squad walks more a turn while it is hidden, in tiles (Arturo, 16/11: «Cuando estas oculto que tengas más
        /// movimiento y que cuando dejes de estarlo tengas lo normal», 3 more): a soldier 11 tiles, not 8. Once the squad is
        /// found, each soldier loses them from what it has left that turn (Events, concealmentBroken), and has its own after.
        /// Paths.ConcealedBonus.
        /// </summary>
        public const int ConcealedMobility = 3;

        private static UnitTemplate Soldier(
            string id,
            string name,
            string @short,
            string weapon,
            string[] abilities,
            IReadOnlyDictionary<string, int> charges,
            int hp = 5,
            int armor = 0,
            // 65 until 31/10 (Arturo: «los porcentajes de disparo son demasiado buenos de primeras»).
            int aim = 55,
            int defense = 0,
            int dodge = 0,
            double mobility = SoldierMobility,
            int sight = 18,
            int detection = 0,
            int crit = 0,
            int flankCrit = 50,
            bool squadsight = false,
            int will = 40,
            bool robotic = false,
            bool undead = false,
            string? secondary = null,
            string? meleeWeapon = null)
        {
            return new UnitTemplate
            {
                Id = id,
                Name = name,
                Short = @short,
                Team = Teams.Xcom,
                Hp = hp,
                Armor = armor,
                Aim = aim,
                Defense = defense,
                Dodge = dodge,
                Mobility = mobility,
                Sight = sight,
                Detection = detection,
                Crit = crit,
                FlankCrit = flankCrit,
                Weapon = weapon,
                Secondary = secondary,
                MeleeWeapon = meleeWeapon,
                Abilities = abilities,
                Charges = charges,
                Squadsight = squadsight,
                Will = will,
                Robotic = robotic,
                Undead = undead,
            };
        }

        private static UnitTemplate Alien(
            string id,
            string name,
            string @short,
            string weapon,
            string[] abilities,
            int hp = 3,
            int armor = 0,
            int aim = 65,
            int defense = 0,
            int dodge = 0,
            double mobility = 8,
            int sight = 18,
            int detection = 8,
            int crit = 0,
            int flankCrit = 33,
            IReadOnlyDictionary<string, int>? charges = null,
            bool squadsight = false,
            int will = 60,
            bool robotic = false,
            bool undead = false,
            string? secondary = null,
            string? meleeWeapon = null)
        {
            return new UnitTemplate
            {
                Id = id,
                Name = name,
                Short = @short,
                Team = Teams.Alien,
                Hp = hp,
                Armor = armor,
                Aim = aim,
                Defense = defense,
                Dodge = dodge,
                Mobility = mobility,
                Sight = sight,
                Detection = detection,
                Crit = crit,
                FlankCrit = flankCrit,
                Weapon = weapon,
                Secondary = secondary,
                MeleeWeapon = meleeWeapon,
                Abilities = abilities,
                Charges = charges ?? new Dictionary<string, int>(),
                Squadsight = squadsight,
                Will = will,
                Robotic = robotic,
                Undead = undead,
            };
        }

        private static IReadOnlyDictionary<string, int> Charges(string? id = null, int uses = 0)
        {
            var out_ = new Dictionary<string, int>();
            if (id != null) out_[id] = uses;
            return out_;
        }

        public static readonly IReadOnlyDictionary<string, UnitTemplate> Templates = new Dictionary<string, UnitTemplate>
        {
            [TemplateIds.Assault] = Soldier(
                TemplateIds.Assault, "Asalto", "ASL", WeaponIds.Shotgun, meleeWeapon: WeaponIds.Sword,
                abilities: new[] { AbilityIds.Shoot, AbilityIds.Slash, AbilityIds.Overwatch, AbilityIds.Grenade, AbilityIds.Reload, AbilityIds.Hunker }, charges: Charges(ChargeIds.Grenade, 1)),
            [TemplateIds.Grenadier] = Soldier(
                TemplateIds.Grenadier, "Granadero", "GRN", WeaponIds.Cannon, hp: 6,
                abilities: new[] { AbilityIds.Shoot, AbilityIds.Launch, AbilityIds.Overwatch, AbilityIds.Reload, AbilityIds.Hunker }, charges: Charges(ChargeIds.Grenade, 2)),
            [TemplateIds.Sharpshooter] = Soldier(
                TemplateIds.Sharpshooter, "Francotirador", "FRT", WeaponIds.Sniper, secondary: WeaponIds.Pistol, aim: 70, squadsight: true,
                abilities: new[] { AbilityIds.Shoot, AbilityIds.Pistol, AbilityIds.Overwatch, AbilityIds.Grenade, AbilityIds.Reload, AbilityIds.Hunker }, charges: Charges(ChargeIds.Grenade, 1)),
            // A recruit with no class yet: rifle, a grenade and the basic actions (classes.ts specialises them).
            [TemplateIds.Rookie] = Soldier(
                TemplateIds.Rookie, "Recluta", "RCL", WeaponIds.Rifle,
                abilities: new[] { AbilityIds.Shoot, AbilityIds.Overwatch, AbilityIds.Grenade, AbilityIds.Reload, AbilityIds.Hunker }, charges: Charges(ChargeIds.Grenade, 1)),
            [TemplateIds.Specialist] = Soldier(
                TemplateIds.Specialist, "Especialista", "ESP", WeaponIds.Rifle,
                abilities: new[] { AbilityIds.Shoot, AbilityIds.Overwatch, AbilityIds.Grenade, AbilityIds.Reload, AbilityIds.Hunker }, charges: Charges(ChargeIds.Grenade, 1)),
            // The living: they take cover and shoot (ai.ts takeAlienTurn), and hear the noise.
            [TemplateIds.Trooper] = Alien(TemplateIds.Trooper, "Saqueador", "SAQ", WeaponIds.TrooperRifle, abilities: new[] { AbilityIds.Shoot, AbilityIds.Overwatch, AbilityIds.Reload, AbilityIds.Grenade }, charges: Charges(ChargeIds.Grenade, 1)),
            [TemplateIds.Officer] = Alien(TemplateIds.Officer, "Cabecilla", "CAB", WeaponIds.OfficerRifle, hp: 6, abilities: new[] { AbilityIds.Shoot, AbilityIds.Overwatch, AbilityIds.Reload }),
            // Cuadro 105 (Arturo, 21/11: «Los lleva el Cazador»): a crossbow, not the net and club; it shoots from afar, watches
            // and reloads like a Saqueador, its arrows uncounted (Unit.Arrows null). Its body gives it (Looting.CarriedGuns).
            [TemplateIds.Lancer] = Alien(TemplateIds.Lancer, "Cazador", "CAZ", WeaponIds.Crossbow, hp: 4, abilities: new[] { AbilityIds.Shoot, AbilityIds.Overwatch, AbilityIds.Reload }),
            // The dead (docs/FASE2.md): claws and teeth, no cover, the horde's AI (ai.ts takeZombieTurn).
            // Harder to put down (playtest 2026-10-15, #12): two more points of health each.
            // Playtest 16/10 #19 and #21: 3 of health; 5 of movement and one action (Arturo, 5/11 #14). The special dead keep
            // their pace, with one action: the Corredor 8, the Acorazado 5, the Chillón 5, the Hinchado 3.
            [TemplateIds.Zombie] = Alien(TemplateIds.Zombie, "Zombi", "ZOM", WeaponIds.Claws, meleeWeapon: WeaponIds.Claws, hp: 3, aim: 60, mobility: ZombieMobility, sight: 14, detection: 6, will: 100, undead: true, abilities: new[] { AbilityIds.Claw, AbilityIds.Smash }),
            [TemplateIds.Xenoid] = Alien(TemplateIds.Xenoid, "Corredor", "COR", WeaponIds.XenoPistol, meleeWeapon: WeaponIds.XenoPistol, hp: 7, aim: 60, mobility: 8, detection: 10, will: 100, undead: true, abilities: new[] { AbilityIds.Claw, AbilityIds.Smash }),
            [TemplateIds.Mec] = Alien(TemplateIds.Mec, "Acorazado", "ACO", WeaponIds.MecCannon, meleeWeapon: WeaponIds.MecCannon, hp: 9, armor: 1, aim: 60, mobility: ZombieMobility, sight: 14, detection: 6, robotic: true, will: 100, undead: true, abilities: new[] { AbilityIds.Claw, AbilityIds.Smash }),
            // The Chillón doesn't bite: it screams (mindspin, noise 16) and raises the dead.
            [TemplateIds.Sectoid] = Alien(TemplateIds.Sectoid, "Chillón", "CHI", WeaponIds.SectoidPistol, hp: 7, mobility: 5, will: 100, undead: true, abilities: new[] { AbilityIds.Mindspin, AbilityIds.Reanimate }),
            // The Hinchado: slow; it bursts when it dies or reaches a soldier (rules.ts burst).
            [TemplateIds.Bloater] = Alien(TemplateIds.Bloater, "Hinchado", "HIN", WeaponIds.BloaterBurst, hp: 8, aim: 0, defense: -15, mobility: 3, sight: 12, detection: 5, will: 100, undead: true, abilities: new[] { AbilityIds.Burst }),
            // El Toro (H6, H6-TORO.md): chapter 1's boss. Two actions (ApPerTurnOf), BruteMobility; nothing makes it panic,
            // the Golpe silencioso doesn't take it (Abilities.TakedownRefusal: the Zombi and the Corredor only).
            [TemplateIds.Brute] = Alien(TemplateIds.Brute, "El Toro", "TRO", WeaponIds.BruteFists, meleeWeapon: WeaponIds.BruteFists, hp: 30, armor: 1, aim: 60, mobility: BruteMobility, sight: 14, detection: 6, will: 100, undead: true, abilities: new[] { AbilityIds.Pound, AbilityIds.Charge, AbilityIds.Roar, AbilityIds.Smash }, charges: Charges(ChargeIds.Roar, 1)),
            // Objectives. The relay is an alien "unit" so every weapon can hit it; it never acts.
            [TemplateIds.Turret] = Soldier(TemplateIds.Turret, "Torreta", "TOR", WeaponIds.TurretGun, hp: 12, armor: 1, aim: 60, mobility: 0, sight: 14, will: 100, robotic: true, abilities: new string[0], charges: Charges()),
            [TemplateIds.Relay] = Alien(TemplateIds.Relay, "Alarma", "ALA", WeaponIds.TrooperRifle, hp: 8, armor: 1, aim: 0, mobility: 0, sight: 0, detection: 0, robotic: true, abilities: new string[0]),
            [TemplateIds.Vip] = Soldier(TemplateIds.Vip, "VIP", "VIP", WeaponIds.Pistol, hp: 4, aim: 50, will: 30, abilities: new[] { AbilityIds.Hunker }, charges: Charges()),
            // G23.6 Evacuación: a civilian walks to La Lata by itself, slower than one of the dead walks (EVACUACION.md: 5 a
            // turn), and does nothing else (no ability: it never shoots).
            [TemplateIds.Civilian] = Soldier(TemplateIds.Civilian, "Civil", "CIV", WeaponIds.Pistol, hp: 3, aim: 0, mobility: CivilianMobility, will: 20, abilities: new string[0], charges: Charges()),
        };

        /// <summary>G23.6: how far a civilian walks in its step, in tiles (EVACUACION.md; a soldier walks 8 and one of the dead 5).</summary>
        public const double CivilianMobility = 5;

        /// <summary>Default kits: each player gets a mix, a solo player gets all six.</summary>
        /// <remarks>Soldiers in a skirmish squad.</remarks>
        public const int SquadSize = 6;

        private static readonly HashSet<string> Attacks = new HashSet<string>
        {
            AbilityIds.Shoot, AbilityIds.Pistol, AbilityIds.Slash, AbilityIds.StunLance, AbilityIds.Claw, AbilityIds.RapidFire,
            AbilityIds.ChainShot, AbilityIds.AimedShot, AbilityIds.Rupture, AbilityIds.LightningHands, AbilityIds.Faceoff,
            AbilityIds.Pound, AbilityIds.SecondGun, AbilityIds.Offhand,
        };

        /// <summary>Abilities that fire a weapon (one roll to hit per shot).</summary>
        public static bool IsAttack(string ability)
        {
            return Attacks.Contains(ability);
        }

        /// <summary>Weapon used by an attack ability. A campaign soldier's are its own (Unit.arms): the primary, or the pistol without one; the knife without a machete.</summary>
        public static WeaponDef AttackWeapon(Unit u, string ability = AbilityIds.Shoot)
        {
            if (u.Arms != null)
            {
                // N11/N12: the long gun or the blade in the pistol's place (Arms.Second).
                var second = SecondGun(u) ? FoundWeapons[u.Arms.Second!].Weapon : WeaponIds.Pistol;
                switch (Abilities[ability].Weapon)
                {
                    case AbilityWeapons.Secondary:
                        return Weapons[second];
                    case AbilityWeapons.Melee:
                        if (ability == AbilityIds.Offhand && Offhand(u)) return Weapons[FoundWeapons[u.Arms.Second!].Weapon];
                        return Weapons[!string.IsNullOrEmpty(u.Arms.Melee) ? FoundWeapons[u.Arms.Melee!].Weapon : WeaponIds.Knife];
                    default:
                        return Weapons[!string.IsNullOrEmpty(u.Arms.Primary) ? FoundWeapons[u.Arms.Primary!].Weapon : second];
                }
            }
            var t = Templates[u.Template];
            switch (Abilities[ability].Weapon)
            {
                case AbilityWeapons.Secondary:
                    return Weapons[t.Secondary ?? t.Weapon];
                case AbilityWeapons.Melee:
                    return Weapons[t.MeleeWeapon ?? t.Weapon];
                default:
                    return Weapons[t.Weapon];
            }
        }

        /// <summary>Rounds in a full clip of the weapon `ability` fires; 0, it never runs out. A campaign soldier's pistol counts them (docs/FASE8.md §A).</summary>
        public static int ClipOf(Unit u, string ability = AbilityIds.Shoot)
        {
            var w = AttackWeapon(u, ability);
            // N18: a yellow's round more.
            var more = Tiers.Has(u, ability, GearTraits.ExtraRound) ? Tiers.TraitRounds : 0;
            if (u.Arms != null && w.Id == WeaponIds.Pistol) return PistolClip + more;
            // Arco y ballesta: nothing mounted on them (ARCO-Y-BALLESTA.md: «sin mejoras»). N11: a second gun's, its own.
            var ext = !w.Arrows && (FiresPrimary(u, ability) && HasMod(u, WeaponModIds.ExtMag) || PistolHasMod(u, ability, WeaponModIds.ExtMag)) ? ExtMag : 0;
            return w.Clip + ext + (w.Clip > 0 && !w.Arrows ? more : 0);
        }

        /// <summary>Arco y ballesta (cuadro 102): arrows to a cell of the pack.</summary>
        public const int ArrowsPile = 10;
        /// <summary>Arco y ballesta (cuadro 105): the arrows a Cazador's body gives besides its crossbow.</summary>
        public const int CazadorArrows = 5;

        /// <summary>
        /// Arco y ballesta (cuadros 101–103): whether `ability` (a shot, or watching to shoot) fires arrows: the primary's, a bow
        /// or a crossbow (WeaponDef.Arrows), or a unit's own weapon without arms of its own (the Cazador's crossbow).
        /// </summary>
        public static bool FiresArrows(Unit u, string ability = AbilityIds.Shoot)
        {
            if (!(IsAttack(ability) || ability == AbilityIds.Overwatch || ability == AbilityIds.KillZone)) return false;
            var shot = IsAttack(ability) ? ability : AbilityIds.Shoot;
            return !FiresSidearm(u, shot) && AttackWeapon(u, shot).Arrows;
        }

        /// <summary>
        /// Arco y ballesta: whether the unit is out of arrows for `ability`, where they are counted (Unit.Arrows): a bow can't
        /// shoot (every shot takes one), a crossbow can't reload. Never for the enemies (null: uncounted).
        /// </summary>
        public static bool OutOfArrows(Unit u) => u.Arrows != null && u.Arrows.Value <= 0;

        /// <summary>Whether the soldier carries a pistol (Arms.Pistol): a unit without arms of its own, its template's.</summary>
        public static bool HasPistol(Unit u)
        {
            return u.Arms == null || u.Arms.Pistol != false;
        }

        /// <summary>Whether the soldier has a gun at all: a weapon in the hand, or a pistol (Arturo, 1/11: nobody starts with one).</summary>
        public static bool HasGun(Unit u)
        {
            return u.Arms == null || !string.IsNullOrEmpty(u.Arms.Primary) || u.Arms.Pistol != false || SecondGun(u);
        }

        /// <summary>Whether `ability` fires the pistol carried beside a primary weapon: it has its own rounds (Unit.pistolAmmo).</summary>
        public static bool FiresSidearm(Unit u, string ability)
        {
            // N11: a second long gun's rounds are the pistol's (Unit.PistolAmmo).
            return !string.IsNullOrEmpty(u.Arms?.Primary) && (AttackWeapon(u, ability).Id == WeaponIds.Pistol || SecondGun(u) && Abilities[ability].Weapon == AbilityWeapons.Secondary);
        }

        /// <summary>Rounds left for `ability`'s weapon.</summary>
        public static int RoundsOf(Unit u, string ability = AbilityIds.Shoot)
        {
            return FiresSidearm(u, ability) ? (u.PistolAmmo ?? 0) : u.Ammo;
        }

        /// <summary>Whether `ability` can fire now: its weapon never runs out, or it has a round left.</summary>
        public static bool LoadedFor(Unit u, string ability = AbilityIds.Shoot)
        {
            // A broken weapon doesn't fire (docs/FASE9.md §5), loaded or not.
            if (FiresPrimary(u, ability) && ConditionOf(u) <= 0) return false;
            // A bow takes an arrow from the pack each shot (Clip 0): none left, it doesn't fire.
            if (ClipOf(u, ability) == 0 && FiresArrows(u, ability) && OutOfArrows(u)) return false;
            return ClipOf(u, ability) == 0 || RoundsOf(u, ability) > 0;
        }

        /// <summary>Reloading: the main gun if it's short of a full clip, otherwise the pistol carried beside it (docs/FASE8.md §A).</summary>
        public static void ReloadWeapon(Unit u)
        {
            var main = ClipOf(u, AbilityIds.Shoot);
            if (ReloadsMain(u)) u.Ammo = main;
            // N11: a second long gun as the pistol, its own clip (N18: a yellow's round more).
            else if (HasPistol(u) || SecondGun(u)) u.PistolAmmo = ClipOf(u, AbilityIds.Pistol);
        }

        /// <summary>Whether a reload now fills the main weapon (else the pistol beside it): ReloadWeapon's choice.</summary>
        public static bool ReloadsMain(Unit u) => u.Ammo < ClipOf(u, AbilityIds.Shoot) || string.IsNullOrEmpty(u.Arms?.Primary);

        /// <summary>Whether every gun the soldier carries is full.</summary>
        public static bool FullyLoaded(Unit u)
        {
            return u.Ammo >= ClipOf(u, AbilityIds.Shoot) && (string.IsNullOrEmpty(u.Arms?.Primary) || !HasPistol(u) && !SecondGun(u) || (u.PistolAmmo ?? 0) >= ClipOf(u, AbilityIds.Pistol));
        }

        /// <summary>Squadsight: the class's, and with arms of its own only with a fusil de precisión in hand (docs/FASE8.md §A).</summary>
        public static bool HasSquadsight(Unit u)
        {
            return Templates[u.Template].Squadsight && (u.Arms == null || AttackWeapon(u, AbilityIds.Shoot).Id == WeaponIds.Sniper);
        }

        /// <summary>
        /// Soldiers' names (Lore, 2026-10-13: people from everywhere, half women and
        /// half men), each with the sex the client picks a model of (Appearance.sex).
        /// </summary>
        public static readonly IReadOnlyList<SoldierName> SoldierNames = new[]
        {
            new SoldierName("Chioma Okafor", Sexes.F), new SoldierName("Kofi Mensah", Sexes.M), new SoldierName("Yuki Tanaka", Sexes.F),
            new SoldierName("Jonas Becker", Sexes.M), new SoldierName("Leila Mansour", Sexes.F), new SoldierName("Arjun Mehta", Sexes.M),
            new SoldierName("Sofia Marin", Sexes.F), new SoldierName("Dmitri Volkov", Sexes.M), new SoldierName("Priya Nair", Sexes.F),
            new SoldierName("Mateo Rojas", Sexes.M), new SoldierName("Anja Kowalska", Sexes.F), new SoldierName("Hiro Sato", Sexes.M),
            new SoldierName("Elena Petrova", Sexes.F), new SoldierName("Omar Saleh", Sexes.M), new SoldierName("Samira Benali", Sexes.F),
            new SoldierName("Liam O'Brien", Sexes.M), new SoldierName("Maya Cohen", Sexes.F), new SoldierName("Pierre Lambert", Sexes.M),
            new SoldierName("Chiara Rossi", Sexes.F), new SoldierName("Ivan Horvat", Sexes.M), new SoldierName("Freya Lund", Sexes.F),
            new SoldierName("Rafael Costa", Sexes.M), new SoldierName("Ana Ríos", Sexes.F), new SoldierName("Erik Nilsson", Sexes.M),
            new SoldierName("Zainab Bello", Sexes.F), new SoldierName("Samuel Adeyemi", Sexes.M), new SoldierName("Hana Novak", Sexes.F),
            new SoldierName("Wei Zhang", Sexes.M), new SoldierName("Lucía Ortega", Sexes.F), new SoldierName("Luca Bianchi", Sexes.M),
            new SoldierName("Ingrid Berg", Sexes.F), new SoldierName("Marcus Reid", Sexes.M), new SoldierName("Mariana Duarte", Sexes.F),
            new SoldierName("Tariq Rahimi", Sexes.M), new SoldierName("Aisha Diallo", Sexes.F), new SoldierName("Pablo Rey", Sexes.M),
        };

        /// <summary>
        /// Names older saves may hold, for sexOfName: the soldiers before 2026-10-13,
        /// those renamed on 2026-10-14 (they clashed with someone else's), and the
        /// relative of «Caras conocidas» retired that day, matched by first name.
        /// </summary>
        private static readonly IReadOnlyList<SoldierName> OldSoldierNames = new[]
        {
            new SoldierName("Ana Ríos", Sexes.F), new SoldierName("Luis Varela", Sexes.M), new SoldierName("Marta Soler", Sexes.F),
            new SoldierName("Iker Ortega", Sexes.M), new SoldierName("Nora Campos", Sexes.F), new SoldierName("Hugo Lázaro", Sexes.M),
            new SoldierName("Elena Vidal", Sexes.F), new SoldierName("Darío Pons", Sexes.M), new SoldierName("Sara Mena", Sexes.F),
            new SoldierName("Raúl Ibarra", Sexes.M), new SoldierName("Lucía Prat", Sexes.F), new SoldierName("Óscar Nieto", Sexes.M),
            new SoldierName("Irene Galán", Sexes.F), new SoldierName("Pablo Rey", Sexes.M), new SoldierName("Clara Bosch", Sexes.F),
            new SoldierName("Adrián Gil", Sexes.M), new SoldierName("Julia Font", Sexes.F), new SoldierName("Marcos Vela", Sexes.M),
            new SoldierName("Amara Okafor", Sexes.F), new SoldierName("Anja Kowalski", Sexes.F), new SoldierName("Nadia Benali", Sexes.F),
            new SoldierName("Pierre Dubois", Sexes.M), new SoldierName("Mariana Costa", Sexes.F), new SoldierName("Tariq Aziz", Sexes.M),
            new SoldierName("Kenji", Sexes.M),
        };

        /// <summary>
        /// The sex a name goes with: the whole name in SOLDIER_NAMES or the old list,
        /// or else its first word against their first names; undefined when nothing
        /// matches (a name the players chose).
        /// </summary>
        public static string? SexOfName(string name)
        {
            var all = SoldierNames.Concat(OldSoldierNames).ToList();
            var whole = all.FirstOrDefault((n) => n.Name == name);
            if (whole != null) return whole.Sex;
            // name.trim().split(/\s+/)[0]
            var trimmed = Js.Trim(name);
            var end = 0;
            while (end < trimmed.Length && !Js.IsSpace(trimmed[end])) end++;
            var first = trimmed.Substring(0, end);
            return all.FirstOrDefault((n) => n.Name.Split(' ')[0] == first)?.Sex;
        }

        // Violet and orange: apart from the interfaces' own blues and cyans, and from the aliens' red.
        public static readonly IReadOnlyList<string> PlayerColors = new[] { "#a678ff", "#ffa630" };

        // ------------------------------------------------------------ ranks & perks

        /// <summary>Every mod at 0; a new one each time, so it is a copy (`{ ...ZERO_MODS }`).</summary>
        public static UnitMods ZeroMods => new UnitMods();

        /// <summary>
        /// Whether `a` and `b` fight each other: the squad against everyone, and among
        /// the enemies the dead against the living (Arturo, 18/10 #47: «los saqueadores
        /// y los zombis se atacan entre sí»).
        /// </summary>
        public static bool HostileTo(Unit a, Unit b)
        {
            return HostileTo(a.Team, a.Template, b.Team, b.Template);
        }

        /// <summary>hostileTo on `Pick&lt;Unit, 'team' | 'template'&gt;`: a team and a template each.</summary>
        public static bool HostileTo(string aTeam, string aTemplate, string bTeam, string bTemplate)
        {
            if (aTeam != bTeam) return true;
            return aTeam == Teams.Alien && Templates[aTemplate].Undead != Templates[bTemplate].Undead;
        }

        /// <summary>
        /// Whether `slot` gives orders to what belongs to `owner` (a soldier, a weapon it carries): its own, and its
        /// partner's while the partner isn't connected (Arturo, 17/10: «si juego solo, debería poder usarlo solo»).
        /// Without `connected`, only its own. Shared units (owner null) are everyone's.
        /// </summary>
        public static bool CommandsFor(int slot, int? owner, IReadOnlyList<int>? connected = null)
        {
            return owner == null || owner == slot || (connected != null && !connected.Contains(owner.Value));
        }

        public static bool HasPerk(Unit u, string id)
        {
            return u.Perks.Contains(id);
        }

        /// <summary>`a` plus `b`, field by field, in a new UnitMods (`b` a Partial&lt;UnitMods&gt;: what it doesn't name is 0).</summary>
        public static UnitMods AddMods(UnitMods a, UnitMods b)
        {
            return new UnitMods
            {
                Aim = a.Aim + b.Aim,
                Crit = a.Crit + b.Crit,
                Defense = a.Defense + b.Defense,
                Mobility = a.Mobility + b.Mobility,
                Damage = a.Damage + b.Damage,
                MeleeDamage = a.MeleeDamage + b.MeleeDamage,
                PistolAim = a.PistolAim + b.PistolAim,
                CloseRangeAim = a.CloseRangeAim + b.CloseRangeAim,
                CloseRangeCrit = a.CloseRangeCrit + b.CloseRangeCrit,
                GrenadeDamage = a.GrenadeDamage + b.GrenadeDamage,
                GrenadeRadius = a.GrenadeRadius + b.GrenadeRadius,
                Heal = a.Heal + b.Heal,
                Aid = a.Aid + b.Aid,
                MeleeAim = a.MeleeAim + b.MeleeAim,
                FlankDamage = a.FlankDamage + b.FlankDamage,
                Shred = a.Shred + b.Shred,
                Will = a.Will + b.Will,
                Pierce = a.Pierce + b.Pierce,
                Dodge = a.Dodge + b.Dodge,
                CritDamage = a.CritDamage + b.CritDamage,
                MeleeCrit = a.MeleeCrit + b.MeleeCrit,
                PistolDamage = a.PistolDamage + b.PistolDamage,
                PistolCrit = a.PistolCrit + b.PistolCrit,
                CloseDamage = a.CloseDamage + b.CloseDamage,
                HeightAim = a.HeightAim + b.HeightAim,
                ReactionKeep = a.ReactionKeep + b.ReactionKeep,
                ReactionDefense = a.ReactionDefense + b.ReactionDefense,
                WatchDefense = a.WatchDefense + b.WatchDefense,
                SquadsightKeep = a.SquadsightKeep + b.SquadsightKeep,
                PairAim = a.PairAim + b.PairAim,
                PairDefense = a.PairDefense + b.PairDefense,
                SpotterAim = a.SpotterAim + b.SpotterAim,
                GrenadeShred = a.GrenadeShred + b.GrenadeShred,
                GrenadeRange = a.GrenadeRange + b.GrenadeRange,
                HoloAim = a.HoloAim + b.HoloAim,
                SuppressAim = a.SuppressAim + b.SuppressAim,
                Hack = a.Hack + b.Hack,
                SearchLuck = a.SearchLuck + b.SearchLuck,
                BoxLuck = a.BoxLuck + b.BoxLuck,
                RoomLuck = a.RoomLuck + b.RoomLuck,
                ModFinds = a.ModFinds + b.ModFinds,
                SearchReach = a.SearchReach + b.SearchReach,
                PsiGuard = a.PsiGuard + b.PsiGuard,
                SlashDisorient = a.SlashDisorient + b.SlashDisorient,
                Sight = a.Sight + b.Sight,
                SmokeSight = a.SmokeSight + b.SmokeSight,
                CalmAura = a.CalmAura + b.CalmAura,
                GunAim = a.GunAim + b.GunAim,
                GunCrit = a.GunCrit + b.GunCrit,
                Quiet = a.Quiet + b.Quiet,
                StoneDamage = a.StoneDamage + b.StoneDamage,
                StoneNoise = a.StoneNoise + b.StoneNoise,
                Care = a.Care + b.Care,
            };
        }
    }
}
