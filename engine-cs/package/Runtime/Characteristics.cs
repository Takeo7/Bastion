#nullable enable
// 0.14.23 (nota 5 de Arturo, 29/11; cuadros 221 y 222; .dev-snapshots/gameplay/notas-29-11/CONTRATO-0.14.23.md): a run's
// soldier grows with points, not bars. Characteristic points go into the characteristic its player picks, each worth less
// than the one before, as Risk of Rain 2's Tougher Times stacks («igual que el oso»); skill points go on the hex board, as
// before. Both come at the end of a stop whose objective was met (Runs.ApplyFight): 2 and 2 to every soldier who
// fought it and lives, and the bonuses of cuadro 222 (0.14.30, Arturo 6/12: 2 and 5 till then). The board's cells add their numbers straight on top (Arturo).
// 0.14.26 (Arturo's notes of 5/12): health and movement no longer take points, only cells (N8; cuadro 230: the points put
// in them given back); a rise that takes several points takes them all at once (N16).
// 0.14.30 (Arturo, 6/12): a soldier starts with no characteristic points (recruits and survivors), only Entrenamiento's.
// 0.14.31 (Arturo, 7/12; cuadro 257): each point raises its characteristic by 1, always, up to 100 (Defensa too): no curve.
// Saves of before keep their figures (Campaign.MigrateRuns, version 34; OldGain).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Engine
{
    /// <summary>The characteristics points go into (CampaignSoldier.Stats' keys), in the sheet's order.</summary>
    public static class StatIds
    {
        /// <summary>Puntería al disparar (UnitMods.GunAim).</summary>
        public const string Aim = "aim";
        /// <summary>Puntería cuerpo a cuerpo (UnitMods.MeleeAim).</summary>
        public const string Melee = "melee";
        /// <summary>Crítico, every attack's (UnitMods.Crit).</summary>
        public const string Crit = "crit";
        /// <summary>Esquiva: off the aim of whoever attacks (UnitMods.Defense).</summary>
        public const string Evade = "evade";
        /// <summary>Defensa: percent off the damage of every blow (UnitMods.Dodge, Characteristics.GuardOf).</summary>
        public const string Guard = "guard";
        /// <summary>Voluntad (UnitMods.Will).</summary>
        public const string Will = "will";
        /// <summary>Suerte al registrar (UnitMods.SearchLuck).</summary>
        public const string Luck = "luck";
        /// <summary>Salud (the most health).</summary>
        public const string Hp = "hp";
        /// <summary>Movimiento (UnitMods.Mobility).</summary>
        public const string Move = "move";

        /// <summary>The sheet's characteristics, in its order.</summary>
        public static readonly IReadOnlyList<string> All = new[] { Aim, Melee, Crit, Evade, Guard, Will, Luck, Hp, Move };

        /// <summary>
        /// Those points go into: the percents. Health and movement only with cells (N8, Arturo 5/12: «salud, movimiento y
        /// acciones solo se consiguen con habilidades»).
        /// </summary>
        public static readonly IReadOnlyList<string> Raised = new[] { Aim, Melee, Crit, Evade, Guard, Will, Luck };
    }

    /// <summary>A characteristic: its name, what it is before any point, and the most its points add (up to 100).</summary>
    public sealed class StatDef
    {
        public string Id { get; set; } = ""; // StatIds
        public string Name { get; set; } = "";
        public int Base { get; set; }
        /// <summary>The most its points add (Characteristics.Gain), on top of Base: 100 − Base; 0 where points don't go (health, movement).</summary>
        public int Cap { get; set; }
        /// <summary>0.14.23 to 0.14.30's cap of the curve, only for Characteristics.OldGain (Campaign.MigrateRuns, version 34).</summary>
        internal int OldCap { get; set; }
        /// <summary>Counted in units (health, movement: drawn in pieces); otherwise a percent (drawn as a bar).</summary>
        public bool Units { get; set; }
    }

    /// <summary>
    /// A line of a soldier's sheet (Characteristics.SheetOf): what it has now with everything (Value), what its points add
    /// (FromPoints), and its next rise: the points it takes (Cost) and what it leaves it at (Next); both null where points
    /// don't go (health, movement, actions, armour) or no longer raise it.
    /// </summary>
    public sealed class StatRow
    {
        /// <summary>A StatIds, or "ap" (actions) or "armor" (armour), which take no points (nor health and movement: StatIds.Raised).</summary>
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public bool Units { get; set; }
        public int Value { get; set; }
        /// <summary>What it is before anything: the soldier's own.</summary>
        public int Base { get; set; }
        /// <summary>The points put in it, and what they add.</summary>
        public int Points { get; set; }
        public int FromPoints { get; set; }
        /// <summary>Value after the next rise (Cost points); null where points don't go.</summary>
        public int? Next { get; set; }
        /// <summary>The points the next rise takes (1 since the 0.14.31), spent by SpendStatCommand; null as Next.</summary>
        public int? Cost { get; set; }
        /// <summary>The most its points take it to with Base (Base + Cap: 100); null where points don't go.</summary>
        public int? Ceiling { get; set; }
        /// <summary>The most it can be (the bar's end): 100 for a percent (Defensa's GuardMax too), the units' value.</summary>
        public int Max { get; set; }
    }

    public static class Characteristics
    {
        /// <summary>A stop whose objective was met (cuadro 221): to each soldier who fought it and lives.</summary>
        public const int StopSkillPoints = 2;
        /// <summary>0.14.30 (Arturo, 6/12): 2 (5 till then).</summary>
        public const int StopStatPoints = 2;
        /// <summary>Cuadro 222: a skill point more to each if the squad killed this many in the stop.</summary>
        public const int KillsForBonus = 8;
        public const int KillsBonus = 1;
        /// <summary>Cuadro 222: a skill point more to each if the squad left the stop unseen.</summary>
        public const int UnseenBonus = 1;
        /// <summary>Cuadro 222: a characteristic point more to each if none of the squad fell (0.14.30, Arturo 6/12: 2 till then).</summary>
        public const int NoneFellBonus = 1;

        /// <summary>A characteristic's most, with everything (points, cells, gear): its points stop there (cuadro 257).</summary>
        public const int StatMax = 100;

        /// <summary>Defensa's most, whatever adds up (cells, points, Cubrirse): 100 % off since the 0.14.31 (75 till then).</summary>
        public const int GuardMax = StatMax;

        public static readonly IReadOnlyDictionary<string, StatDef> Defs = new Dictionary<string, StatDef>
        {
            [StatIds.Aim] = new StatDef { Id = StatIds.Aim, Name = "Puntería al disparar", Base = Bars.BaseAim, Cap = StatMax - Bars.BaseAim, OldCap = 30 },
            [StatIds.Melee] = new StatDef { Id = StatIds.Melee, Name = "Puntería cuerpo a cuerpo", Base = Bars.BaseAim, Cap = StatMax - Bars.BaseAim, OldCap = 30 },
            [StatIds.Crit] = new StatDef { Id = StatIds.Crit, Name = "Crítico", Base = 0, Cap = StatMax, OldCap = 30 },
            [StatIds.Evade] = new StatDef { Id = StatIds.Evade, Name = "Esquiva", Base = 0, Cap = StatMax, OldCap = 30 },
            [StatIds.Guard] = new StatDef { Id = StatIds.Guard, Name = "Defensa", Base = 0, Cap = StatMax, OldCap = 40 },
            [StatIds.Will] = new StatDef { Id = StatIds.Will, Name = "Voluntad", Base = Bars.BaseWill, Cap = StatMax - Bars.BaseWill, OldCap = 50 },
            [StatIds.Luck] = new StatDef { Id = StatIds.Luck, Name = "Suerte al registrar", Base = Content.SearchLuck, Cap = StatMax - Content.SearchLuck, OldCap = 40 },
            // N8 (0.14.26): only cells raise them (6 and 4 till then).
            [StatIds.Hp] = new StatDef { Id = StatIds.Hp, Name = "Salud", Base = Bars.BaseHp, Units = true },
            [StatIds.Move] = new StatDef { Id = StatIds.Move, Name = "Movimiento", Base = (int)Content.SoldierMobility, Units = true },
        };

        /// <summary>What `points` in `stat` add: one each (0.14.31, cuadro 257), no more than its Cap (100 − Base).</summary>
        public static int Gain(string stat, int points)
        {
            if (points <= 0 || !Defs.TryGetValue(stat, out var def) || def.Cap <= 0) return 0;
            return Math.Min(points, def.Cap);
        }

        /// <summary>
        /// 0.14.23 to 0.14.30's gain, only to bring a save up to date (Campaign.MigrateRuns, version 34): Tougher Times' curve,
        /// OldCap · (1 − 1/(1 + 0.15 n)), rounded as JavaScript's Math.round (5 points in Puntería: 13).
        /// </summary>
        internal static int OldGain(string stat, int points)
        {
            if (points <= 0 || !Defs.TryGetValue(stat, out var def) || def.OldCap <= 0) return 0;
            return (int)Js.Round(def.OldCap * (1 - 1 / (1 + 0.15 * points)));
        }

        /// <summary>
        /// The points `stat` takes to rise from `points`: 1, or null where points don't go or it no longer rises (its points
        /// at its Cap, or `value`, what it is now with everything, at StatMax already).
        /// </summary>
        public static int? CostOfNext(string stat, int points, int? value = null)
        {
            if (!StatIds.Raised.Contains(stat)) return null;
            if (points >= Defs[stat].Cap || value >= StatMax) return null;
            return 1;
        }

        private static int Of(IReadOnlyDictionary<string, int>? stats, string id) => stats != null && stats.TryGetValue(id, out var n) ? n : 0;

        /// <summary>What the points add to a soldier's mods, characteristic by characteristic.</summary>
        public static UnitMods ModsOf(string stat, int points)
        {
            var more = Gain(stat, points);
            switch (stat)
            {
                case StatIds.Aim: return new UnitMods { GunAim = more };
                case StatIds.Melee: return new UnitMods { MeleeAim = more };
                case StatIds.Crit: return new UnitMods { Crit = more };
                case StatIds.Evade: return new UnitMods { Defense = more };
                case StatIds.Guard: return new UnitMods { Dodge = more };
                case StatIds.Will: return new UnitMods { Will = more };
                case StatIds.Luck: return new UnitMods { SearchLuck = more };
                default: return new UnitMods();
            }
        }

        /// <summary>
        /// Where a run's soldier's mods come from (as Bars.ModSourcesOf, the bars' growth swapped for the points): the base
        /// aim, each characteristic with points (its name), each cell, each thing on the belt, Mano de machete with the machete.
        /// </summary>
        public static List<ModSource> SourcesOf(IReadOnlyDictionary<string, int>? stats, IReadOnlyList<string> board, IReadOnlyList<string>? gear = null, Arms? arms = null)
        {
            var all = Bars.ModSourcesOf(null, board, gear, arms);
            var at = 1;
            foreach (var id in StatIds.Raised)
            {
                if (Of(stats, id) <= 0) continue;
                all.Insert(at++, new ModSource { Label = Defs[id].Name, Mods = ModsOf(id, Of(stats, id)) });
            }
            return all;
        }

        /// <summary>A run's soldier's numbers (Bars.FighterStatsOf, with its points instead of its bars).</summary>
        public static FighterStats FighterOf(IReadOnlyDictionary<string, int>? stats, IReadOnlyList<string> board, IReadOnlyList<string>? gear = null, Arms? arms = null)
        {
            return Bars.Fighter(SourcesOf(stats, board, gear, arms), 0, board, gear, arms);
        }

        /// <summary>
        /// Defensa of `u` now, in percent: its own (template, points, cells) and Cubrirse's, at most GuardMax. What a blow
        /// loses after the armour (Aim.DamageTakenBy, Rules.Damage).
        /// </summary>
        public static int GuardOf(Unit u)
        {
            var own = Content.Templates[u.Template].Dodge + u.Mods.Dodge + (u.Hunkered ? Content.HunkerDodge : 0);
            return Math.Max(0, Math.Min(GuardMax, own));
        }

        // ------------------------------------------------------------- the soldier

        /// <summary>
        /// A soldier of before the points (CampaignSoldier.SkillPoints null): every bar it filled is a skill point earned, as
        /// it was, and a characteristic point to spend; what the bars added goes (contract § 8). Once only.
        /// 0.14.30 (Arturo, 6/12): `stats` false for a new soldier (Runs.NewSoldier): its bars give skill points only, no
        /// characteristic points; a save's soldier of before (RunsCampaign's migration, Earn) still gets both.
        /// </summary>
        public static void FromBars(CampaignSoldier s, bool stats = true)
        {
            if (s.SkillPoints != null) return;
            var bars = Bars.TotalBars(s.Skills);
            s.SkillPoints = bars;
            s.StatPoints = (s.StatPoints ?? 0) + (stats ? bars : 0);
            s.Stats ??= new Dictionary<string, int>();
            s.Skills = Bars.NoSkills();
            s.Growth = Bars.NoGrowth();
        }

        /// <summary>Skill points earned and not spent on the board (Bars.PointsLeft's, from the points).</summary>
        public static int SkillPointsLeft(CampaignSoldier s)
        {
            return Math.Max(0, (s.SkillPoints ?? Bars.TotalBars(s.Skills)) - Bars.Spent(s.Board));
        }

        /// <summary>The points `s` has put in `stat`.</summary>
        public static int PointsIn(CampaignSoldier s, string stat) => Of(s.Stats, stat);

        /// <summary>Why `slot` can't raise `stat` of `s` now (its next rise, CostOfNext's point; none at StatMax), or null.</summary>
        public static string? RaiseRefusal(CampaignState c, int slot, string soldier, string stat)
        {
            var s = c.Soldiers.FirstOrDefault((x) => x.Id == soldier);
            if (s == null || !s.Alive) return RunTexts.NoSoldier;
            if (s.Owner != slot) return Texts.NotYours;
            if (c.Run?.Phase == RunPhases.Fight) return RunTexts.LearnInFight;
            if (!Defs.ContainsKey(stat)) return Texts.NoStat;
            if (!StatIds.Raised.Contains(stat)) return Texts.OnlyCells;
            var cost = CostOfNext(stat, PointsIn(s, stat), ValueNow(c, s, stat));
            if (cost == null) return Texts.NoHigher;
            if ((s.StatPoints ?? 0) <= 0) return Texts.NoPoints;
            if (s.StatPoints < cost) return Texts.Takes(cost.Value);
            return null;
        }

        /// <summary>The next rise of `stat` of `s`, a point (RaiseRefusal said yes).</summary>
        public static void Raise(CampaignSoldier s, string stat)
        {
            var cost = CostOfNext(stat, PointsIn(s, stat)) ?? 0;
            s.Stats ??= new Dictionary<string, int>();
            s.Stats[stat] = Of(s.Stats, stat) + cost;
            s.StatPoints = (s.StatPoints ?? 0) - cost;
        }

        /// <summary>
        /// N8 (cuadro 230): the points put in health and movement given back to spend, what they added gone. A run's health
        /// no more than its most now, never below 1 (as the 0.14.23's). Once: nothing left in them after.
        /// </summary>
        public static void GiveBackUnits(CampaignState c)
        {
            foreach (var s in c.Soldiers)
            {
                if (s.Stats == null) continue;
                foreach (var id in new[] { StatIds.Hp, StatIds.Move })
                {
                    var points = Of(s.Stats, id);
                    s.Stats.Remove(id);
                    if (points > 0) s.StatPoints = (s.StatPoints ?? 0) + points;
                }
            }
            if (c.Run == null) return;
            foreach (var id in c.Run.Hp.Keys.ToList())
            {
                var s = c.Soldiers.FirstOrDefault((x) => x.Id == id);
                if (s != null) c.Run.Hp[id] = Math.Max(1, Math.Min(c.Run.Hp[id], Runs.MaxHp(s)));
            }
        }

        /// <summary>What `stat` of `s` is now with everything (SheetOf's Value).</summary>
        private static int ValueNow(CampaignState c, CampaignSoldier s, string stat) => SheetOf(c, s).FirstOrDefault((r) => r.Id == stat)?.Value ?? 0;

        /// <summary>
        /// A run's soldier's sheet (Arturo's nota 6): its characteristics with everything it sets out with (points, cells,
        /// belt, vest, traits, rank), as Runs.SquadMemberOf makes it; then its actions and its armour.
        /// </summary>
        public static List<StatRow> SheetOf(CampaignState c, CampaignSoldier s)
        {
            var m = Runs.SquadMemberOf(c, s);
            var tpl = Content.Templates[m.Template];
            var mods = m.Mods;
            int ValueOf(string id)
            {
                switch (id)
                {
                    case StatIds.Aim: return tpl.Aim + mods.Aim + mods.GunAim;
                    case StatIds.Melee: return tpl.Aim + mods.Aim + mods.MeleeAim;
                    case StatIds.Crit: return tpl.Crit + mods.Crit;
                    case StatIds.Evade: return tpl.Defense + mods.Defense;
                    case StatIds.Guard: return Math.Max(0, Math.Min(GuardMax, tpl.Dodge + mods.Dodge));
                    case StatIds.Will: return m.Will;
                    case StatIds.Luck: return Content.SearchLuck + mods.SearchLuck;
                    case StatIds.Hp: return m.MaxHp;
                    default: return (int)Math.Floor(tpl.Mobility + mods.Mobility);
                }
            }
            var rows = new List<StatRow>();
            foreach (var id in StatIds.All)
            {
                var def = Defs[id];
                var points = PointsIn(s, id);
                var value = ValueOf(id);
                var from = Gain(id, points);
                // The next rise, a point, up to StatMax; none for health and movement (N8).
                var cost = CostOfNext(id, points, def.Units ? (int?)null : value);
                int? next = cost == null ? (int?)null : Math.Min(StatMax, value - from + Gain(id, points + cost.Value));
                var raised = StatIds.Raised.Contains(id);
                rows.Add(new StatRow
                {
                    Id = id, Name = def.Name, Units = def.Units, Value = value, Base = def.Base, Points = points, FromPoints = from, Next = next, Cost = cost,
                    Ceiling = raised ? def.Base + def.Cap : (int?)null, Max = def.Units ? value : StatMax,
                });
            }
            var ap = Content.ApPerTurn + (m.Rank >= Content.ThirdActionRank ? 1 : 0);
            rows.Add(new StatRow { Id = "ap", Name = "Acciones", Units = true, Value = ap, Base = Content.ApPerTurn, Max = Content.ApPerTurn + 1 });
            rows.Add(new StatRow { Id = "armor", Name = "Blindaje", Units = true, Value = m.Armor, Base = 0, Max = Math.Max(2, m.Armor) });
            return rows;
        }

        /// <summary>What these rules say (Lore's to polish; RunTexts' are theirs).</summary>
        public static class Texts
        {
            public const string NotYours = "Solo puedes subir las características de tus soldados.";
            public const string NoStat = "Esa característica no existe.";
            public const string NoPoints = "No le quedan puntos de característica: se ganan al cumplir el objetivo de una parada.";
            /// <summary>N8: health and movement, only with cells.</summary>
            public const string OnlyCells = "La salud y el movimiento solo suben con habilidades.";
            /// <summary>What the next rise takes (a point since the 0.14.31; NoPoints says it first).</summary>
            public static string Takes(int cost) => $"Hacen falta {cost} puntos.";
            public const string NoHigher = "No sube más.";
            /// <summary>How skill points are won, for the board's refusals (Bars.UnlockBlocker: «No le quedan puntos de habilidad: …».</summary>
            public const string SkillPointsWon = "se ganan al cumplir el objetivo de una parada";
            /// <summary>The log, at a stop's end with its objective met: what each of the squad standing gets.</summary>
            public static string Earned(int skill, int stat) => $"Objetivo cumplido: cada soldado que ha luchado gana {skill} {(skill == 1 ? "punto" : "puntos")} de habilidad y {stat} de característica.";
            public static string Kills(int kills) => $"La escuadra suma {kills} bajas: +{KillsBonus} punto de habilidad a cada uno.";
            public const string Unseen = "Nadie os ha descubierto: +1 punto de habilidad a cada uno.";
            public static readonly string NoneFell = $"No ha caído nadie: +{NoneFellBonus} {(NoneFellBonus == 1 ? "punto" : "puntos")} de característica a cada uno.";
        }
    }
}
