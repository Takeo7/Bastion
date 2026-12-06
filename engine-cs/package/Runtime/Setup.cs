#nullable enable
// setup.ts: making a mission (createMission): its map (mapgen.ts, maps.ts or base.ts), the squad, the dead and their
// plans, the objective, the evacuation and the night's lights.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Engine
{
    /// <summary>A campaign soldier going into a mission, with everything already computed.</summary>
    public sealed class SquadMember
    {
        public string CampaignId { get; set; } = "";
        public string Name { get; set; } = "";
        public string? Nickname { get; set; }
        public Appearance? Appearance { get; set; }
        public int? WeaponTier { get; set; }
        public int? ArmorTier { get; set; }
        /// <summary>A found weapon's name, when the soldier carries one (docs/FASE4.md).</summary>
        public string? WeaponName { get; set; }
        public int Owner { get; set; } // Slot
        /// <summary>The class, or 'rookie' for a recruit with no class yet.</summary>
        public string Template { get; set; } = ""; // TemplateIds
        public int Rank { get; set; }
        public List<string> Perks { get; set; } = new List<string>(); // PerkIds
        public UnitMods Mods { get; set; } = new UnitMods();
        public int MaxHp { get; set; }
        public int Hp { get; set; }
        public Dictionary<string, int> Charges { get; set; } = new Dictionary<string, int>(); // ChargeIds → uses (Partial<Record>)
        public int Will { get; set; }
        public int Armor { get; set; }
        public List<string> Gear { get; set; } = new List<string>(); // ItemIds
        /// <summary>Backpack slots, when not BACKPACK_SLOTS (the Chapistería's one more, docs/FASE8.md §C).</summary>
        public int? PackSlots { get; set; }
        /// <summary>Its own weapons (docs/FASE8.md §A); absent, its class's.</summary>
        public Arms? Arms { get; set; }
        /// <summary>Spare magazines it sets out with (the Taller's munition); absent, SPARE_MAGS.</summary>
        public int? Mags { get; set; }
        /// <summary>Its experience lines, to fill out there (docs/FASE10.md §2).</summary>
        public MissionLines? Lines { get; set; }
        /// <summary>A run's soldier (H3): its pack and its kit's places, copied onto the unit (Unit.Pack, Unit.Kit).</summary>
        public GearGrid? Pack { get; set; }
        public KitPlaces? Kit { get; set; }
    }

    /// <summary>MapSource's `kind`.</summary>
    public static class MapSourceKinds
    {
        public const string Handmade = "handmade";
        public const string Generated = "generated";
        public const string Base = "base";

        public static readonly IReadOnlyList<string> All = new[] { Handmade, Generated, Base };
    }

    /// <summary>
    /// Hand-made map by id, or a procedural one from a biome and a seed. `site`: a scenario other than the biome's usual one
    /// (playtest 2026-10-14, #25). `base`: the campaign's base, for its siege (docs/FASE12.md §11).
    ///   | { kind: 'handmade'; id: string }
    ///   | { kind: 'generated'; biome: Biome; seed: number; site?: Site; medical?: 'clinic' | 'ward' | 'hospital' }
    ///   | { kind: 'base'; base: BaseState }
    /// </summary>
    public sealed class MapSource
    {
        public string Kind { get; set; } = MapSourceKinds.Generated; // MapSourceKinds
        /// <summary>A hand-made map's (maps.ts MAPS).</summary>
        public string? Id { get; set; }
        public string? Biome { get; set; } // Biomes
        /// <summary>A generated map's; missing on the others (a campaign's siege offer is `{ kind: 'handmade', id: 'bastion' }`).</summary>
        public int? Seed { get; set; }
        public string? Site { get; set; } // Sites
        public string? Medical { get; set; } // MedicalSiteKinds
        public BaseState? Base { get; set; }

        public static MapSource Handmade(string id)
        {
            return new MapSource { Kind = MapSourceKinds.Handmade, Id = id };
        }

        public static MapSource Generated(string biome, int seed, string? site = null, string? medical = null)
        {
            return new MapSource { Kind = MapSourceKinds.Generated, Biome = biome, Seed = seed, Site = site, Medical = medical };
        }

        public static MapSource OfBase(BaseState @base)
        {
            return new MapSource { Kind = MapSourceKinds.Base, Base = @base };
        }
    }

    /// <summary>MissionOptions.leader: `{ template: TemplateId; name: string }`.</summary>
    public sealed class MissionLeader
    {
        public string Template { get; set; } = ""; // TemplateIds
        public string Name { get; set; } = "";
    }

    /// <summary>MissionOptions.siegePlan: `{ count: number; sides: number[] }`.</summary>
    public sealed class SiegePlan
    {
        public int Count { get; set; }
        public List<int> Sides { get; set; } = new List<int>();
    }

    public sealed class MissionOptions
    {
        public MapSource Map { get; set; } = new MapSource();
        /// <summary>Seats taking part; soldiers are split evenly between them.</summary>
        public List<int> Slots { get; set; } = new List<int>();
        public Rng Rng { get; set; } = new Rng(0);
        public string? Kind { get; set; } // MissionKinds
        public int? SquadSize { get; set; }
        /// <summary>Campaign squad; when absent a default squad is generated (skirmish).</summary>
        public List<SquadMember>? Squad { get; set; }
        /// <summary>Alien pods in order; defaults to the map's pods or a plan for the difficulty.</summary>
        public List<List<string>>? Pods { get; set; } // TemplateIds
        /// <summary>1 (easy) to 4 (hard): default pods and reinforcements.</summary>
        public int? Difficulty { get; set; }
        /// <summary>Objective timer override.</summary>
        public int? Turns { get; set; }
        /// <summary>Added to every hack attempt (campaign research).</summary>
        public int? HackBonus { get; set; }
        /// <summary>Skirmish: soldiers start as sergeants to captains with random abilities.</summary>
        public bool? Veterans { get; set; }
        public CampaignMission? CampaignMission { get; set; }
        /// <summary>Rescue: who waits at the objective (story chapters, side quests); a random name otherwise.</summary>
        public string? VipName { get; set; }
        /// <summary>A sabotage's alarm (playtest 2026-10-15, #14), and what the objective is called.</summary>
        public string? Alarm { get; set; } // Alarms
        public string? ObjectiveName { get; set; }
        /// <summary>Names the first enemy of this kind (a side quest's leader).</summary>
        public MissionLeader? Leader { get; set; }
        /// <summary>A night mission (docs/ALTURA-Y-NOCHE.md): one more group of the dead, and the living see less.</summary>
        public bool? Night { get; set; }
        /// <summary>Played in real time (docs/TIEMPO-REAL.md): the host's clock runs it from a pause at the start.</summary>
        public bool? Realtime { get; set; }
        /// <summary>The living hold it (docs/ZOMBIS-PRIMERO.md): their bands and their garrison; without it, the dead's.</summary>
        public bool? Living { get; set; }
        /// <summary>A recovery whose story puts the item outdoors (playtest 2026-10-14, #27).</summary>
        public bool? ItemOutdoors { get; set; }
        /// <summary>The campaign counts its pistols (CampaignState.Pistols; Arturo, 1/11): MissionState.Pistols.</summary>
        public bool? Pistols { get; set; }
        /// <summary>Still winter in the campaign (campaign.ts wintry): the map under snow.</summary>
        public bool? Snow { get; set; }
        /// <summary>Rain or snow falling (Weathers; Campaign.OfferWeather); null, clear.</summary>
        public string? Weather { get; set; }
        /// <summary>A campaign's siege (docs/FASE12.md §11.5): how many of the dead come in all, and by which sides; without it, the test siege's waves.</summary>
        public SiegePlan? SiegePlan { get; set; }
        /// <summary>La Lata's vehicle in a campaign (campaign.ts VEHICLE_SEATS: 0 todoterreno … 3 autobús); the bus without it.</summary>
        public int? Vehicle { get; set; }
        /// <summary>
        /// A run's fight (cuadro 122, Arturo 22/11: no abandoning, and a game lost with nobody left): La Lata always, a Limpieza's
        /// too, where leaving on it is a retreat (CheckOutcome), with no clock. Without it, a Limpieza has none, as before.
        /// </summary>
        public bool? EvacAlways { get; set; }
        /// <summary>Where defenders stand when a siege begins (campaign.ts siegePosts, by campaignId): the rest, at the spawns.</summary>
        public Dictionary<string, Vec2>? Posts { get; set; }
        /// <summary>The runs' «horda despierta» (H3): every group alert, and a wave by an edge in the first enemy turn (MissionState.Awake).</summary>
        public bool? Awake { get; set; }
        /// <summary>A run's Asedio (H5): La Lata on this turn, waves every two turns before it (MissionState.HoldUntil).</summary>
        public int? HoldUntil { get; set; }
        /// <summary>A run's Travesía (H5): the squad starts at the far end from La Lata, the horde behind it.</summary>
        public bool? Crossing { get; set; }
        /// <summary>A run's Sigilo (H5): a recovery that must stay unseen (MissionState.Stealth).</summary>
        public bool? Stealth { get; set; }
        /// <summary>A run's Guarida (H5): the guard's template; the reward's box in its room (MissionState.Lair).</summary>
        public string? Guard { get; set; } // TemplateIds
        /// <summary>A boss's fight (H6): the first unit of its template in the groups is the one to kill (MissionState.Boss).</summary>
        public string? Boss { get; set; } // TemplateIds
        /// <summary>A run's normal node (Gameplay, 16/11): La Lata near the squad (GenOptions.EvacNear).</summary>
        public bool? EvacNear { get; set; }
        /// <summary>N19: La Lata where the squad comes in (GenOptions.EvacAtEntry).</summary>
        public bool? EvacAtEntry { get; set; }
        /// <summary>N9: the game's level's share of the lone dead (Levels.Def.Dead); missing, 1.</summary>
        public double? DeadScale { get; set; }
        /// <summary>A run's Saqueadores (G23.5): a camp of the living with its stash (GenOptions.Camp, MissionState.Raiders).</summary>
        public bool? Raiders { get; set; }
        /// <summary>
        /// A run's Rescate (N2): the survivor at the objective, a recruit with a knife (RunFights.SurvivorOf), captive till
        /// talked to, in a circle to look in (MissionState.SearchArea). Without it, the VIP of before (VipName).
        /// </summary>
        public SquadMember? Survivor { get; set; }
        /// <summary>A run's La Lata's seats (MissionState.Seats, N2): who doesn't fit is lost.</summary>
        public int? Seats { get; set; }
        /// <summary>A run's Rescate with Cuervos (RunNode.Guarded, MissionState.Guarded): the survivor their prisoner.</summary>
        public bool? Guarded { get; set; }
    }

    public static partial class Setup
    {
        /// <summary>What a skirmish soldier carries in the hand (docs/FASE9.md §6): one of these, at random.</summary>
        private static readonly IReadOnlyList<string> SkirmishArms = new[] { FoundWeaponIds.AssaultRifle, FoundWeaponIds.PumpShotgun, FoundWeaponIds.PrecisionRifle, FoundWeaponIds.MachineGun };
        /// <summary>And on the belt: grenades, and one of these.</summary>
        private static readonly IReadOnlyList<string> SkirmishBelt = new[] { ItemIds.FirstAid, ItemIds.SmokeGrenade, ItemIds.Flashbang };

        /// <summary>A skirmish soldier (docs/FASE10.md §7): a weapon and gear at random; a veteran, bars filled in every line and its board.</summary>
        private static (FighterStats Stats, Arms Arms, List<string> Gear, MissionLines Lines) SkirmishSoldier(Rng rng, bool veteran)
        {
            var primary = rng.Pick(SkirmishArms);
            var arms = new Arms { Primary = primary, Melee = rng.Next() < 0.5 ? FoundWeaponIds.Machete : null };
            var gear = new List<string> { ItemIds.FragGrenade, rng.Pick(SkirmishBelt) };
            var lines = veteran ? Bars.VeteranSkills(rng) : Bars.RecruitSkills(rng);
            var board = veteran ? (IReadOnlyList<string>)lines.Board! : new string[0];
            return (Bars.FighterStatsOf(lines.Skills, lines.Growth, board, gear, arms), arms, gear, Bars.MissionLinesOf(lines.Skills, lines.Growth));
        }

        /// <summary>Whether a unit counts its spare magazines (docs/FASE7.md): the squad's, with a weapon that takes them.</summary>
        private static bool CountsMags(string team, string weapon)
        {
            return team == Teams.Xcom && Content.Weapons[weapon].Clip > 0;
        }

        private static Arms CopyArms(Arms a)
        {
            return new Arms
            {
                Primary = a.Primary,
                PrimaryId = a.PrimaryId,
                Condition = a.Condition,
                Mods = a.Mods != null ? new List<string>(a.Mods) : null,
                PistolMods = a.PistolMods != null ? new List<string>(a.PistolMods) : null,
                Melee = a.Melee,
                MeleeId = a.MeleeId,
                Pistol = a.Pistol,
                PistolId = a.PistolId,
                Second = a.Second,
            };
        }

        /// <summary>
        /// A soldier's own weapons, loaded, and its spare magazines (docs/FASE8.md §A): TypeScript's `armed(u, m)`, a
        /// Partial&lt;Unit&gt; worked out on `u` as makeUnit gave it, spread over the unit being made.
        /// </summary>
        private static Action<Unit> Armed(Unit u, Arms? marms, int? mags)
        {
            if (marms == null)
            {
                if (mags != null && u.Mags != null) return (unit) => unit.Mags = mags;
                return (unit) => { };
            }
            var arms = CopyArms(marms);
            var withArms = Events.CloneUnit(u);
            withArms.Arms = arms;
            // Without a gun at all (Arturo, 1/11: no pistol, nothing in the hand), nothing to load.
            var ammo = Content.HasGun(withArms) ? Content.ClipOf(withArms, AbilityIds.Shoot) : 0;
            var primary = !string.IsNullOrEmpty(arms.Primary);
            // N11: a second long gun's rounds are the pistol's.
            var side = arms.Pistol != false || Content.SecondGun(withArms);
            var sideAmmo = Content.ClipOf(withArms, AbilityIds.Pistol);
            return (unit) =>
            {
                unit.Arms = arms;
                unit.Ammo = ammo;
                if (primary && side) unit.PistolAmmo = sideAmmo;
                unit.Mags = mags ?? 0;
            };
        }

        /// <summary>A unit of a kind, on `pos` (on the ground unless it says its level).</summary>
        public static Unit MakeUnit(string id, string template, string name, int? owner, Pos pos, string? podId)
        {
            var t = Content.Templates[template];
            var u = new Unit
            {
                Id = id,
                Team = t.Team,
                Template = template,
                Name = name,
                Owner = owner,
                Pos = Grid.ToPos(pos),
                Hp = t.Hp,
                MaxHp = t.Hp,
                Armor = t.Armor,
                Ap = t.Team == Teams.Xcom ? Content.ApPerTurn : 0,
                Ammo = Content.Weapons[t.Weapon].Clip,
                Charges = new Dictionary<string, int>(t.Charges),
                Overwatch = false,
                Hunkered = false,
                Aided = 0,
                Stunned = false,
                Alive = true,
                Evacuated = false,
                PodId = podId,
                Rank = 0,
                Perks = new List<string>(),
                Mods = Content.ZeroMods,
                Kills = 0,
                CampaignId = null,
                Objective = false,
                Captive = false,
                Will = t.Will,
                Cooldowns = new Dictionary<string, int>(),
                KillZone = false,
                ReactedTo = new List<string>(),
                Suppressing = null,
                SuppressedBy = null,
                Marked = 0,
                Ruptured = 0,
                Disoriented = 0,
                Panicked = false,
                ControlledBy = null,
                ControlTurns = 0,
                Reanimated = false,
                Refunded = false,
                Gear = new List<string>(),
            };
            // The enemies look one way from the start (los.ts inViewCone): one of eight, from where they stand, no dice spent.
            if (t.Team != Teams.Xcom) u.Facing = (((pos.X * 7 + pos.Y * 13 + id.Length) % 8) * Math.PI) / 4;
            if (template == TemplateIds.Zombie) u.Outfit = OutfitOf(id, pos);
            if (CountsMags(t.Team, t.Weapon)) u.Mags = Content.SpareMags;
            return u;
        }

        /// <summary>
        /// The uniform a common zombie wore (Unit.Outfit): Content.Uniforms.Police in a hundred a policeman's, the next
        /// Military a soldier's; from where it stands and its id, as its facing, no dice spent.
        /// </summary>
        private static string? OutfitOf(string id, Pos pos)
        {
            var roll = (pos.X * 31 + pos.Y * 17 + id.Sum((ch) => ch) * 7) % 100;
            return roll < Content.Uniforms.Police ? Outfits.Police : roll < Content.Uniforms.Police + Content.Uniforms.Military ? Outfits.Military : null;
        }

        public static readonly IReadOnlyDictionary<string, string> MissionNames = new Dictionary<string, string>
        {
            [MissionKinds.Elimination] = "Limpieza",
            [MissionKinds.Recovery] = "Botín",
            [MissionKinds.Sabotage] = "Sabotaje",
            [MissionKinds.Hack] = "Arreglar la radio",
            [MissionKinds.Rescue] = "Rescate",
            [MissionKinds.Scavenge] = "Saqueo",
        };

        /// <summary>How a night mission is labelled (placeholder for Lore).</summary>
        public const string NightLabel = "De noche";

        /// <summary>The extra group of the dead a night mission starts with (NIGHT in content.ts).</summary>
        public static List<string> NightPod(int difficulty)
        {
            // Twice as many as before the playtest of 2026-10-14 (#26): the night is theirs.
            return difficulty >= 3
                ? new List<string> { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Xenoid, TemplateIds.Xenoid }
                : new List<string> { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie };
        }

        public static readonly IReadOnlyDictionary<string, string> BiomeNames = new Dictionary<string, string>
        {
            [Biomes.City] = "Ciudad",
            [Biomes.Wilds] = "Afueras",
            [Biomes.Facility] = "Fábrica",
        };

        /// <summary>
        /// XCOM turns to secure each objective, tuned on 36×36 maps (see `missionTurns`). Only where the clock makes sense
        /// (Arturo, 5/11: «una bomba, una alarma, se está cayendo algo»): the sabotage's alarm. A recovery (Content.RecoveryTurns),
        /// a hack and a rescue had theirs till 0.11.9; La Lata waits for them now.
        /// </summary>
        public static readonly IReadOnlyDictionary<string, int> MissionTurnsByKind = new Dictionary<string, int>
        {
            [MissionKinds.Sabotage] = 10,
        };

        /// <summary>
        /// A mission saved half played under rules since changed, brought up to date as it is loaded (the room, before
        /// resuming it): the clock off where there is none now (Arturo, 5/11).
        /// </summary>
        public static void UpToDate(GameState s)
        {
            if (s.Mission != null && s.Mission.TurnsLeft != null && !MissionTurnsByKind.ContainsKey(s.Mission.Kind)) s.Mission.TurnsLeft = null;
            // A run's fight saved half played before the 0.14.0 (Producto's review of 23/11): its pits, as one set out now
            // (NoPits). Without La Lata (a Limpieza had none) it may be abandoned (Rules.AbandonAllowed).
            if (s.Run != null && s.Mission != null && s.Mission.Pits == null && s.Mission.EvacZone.Count > 0 && s.Outcome == null) NoPits(s);
            // A fight saved half played before M1 (0.14.1's and older): its buildings open to the outside found, as one set out
            // now (Buildings.FindOpen; Producto, cuadro 134: «sin excepción»).
            if (s.Mission != null && s.Outcome == null) Buildings.FindOpen(s);
            // A run's survivor saved half played before cuadro 140 (0.14.2's and older), with no pack: a recruit's, empty.
            if (s.Run != null && s.Mission != null && s.Outcome == null) SurvivorPack(s);
            // Gear with no id (Red, 23/11: a survivor's knife), numbered.
            if (s.Run != null && s.Mission != null && s.Outcome == null) NumberGear(s);
        }

        /// <summary>
        /// Turns to secure the objective on a map `size` tiles across: on bigger maps
        /// the objective lies further away, so every 6 tiles beyond 36 add a turn, half
        /// as much again when the data or the VIP has to be brought back to the evac.
        /// </summary>
        public static int? MissionTurns(string kind, double size)
        {
            if (!MissionTurnsByKind.TryGetValue(kind, out var @base)) return null;
            var extra = Math.Max(0, (size - 36) / 6);
            return @base + (int)Js.Round(kind == MissionKinds.Recovery || kind == MissionKinds.Rescue ? extra * 1.5 : extra);
        }

        /// <summary>The walk a generated map of 48 takes, today (the median of MissionLayout.route over its kinds, 19/10).</summary>
        private const int Route48 = 83;

        /// <summary>
        /// Turns by the walk the map's mission takes (docs/MAPAS.md §6: from the squad to the objective and on to the
        /// evacuation), as missionTurns gives a map whose walk is as long: a 48 map's at ROUTE_48, a 36's at three quarters
        /// of it. A bigger map whose walk is no longer gets no more turns.
        /// </summary>
        public static int? RouteTurns(string kind, int route)
        {
            return MissionTurns(kind, 36 + 48 * ((double)route / Route48 - 0.75));
        }

        /// <summary>A run's Rescate's circle to look in (N2): this wide, round a place at most half of it from the survivor.</summary>
        public const double SearchRadius = 5;

        /// <summary>The circle round somewhere near the survivor on `spot`, within the map: they are in it, seldom at its middle.</summary>
        private static SearchArea SearchAreaOf(MissionLayout layout, Vec2 spot, Rng rng)
        {
            var reach = (int)Math.Floor(SearchRadius / 2);
            var x = Math.Max(0, Math.Min(layout.Width - 1, spot.X - reach + rng.Int(2 * reach + 1)));
            var y = Math.Max(0, Math.Min(layout.Height - 1, spot.Y - reach + rng.Int(2 * reach + 1)));
            return new SearchArea { Center = new Vec2 { X = x, Y = y }, Radius = SearchRadius };
        }

        /// <summary>
        /// A run's survivor (N2) made a unit on `at` from what RunFights.SurvivorOf drew: nobody's and captive, without a
        /// move or an action till talked to.
        /// </summary>
        public static Unit SurvivorUnit(string id, SquadMember m, Pos at)
        {
            var u = MemberUnit(id, m, at);
            u.Owner = null;
            u.Captive = true;
            u.Ap = 0;
            u.Moves = 0;
            return u;
        }

        /// <summary>
        /// A squad member made a unit on `at` (a campaign's soldier, its arms, stats, pack and kit); a run's survivor too
        /// (N2), with no campaign id till they join.
        /// </summary>
        private static Unit MemberUnit(string id, SquadMember m, Pos at)
        {
            var u = MakeUnit(id, m.Template, m.Name, m.Owner, at, null);
            var arm = Armed(u, m.Arms, m.Mags);
            u.Rank = m.Rank;
            u.Ap = Content.ApPerTurnOf(u);
            u.Perks = new List<string>(m.Perks);
            u.Mods = Content.AddMods(m.Mods, new UnitMods());
            u.MaxHp = m.MaxHp;
            u.Hp = m.Hp;
            u.Charges = new Dictionary<string, int>(m.Charges);
            u.CampaignId = string.IsNullOrEmpty(m.CampaignId) ? null : m.CampaignId;
            u.Nickname = m.Nickname;
            u.Appearance = m.Appearance != null ? CopyAppearance(m.Appearance) : null;
            u.WeaponTier = m.WeaponTier;
            u.ArmorTier = m.ArmorTier;
            if (!string.IsNullOrEmpty(m.WeaponName)) u.WeaponName = m.WeaponName;
            u.Will = m.Will;
            u.Armor = m.Armor;
            if (m.PackSlots != null && m.PackSlots != 0) u.PackSlots = m.PackSlots;
            if (m.Lines != null) u.Lines = Bars.MissionLinesOf(m.Lines.Start, m.Lines.Growth, m.Lines.Bonus);
            arm(u);
            u.Gear = new List<string>(m.Gear);
            // A run's soldier (H3): its pack and its kit, its own copy.
            if (m.Pack != null) u.Pack = Gears.CloneGrid(m.Pack);
            // Arco y ballesta (cuadro 102): a run's soldier counts the arrows in its pack.
            RunPack.SyncArrows(u);
            if (m.Kit != null)
            {
                u.Kit = Gears.ClonePlaces(m.Kit);
                // N18: a yellow's round more, once its kit is there (Tiers.Firing).
                if (Content.HasGun(u)) u.Ammo = Content.ClipOf(u, AbilityIds.Shoot);
                if (u.PistolAmmo != null) u.PistolAmmo = Content.ClipOf(u, AbilityIds.Pistol);
            }
            return u;
        }

        /// <summary>
        /// How long La Lata is at each stage (campaign.ts VEHICLE_SEATS: the 4×4, the van, the lorry, the bus; and the runs'
        /// motorbike, Runs.Moto, N4), in tiles, as Arte draws it.
        /// </summary>
        private static readonly IReadOnlyList<int> VehicleLength = new[] { 3, 4, 6, 9, 2 };

        /// <summary>
        /// The place the map keeps for the bus cut to La Lata's length (Arte, 20/10): its nose where it was, what is behind
        /// it ground again. Never longer than the place.
        /// </summary>
        private static void FitVehicle(MissionLayout layout, int vehicle)
        {
            var bus = layout.EvacBus;
            if (bus == null) return;
            var d = Grid.Dirs4[bus.Heading];
            int Along(Vec2 p) => p.X * d.X + p.Y * d.Y;
            var nose = bus.Tiles.Count > 0 ? bus.Tiles.Max(Along) : double.NegativeInfinity;
            var length = VehicleLength[Math.Max(0, Math.Min(VehicleLength.Count - 1, vehicle))];
            var kept = bus.Tiles.Where((p) => Along(p) > nose - length).ToList();
            foreach (var p in bus.Tiles)
            {
                if (kept.Contains(p)) continue;
                layout.Tiles[p.Y * layout.Width + p.X] = TileKinds.Floor;
                if (layout.Decor != null) layout.Decor[p.Y * layout.Width + p.X] = 0;
            }
            // The motorbike is low, as a parked car (nota 19 del 28/11, cuadro 207: as `high` as the bus it hid the dead behind
            // it from whoever stood by it): half cover, seen and shot over.
            if (vehicle == Runs.Moto) foreach (var p in kept) layout.Tiles[p.Y * layout.Width + p.X] = TileKinds.Low;
            bus.Tiles = kept;
        }

        /// <summary>The side of the map a source makes (a generated town is bigger: mapgen.ts generatedSize), for its groups of the dead.</summary>
        public static int SideOf(MapSource map)
        {
            if (map.Kind != MapSourceKinds.Generated) return Mapgen.GenSize;
            var (width, height) = Mapgen.GeneratedSize(map.Biome!, map.Site, map.Medical == MedicalSiteKinds.Hospital);
            return Math.Max(width, height);
        }

        /// <summary>How many more of the dead a map bigger than GEN_SIZE has, besides those its size brings (scalePods).</summary>
        public const double BigMapDead = 1.25;

        /// <summary>
        /// As many groups as the map's side is longer than 48 (docs/MAPAS.md §6), and a quarter more on a big one: 13 at 64
        /// and 15 at 72 at difficulty 2, the first ones again. With a `share` below 1 (Places.DeadShare), that part of them,
        /// fewer than the plan's own if it comes to that.
        /// </summary>
        public static List<List<string>> ScalePods(IReadOnlyList<IReadOnlyList<string>> plan, int side, double share = 1)
        {
            // On the big maps a quarter more besides (Ana and Arturo, 20/10: since the maps grew it had got easier).
            var n = (int)Js.Round(((double)(plan.Count * side) / Mapgen.GenSize) * (side > Mapgen.GenSize ? BigMapDead : 1) * share);
            var out_ = new List<List<string>>();
            for (var i = 0; i < (share < 1 ? Math.Max(1, n) : Math.Max(plan.Count, n)); i++) out_.Add(new List<string>(plan[i % plan.Count]));
            return out_;
        }

        /// <summary>
        /// A plan's groups for the map they go to (scalePods): what a campaign's operation brings when it is launched. A
        /// city's as its size makes them; anywhere else, its place's share of a town's (Places.DeadShare, Arturo 31/10:
        /// «en la ciudad tiene sentido que haya muchos pero en un pueblo o en el campo menos»), whatever the map's size.
        /// </summary>
        public static List<List<string>> PodsFor(MapSource map, List<List<string>> plan, int? story = null)
        {
            if (map.Kind != MapSourceKinds.Generated || plan.Count == 0) return plan;
            var place = Places.Of(map, story);
            return place == null || place == Places.City ? ScalePods(plan, SideOf(map)) : ScalePods(plan, Mapgen.TownSize, Places.DeadShare[place]);
        }

        private static List<List<string>> Groups(params string[][] groups)
        {
            return groups.Select((g) => g.ToList()).ToList();
        }

        /// <summary>
        /// The dead by difficulty for procedural maps (docs/ZOMBIS-PRIMERO.md): every
        /// mission is the dead's, but those where the living hold something
        /// (livingPlan). Three times as many as at first (playtest 2026-10-14, #26:
        /// going into town has to be a risk): about 20 at difficulty 1 and 45 at 4, in
        /// groups of three to five spread over the map, so the streets are full of them.
        /// </summary>
        public static List<List<string>> PodPlan(int difficulty)
        {
            const string z = TemplateIds.Zombie;
            const string xenoid = TemplateIds.Xenoid;
            const string bloater = TemplateIds.Bloater;
            const string sectoid = TemplateIds.Sectoid;
            const string mec = TemplateIds.Mec;
            switch (Math.Max(1, Math.Min(4, difficulty)))
            {
                case 1:
                    return Groups(new[] { z, z, z }, new[] { z, z, z }, new[] { z, z, z, bloater }, new[] { z, z, z }, new[] { z, z, z, z }, new[] { z, z, z });
                case 2:
                    return Groups(new[] { z, z, xenoid }, new[] { sectoid, z, z }, new[] { z, z, z, bloater }, new[] { z, xenoid, z, z }, new[] { z, z, z }, new[] { z, z, z, z }, new[] { z, xenoid, z }, new[] { z, z, z, bloater });
                case 3:
                    return Groups(
                        new[] { z, z, z, xenoid },
                        new[] { mec, z, z, z },
                        new[] { sectoid, z, xenoid, z },
                        new[] { z, z, z, bloater },
                        new[] { z, z, xenoid, z },
                        new[] { z, z, z, z },
                        new[] { mec, z, z },
                        new[] { z, z, z, bloater },
                        new[] { z, xenoid, z, z });
                default:
                    return Groups(
                        new[] { mec, z, z, z, z },
                        new[] { sectoid, xenoid, z, z },
                        new[] { xenoid, xenoid, z, z },
                        new[] { bloater, z, z, z, z },
                        new[] { mec, xenoid, z, z },
                        new[] { z, z, z, z, z },
                        new[] { sectoid, z, z, z },
                        new[] { bloater, z, z, z, xenoid },
                        new[] { mec, z, z, z },
                        new[] { z, z, xenoid, z, z });
            }
        }

        /// <summary>
        /// Bands of the living (the Cuervos, the Congregación) by difficulty: only in
        /// the missions that are theirs (docs/ZOMBIS-PRIMERO.md), two of them with two
        /// groups of the dead about (missionPods).
        /// </summary>
        public static List<List<string>> LivingPlan(int difficulty)
        {
            const string trooper = TemplateIds.Trooper;
            const string officer = TemplateIds.Officer;
            const string lancer = TemplateIds.Lancer;
            switch (Math.Max(1, Math.Min(4, difficulty)))
            {
                case 1:
                    return Groups(new[] { trooper, trooper }, new[] { trooper, officer }, new[] { trooper, trooper, lancer });
                case 2:
                    return Groups(new[] { trooper, lancer }, new[] { trooper, officer }, new[] { trooper, trooper, lancer });
                case 3:
                    return Groups(new[] { officer, lancer }, new[] { officer, trooper, trooper }, new[] { lancer, trooper, trooper });
                default:
                    return Groups(new[] { officer, lancer, trooper }, new[] { officer, trooper, trooper }, new[] { lancer, officer });
            }
        }

        /// <summary>
        /// The enemy groups of a procedural mission (docs/ZOMBIS-PRIMERO.md): a
        /// Saqueo's dead scattered about; a mission of the living, two of their bands
        /// and two groups of the dead; any other, the dead.
        /// </summary>
        public static List<List<string>> MissionPods(int difficulty, string kind, bool living = false)
        {
            if (kind == MissionKinds.Scavenge) return ScavengePlan(difficulty);
            return living ? LivingPlan(difficulty).Take(2).Concat(PodPlan(difficulty).Take(2)).ToList() : PodPlan(difficulty);
        }

        /// <summary>
        /// Saqueo: the dead scattered about the town in small groups, unaware. The
        /// horde comes later, by the edges (HORDE_WAVES).
        /// </summary>
        public static List<List<string>> ScavengePlan(int difficulty)
        {
            // Three times as many as at first (playtest 2026-10-14, #26), in small groups all over the town.
            const string z = TemplateIds.Zombie;
            const string xenoid = TemplateIds.Xenoid;
            const string bloater = TemplateIds.Bloater;
            const string sectoid = TemplateIds.Sectoid;
            const string mec = TemplateIds.Mec;
            switch (Math.Max(1, Math.Min(4, difficulty)))
            {
                case 1:
                    return Groups(new[] { z, z }, new[] { z, z }, new[] { z, z, z }, new[] { xenoid, z }, new[] { z, bloater, z }, new[] { z, z }, new[] { z, z, z }, new[] { z, z }, new[] { z, z, z }, new[] { z, xenoid });
                case 2:
                    return Groups(new[] { z, z, z }, new[] { z, xenoid, z }, new[] { z, z, bloater }, new[] { sectoid, z, z }, new[] { z, z, z }, new[] { z, z }, new[] { z, xenoid, z }, new[] { z, z, z, bloater }, new[] { z, z, z }, new[] { z, z, z });
                case 3:
                    return Groups(
                        new[] { z, z, xenoid },
                        new[] { mec, z, z },
                        new[] { z, z, bloater },
                        new[] { sectoid, z, z, z },
                        new[] { xenoid, z, z },
                        new[] { z, z, z, z },
                        new[] { z, xenoid, z },
                        new[] { z, z, z, bloater },
                        new[] { mec, z, z },
                        new[] { z, z, z, z });
                default:
                    return Groups(
                        new[] { z, z, z, xenoid },
                        new[] { mec, z, z, z },
                        new[] { bloater, z, z, z },
                        new[] { sectoid, z, xenoid, z },
                        new[] { mec, xenoid, z },
                        new[] { z, z, z, bloater },
                        new[] { xenoid, z, z, z },
                        new[] { z, z, z, z, z },
                        new[] { sectoid, z, z },
                        new[] { mec, z, z, z },
                        new[] { z, xenoid, z, z });
            }
        }

        /// <summary>
        /// Saqueo (docs/FASE2.md): who comes in each wave of the horde, by difficulty;
        /// the horde comes later, by the edges (HORDE_WAVES).
        /// </summary>
        private static readonly IReadOnlyDictionary<int, IReadOnlyList<string>> HordeWaves = new Dictionary<int, IReadOnlyList<string>>
        {
            [1] = new[] { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie },
            [2] = new[] { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Xenoid, TemplateIds.Xenoid },
            [3] = new[] { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Xenoid, TemplateIds.Xenoid, TemplateIds.Bloater, TemplateIds.Zombie },
            [4] = new[] { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Xenoid, TemplateIds.Xenoid, TemplateIds.Mec, TemplateIds.Bloater },
        };

        public static List<string> HordeWave(int difficulty)
        {
            return new List<string>(HordeWaves[Math.Max(1, Math.Min(4, difficulty))]);
        }

        /// <summary>
        /// Nobody drops in out of nowhere (playtest 2026-10-13): one more group on the
        /// map from the start, in the missions that had one (elimination from
        /// difficulty 3 on, and every mission with an objective but the Saqueo). The
        /// living's when the mission is theirs, the dead's round the objective
        /// otherwise (docs/ZOMBIS-PRIMERO.md).
        /// </summary>
        private static readonly IReadOnlyDictionary<int, IReadOnlyList<string>> GarrisonOf = new Dictionary<int, IReadOnlyList<string>>
        {
            [1] = new[] { TemplateIds.Trooper, TemplateIds.Trooper },
            [2] = new[] { TemplateIds.Trooper, TemplateIds.Lancer },
            [3] = new[] { TemplateIds.Officer, TemplateIds.Trooper, TemplateIds.Lancer },
            [4] = new[] { TemplateIds.Officer, TemplateIds.Lancer, TemplateIds.Trooper },
        };
        private static readonly IReadOnlyDictionary<int, IReadOnlyList<string>> DeadGarrison = new Dictionary<int, IReadOnlyList<string>>
        {
            [1] = new[] { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Zombie },
            [2] = new[] { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Xenoid },
            [3] = new[] { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Xenoid, TemplateIds.Bloater },
            [4] = new[] { TemplateIds.Zombie, TemplateIds.Zombie, TemplateIds.Mec, TemplateIds.Xenoid },
        };

        public static List<string>? Garrison(string kind, int difficulty, bool living = false)
        {
            if (kind == MissionKinds.Scavenge || (kind == MissionKinds.Elimination && difficulty < 3)) return null;
            return new List<string>((living ? GarrisonOf : DeadGarrison)[Math.Max(1, Math.Min(4, difficulty))]);
        }

        /// <summary>A siege's wave comes in groups of at most this many, so that each finds room by its edge.</summary>
        private const int SiegeGroup = 5;

        /// <summary>
        /// A siege's waves (docs/FASE12.md, hito 1): one at the end of every enemy turn
        /// from the first to the eighth, with no turn empty (Arturo, 1/11: «tienen que
        /// aparecer cada turno zombies»; before, five, with a breath after the third and
        /// nothing after the sixth), more as it goes on, with the same specials: a Corredor,
        /// a Hinchado, an Acorazado, and a Corredor and a Chillón with the last. Each one's
        /// groups spread over every side the siege comes by at once (Ana, 23/10: «que
        /// lleguen de todos lados y a la vez»).
        /// </summary>
        public static List<Reinforcement> SiegeWaves(int difficulty, Rng rng, SiegePlan? plan = null)
        {
            var d = Math.Max(1, Math.Min(4, difficulty));
            List<string> Zombies(int n) => Enumerable.Repeat(TemplateIds.Zombie, n).ToList();
            // A campaign's siege brings its own count, the same five specials and the zombies for the rest, spread over
            // the eight waves (more as it goes on; what the rounding leaves, to the waves it shortchanged most). One too small
            // for them all, the first (Campaign.SiegeOpening), is plain zombies, one a turn at least.
            var share = new[] { 0.08, 0.1, 0.11, 0.12, 0.13, 0.14, 0.15, 0.17 };
            var plain = plan != null && plan.Count < share.Length + 5;
            var total = plan != null ? Math.Max(share.Length, plain ? plan.Count : plan.Count - 5) : 0;
            var counts = share.Select((s) => Math.Max(1, (int)Math.Floor(total * s))).ToArray();
            var order = share.Select((s, k) => k).ToList();
            Js.Sort(order, (a, b) =>
            {
                var by = (total * share[b]) % 1 - (total * share[a]) % 1;
                return by != 0 && !double.IsNaN(by) ? by : b - a;
            });
            foreach (var k in order)
            {
                if (counts.Sum() >= total) break;
                counts[k]++;
            }
            int Many(int k, int test) => plan != null ? counts[k] : test;
            IEnumerable<string> With(params string[] specials) => plain ? new string[0] : specials;
            var waves = new List<(int Turn, List<string> Units)>
            {
                (1, Zombies(Many(0, 1 + d))),
                (2, Zombies(Many(1, 2 + d)).Concat(With(TemplateIds.Xenoid)).ToList()),
                (3, Zombies(Many(2, 2 + d)).Concat(With(TemplateIds.Bloater)).ToList()),
                (4, Zombies(Many(3, 2 + d))),
                (5, Zombies(Many(4, 3 + d)).Concat(With(TemplateIds.Mec)).ToList()),
                (6, Zombies(Many(5, 3 + d))),
                (7, Zombies(Many(6, 3 + d))),
                (8, Zombies(Many(7, 3 + d)).Concat(With(TemplateIds.Xenoid, TemplateIds.Sectoid)).ToList()),
            };
            // By the sides the plan says (what the Sala de radio hears), or any of the four.
            var sides = plan != null && plan.Sides.Count > 0 ? plan.Sides : new List<int> { 0, 1, 2, 3 };
            // Each side the plan names sees someone come by it: its first groups go one to each, in a random order.
            var first = plan != null ? new List<int>(sides) : new List<int>();
            for (var i = first.Count - 1; i > 0; i--)
            {
                var j = rng.Int(i + 1);
                var t = first[i];
                first[i] = first[j];
                first[j] = t;
            }
            var out_ = new List<Reinforcement>();
            var next = rng.Int(sides.Count);
            foreach (var w in waves)
            {
                // Over every side at once: as many groups as sides (fewer for a wave too small to split), dealt round them.
                var groups = Math.Max(1, Math.Min(Math.Min(sides.Count, (int)Math.Ceiling(w.Units.Count / 2.0)), w.Units.Count));
                var size = Math.Min(SiegeGroup, (int)Math.Ceiling((double)w.Units.Count / groups));
                for (var i = 0; i < w.Units.Count; i += size)
                {
                    var side = out_.Count < first.Count ? first[out_.Count] : sides[next++ % sides.Count];
                    out_.Add(new Reinforcement { Id = $"r{out_.Count + 1}", Turn = w.Turn, Pos = null, Units = w.Units.Skip(i).Take(size).ToList(), Landed = false, Horde = true, Side = side });
                }
            }
            return out_;
        }

        /// <summary>The pressure on the clock of sabotage and hack: zombies drawn in by the edges, at the end of these enemy turns.</summary>
        private static List<int> HordeTurns(string kind)
        {
            return kind == MissionKinds.Sabotage || kind == MissionKinds.Hack ? new List<int> { 4, 8 } : new List<int>();
        }

        /// <summary>Who a rescue frees, when it isn't a story's or a quest's (their sex is in lore.ts NAMED_SEX).</summary>
        /// <remarks>Who an ordinary rescue is for; the campaign picks one when it offers the operation (MissionOffer.vip).</remarks>
        public static readonly IReadOnlyList<string> VipNames = new[] { "Dra. Irina Sokolova", "Ing. Kenji Mori", "Alcaldesa Mara Velasco", "Dr. Femi Adebayo", "Agente Claire Dubois" };

        /// <summary>
        /// The battlefield a kind asks the generator for, when it isn't its own: a
        /// Saqueo is laid out like a recovery (houses, shops and offices toward the
        /// evac), and the recovery's item is never placed.
        /// </summary>
        private static readonly IReadOnlyDictionary<string, string> LayoutKind = new Dictionary<string, string> { [MissionKinds.Scavenge] = MissionKinds.Recovery };

        public static MissionLayout MissionLayout(MapSource map, string kind, List<int> podSizes, bool itemOutdoors = false, bool clinic = false, bool hospital = false, string? alarm = null, bool evacNear = false, bool camp = false, bool evac = false, bool evacEntry = false)
        {
            if (map.Kind == MapSourceKinds.Base) return Base.BaseLayout(map.Base!);
            if (map.Kind == MapSourceKinds.Handmade)
            {
                if (map.Id == null || !Maps.All.TryGetValue(map.Id, out var def)) throw new InvalidOperationException($"Unknown map {map.Id}");
                return Mapgen.HandmadeLayout(def, kind);
            }
            return Mapgen.GenerateLayout(new GenOptions
            {
                Biome = map.Biome!,
                Kind = LayoutKind.TryGetValue(kind, out var layoutKind) ? layoutKind : kind,
                PodSizes = podSizes,
                Seed = map.Seed ?? 0,
                Site = !string.IsNullOrEmpty(map.Site) ? map.Site : null,
                Medical = !string.IsNullOrEmpty(map.Medical) ? map.Medical : null,
                ItemOutdoors = itemOutdoors ? true : (bool?)null,
                Clinic = clinic ? true : (bool?)null,
                Hospital = hospital ? true : (bool?)null,
                Alarm = !string.IsNullOrEmpty(alarm) ? alarm : null,
                EvacNear = evacNear ? true : (bool?)null,
                EvacAtEntry = evacEntry ? true : (bool?)null,
                Camp = camp ? true : (bool?)null,
                Evac = evac ? true : (bool?)null,
            });
        }

        /// <summary>
        /// The lone dead of a mission, by its difficulty (1 to 4), over the patrols (Ana, 22/10: «que cuando entras en una casa
        /// pueda haber un zombi o dos, que cuando giras una esquina le tengas justo ahí»; Arturo: on top of them, a little
        /// harder). Each stands still where it is, facing anywhere, till it notices someone or hears something.
        /// </summary>
        public static readonly IReadOnlyList<int> Lurkers = new[] { 0, 3, 4, 5, 6 };
        /// <summary>None of them this near where the squad starts, nor this near the bus.</summary>
        private const int LurkerClear = 14;
        private const int LurkerBus = 5;
        /// <summary>Nor this near another of them, or the patrols.</summary>
        private const int LurkerGap = 7;
        private const int LurkerPodGap = 4;

        /// <summary>
        /// Where the lone dead wait (LURKERS): half inside the buildings, on a room's floor; half outside, just round a
        /// building's outer corner (one of its tiles diagonal to theirs, none beside), so one may be right there as the squad
        /// turns it. Never near where the squad starts, the bus or each other. On maps with buildings only.
        /// </summary>
        /// <remarks>`indoors` (the offices and the shed, H9): none at the corners out of doors (the strip is the squad's).</remarks>
        private static List<(Pos Pos, double Facing)> LurkerSpots(MissionLayout layout, IReadOnlyList<Unit> units, int count, Rng rng, bool indoors = false)
        {
            var w = layout.Width;
            var h = layout.Height;
            var tiles = layout.Tiles;
            var storeys = layout.Storeys;
            if (storeys == null || count <= 0) return new List<(Pos, double)>();
            int At(int x, int y) => y * w + x;
            // A ruin as a building (G14): its storeys gone, the dead wait in it and round its corners as before.
            var ruins = new HashSet<int>(layout.Ruins ?? new List<int>());
            bool Built(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && (Js.At(storeys, At(x, y), 0) > 0 || ruins.Contains(At(x, y)));
            bool Near(int x, int y, IEnumerable<Vec2> ps, double d) => ps.Any((p) => Js.Hypot(p.X - x, p.Y - y) < d);
            var dead = units.Where((u) => u.Team == Teams.Alien).Select((u) => (Vec2)u.Pos).ToList();
            var taken = new HashSet<int>(units.Select((u) => At(u.Pos.X, u.Pos.Y)));
            // Nobody waits on fire, nor in the alley round a map that is one building (cuadro 194).
            foreach (var f in layout.Fires ?? new List<Fire>()) taken.UnionWith(f.Tiles);
            taken.UnionWith(layout.Alley ?? new List<int>());
            // Nor in a police station's cell (H9): nobody goes in to finish them (Networking, R1: a Limpieza never won).
            foreach (var r in (layout.Interiors ?? new List<InteriorSite>()).SelectMany((x) => x.Rooms).Where((r) => r.Use == PoliceUses.Cells)) for (var y = r.Y; y < r.Y + r.H; y++) for (var x = r.X; x < r.X + r.W; x++) taken.Add(At(x, y));
            var inside = new List<Vec2>();
            var corners = new List<Vec2>();
            var diagonals = new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) };
            for (var y = 1; y < h - 1; y++)
            {
                for (var x = 1; x < w - 1; x++)
                {
                    var i = At(x, y);
                    if (tiles[i] != TileKinds.Floor || Js.At(layout.Elev, i, 0) != 0 || (layout.Ground != null && i < layout.Ground.Count && layout.Ground[i] == 4) || taken.Contains(i)) continue;
                    if (Near(x, y, layout.Spawns, LurkerClear) || Near(x, y, layout.EvacZone, LurkerBus) || Near(x, y, dead, LurkerPodGap)) continue;
                    if (Built(x, y)) inside.Add(new Vec2 { X = x, Y = y });
                    else if (!indoors && !Grid.Dirs4.Any((d) => Built(x + d.X, y + d.Y)) && diagonals.Count((dd) => Built(x + dd.Item1, y + dd.Item2)) == 1) corners.Add(new Vec2 { X = x, Y = y });
                }
            }
            var out_ = new List<(Pos Pos, double Facing)>();
            void Draw(List<Vec2> from, int n)
            {
                for (var tries = 0; tries < 60 && n > 0 && from.Count > 0; tries++)
                {
                    var p = from[rng.Int(from.Count)];
                    if (Near(p.X, p.Y, out_.Select((o) => (Vec2)o.Pos), LurkerGap)) continue;
                    // Facing anywhere: a way round it, at random.
                    var d = Grid.Dirs4[rng.Int(4)];
                    out_.Add((new Pos { X = p.X, Y = p.Y, Z = 0 }, Los.FacingTo(p, new Vec2 { X = p.X + d.X, Y = p.Y + d.Y })!.Value));
                    n--;
                }
            }
            Draw(inside, (int)Math.Ceiling(count / 2.0));
            Draw(corners, count - out_.Count);
            // Not enough corners: the rest inside, and the other way round.
            Draw(inside, count - out_.Count);
            return out_;
        }

        /// <summary>los.ts facingTo, where the point looked at may lie between tiles (the map's middle).</summary>
        private static double? FacingToward(Vec2 a, double bx, double by)
        {
            return a.X == bx && a.Y == by ? (double?)null : Js.Atan2(by - a.Y, bx - a.X);
        }

        public static GameState CreateMission(MissionOptions opts)
        {
            if (opts.Slots.Count == 0) throw new InvalidOperationException("A mission needs at least one player");
            var rng = opts.Rng;
            var difficulty = opts.Difficulty ?? 2;
            var handmade = opts.Map.Kind == MapSourceKinds.Handmade && opts.Map.Id != null && Maps.All.TryGetValue(opts.Map.Id, out var def) ? def : null;
            // On a base, it is always a siege (docs/FASE12.md).
            string kind = handmade?.Siege == true || opts.Map.Kind == MapSourceKinds.Base ? MissionKinds.Elimination : (opts.Kind ?? MissionKinds.Elimination);
            List<List<string>> basePlan;
            if (opts.Pods != null) basePlan = opts.Pods;
            else if (handmade != null)
            {
                // Object.keys(…).sort(): by UTF-16 code units, ordinal.
                var keys = handmade.Pods.Keys.ToList();
                Js.Sort(keys, (a, b) => string.CompareOrdinal(a, b));
                basePlan = keys.Select((k) => handmade.Pods[k].ToList()).ToList();
            }
            else basePlan = PodsFor(opts.Map, MissionPods(difficulty, kind, opts.Living == true), opts.CampaignMission?.Story);
            // The garrison from the start (the living's, if it is theirs); at night, the dead out in force too (a hand-made map has no room for either).
            var extra = Garrison(kind, difficulty, opts.Living == true);
            // A siege by night brings no more than its waves: nobody waits inside the base.
            var plan = new List<List<string>>(basePlan);
            if (extra != null) plan.Add(extra);
            if (opts.Night == true && opts.Map.Kind != MapSourceKinds.Base) plan.Add(NightPod(difficulty));
            var layout = MissionLayout(opts.Map, kind, plan.Select((p) => p.Count).ToList(), opts.ItemOutdoors == true, opts.CampaignMission?.Story == 1, opts.CampaignMission?.Story == 2, opts.Alarm, opts.EvacNear == true, opts.Raiders == true, opts.EvacAlways == true, opts.EvacAtEntry == true);
            // Cuadro 250: La Lata come in with the squad nose in, the squad ahead of it.
            if (opts.EvacAtEntry == true) NoseIn(layout, false);
            if (opts.Vehicle != null) FitVehicle(layout, opts.Vehicle.Value);
            if (opts.EvacAtEntry == true)
            {
                NoseIn(layout, true);
                FrontSpawns(layout);
            }
            // A run's Travesía (H5): the squad at the far end from La Lata.
            if (opts.Crossing == true) FarSpawns(layout);
            // A map that can't host the objective falls back to elimination.
            var objectiveMissing =
                (kind == MissionKinds.Recovery && layout.Item == null) ||
                (kind == MissionKinds.Hack && layout.Terminal == null) ||
                ((kind == MissionKinds.Sabotage || kind == MissionKinds.Rescue) && layout.ObjectiveSpot == null) ||
                (kind != MissionKinds.Elimination && layout.EvacZone.Count == 0);
            if (objectiveMissing) kind = MissionKinds.Elimination;
            var squadSize = Math.Min(opts.SquadSize ?? Content.SquadSize, layout.Spawns.Count);

            var names = Content.SoldierNames.ToList();
            for (var i = names.Count - 1; i > 0; i--)
            {
                var j = rng.Int(i + 1);
                var t = names[i];
                names[i] = names[j];
                names[j] = t;
            }

            var units = new List<Unit>();
            if (opts.Squad != null)
            {
                // Posted defenders where they were put (#58: on free ground); the rest, at the spawns left over.
                int At(Vec2 p) => p.Y * layout.Width + p.X;
                // A post a turret, a trap or the wire was built on since goes back to the spawns.
                var held = opts.Map.Kind == MapSourceKinds.Base ? Base.ArmedTiles(opts.Map.Base!) : new JsSet<int>();
                var posted = opts.Squad.Select((m) =>
                {
                    Vec2? p = null;
                    if (!string.IsNullOrEmpty(m.CampaignId) && opts.Posts != null && opts.Posts.TryGetValue(m.CampaignId, out var post)) p = post;
                    return p != null && Js.At(layout.Tiles, At(p), "") == TileKinds.Floor && !held.Has(At(p)) ? p : null;
                }).ToList();
                var taken = new HashSet<int>(posted.Where((p) => p != null).Select((p) => At(p!)));
                var spare = layout.Spawns.Where((p) => !taken.Contains(At(p))).ToList();
                var count = Math.Min(opts.Squad.Count, layout.Spawns.Count);
                for (var i = 0; i < count; i++)
                {
                    var m = opts.Squad[i];
                    Vec2? at = posted[i];
                    if (at == null && spare.Count > 0)
                    {
                        at = spare[0];
                        spare.RemoveAt(0);
                    }
                    at ??= layout.Spawns[i];
                    units.Add(MemberUnit($"s{i + 1}", m, Grid.Ground(at)));
                }
            }
            else
            {
                var perPlayer = (int)Math.Ceiling((double)squadSize / opts.Slots.Count);
                for (var i = 0; i < squadSize; i++)
                {
                    var owner = opts.Slots[Math.Min((int)Math.Floor((double)i / perPlayer), opts.Slots.Count - 1)];
                    var name = names[i].Name;
                    var sex = names[i].Sex;
                    var u = MakeUnit($"s{i + 1}", TemplateIds.Rookie, name, owner, Grid.Ground(layout.Spawns[i]), null);
                    var (stats, arms, gear, lines) = SkirmishSoldier(rng, opts.Veterans == true);
                    u.Rank = stats.Rank;
                    u.Ap = Content.ApPerTurnOf(u);
                    u.Perks = stats.Perks;
                    u.Mods = stats.Mods;
                    u.MaxHp = stats.MaxHp;
                    u.Hp = stats.MaxHp;
                    u.Charges = stats.Charges;
                    u.Will = stats.Will;
                    u.Armor = stats.Armor;
                    u.Gear = gear;
                    u.Appearance = Appearances.DefaultAppearance(owner, null, sex, name, Appearances.Wardrobe);
                    u.Lines = lines;
                    Armed(u, arms, Content.SpareMags)(u);
                    units.Add(u);
                }
            }

            // The base's own defences (docs/FASE12.md §11.4): its turrets, standing and with whatever they have left in them.
            var defences = opts.Map.Kind == MapSourceKinds.Base ? BaseDefences(opts.Map.Base!, layout.Width) : ((List<Unit> Turrets, List<Trap> Traps, List<int> Slow)?)null;
            if (defences != null) units.AddRange(defences.Value.Turrets);

            string? objectiveUnit = null;
            if (kind == MissionKinds.Sabotage && layout.ObjectiveSpot != null)
            {
                var relay = MakeUnit("relay", TemplateIds.Relay, opts.ObjectiveName ?? Content.Templates[TemplateIds.Relay].Name, null, Grid.Ground(layout.ObjectiveSpot), null);
                relay.Objective = true;
                units.Add(relay);
                objectiveUnit = "relay";
            }
            SearchArea? searchArea = null;
            if (kind == MissionKinds.Rescue && layout.ObjectiveSpot != null)
            {
                // A run's survivor (N2): a recruit with a knife, nobody's till talked to; the VIP of before otherwise.
                var vip = opts.Survivor != null ? SurvivorUnit("vip", opts.Survivor, Grid.Ground(layout.ObjectiveSpot)) : MakeUnit("vip", TemplateIds.Vip, opts.VipName ?? rng.Pick(VipNames), null, Grid.Ground(layout.ObjectiveSpot), null);
                if (opts.Survivor != null)
                {
                    searchArea = SearchAreaOf(layout, layout.ObjectiveSpot, new Rng(unchecked((uint)((opts.Map.Seed ?? 0) ^ 0x5ea7c4))));
                }
                vip.Captive = true;
                vip.Ap = 0;
                // Nor movement: on the first turn there is no TurnBegan to take it away (review of 10/11, #12).
                vip.Moves = 0;
                units.Add(vip);
                objectiveUnit = "vip";
            }

            var pods = new List<Pod>();
            var alienIndex = 0;
            // A map that is one building (H7, the hospital only inside; H9, the offices and the shed).
            var oneBuilding = opts.Map.Kind == MapSourceKinds.Generated && Sites.IsInside(opts.Map.Site);
            // From difficulty 2, one group of the living posted upstairs, where the map has room for it (decision 7 in docs/FASE6-PLAN.md).
            var perch = layout.Perch ?? new List<Pos>();
            var perched = difficulty >= 2 ? plan.FindIndex((members) => members.Count > 0 && members.Count <= perch.Count && members.All((t) => !Content.Templates[t].Undead)) : -1;
            for (var i = 0; i < plan.Count; i++)
            {
                var members = plan[i];
                var spot = i == perched ? new PodSpot { Tiles = perch, Patrol = new List<Pos>() } : Js.At(layout.Pods, i, null!);
                if (spot == null) continue;
                var pod = new Pod { Id = $"p{i + 1}", Active = false, UnitIds = new List<string>(), Patrol = spot.Patrol.Select(Grid.ToPos).ToList(), PatrolIndex = 0 };
                var k = 0;
                foreach (var template in members.Take(spot.Tiles.Count))
                {
                    var id = $"a{++alienIndex}";
                    units.Add(MakeUnit(id, template, Content.Templates[template].Name, null, spot.Tiles[k], pod.Id));
                    pod.UnitIds.Add(id);
                    k++;
                }
                if (pod.UnitIds.Count > 0) pods.Add(pod);
            }
            // A run's Guarida (H5): the reward's box in a room, its guard and group round it.
            var lair = !string.IsNullOrEmpty(opts.Guard) ? PlaceLair(layout, opts.Guard!, units, pods, ref alienIndex) : null;
            // Over the patrols, the lone dead that wait where they stand, in the houses and round the corners (Ana and Arturo, 22/10).
            if (layout.Siege != true && opts.Map.Kind == MapSourceKinds.Generated && plan.Any((members) => members.Any((t) => Content.Templates[t].Undead)))
            {
                // Drawn from the map's own seed, so the rest of the mission is as it was.
                // On the maps of H9 out of doors, as many as their ground holds (Places.WalkShare).
                var lone = Lurkers[Math.Min(difficulty, Lurkers.Count - 1)];
                var place = Places.Of(opts.Map, opts.CampaignMission?.Story);
                if (place != null && Places.WalkShare.TryGetValue(place, out var walk)) lone = Math.Max(1, (int)Js.Round(lone * walk));
                if (opts.DeadScale != null) lone = Math.Max(0, (int)Js.Round(lone * opts.DeadScale.Value));
                var spots = LurkerSpots(layout, units, lone, new Rng(unchecked((uint)((opts.Map.Seed ?? 0) ^ 0x2f6b))), Sites.IndoorsOnly(opts.Map.Site));
                for (var k = 0; k < spots.Count; k++)
                {
                    var id = $"a{++alienIndex}";
                    var pod = new Pod { Id = $"l{k + 1}", Active = false, UnitIds = new List<string> { id }, Patrol = new List<Pos>(), PatrolIndex = 0 };
                    var zombie = MakeUnit(id, TemplateIds.Zombie, Content.Templates[TemplateIds.Zombie].Name, null, spots[k].Pos, pod.Id);
                    zombie.Facing = spots[k].Facing;
                    units.Add(zombie);
                    pods.Add(pod);
                }
            }
            // On a map that is one building, the dead over its storeys (H7), on a seed of their own.
            if (oneBuilding) UpstairsDead(layout, units, pods, new Rng(unchecked((uint)((opts.Map.Seed ?? 0) ^ 0x75707374))));
            // The caged of a police station (H9; Arturo, 17/11), on a seed of their own.
            CagedDead(layout, units, pods, ref alienIndex, new Rng(unchecked((uint)((opts.Map.Seed ?? 0) ^ 0xca9ed))));
            // The dead in plain clothes that start inside a clinic or a hospital wear its patients' gowns (Arturo, 9/11: the patients
            // of Horror Asylum); a uniform stays a uniform.
            foreach (var site in layout.Medical ?? new List<MedicalSite>())
            {
                foreach (var u in units)
                {
                    if (u.Template != TemplateIds.Zombie || u.Outfit != null) continue;
                    if (u.Pos.X >= site.X && u.Pos.X < site.X + site.W && u.Pos.Y >= site.Y && u.Pos.Y < site.Y + site.H) u.Outfit = Outfits.Patient;
                }
            }
            var leader = opts.Leader != null ? units.FirstOrDefault((u) => u.Team == Teams.Alien && u.Template == opts.Leader.Template) : null;
            if (leader != null) leader.Name = opts.Leader!.Name;

            // A siege of the base (docs/FASE12.md): its waves; every door and barricade holds so much; the squad has its magazines at hand.
            var siege = layout.Siege == true ? new Siege { Hold = Content.Siege.Hold } : null;
            var reinforcements = siege != null
                ? SiegeWaves(difficulty, rng, opts.SiegePlan)
                : HordeTurns(kind).Select((turn, i) => new Reinforcement { Id = $"r{i + 1}", Turn = turn, Pos = null, Units = HordeWave(difficulty), Landed = false, Horde = true }).ToList();
            var breakables = layout.Breakables != null ? new Dictionary<int, int>(layout.Breakables) : new Dictionary<int, int>();
            if (siege != null && layout.Breakables == null)
            {
                for (var i = 0; i < layout.Tiles.Count; i++) if (layout.Tiles[i] == TileKinds.Door) breakables[i] = Content.Siege.Door;
                foreach (var b in layout.Barricades ?? new List<Vec2>()) breakables[b.Y * layout.Width + b.X] = Content.Siege.Barricade;
            }
            if (siege != null)
            {
                foreach (var u in units) if (u.Team == Teams.Xcom && u.Mags != null) u.Mags = Math.Max(u.Mags.Value, Content.Siege.Mags);
            }
            // A run's Asedio (H5): waves every two turns till La Lata comes.
            // A map that is one building (H7): its edges are out of play but the strip, so the waves by any edge there is room
            // on (the strip, the rooms by the outer walls).
            if (opts.HoldUntil != null && siege == null) reinforcements.AddRange(HoldWaves(difficulty, opts.HoldUntil.Value, reinforcements.Count + 1).Select((r) =>
            {
                if (oneBuilding) r.Side = null;
                return r;
            }));
            // The runs' «horda despierta» (H3): every group alert from the start, and a wave by an edge in the first enemy turn.
            var awake = opts.Awake == true && siege == null;
            if (awake)
            {
                foreach (var pod in pods) pod.Active = true;
                reinforcements.Add(new Reinforcement { Id = $"r{reinforcements.Count + 1}", Turn = 1, Pos = null, Units = HordeWave(difficulty), Landed = false, Horde = true });
            }

            var mission = new MissionState
            {
                Kind = kind,
                TurnsLeft = kind == MissionKinds.Elimination ? null : opts.Turns ?? (layout.Route != null && layout.Route != 0 ? RouteTurns(kind, layout.Route.Value) : MissionTurns(kind, Math.Max(layout.Width, layout.Height))),
                Item = kind == MissionKinds.Recovery && layout.Item != null ? new MissionItem { Pos = Grid.Ground(layout.Item), Carrier = null, Evacuated = false } : null,
                EvacZone = kind == MissionKinds.Elimination && opts.EvacAlways != true ? new List<Vec2>() : layout.EvacZone,
                EvacBus = (kind != MissionKinds.Elimination || opts.EvacAlways == true) && layout.EvacBus != null ? layout.EvacBus : null,
                Terminal = kind == MissionKinds.Hack && layout.Terminal != null ? Grid.Ground(layout.Terminal) : null,
                ObjectiveUnit = objectiveUnit,
                ObjectiveDone = false,
                HackBonus = opts.HackBonus ?? 0,
                Alarm = !string.IsNullOrEmpty(opts.Alarm) ? opts.Alarm : null,
                Pistols = opts.Pistols == true ? true : (bool?)null,
                Reinforcements = reinforcements,
                Difficulty = difficulty,
                // The dead keep coming by the edges on every mission you leave by bus (playtest 2026-10-15, #11); in a Limpieza,
                // only as the noise calls them (Arturo, 29/10). A siege has its own waves.
                Horde = siege == null ? HordeWave(difficulty) : null,
                Night = opts.Night == true,
                Siege = siege,
                Awake = awake ? true : (bool?)null,
                // The runs' stages (H5, H6).
                HoldUntil = siege == null ? opts.HoldUntil : null,
                HordeSide = opts.Crossing == true && layout.Spawns.Count > 0 && !oneBuilding ? StartSide(layout) : (int?)null,
                Stealth = opts.Stealth == true && kind == MissionKinds.Recovery ? true : (bool?)null,
                Lair = lair,
                Boss = !string.IsNullOrEmpty(opts.Boss) ? units.FirstOrDefault((u) => u.Template == opts.Boss)?.Id : null,
                Inside = oneBuilding ? true : (bool?)null,
                Alley = layout.Alley != null ? new List<int>(layout.Alley) : null,
                Seats = opts.Seats,
                SearchArea = searchArea,
                Survivor = searchArea != null ? objectiveUnit : null,
                Guarded = searchArea != null && opts.Guarded == true ? true : (bool?)null,
            };

            // The squad starts looking into the map (Arturo, 23/10: «los soldados aparecen mirando al revés»): towards what the
            // mission is about, or the map's middle. Only how they stand: the squad sees all round (los.ts inViewCone).
            var aheadSpot = layout.ObjectiveSpot ?? layout.Item ?? layout.Terminal;
            var aheadX = aheadSpot != null ? aheadSpot.X : (layout.Width - 1) / 2.0;
            var aheadY = aheadSpot != null ? aheadSpot.Y : (layout.Height - 1) / 2.0;
            foreach (var u in units)
            {
                if (u.Team != Teams.Xcom || u.Facing != null || u.Automaton != null) continue;
                var f = FacingToward(u.Pos, aheadX, aheadY);
                if (f != null) u.Facing = f;
            }

            var tiles = new List<string>(layout.Tiles);
            // The terminal only exists on hack missions (hand-made maps add it on demand).
            if (kind != MissionKinds.Hack && layout.Terminal != null) tiles[layout.Terminal.Y * layout.Width + layout.Terminal.X] = TileKinds.Floor;

            var state = new GameState
            {
                Seq = 0,
                MapId = layout.Id,
                // In the campaign the map is called as the operation (playtest 2026-10-15, #20): one name for the place everywhere.
                MapName = opts.CampaignMission?.Name ?? layout.Name,
                Biome = layout.Biome,
                Site = !string.IsNullOrEmpty(layout.Site) ? layout.Site : null,
                Width = layout.Width,
                Height = layout.Height,
                Tiles = tiles,
                Elev = new List<int>(layout.Elev),
                Ground = layout.Ground != null ? new List<int>(layout.Ground) : null,
                Medical = layout.Medical?.Select(CopyMedical).ToList(),
                Interiors = layout.Interiors?.Select((x) => x.Copy()).ToList(),
                Homes = layout.Homes?.Select(CopyHome).ToList(),
                Pitched = layout.Pitched?.Select((p) => new PitchedRoof { X = p.X, Y = p.Y, W = p.W, H = p.H, Kind = p.Kind }).ToList(),
                Markets = layout.Markets?.Select((m) => new MarketSite { X = m.X, Y = m.Y, W = m.W, H = m.H, Front = m.Front, Stock = m.Stock }).ToList(),
                Decor = layout.Decor != null ? new List<int>(layout.Decor) : null,
                Storeys = layout.Storeys != null ? new List<int>(layout.Storeys) : null,
                Wrecks = layout.Wrecks?.Select((w) => new Wreck { Anchor = w.Anchor, Kind = w.Kind, Tilt = w.Tilt }).ToList(),
                Fires = layout.Fires?.Select((f) => new Fire { Id = f.Id, Source = f.Source, Tiles = new List<int>(f.Tiles) }).ToList(),
                Frame = layout.Frame?.Select((f) => new FramePiece { Kind = f.Kind, X = f.X, Y = f.Y, W = f.W, H = f.H, Side = f.Side, Storeys = f.Storeys }).ToList(),
                Levels = layout.Levels?.Select((l) => new Level { Tiles = new List<string?>(l.Tiles), Decor = l.Decor != null ? new List<int>(l.Decor) : null }).ToList(),
                Lights = new List<Light>(),
                Units = units,
                Pods = pods,
                Mission = mission,
                Turn = 1,
                ActiveTeam = Teams.Xcom,
                // The dead know where the base is.
                Concealed = siege == null,
                Ready = new[] { false, false },
                // The first with soldiers of their own (Arturo, 29/11, 0.14.22: one with none has no turn; Rules.Fielded), the
                // first of all if none has.
                Command = opts.Slots.Where((slot) => units.Any((u) => u.Alive && u.Team == Teams.Xcom && u.Owner == slot && u.Lame != true)).Select((slot) => (int?)slot).FirstOrDefault() ?? (opts.Slots.Count > 0 ? opts.Slots[0] : 0),
                Solo = opts.Slots.Count == 1 ? true : (bool?)null,
                Outcome = null,
                OutcomeReason = null,
                CampaignMission = opts.CampaignMission,
                Snow = opts.Snow == true ? true : (bool?)null,
                Weather = !string.IsNullOrEmpty(opts.Weather) ? opts.Weather : null,
                Breakables = siege != null ? breakables : null,
                // The campaign's base, as it stands (docs/FASE12.md §11): what the client draws, and what the siege's end gives back.
                Base = opts.Map.Kind == MapSourceKinds.Base
                    ? new SiegeBase
                    {
                        Pieces = opts.Map.Base!.Pieces.Select(CopyPiece).ToList(),
                        Felled = opts.Map.Base.Felled != null && opts.Map.Base.Felled.Count > 0 ? new List<int>(opts.Map.Base.Felled) : null,
                        Level = opts.Map.Base.Level != null && opts.Map.Base.Level != 0 ? opts.Map.Base.Level : null,
                    }
                    : null,
                Traps = defences != null && defences.Value.Traps.Count > 0 ? defences.Value.Traps : null,
                Slow = defences != null && defences.Value.Slow.Count > 0 ? defences.Value.Slow : null,
                Smoke = new List<SmokeCloud>(),
                Vehicle = opts.Vehicle,
            };
            // The map's street lights (they never go out): each lights what its lamp sees round it, worked out once.
            var lights = layout.Lights ?? new List<LayoutLight>();
            state.Lights = lights.Select((tile, i) => new Light
            {
                Id = $"l{i + 1}",
                Tile = Grid.Ground(tile),
                Radius = tile.Radius ?? Content.Night.StreetLight,
                Tiles = Los.LightTiles(state, Grid.Ground(tile), tile.Radius ?? Content.Night.StreetLight, Content.Night.LampHeight),
            }).ToList();
            // What burns lights round it at night as a lamp does, lower down, and never goes out: its light has the fire's id.
            foreach (var f in state.Fires ?? new List<Fire>())
            {
                var at = Grid.PosOf(state, f.Source);
                state.Lights.Add(new Light { Id = f.Id, Tile = at, Radius = Content.Flames.Light, Tiles = Los.LightTiles(state, at, Content.Flames.Light, Content.Flames.LightHeight) });
            }
            PlacePoliceCars(state, rng);
            // Each on a draw of its own, so nothing else moves (G21, G19).
            PlaceLootedCars(state, new Rng((opts.Map.Seed ?? 0) * 37 + LootedSalt));
            PlacePieces(state, new Rng((opts.Map.Seed ?? 0) * 31 + PiecesSalt));
            // M1 (Arturo, cuadros 133 and 134): the buildings open to the outside with no door to close, found from the start.
            Buildings.FindOpen(state);
            AwakeHeard(state);
            // Paused at the start, while the briefing is read: the space bar (or «Empezar») sets the clock going.
            if (opts.Realtime == true) state.Realtime = new Realtime { Clock = 0, Paused = true, Units = new Dictionary<string, RtUnit>() };
            return state;
        }

        private const int PiecesSalt = 0x6719;
        private const int LootedSalt = 0x1007;
        /// <summary>One whole car in so many has had its boot rifled before the squad came (G21).</summary>
        public const int LootedShare = 3;

        /// <summary>
        /// G21 (Arturo, 18/11, cuadros 70, 72 y 74: «uno de cada tres»; «oxidado = no se registra»): of the whole cars on the
        /// ground whose boot opens (Looting.BootOf), one in LootedShare was rifled already (MissionState.Rifled): no boot to
        /// open any more, drawn rusted. Never a police car (PoliceCar: a police station's two, and any other, always
        /// something in them). What is left in the rest is a little better (Spots.Trunk). Public for its test.
        /// </summary>
        public static void PlaceLootedCars(GameState s, Rng rng)
        {
            if (s.Decor == null) return;
            var burning = new HashSet<int>((s.Fires ?? new List<Fire>()).SelectMany((f) => f.Tiles.Append(f.Source)));
            var police = new HashSet<int>(s.Mission.PoliceCar ?? new List<int>());
            var rifled = new List<int>();
            for (var i = 0; i < s.Decor.Count; i++)
            {
                var car = Decor.ObjectAt(s.Decor, s.Width, i);
                if (car == null || car.Kind != DecorKinds.CarFront || car.Anchor != i || car.Tiles.Count < 2 || car.Tiles.Any(burning.Contains) || police.Contains(i)) continue;
                var boot = car.Tiles.FirstOrDefault((j) => Looting.BootOf(s, j) == i);
                if (Looting.BootOf(s, boot) != i || rng.Int(LootedShare) != 0) continue;
                rifled.Add(i);
            }
            s.Mission.Rifled = rifled.Count > 0 ? rifled : null;
        }
        /// <summary>One medicine cabinet in so many holds something (cuadro 67; at least one in each medical building).</summary>
        public const int CabinetShare = 4;
        /// <summary>One evidence shelf in so many is empty from the start.</summary>
        public const int EvidenceEmpty = 6;
        /// <summary>Nota 3 of the 0.14.22: one shed's shelving in so many holds something, never fewer nor more than these (but all there are).</summary>
        public const int ShelvingShare = 4;
        public static readonly IReadOnlyList<int> ShelvingHeld = new[] { 4, 8 };
        /// <summary>J03 (Arturo, 5/12): one vending machine in so many holds something, at least one on a map with any standing.</summary>
        public const int VendingShare = 3;

        /// <summary>
        /// G19 (CONTRATO.md §1, §3; cuadros 65–67): which of the pieces searched one by one hold something
        /// (MissionState.Pieces): of a police station's racks, one (the one drawn with its rifles); of its evidence shelves,
        /// five in six; of the medicine cabinets anywhere, one in CabinetShare and at least one in each medical building;
        /// the rest always (some of them may still turn up nothing: Looting.RollPiece). Never one knocked down
        /// (SearchPieces.Standing: drawn fallen, nothing in it; Producto, 18/11); a camping's tents (cuadro 188); a shed's
        /// shelving, one in ShelvingShare (nota 3 of the 0.14.22); the vending machines, the street's and a police station's,
        /// one in VendingShare and at least one (J03). Null on a map with none. (Public for its test.)
        /// </summary>
        public static void PlacePieces(GameState s, Rng rng)
        {
            var held = new List<int>();
            // Any piece at all, standing or not: a map with some has its rooms searched piece by piece.
            var any = false;
            foreach (var site in (s.Interiors ?? new List<InteriorSite>()).Where((x) => x.Kind == InteriorKinds.Police))
            {
                var racks = new List<int>();
                foreach (var d in site.Dressing)
                {
                    var at = new Pos { X = d.X, Y = d.Y, Z = d.Z };
                    // Its vending machine with the street's (J03), below.
                    if (!SearchPieces.Police.Contains(d.Kind) || d.Kind == SearchPieces.PoliceVending) continue;
                    any = true;
                    if (!SearchPieces.Standing(s, at, d.Kind)) continue;
                    var node = Grid.NodeOf(s, at);
                    if (d.Kind == SearchPieces.WeaponRack) racks.Add(node);
                    else if (d.Kind != SearchPieces.EvidenceShelf || rng.Int(EvidenceEmpty) != 0) held.Add(node);
                }
                if (racks.Count > 0) held.Add(rng.Pick(racks));
            }
            var cabinets = new List<Pos>();
            var stocked = new List<Pos>();
            for (var z = 0; z < Grid.LevelCount(s); z++)
            {
                var decor = z == 0 ? s.Decor : Grid.LevelOf(s, z - 1)?.Decor;
                if (decor == null) continue;
                for (var i = 0; i < s.Width * s.Height && i < decor.Count; i++)
                {
                    var o = Decor.ObjectAt(decor, s.Width, i);
                    if (o == null || o.Anchor != i || !SearchPieces.Medical.Contains(o.Kind)) continue;
                    var p = new Pos { X = i % s.Width, Y = i / s.Width, Z = z };
                    any = true;
                    if (!SearchPieces.Standing(s, p, o.Kind)) continue;
                    if (o.Kind != SearchPieces.MedicalCabinet) held.Add(Grid.NodeOf(s, p));
                    else if (rng.Int(CabinetShare) == 0) stocked.Add(p);
                    else cabinets.Add(p);
                }
            }
            // A medical building with cabinets and none of them holding anything: one does.
            foreach (var m in s.Medical ?? new List<MedicalSite>())
            {
                bool In(Pos p) => p.X >= m.X && p.Y >= m.Y && p.X < m.X + m.W && p.Y < m.Y + m.H;
                var empty = cabinets.Where(In).ToList();
                if (empty.Count > 0 && !stocked.Any(In)) stocked.Add(rng.Pick(empty));
            }
            held.AddRange(stocked.Select((p) => Grid.NodeOf(s, p)));
            // Cuadro 188: a camping's tents, the military and the quarantine one always, one of the campers' in TentEmpty empty
            // from the start; not the raiders' (G23.5: their stash is their crates). Last, so nothing above moves.
            foreach (var site in (s.Interiors ?? new List<InteriorSite>()).Where((x) => x.Kind == InteriorKinds.Camping))
            {
                var camp = site.Rooms.FirstOrDefault((r) => r.Use == CampUses.Raiders);
                foreach (var d in site.Dressing.Where((d) => d.Block != null && SearchPieces.Tents.Contains(d.Kind)))
                {
                    var at = new Pos { X = d.X, Y = d.Y, Z = d.Z };
                    if (camp != null && d.X >= camp.X && d.Y >= camp.Y && d.X < camp.X + camp.W && d.Y < camp.Y + camp.H) continue;
                    any = true;
                    if (!SearchPieces.Standing(s, at, d.Kind)) continue;
                    if (d.Kind == SearchPieces.TentMilitary || rng.Int(Looting.TentEmpty) != 0) held.Add(Grid.NodeOf(s, at));
                }
            }
            // Nota 3 of the 0.14.22: a shed's shelving, one in ShelvingShare holding something, between ShelvingHeld's bounds;
            // after the rest, so nothing above moves.
            foreach (var site in (s.Interiors ?? new List<InteriorSite>()).Where((x) => x.Kind == InteriorKinds.Shed))
            {
                var shelves = new List<int>();
                foreach (var d in site.Dressing.Where((d) => SearchPieces.Shed.Contains(d.Kind)))
                {
                    var at = new Pos { X = d.X, Y = d.Y, Z = d.Z };
                    any = true;
                    if (SearchPieces.Standing(s, at, d.Kind)) shelves.Add(Grid.NodeOf(s, at));
                }
                var count = Math.Min(shelves.Count, Math.Max(ShelvingHeld[0], Math.Min(ShelvingHeld[1], shelves.Count / ShelvingShare)));
                for (var k = 0; k < count; k++)
                {
                    var node = rng.Pick(shelves);
                    shelves.Remove(node);
                    held.Add(node);
                }
            }
            // J03 (Arturo, 5/12): the vending machines, the street's and a police station's, one in VendingShare holding
            // something, at least one; after the rest, so nothing above moves.
            var machines = new List<int>();
            foreach (var site in (s.Interiors ?? new List<InteriorSite>()).Where((x) => x.Kind == InteriorKinds.Police))
            {
                foreach (var d in site.Dressing.Where((d) => d.Kind == SearchPieces.PoliceVending))
                {
                    var at = new Pos { X = d.X, Y = d.Y, Z = d.Z };
                    any = true;
                    if (SearchPieces.Standing(s, at, d.Kind)) machines.Add(Grid.NodeOf(s, at));
                }
            }
            for (var i = 0; i < s.Width * s.Height && i < (s.Decor?.Count ?? 0); i++)
            {
                var o = Decor.ObjectAt(s.Decor!, s.Width, i);
                if (o == null || o.Anchor != i || !SearchPieces.Street.Contains(o.Kind)) continue;
                var p = new Pos { X = i % s.Width, Y = i / s.Width, Z = 0 };
                any = true;
                if (SearchPieces.Standing(s, p, o.Kind)) machines.Add(Grid.NodeOf(s, p));
            }
            var stock = machines.Count == 0 ? 0 : Math.Max(1, machines.Count / VendingShare);
            for (var k = 0; k < stock; k++)
            {
                var node = rng.Pick(machines);
                machines.Remove(node);
                held.Add(node);
            }
            s.Mission.Pieces = any ? held.OrderBy((n) => n).ToList() : null;
        }

        /// <summary>
        /// The police cars (Arturo, 2/11: «en los coches de policía hay más probabilidad de que haya armas, en cualquier
        /// misión»): one whole car in PoliceCarShare on the ground, not a wreck nor burning, its nose and boot in
        /// MissionState.PoliceCar; every one on a police station's map (its strip's two, G19). Its boot holds a gun more
        /// often (Looting.PoliceBoot).
        /// </summary>
        private static void PlacePoliceCars(GameState s, Rng rng)
        {
            var burning = new HashSet<int>((s.Fires ?? new List<Fire>()).SelectMany((f) => f.Tiles.Append(f.Source)));
            // A police station's map (G19): its cars are the two on its strip, both its own.
            var station = (s.Interiors ?? new List<InteriorSite>()).Any((x) => x.Kind == InteriorKinds.Police);
            var police = new List<int>();
            for (var i = 0; i < (s.Decor?.Count ?? 0); i++)
            {
                var look = Decor.DecorOf(s.Decor![i]);
                if (look == null || look.Kind != DecorKinds.CarFront) continue;
                var car = Decor.ObjectAt(s.Decor, s.Width, i);
                if (car == null || car.Anchor != i || car.Tiles.Any(burning.Contains)) continue;
                var boot = car.Tiles.FirstOrDefault((j) => Looting.BootOf(s, j) == i);
                if (car.Tiles.Count < 2 || Looting.BootOf(s, boot) != i || (!station && rng.Int(PoliceCarShare) != 0)) continue;
                police.Add(i);
                police.Add(boot);
            }
            s.Mission.PoliceCar = police.Count > 0 ? police : null;
        }

        /// <summary>One whole car in this many is a police car.</summary>
        private const int PoliceCarShare = 6;

        private static Appearance CopyAppearance(Appearance a)
        {
            return new Appearance { Primary = a.Primary, Secondary = a.Secondary, Visor = a.Visor, Head = a.Head, Build = a.Build, Sex = a.Sex, Helmet = a.Helmet, Torso = a.Torso, Arms = a.Arms, Legs = a.Legs, Character = a.Character, Wardrobe = a.Wardrobe };
        }

        private static MedicalDetail CopyDetail(MedicalDetail d)
        {
            return new MedicalDetail { Kind = d.Kind, X = d.X, Y = d.Y, Z = d.Z, Facing = d.Facing, Height = d.Height, Variant = d.Variant };
        }

        private static MedicalSite CopyMedical(MedicalSite b)
        {
            return new MedicalSite
            {
                X = b.X,
                Y = b.Y,
                W = b.W,
                H = b.H,
                Wear = b.Wear,
                Kind = b.Kind,
                Rooms = b.Rooms?.Select((r) => new MedicalRoom { X = r.X, Y = r.Y, W = r.W, H = r.H, Z = r.Z, Use = r.Use }).ToList(),
                Dressing = b.Dressing?.Select(CopyDetail).ToList(),
            };
        }

        private static HomeSite CopyHome(HomeSite h)
        {
            return new HomeSite
            {
                X = h.X,
                Y = h.Y,
                W = h.W,
                H = h.H,
                Wear = h.Wear,
                Rooms = h.Rooms.Select((r) => new HomeRoom { X = r.X, Y = r.Y, W = r.W, H = r.H, Z = r.Z, Use = r.Use }).ToList(),
                Dressing = h.Dressing?.Select(CopyDetail).ToList(),
            };
        }

        private static BasePiece CopyPiece(BasePiece p)
        {
            return new BasePiece { Id = p.Id, Piece = p.Piece, X = p.X, Y = p.Y, Rot = p.Rot, Size = p.Size != null ? (int[])p.Size.Clone() : null, Hp = p.Hp, Level = p.Level, Charges = p.Charges };
        }

        /// <summary>
        /// The base's defences that act in a siege (docs/FASE12.md §11.4), from what
        /// stands on it: its turrets as units with nobody's orders (their health and
        /// the rounds left in them), its traps still set, and its barbed wire.
        /// </summary>
        private static (List<Unit> Turrets, List<Trap> Traps, List<int> Slow) BaseDefences(BaseState @base, int width)
        {
            var turrets = new List<Unit>();
            var traps = new List<Trap>();
            var slow = new List<int>();
            foreach (var p in @base.Pieces)
            {
                if (p.Hp <= 0) continue;
                var node = p.Y * width + p.X;
                if (p.Piece == PieceIds.Turret)
                {
                    var u = MakeUnit($"tur-{p.Id}", TemplateIds.Turret, Content.Templates[TemplateIds.Turret].Name, null, new Pos { X = p.X, Y = p.Y }, null);
                    // Made to fire at what comes in: none of a soldier's loss of aim on a reaction shot (18/10 test: 27 against a Corredor).
                    var mods = Content.AddMods(u.Mods, new UnitMods());
                    mods.ReactionKeep = (int)Js.Round(Content.ReactionPenalty * 100);
                    u.Mods = mods;
                    u.Ap = 0;
                    u.Hp = p.Hp;
                    u.MaxHp = Base.Pieces[PieceIds.Turret].Hp;
                    u.Ammo = p.Charges ?? 0;
                    u.Automaton = new Automaton { Piece = p.Id };
                    turrets.Add(u);
                }
                else if (p.Piece == PieceIds.Mine || p.Piece == PieceIds.Spikes || p.Piece == PieceIds.Snare)
                {
                    if ((p.Charges ?? 0) > 0) traps.Add(new Trap { Piece = p.Id, Kind = p.Piece, Node = node, Charges = p.Charges!.Value });
                }
                else if (p.Piece == PieceIds.Wire) slow.Add(node);
            }
            return (turrets, traps, slow);
        }

        /// <summary>
        /// A mission saved before buildings had storeys (docs/FASE6-PLAN.md): every
        /// place in it gets its level, the ground. Harmless on a mission that has them.
        /// </summary>
        /// <remarks>
        /// In C# a place always has its `z` (0 when the JSON had none: Pos), so making it the ground is done when the save is
        /// read; what is left of TypeScript's is the rest.
        /// </remarks>
        public static GameState NormalizeMission(GameState s)
        {
            // An opening mission already in progress keeps its state, with the approved presentation.
            if (s.CampaignMission?.Story == 1)
            {
                s.CampaignMission.Name = Lore.Story[0].Title;
                s.CampaignMission.Briefing = Lore.Story[0].Briefing;
                s.CampaignMission.Kicker = null;
            }
            foreach (var u in s.Units)
            {
                // A mission saved before magazines were counted (docs/FASE7.md): the squad starts with its spares.
                if (u.Mags == null && CountsMags(u.Team, Content.Templates[u.Template].Weapon)) u.Mags = Content.SpareMags;
            }
            StairAccess.RepairStairAccess(s);
            return s;
        }
    }
}
