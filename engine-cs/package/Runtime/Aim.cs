#nullable enable
// aim.ts: hit chance, the roll and the damage of an attack, and the Armería's weapon cards.
// Hit chance follows XCOM 2's X2AbilityToHitCalc_StandardAim:
// aim + weapon aim + range − defense − cover, reaction shots lose 30 %,
// flanking adds crit, crit and graze are carved out of the hit band.
// Melee ignores cover and range; squadsight shots lose aim beyond sight range.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Engine
{
    public sealed class Modifier
    {
        public string Label { get; set; } = "";
        public int Value { get; set; }
    }

    public sealed class ShotPreview
    {
        /// <summary>Tile the attacker strikes from (own tile, step-out tile or melee position).</summary>
        public Pos Origin { get; set; } = new Pos();
        public int Hit { get; set; }
        public int Crit { get; set; }
        public int Graze { get; set; }
        public bool Flanked { get; set; }
        public int Cover { get; set; } // CoverLevel: 0–2.
        public double Distance { get; set; }
        public bool Squadsight { get; set; }
        public List<Modifier> Mods { get; set; } = new List<Modifier>();
        public List<Modifier> CritMods { get; set; } = new List<Modifier>();
        /// <summary>
        /// What gives the target its cover against this shot (cuadro 157, P5: «como hoy, y que se vea»), the «Cobertura»
        /// line's: the tile beside it, and what stands there (Grid.CoverPiece: a DecorKinds such as «shelf», or a TileKinds
        /// such as «wall», «door», «window»). Null with no cover (and on a blow).
        /// </summary>
        public Pos? CoverTile { get; set; }
        public string? CoverPiece { get; set; }
        /// <summary>The distance in whole tiles, as the range table reads it (the «Alcance» line's).</summary>
        public int Tiles { get; set; }
        /// <summary>Fired from Origin, a tile beside the shooter's, stepping out from beside high cover (Los.PeekOrigins).</summary>
        public bool Peeked { get; set; }
    }

    public sealed class ShotOptions
    {
        public string? Ability { get; set; } // AttackAbilities
        public bool Reaction { get; set; }
        /// <summary>Evaluate as if the attacker stood here (AI planning, melee approach); without a level, on the ground.</summary>
        public Pos? From { get; set; }
    }

    /// <summary>resolveShot's `{ result: ShotResult; roll: number }`.</summary>
    public sealed class ShotRoll
    {
        public string Result { get; set; } = ""; // ShotResults
        public int Roll { get; set; }
    }

    public sealed class DamageRange
    {
        public int Min { get; set; }
        public int Max { get; set; }
    }

    /// <summary>damageTaken's `{ total: number; mitigated: number }`.</summary>
    public sealed class DamageTaken
    {
        public int Total { get; set; }
        public int Mitigated { get; set; }
    }

    /// <summary>
    /// What an attack would take off, for the players to decide with: the health a
    /// hit, a critical and a graze remove (after the target's armour and Ruptura;
    /// with no target, the weapon's own numbers), and the armour.
    /// </summary>
    public sealed class DamagePreview
    {
        public DamageRange Hit { get; set; } = new DamageRange();
        /// <summary>Null for what never crits or grazes (explosives).</summary>
        public DamageRange? Crit { get; set; }
        public DamageRange? Graze { get; set; }
        /// <summary>Armour that soaks each hit, after what the attack pierces (0 without a target).</summary>
        public int Armor { get; set; }
        /// <summary>Armour each hit strips.</summary>
        public int Shred { get; set; }
    }

    /// <summary>shotDamageMods's `{ bonus; mult; shred; pierce; critBonus }`.</summary>
    public sealed class ShotDamageMods
    {
        public int Bonus { get; set; }
        public double Mult { get; set; }
        public int Shred { get; set; }
        public int Pierce { get; set; }
        public int CritBonus { get; set; }
    }

    /// <summary>A distance and the aim it gives (WeaponProfile.range).</summary>
    public sealed class RangeAim
    {
        public int Tiles { get; set; }
        public int Aim { get; set; }
    }

    /// <summary>What a weapon of the Armería does, to choose one (Arturo, 17/10: «para saber qué elegir»).</summary>
    public sealed class WeaponProfile
    {
        /// <summary>The Armería's kind; absent for what every soldier carries (the pistol, the knife: baseWeaponProfile).</summary>
        public string? Kind { get; set; } // FoundWeaponIds
        public string Name { get; set; } = "";
        public bool Melee { get; set; }
        /// <summary>Damage of a hit and of a critical one.</summary>
        public DamageRange Damage { get; set; } = new DamageRange();
        public DamageRange CritDamage { get; set; } = new DamageRange();
        /// <summary>Chance of a critical, of the weapon alone.</summary>
        public int Crit { get; set; }
        /// <summary>Aim the weapon itself adds (a scope, being worn).</summary>
        public int Aim { get; set; }
        /// <summary>Rounds in the magazine; 0, none needed.</summary>
        public int Clip { get; set; }
        /// <summary>Actions a shot takes.</summary>
        public int Actions { get; set; }
        /// <summary>How far, in tiles, a shot is heard.</summary>
        public int Noise { get; set; }
        /// <summary>Armour each hit takes off.</summary>
        public int Shred { get; set; }
        /// <summary>Where it shoots well: short, medium or long ('none' for a blade).</summary>
        public string Reach { get; set; } = ""; // RangeTableIds
        /// <summary>Aim the distance adds or takes, at a few distances (tiles).</summary>
        public List<RangeAim> Range { get; set; } = new List<RangeAim>();
        /// <summary>N18: its tier (Tiers.White to Tiers.Yellow), in the numbers above already (Aim.Tiered).</summary>
        public int Tier { get; set; }
        /// <summary>N18: a yellow's trait (GearTraits), in the numbers above already; its line, Tiers.TraitLines.</summary>
        public string? Trait { get; set; }
        /// <summary>N18, the red: which unique (UniqueIds), its numbers above already; its name and line, Uniques.Defs.</summary>
        public string? Unique { get; set; }
    }

    /// <summary>One of a soldier's bonuses on a weapon's card (O7): where it comes from, and what it adds with that weapon.</summary>
    public sealed class CardBonus
    {
        /// <summary>Its name as the game shows it (a cell of the board, a line, a trait, a thing on the belt); "" if none.</summary>
        public string Label { get; set; } = "";
        public int Damage { get; set; }
        public int CritDamage { get; set; }
        public int Aim { get; set; }
        public int Crit { get; set; }
    }

    /// <summary>
    /// A weapon's card in a soldier's hands (O7, Arturo 25/11: «el daño que voy a hacer, no el del arma en sí»): the weapon
    /// alone (Weapon, the Armería's card), and what that soldier does with it, from the front and out of point-blank range
    /// (ShotDamage's), with the aim and the crit it fights with before reach, cover and defence, and the bonuses by name.
    /// </summary>
    public sealed class SoldierWeaponCard
    {
        public WeaponProfile Weapon { get; set; } = new WeaponProfile();
        /// <summary>The attack the numbers are of: the plain one with that weapon (AbilityIds: shoot, pistol or slash).</summary>
        public string Ability { get; set; } = "";
        public DamageRange Damage { get; set; } = new DamageRange();
        public DamageRange CritDamage { get; set; } = new DamageRange();
        public int Aim { get; set; }
        public int Crit { get; set; }
        public List<CardBonus> Bonuses { get; set; } = new List<CardBonus>();
        /// <summary>
        /// What of Aim is the soldier's, neither the weapon's (Weapon.Aim, a scope with it) nor a bonus with a name (UI,
        /// cuadro 156: «base 55 · arma +15 · Pulso firme +3»): its template's and the base of Bars (55 on a run), the attack's
        /// own (none today), and without `sources`, all of its mods. Aim = BaseAim + Weapon.Aim + Σ Bonuses.Aim.
        /// </summary>
        public int BaseAim { get; set; }
        /// <summary>The same of the crit: Crit = clamp(BaseCrit + Weapon.Crit + Σ Bonuses.Crit, 0, 100).</summary>
        public int BaseCrit { get; set; }
    }

    public static class Aim
    {
        private static int Clamp(int v, int lo, int hi)
        {
            return Math.Max(lo, Math.Min(hi, v));
        }

        /// <summary>Bad luck (XCOM 2's aim assist): aim per miss in a row by a player's soldiers, counting up to two.</summary>
        public const int BadLuckAim = 10;
        public const int BadLuckMisses = 2;

        /// <summary>The bad-luck aim `u`'s next shot gets: only a player's own soldiers, never the aliens.</summary>
        public static int BadLuckAimOf(GameState s, Unit u)
        {
            if (u.Team != Teams.Xcom || u.Owner == null || !string.IsNullOrEmpty(u.ControlledBy)) return 0;
            return BadLuckAim * Math.Min(BadLuckMisses, Js.At(s.MissStreak, u.Owner.Value, 0));
        }

        /// <summary>Melee reach: the eight surrounding tiles.</summary>
        public static bool Adjacent(Vec2 a, Vec2 b)
        {
            return Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) == 1;
        }

        /// <summary>Adjacent and on the same level: a blade can't reach someone on the roof above, or on the storey above.</summary>
        /// <remarks>
        /// Across a police cell's bars too (AcrossBars; Arturo, 17/11): the caged bite through them, and are struck so. On a
        /// flight's tile, only along the flight (cuadros 189 and 196): its next tile, its foot, its landing; never over its banister.
        /// </remarks>
        public static bool InMeleeReach(GameState s, Pos a, Pos b)
        {
            // On a flight's tile (cuadro 189), only along the flight, either way: the next tile of it, its foot, its landing (a
            // storey up: Flights.TopAndLanding). Not from the side over its banister (cuadro 196, Arturo: «Solo a lo largo»).
            if (Flights.MidFlight(s, a) || Flights.MidFlight(s, b)) return Paths.StepBetween(s, a, b) != null;
            return (Adjacent(a, b) || AcrossBars(s, a, b)) && Grid.HeightAt(s, a) == Grid.HeightAt(s, b);
        }

        /// <summary>
        /// Whether `a` and `b` have only a line of bars between them (H9: TileKinds.Bars, a tile): on one storey, straight
        /// across it, two tiles apart (not a diagonal), the bars' tile in the middle. A blow, a bite and the Golpe silencioso
        /// reach across it (InMeleeReach); nobody walks through.
        /// </summary>
        public static bool AcrossBars(GameState s, Pos a, Pos b)
        {
            if (a.Z != b.Z) return false;
            int dx = b.X - a.X, dy = b.Y - a.Y;
            if (!((Math.Abs(dx) == 2 && dy == 0) || (Math.Abs(dy) == 2 && dx == 0))) return false;
            var mid = new Pos { X = a.X + dx / 2, Y = a.Y + dy / 2, Z = a.Z };
            return Grid.InBounds(s, mid.X, mid.Y) && Grid.KindAt(s, mid) == TileKinds.Bars;
        }

        /// <summary>
        /// Whether `u`'s blade reaches `b` from `a`: alongside, or with the rake (Content.ReachOf) two tiles off in a straight
        /// line or a diagonal, on the same level, over a tile it could stand on with nobody in it.
        /// </summary>
        public static bool InReachOf(GameState s, Unit u, Pos a, Pos b)
        {
            if (InMeleeReach(s, a, b)) return true;
            int dx = b.X - a.X, dy = b.Y - a.Y;
            if (Content.ReachOf(u) < 2 || Math.Max(Math.Abs(dx), Math.Abs(dy)) != 2 || (dx % 2 != 0) || (dy % 2 != 0) || Grid.HeightAt(s, a) != Grid.HeightAt(s, b)) return false;
            var mid = new Pos { X = a.X + dx / 2, Y = a.Y + dy / 2, Z = a.Z };
            return Flights.CanStopAt(s, mid) && Grid.HeightAt(s, mid) == Grid.HeightAt(s, a) && Grid.UnitAt(s, mid) == null && Paths.StepBetween(s, a, mid) != null && Paths.StepBetween(s, mid, b) != null;
        }

        /// <summary>Whether any living member of `team` can see `target`.</summary>
        public static bool TeamSees(GameState s, string team, Unit target)
        {
            return s.Units.Any((u) => Los.IsViewer(u, team) && Los.CanSee(s, u, target));
        }

        /// <summary>
        /// "Llave doble": a living soldier of the other player within 4 tiles of `pos`; playing alone (GameState.Solo; T2,
        /// Arturo 18/11), any comrade.
        /// </summary>
        public static bool PartnerNear(GameState s, Unit u, Pos pos)
        {
            if (u.Owner == null) return false;
            return s.Units.Any((o) => o.Alive && o.Team == u.Team && o.Owner != null && (s.Solo == true ? o.Id != u.Id && !o.Captive : o.Owner != u.Owner) && Grid.Distance(o.Pos, pos) <= 4 && Grid.SameSpace(s, o.Pos, pos));
        }

        /// <summary>Null when the attack is impossible (no line of sight, or not adjacent for melee).</summary>
        public static ShotPreview? PreviewShot(GameState s, Unit shooter, Unit target, ShotOptions? opts = null)
        {
            opts ??= new ShotOptions();
            var ability = opts.Ability ?? AbilityIds.Shoot;
            var from = opts.From != null ? Grid.ToPos(opts.From) : shooter.Pos;
            var st = Content.Templates[shooter.Template];
            var tt = Content.Templates[target.Template];
            var weapon = Content.AttackWeapon(shooter, ability);

            var def = Content.Abilities[ability];
            var primary = (def.Weapon ?? AbilityWeapons.Primary) == AbilityWeapons.Primary;
            Pos? origin;
            var squadsight = false;
            if (weapon.Melee)
            {
                origin = InReachOf(s, shooter, from, target.Pos) ? from : null;
            }
            else
            {
                origin = Los.SightOrigin(s, from, target.Pos, Los.SightTo(s, shooter, target.Pos), Los.WindowReachOf(shooter.Team), shooter.Mods.SmokeSight > 0);
                if (origin == null && primary && Content.HasSquadsight(shooter) && TeamSees(s, shooter.Team, target))
                {
                    origin = Los.SightOrigin(s, from, target.Pos, double.PositiveInfinity, Los.WindowReachOf(shooter.Team), shooter.Mods.SmokeSight > 0);
                    squadsight = origin != null;
                }
            }
            if (origin == null) return null;

            var dist = Grid.Distance(origin, target.Pos);
            var cover = weapon.Melee ? 0 : Cover.CoverAgainst(s, target.Pos, origin);
            var flanked = !weapon.Melee && cover == 0;

            var sm = shooter.Mods;
            var mods = new List<Modifier> { new Modifier { Label = "Puntería", Value = st.Aim + sm.Aim } };
            if (weapon.Aim != 0) mods.Add(new Modifier { Label = weapon.Melee ? "Arma cuerpo a cuerpo" : "Arma", Value = weapon.Aim });
            if (def.Aim.HasValue && def.Aim.Value != 0) mods.Add(new Modifier { Label = def.Name, Value = def.Aim.Value });
            if (weapon.Melee && sm.MeleeAim != 0) mods.Add(new Modifier { Label = "Cuerpo a cuerpo", Value = sm.MeleeAim });
            if (!weapon.Melee && sm.GunAim != 0) mods.Add(new Modifier { Label = "Tiro", Value = sm.GunAim });
            // The weapon in the hand (docs/FASE9.md §5): worn, a scope, a stock that steadies it on watch.
            if (Content.FiresPrimary(shooter, ability))
            {
                if (Content.ConditionOf(shooter) < Content.WornBelow) mods.Add(new Modifier { Label = "Gastada", Value = -Content.WornAim });
                if (Content.HasMod(shooter, WeaponModIds.Scope)) mods.Add(new Modifier { Label = "Mira", Value = Content.ModAim });
                if (opts.Reaction && Content.HasMod(shooter, WeaponModIds.Stock)) mods.Add(new Modifier { Label = "Culata", Value = Content.ModAim });
            }
            // The pistol's scope (nota 5).
            else if (Content.PistolHasMod(shooter, ability, WeaponModIds.Scope)) mods.Add(new Modifier { Label = "Mira", Value = Content.ModAim });
            // N18: the tier of what it fires or strikes with, by its name.
            var tier = Tiers.Of(Tiers.Firing(shooter, ability));
            if (Tiers.AimBy[tier] != 0) mods.Add(new Modifier { Label = Tiers.Names[tier], Value = Tiers.AimBy[tier] });
            // A unique's own (El Carnicero), by its name.
            if (Uniques.AimOf(shooter, ability) is var ownAim && ownAim != 0) mods.Add(new Modifier { Label = Uniques.Defs[Uniques.Firing(shooter, ability)!].Name, Value = ownAim });
            if (shooter.Disoriented != 0) mods.Add(new Modifier { Label = "Desorientación", Value = -Content.DisorientedAim });
            if (!string.IsNullOrEmpty(shooter.SuppressedBy))
            {
                var by = s.Units.Find((u) => u.Id == shooter.SuppressedBy);
                mods.Add(new Modifier { Label = "Supresión", Value = -(Content.SuppressedAim + (by?.Mods.SuppressAim ?? 0)) });
            }
            if (target.Marked != 0 && shooter.Team != target.Team) mods.Add(new Modifier { Label = "Marcado", Value = target.Marked });
            var luck = BadLuckAimOf(s, shooter);
            if (luck != 0) mods.Add(new Modifier { Label = "Mala racha", Value = luck });
            if (!weapon.Melee)
            {
                var range = Content.RangeModifier(weapon.Range, dist);
                if (range != 0) mods.Add(new Modifier { Label = "Alcance", Value = range });
            }
            if (!weapon.Melee && Grid.HeightAt(s, origin) > Grid.HeightAt(s, target.Pos))
            {
                mods.Add(new Modifier { Label = "Ventaja de altura", Value = Content.HeightAdvantageAim });
                if (sm.HeightAim != 0) mods.Add(new Modifier { Label = "Tejado", Value = sm.HeightAim });
            }
            if (sm.PairAim != 0 && PartnerNear(s, shooter, from)) mods.Add(new Modifier { Label = "Codo con codo", Value = sm.PairAim });
            if (sm.SpotterAim != 0 && PartnerNear(s, shooter, target.Pos)) mods.Add(new Modifier { Label = "Fuego cruzado", Value = sm.SpotterAim });
            // The pistol's own (N11: not a second long gun's).
            var pistol = def.Weapon == AbilityWeapons.Secondary && weapon.Id == WeaponIds.Pistol;
            if (pistol && sm.PistolAim != 0) mods.Add(new Modifier { Label = "Pistolero", Value = sm.PistolAim });
            var close = !weapon.Melee && dist <= 4;
            if (close && sm.CloseRangeAim != 0) mods.Add(new Modifier { Label = "Quemarropa", Value = sm.CloseRangeAim });
            // «Contener el aliento» (it was «Sin rozaduras»; no grazes left since the 0.14.23, contract § 6): aim with the long weapon.
            if (primary && !weapon.Melee && Content.HasPerk(shooter, PerkIds.Serenity)) mods.Add(new Modifier { Label = SerenityLabel, Value = SerenityAim });
            if (squadsight)
            {
                var beyond = (int)Math.Max(0, Math.Floor(dist - Los.SightTo(s, shooter, target.Pos)));
                if (beyond != 0) mods.Add(new Modifier { Label = "Visión de escuadra", Value = Math.Min(0, Content.SquadsightDistanceMod + sm.SquadsightKeep) * beyond });
            }
            var defense = tt.Defense + target.Mods.Defense;
            // The names the player reads swapped (Arturo, 29/11, 0.14.22): Defense is «Esquiva», Dodge «Defensa»; the rules as they were.
            if (defense != 0) mods.Add(new Modifier { Label = "Esquiva", Value = -defense });
            if (target.Overwatch && target.Mods.WatchDefense != 0) mods.Add(new Modifier { Label = "Puesto fijo", Value = -target.Mods.WatchDefense });
            if (target.Mods.PairDefense != 0 && PartnerNear(s, target, target.Pos)) mods.Add(new Modifier { Label = "Parapeto", Value = -target.Mods.PairDefense });
            if (cover == 1) mods.Add(new Modifier { Label = "Cobertura baja", Value = -Content.LowCoverBonus });
            if (cover == 2) mods.Add(new Modifier { Label = "Cobertura alta", Value = -Content.HighCoverBonus });
            if (target.Hunkered) mods.Add(new Modifier { Label = "Cubriéndose", Value = -Content.HunkerDefense });
            // On the ground, knocked down by El Toro (H6).
            if (target.Down == true) mods.Add(new Modifier { Label = "Tumbado", Value = Toro.DownDefense }); // Lore: provisional
            if (target.Aided != 0) mods.Add(new Modifier { Label = "Atendido", Value = -target.Aided });
            if (!weapon.Melee && shooter.Mods.SmokeSight == 0 && s.Smoke.Any((c) => Grid.Distance(c.Pos, target.Pos) <= c.Radius && Grid.SameSpace(s, c.Pos, target.Pos))) mods.Add(new Modifier { Label = "Humo", Value = -Content.SmokeDefense });

            var hit = mods.Sum((m) => m.Value);
            if (opts.Reaction)
            {
                var penalty = -(int)Math.Floor(Math.Max(hit, 0) * Math.Max(0, Content.ReactionPenalty - sm.ReactionKeep / 100.0));
                if (penalty != 0) mods.Add(new Modifier { Label = "Fuego de reacción", Value = penalty });
                hit += penalty;
                if (target.Mods.ReactionDefense != 0)
                {
                    mods.Add(new Modifier { Label = "Reflejos", Value = -target.Mods.ReactionDefense });
                    hit -= target.Mods.ReactionDefense;
                }
            }
            hit = Clamp(hit, 0, 100);

            var critMods = new List<Modifier>();
            if (!opts.Reaction || Content.HasPerk(shooter, PerkIds.GuardCrit))
            {
                if (st.Crit != 0) critMods.Add(new Modifier { Label = "Base", Value = st.Crit });
                if (sm.Crit != 0) critMods.Add(new Modifier { Label = "Habilidad", Value = sm.Crit });
                if (weapon.Melee && sm.MeleeCrit != 0) critMods.Add(new Modifier { Label = "Golpe certero", Value = sm.MeleeCrit });
                if (!weapon.Melee && sm.GunCrit != 0) critMods.Add(new Modifier { Label = "Tiro", Value = sm.GunCrit });
                if (pistol && sm.PistolCrit != 0) critMods.Add(new Modifier { Label = "Gatillo fino", Value = sm.PistolCrit });
                if (weapon.Crit != 0) critMods.Add(new Modifier { Label = "Arma", Value = weapon.Crit });
                if (close && sm.CloseRangeCrit != 0) critMods.Add(new Modifier { Label = "Quemarropa", Value = sm.CloseRangeCrit });
                if (flanked && st.FlankCrit != 0) critMods.Add(new Modifier { Label = "Flanqueo", Value = st.FlankCrit });
                if (squadsight) critMods.Add(new Modifier { Label = "Visión de escuadra", Value = Content.SquadsightCritMod });
                if (Tiers.Has(shooter, ability, GearTraits.Crit)) critMods.Add(new Modifier { Label = Tiers.Names[Tiers.Yellow], Value = Tiers.TraitCrit });
                if (Uniques.CritOf(shooter, ability) is var ownCrit && ownCrit != 0) critMods.Add(new Modifier { Label = Uniques.Defs[Uniques.Firing(shooter, ability)!].Name, Value = ownCrit });
            }
            var crit = Clamp(critMods.Sum((m) => m.Value), 0, 100);

            // No grazes since the 0.14.23 (Arturo, nota 5): Defensa (Dodge) takes a percent off the damage instead (Rules.Damage).
            var graze = 0;

            var coverTile = cover > 0 ? Cover.CoverTileAgainst(s, target.Pos, origin) : null;
            return new ShotPreview
            {
                Origin = origin, Hit = hit, Crit = crit, Graze = graze, Flanked = flanked, Cover = cover, Distance = dist, Squadsight = squadsight, Mods = mods, CritMods = critMods,
                CoverTile = coverTile, CoverPiece = coverTile != null ? Grid.CoverPiece(s, target.Pos, coverTile) : null,
                Tiles = (int)Math.Floor(dist), Peeked = !Grid.SamePos(origin, from),
            };
        }

        /// <summary>Single d100 roll; crit and graze bands sit inside the hit band.</summary>
        public static string RollShot(ShotPreview p, Rng rng)
        {
            return ResolveShot(p, rng).Result;
        }

        /// <summary>
        /// The same roll, with the die shown to the players: `roll` runs 1–100 and the
        /// shot hits when it is at most `p.hit` (a crit at most `p.crit`).
        /// </summary>
        public static ShotRoll ResolveShot(ShotPreview p, Rng rng)
        {
            var roll = rng.Int(100);
            var crit = Math.Min(p.Crit, p.Hit);
            var graze = Math.Min(p.Graze, p.Hit - crit);
            var result = roll >= p.Hit ? ShotResults.Miss : roll < crit ? ShotResults.Crit : roll < crit + graze ? ShotResults.Graze : ShotResults.Hit;
            return new ShotRoll { Result = result, Roll = roll + 1 };
        }

        public static int RollDamage(WeaponDef weapon, string result, Rng rng, int bonus = 0, double mult = 1, int critBonus = 0)
        {
            if (result == ShotResults.Miss) return 0;
            var spread = weapon.Spread != 0 ? rng.Range(-weapon.Spread, weapon.Spread) : 0;
            var plusOne = weapon.PlusOne != 0 && rng.Int(100) < weapon.PlusOne ? 1 : 0;
            return DamageOf(weapon, result, spread + plusOne, bonus, mult, critBonus);
        }

        /// <summary>A roll's damage once its dice (the spread and the +1) have come up `dice`.</summary>
        private static int DamageOf(WeaponDef weapon, string result, int dice, int bonus, double mult, int critBonus)
        {
            var dmg = weapon.Damage + bonus + dice;
            if (result == ShotResults.Crit) dmg += weapon.CritDamage + critBonus;
            if (mult != 1) dmg = (int)Math.Ceiling(dmg * mult);
            if (result == ShotResults.Graze) dmg = (int)Js.Round(dmg * Content.GrazeDamageMult);
            return Math.Max(1, dmg);
        }

        /// <summary>The lowest and the highest `rollDamage` can give for this result.</summary>
        public static DamageRange DamageRangeOf(WeaponDef weapon, string result, int bonus = 0, double mult = 1, int critBonus = 0)
        {
            return new DamageRange
            {
                Min = DamageOf(weapon, result, -weapon.Spread, bonus, mult, critBonus),
                Max = DamageOf(weapon, result, weapon.Spread + (weapon.PlusOne != 0 ? 1 : 0), bonus, mult, critBonus),
            };
        }

        /// <summary>«Contener el aliento»'s aim with the long weapon (0.14.23), under the cell's name.</summary>
        public const int SerenityAim = 10;
        private static string SerenityLabel => Board.Cells.FirstOrDefault((c) => c.Perk == PerkIds.Serenity)?.Name ?? "";

        /// <summary>
        /// What a hit of `raw` does to `u`: Ruptura adds to it, then armour (less what
        /// the attack pierces) soaks up to its value. Defensa comes after (RangeOn, Rules.Damage).
        /// </summary>
        public static DamageTaken DamageTakenBy(Unit u, int raw, int pierce = 0)
        {
            var total = raw + u.Ruptured;
            return new DamageTaken { Total = total, Mitigated = Math.Min(Math.Max(0, u.Armor - pierce), total) };
        }

        /// <summary>`range` as it lands on `target` (unchanged without one).</summary>
        public static DamageRange RangeOn(Unit? target, DamageRange range, int pierce = 0)
        {
            if (target == null) return range;
            // Defensa (0.14.23): its percent off what the armour lets through, the part short of a whole point at random.
            var guard = Characteristics.GuardOf(target);
            int Dealt(int raw, bool low)
            {
                var d = DamageTakenBy(target, raw, pierce);
                var left = d.Total - d.Mitigated;
                var cut = left * guard / 100.0;
                return left - (int)(low ? Math.Ceiling(cut) : Math.Floor(cut));
            }
            return new DamageRange { Min = Dealt(range.Min, true), Max = Dealt(range.Max, false) };
        }

        /// <summary>
        /// Damage of an attack (shots, blades, Cara a cara): `shot`
        /// gives the flank and the distance it is fired from; without it, as from the
        /// front and out of point-blank range, which is what the cards show.
        /// </summary>
        public static DamagePreview ShotDamage(Unit shooter, string ability, Unit? target = null, ShotPreview? shot = null)
        {
            var weapon = Content.AttackWeapon(shooter, ability);
            var dm = ShotDamageModsOf(shooter, ability, shot?.Flanked ?? false, shot?.Distance ?? double.PositiveInfinity);
            DamageRange Roll(string result) => RangeOn(target, DamageRangeOf(weapon, result, dm.Bonus, dm.Mult, dm.CritBonus), dm.Pierce);
            return new DamagePreview
            {
                Hit = Roll(ShotResults.Hit),
                Crit = Roll(ShotResults.Crit),
                Graze = Roll(ShotResults.Graze),
                Armor = target != null ? Math.Max(0, target.Armor - dm.Pierce) : 0,
                Shred = dm.Shred,
            };
        }

        /// <summary>Extra damage, multiplier and shred a shot gets from the ability and the shooter's talents.</summary>
        public static ShotDamageMods ShotDamageModsOf(Unit shooter, string ability, bool flanked, double dist = double.PositiveInfinity)
        {
            var def = Content.Abilities[ability];
            var weapon = Content.AttackWeapon(shooter, ability);
            var primary = (def.Weapon ?? AbilityWeapons.Primary) == AbilityWeapons.Primary;
            var m = shooter.Mods;
            var weaponBonus = weapon.Melee ? m.MeleeDamage : primary ? m.Damage : def.Weapon == AbilityWeapons.Secondary && weapon.Id == WeaponIds.Pistol ? m.PistolDamage : 0;
            var close = !weapon.Melee && dist <= 4 ? m.CloseDamage : 0;
            // N18: the tier's damage, and a yellow's pierce.
            var bonus = weaponBonus + (def.DamageBonus ?? 0) + (flanked ? m.FlankDamage : 0) + close + Tiers.DamageOf(shooter, ability) + Uniques.DamageOf(shooter, ability);
            var gun = primary && !weapon.Melee;
            var pierce = (gun ? m.Pierce : 0) + (Tiers.Has(shooter, ability, GearTraits.Pierce) ? Tiers.TraitPierce : 0);
            return new ShotDamageMods { Bonus = bonus, Mult = def.DamageMult ?? 1, Shred = weapon.Shred + (gun ? m.Shred : 0), Pierce = pierce, CritBonus = m.CritDamage };
        }

        public static WeaponDef WeaponOf(Unit u)
        {
            return Content.AttackWeapon(u, AbilityIds.Shoot);
        }

        // ------------------------------------------------- a weapon in a soldier's hands (O7)

        /// <summary>The kit place a weapon of the Armería goes in (FoundWeaponDef.slot).</summary>
        public static string SlotOf(FoundWeaponDef def)
        {
            return def.Slot == FoundWeaponSlots.Melee ? KitSlots.Melee : def.Slot == FoundWeaponSlots.Sidearm ? KitSlots.Pistol : KitSlots.Primary;
        }

        /// <summary>
        /// The card of weapon `g` in `u`'s hands (O7): `g` put in its place, the rest as `u` has it (a pistol beside a weapon
        /// in the hand is the pistol's shot, with nothing in the hand the main one's: Content.AttackWeapon), with `u`'s mods as
        /// they are (a run's fight: as it set out; Mano de machete only with the machete it set out with). The numbers are the
        /// rules' own: the damage ShotDamage's, the aim and the crit PreviewShot's terms that don't depend on the target or the
        /// place. `sources` (Runs.SourcesOf), the bonuses by name; what of `u`'s mods none of them gives, a bonus with no name.
        /// Null if `g` isn't a weapon.
        /// </summary>
        /// <remarks>N11/N12: `place` KitSlots.Pistol, a long gun or a blade as the second (Arms.Second); missing, its own place.</remarks>
        public static SoldierWeaponCard? CardFor(Unit u, Gear g, IReadOnlyList<ModSource>? sources = null, string? place = null)
        {
            var def = Content.GearWeapon(g);
            if (def == null) return null;
            var slot = place ?? SlotOf(def);
            var a = u.Arms;
            var kit = Gears.ClonePlaces(u.Kit ?? new KitPlaces());
            var probe = new Unit
            {
                Template = u.Template,
                Mods = u.Mods,
                Arms = a != null ? new Arms { Primary = a.Primary, PrimaryId = a.PrimaryId, Condition = a.Condition, Mods = a.Mods != null ? new List<string>(a.Mods) : null, PistolMods = a.PistolMods != null ? new List<string>(a.PistolMods) : null, Melee = a.Melee, MeleeId = a.MeleeId, Pistol = a.Pistol, PistolId = a.PistolId, Second = a.Second } : new Arms(),
                Kit = kit,
            };
            var before = Gears.InSlot(kit, slot);
            var put = Gears.CloneGear(g);
            Gears.SetSlot(kit, slot, put);
            RunPack.Refit(probe, slot, before, put);
            var ability = slot == KitSlots.Melee ? AbilityIds.Slash : slot == KitSlots.Pistol && Content.Offhand(probe) ? AbilityIds.Offhand : slot == KitSlots.Pistol && !string.IsNullOrEmpty(probe.Arms!.Primary) ? (Content.SecondGun(probe) ? AbilityIds.SecondGun : AbilityIds.Pistol) : AbilityIds.Shoot;
            var weapon = Content.AttackWeapon(probe, ability);
            var adef = Content.Abilities[ability];
            var secondary = adef.Weapon == AbilityWeapons.Secondary && weapon.Id == WeaponIds.Pistol;
            var st = Content.Templates[probe.Template];
            // The shooter's own terms, as PreviewShot adds them for this weapon.
            int AimOf(UnitMods m) => m.Aim + (weapon.Melee ? m.MeleeAim : m.GunAim) + (secondary ? m.PistolAim : 0);
            int CritOf(UnitMods m) => m.Crit + (weapon.Melee ? m.MeleeCrit : m.GunCrit) + (secondary ? m.PistolCrit : 0);
            int BonusOf(UnitMods m) => ShotDamageModsOf(new Unit { Template = probe.Template, Arms = probe.Arms, Kit = kit, Mods = m }, ability, false).Bonus;
            var aim = st.Aim + AimOf(probe.Mods) + weapon.Aim + (adef.Aim ?? 0);
            if (Content.FiresPrimary(probe, ability))
            {
                if (Content.ConditionOf(probe) < Content.WornBelow) aim -= Content.WornAim;
                if (Content.HasMod(probe, WeaponModIds.Scope)) aim += Content.ModAim;
            }
            else if (Content.PistolHasMod(probe, ability, WeaponModIds.Scope)) aim += Content.ModAim;
            // N18: the tier's, the weapon's own (its profile has it); a unique's too.
            aim += Tiers.AimOf(probe, ability) + Uniques.AimOf(probe, ability);
            var damage = ShotDamage(probe, ability);
            var crit = st.Crit + CritOf(probe.Mods) + weapon.Crit + (Tiers.Has(probe, ability, GearTraits.Crit) ? Tiers.TraitCrit : 0) + Uniques.CritOf(probe, ability);
            // The knife is no weapon of the Armería's (Content.Knife): its card as every soldier's (UI, 25/11).
            var profile = Content.FoundWeapons.ContainsKey(def.Id) ? WeaponProfileOf(def.Id, 100, g.Mods ?? new List<string>()) : BaseWeaponProfile(def.Weapon, def.Name);
            profile.Kind = def.Id;
            Tiered(profile, g);
            var card = new SoldierWeaponCard
            {
                Weapon = profile,
                Ability = ability,
                Damage = damage.Hit,
                CritDamage = damage.Crit ?? damage.Hit,
                Aim = aim,
                Crit = Clamp(crit, 0, 100),
            };
            // The soldier's own (cuadro 156): what is neither the weapon's nor a bonus with a name.
            void Base()
            {
                card.BaseAim = card.Aim - card.Weapon.Aim - card.Bonuses.Sum((b) => b.Aim);
                card.BaseCrit = crit - card.Weapon.Crit - card.Bonuses.Sum((b) => b.Crit);
            }
            if (sources == null)
            {
                Base();
                return card;
            }
            var zero = BonusOf(Content.ZeroMods);
            var named = new CardBonus();
            foreach (var src in sources)
            {
                var b = new CardBonus { Label = src.Label, Damage = BonusOf(src.Mods) - zero, CritDamage = src.Mods.CritDamage, Aim = AimOf(src.Mods), Crit = CritOf(src.Mods) };
                named.Damage += b.Damage;
                named.CritDamage += b.CritDamage;
                named.Aim += b.Aim;
                named.Crit += b.Crit;
                if (!src.Base && (b.Damage != 0 || b.CritDamage != 0 || b.Aim != 0 || b.Crit != 0)) card.Bonuses.Add(b);
            }
            // What of the mods none of the sources gives (they are a fight's, and the soldier's now are another's).
            var rest = new CardBonus { Damage = BonusOf(probe.Mods) - zero - named.Damage, CritDamage = probe.Mods.CritDamage - named.CritDamage, Aim = AimOf(probe.Mods) - named.Aim, Crit = CritOf(probe.Mods) - named.Crit };
            if (rest.Damage != 0 || rest.CritDamage != 0 || rest.Aim != 0 || rest.Crit != 0) card.Bonuses.Add(rest);
            Base();
            return card;
        }

        // ------------------------------------------------------------- the Armería

        /// <summary>The distances a weapon's card shows its aim at.</summary>
        private static readonly IReadOnlyList<int> ProfileTiles = new[] { 2, 5, 8, 12, 16 };

        /// <summary>
        /// A weapon's card for the Armería: `condition` and `mods` as the weapon is
        /// (a worn one aims worse, a scope better, a silencer makes no noise, an
        /// extended magazine holds more); without them, as found, with the mod a good
        /// find comes with.
        /// </summary>
        public static WeaponProfile WeaponProfileOf(string kind, double condition = 100, IReadOnlyList<string>? mods = null)
        {
            var def = Content.FoundWeapons[kind];
            mods ??= def.Mod != null ? new[] { def.Mod } : new string[0];
            var profile = ProfileOf(Content.Weapons[def.Weapon], def.Name, condition, mods);
            profile.Kind = kind;
            return profile;
        }

        /// <summary>
        /// N18: a weapon's profile with its gear's tier: the aim and the damage it adds, and a yellow's trait (+10 crit, a
        /// round more, half the noise; the pierce has no number of the profile's: its line says it).
        /// </summary>
        public static WeaponProfile Tiered(WeaponProfile profile, Gear? g)
        {
            var tier = Tiers.Of(g);
            profile.Tier = tier;
            profile.Trait = Tiers.TraitOf(g);
            profile.Aim += Tiers.AimBy[tier];
            var more = Tiers.DamageBy[tier];
            profile.Damage = new DamageRange { Min = profile.Damage.Min + more, Max = profile.Damage.Max + more };
            profile.CritDamage = new DamageRange { Min = profile.CritDamage.Min + more, Max = profile.CritDamage.Max + more };
            if (profile.Trait == GearTraits.Crit) profile.Crit += Tiers.TraitCrit;
            if (profile.Trait == GearTraits.ExtraRound && profile.Clip > 0) profile.Clip += Tiers.TraitRounds;
            if (profile.Trait == GearTraits.Quiet) profile.Noise /= 2;
            // A unique's own (cuadro 240): La Abuela's damage as with both barrels.
            if (Uniques.Of(g) is string id)
            {
                var own = Uniques.Defs[id];
                profile.Unique = id;
                profile.Name = own.Name;
                profile.Aim += own.Aim;
                profile.Crit += own.Crit;
                profile.Damage = new DamageRange { Min = profile.Damage.Min + own.Damage, Max = profile.Damage.Max + own.Damage };
                profile.CritDamage = new DamageRange { Min = profile.CritDamage.Min + own.Damage, Max = profile.CritDamage.Max + own.Damage };
            }
            return profile;
        }

        /// <summary>The card of what every soldier carries without one of the Armería's: the pistol (`pistol`) or the knife (`knife`).</summary>
        public static WeaponProfile BaseWeaponProfile(string weapon, string? name = null)
        {
            return ProfileOf(Content.Weapons[weapon], name ?? Content.Weapons[weapon].Name, 100, new string[0]);
        }

        private static WeaponProfile ProfileOf(WeaponDef w, string name, double condition, IReadOnlyList<string> mods)
        {
            var gun = !w.Melee;
            return new WeaponProfile
            {
                Name = name,
                Melee = w.Melee,
                Damage = DamageRangeOf(w, ShotResults.Hit),
                CritDamage = DamageRangeOf(w, ShotResults.Crit),
                Crit = w.Crit,
                Aim = w.Aim + (gun && mods.Contains(WeaponModIds.Scope) ? Content.ModAim : 0) - (gun && condition < Content.WornBelow ? Content.WornAim : 0),
                Clip = w.Clip + (gun && w.Clip > 0 && mods.Contains(WeaponModIds.ExtMag) ? Content.ExtMag : 0),
                Actions = w.ApCost,
                Noise = gun && mods.Contains(WeaponModIds.Silencer) ? 0 : w.Noise,
                Shred = w.Shred,
                Reach = w.Range,
                Range = w.Melee ? new List<RangeAim>() : ProfileTiles.Select((tiles) => new RangeAim { Tiles = tiles, Aim = Content.RangeModifier(w.Range, tiles) }).ToList(),
            };
        }
    }
}
