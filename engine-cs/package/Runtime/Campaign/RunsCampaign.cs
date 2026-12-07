#nullable enable
// The runs in Campaign (.dev-snapshots/gameplay/runs/H0-DISENO.md §3; new in C#): a new campaign of version 28, how to
// tell one, and what Runs takes from Campaign's own helpers (a soldier, the log, the player who needs soldiers most, a
// seed, the commands of before that stay). The campaign of before (CampaignVersion, CreateCampaign) goes on as it was
// until the runs replace it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Bastion.Engine
{
    public static partial class Campaign
    {
        /// <summary>
        /// A campaign of runs: the stash, the kits, the upgrades and the node maps (H0). CampaignVersion stays for the one of
        /// before. 29 since N3 and N4 (17/11): no Superviviente stop, and the squad's seats from 2; 30 since T2 (18/11): no
        /// «Arreglar la radio» (MigrateRuns); 31 since the 0.14.23: points, not bars (Characteristics.FromBars); 32 since the
        /// 0.14.26: no points in health and movement (Characteristics.GiveBackUnits); 33 since the 0.14.27: Ojo de águila and Sin
        /// dudar off the board (Board.Shelved); 34 since the 0.14.31: a point a point, up to 100 (Characteristics.Gain; the points
        /// spent turned into those that give the figure they gave, Characteristics.OldGain).
        /// </summary>
        public const int RunsCampaignVersion = 34;

        /// <summary>The first campaign of runs, the 0.13.0's (SaveStore.FreshVersion): from it, MigrateRuns brings it up to date.</summary>
        public const int FirstRunsVersion = 28;

        /// <summary>Whether a campaign is one of runs (version 28 on, with its stash).</summary>
        public static bool IsRuns(CampaignState c)
        {
            return c.Version >= FirstRunsVersion && c.Stash != null;
        }

        /// <summary>«Arreglar la radio» (NodeKinds), gone since T2 (18/11): only in saves, a normal fight once loaded.</summary>
        public const string OldRadioStage = "hack";

        /// <summary>The 0.13.0's Superviviente stop (NodeKinds), gone since N3: only in its saves, a Refugio once loaded.</summary>
        public const string OldSurvivorStop = "survivor";

        /// <summary>What the 0.13.0's «squad» levels had cost (4 seats free, then 150 and 300 §): paid back by MigrateRuns.</summary>
        public static readonly IReadOnlyList<int> SquadPaid0130 = new[] { 0, 150, 450 };

        /// <summary>
        /// A campaign of runs saved by an earlier version, brought up to RunsCampaignVersion. From 28 (the 0.13.0): every
        /// campaign goes out with 2 seats now (N4, Arturo 17/11, cuadro 23: down to 2, and what was paid back), so its «squad»
        /// upgrade is 0 again and the § its levels cost go into the stash (Lore.SeatsReset in the log); the squad that would go
        /// out, as many as fit; a run under way ends with the squad that went (RunFights.Launch's seats). A Superviviente
        /// stop on its map is a Refugio (N3), and one the squad is at, a rest.
        /// </summary>
        public static CampaignState MigrateRuns(CampaignState c)
        {
            if (c.Version >= RunsCampaignVersion) return c;
            if (c.Version < 29 && c.Stash != null)
            {
                var upgrades = c.Upgrades ??= new Dictionary<string, int>();
                var level = Math.Max(0, Math.Min(SquadPaid0130.Count - 1, Runs.Level(c, UpgradeIds.Squad)));
                upgrades.Remove(UpgradeIds.Squad);
                var refund = SquadPaid0130[level];
                if (refund > 0)
                {
                    // Into the stash, piles of 100; what it has no room for, into the packs at the base.
                    var packs = c.Soldiers.Where((s) => s.Alive && s.Kit != null).Select((s) => s.Kit!.Pack);
                    for (var left = refund; left > 0; left -= Content.PileOf(GearKinds.Supplies, null))
                    {
                        var pile = Gears.NewGear(c, GearKinds.Supplies, null, Math.Min(Content.PileOf(GearKinds.Supplies, null), left));
                        foreach (var grid in new[] { c.Stash }.Concat(packs))
                        {
                            if (Gears.Stow(grid, pile) == 0) break;
                        }
                    }
                }
                Log(c, Lore.SeatsReset(refund), LogTones.Good);
                // The squad that would go out, as a new one is picked (each player's, as many as they may take).
                if (c.Run == null) c.Squad = Runs.DefaultSquad(c, c.Players);
                var run = c.Run;
                if (run != null)
                {
                    var at = run.Nodes.FirstOrDefault((n) => n.Id == run.At);
                    if (run.Phase == RunPhases.Stop && run.Stop != null && at?.Kind == OldSurvivorStop && run.Stop.Outcome == null)
                    {
                        foreach (var id in run.Squad)
                        {
                            var s = c.Soldiers.FirstOrDefault((x) => x.Id == id);
                            if (s != null && s.Alive) run.Hp[id] = Runs.MaxHp(s);
                        }
                        run.Stop = new StopState { Outcome = "refuge.rest", Leaving = run.Stop.Leaving };
                    }
                    foreach (var n in run.Nodes.Where((n) => n.Kind == OldSurvivorStop)) n.Kind = NodeKinds.Refuge;
                }
            }
            // T2 (Arturo, 18/11): «Arreglar la radio» gone from the maps; one still on a map is a normal fight there (one being
            // fought goes on as it was launched: its mission is the save's).
            if (c.Version < 30 && c.Stash != null && c.Run != null)
            {
                foreach (var n in c.Run.Nodes.Where((n) => n.Kind == OldRadioStage)) n.Kind = NodeKinds.Normal;
            }
            // 0.14.23 (contract § 8): the bars gone; each filled one a skill point as it was and a characteristic point to spend.
            if (c.Version < 31 && c.Stash != null)
            {
                foreach (var s in c.Soldiers) Characteristics.FromBars(s);
                // The vests' health gone (+2 and +4 till then), and the bars': a run's health no more than its most now
                // (Producto, 29/11: «7 de 5 de salud»).
                if (c.Run != null)
                {
                    foreach (var id in c.Run.Hp.Keys.ToList())
                    {
                        var s = c.Soldiers.FirstOrDefault((x) => x.Id == id);
                        if (s != null) c.Run.Hp[id] = Math.Max(1, Math.Min(c.Run.Hp[id], Runs.MaxHp(s)));
                    }
                }
            }
            // N8 (0.14.26, cuadro 230): health and movement no longer take points; those put in them given back to spend.
            if (c.Version < 32 && c.Stash != null) Characteristics.GiveBackUnits(c);
            // Cuadro 240 (0.14.27): Ojo de águila and Sin dudar off the board (Board.Shelved), for Segunda arma and Dos manos;
            // whoever had them, their points back to spend (Characteristics.SkillPointsLeft counts the board's cells only).
            if (c.Version < 33 && c.Stash != null)
            {
                foreach (var s in c.Soldiers) s.Board.RemoveAll((id) => Board.Shelved.ContainsKey(id));
            }
            // Cuadro 257 (0.14.31): each point raises its characteristic by 1. Every soldier's, alive or fallen, points spent
            // become as many as the figure they gave (5 in Puntería gave +13: 13 now), so nothing it has changes; the points
            // to spend stay as they are.
            if (c.Version < 34 && c.Stash != null)
            {
                foreach (var s in c.Soldiers)
                {
                    if (s.Stats == null) continue;
                    foreach (var id in s.Stats.Keys.ToList()) s.Stats[id] = Characteristics.OldGain(id, s.Stats[id]);
                }
            }
            c.Version = RunsCampaignVersion;
            return c;
        }

        /// <summary>
        /// A new campaign of runs: Runs.StartSoldiers a player (one each since the 0.14.19), each with a knife and the pack empty;
        /// the stash empty, 0 §, chapter 1, no run. The squad that would go out is everyone (Runs.DefaultSquad).
        /// </summary>
        /// <remarks>`soldiers`: how many in all, shared out a player each in turn (the tests' fixtures of before: 4).</remarks>
        public static CampaignState CreateRunsCampaign(IReadOnlyList<int> players, Rng rng, int? soldiers = null)
        {
            var c = new CampaignState
            {
                Version = RunsCampaignVersion,
                Day = 1,
                Players = new List<int>(players),
                Credits = 0,
                Soldiers = new List<CampaignSoldier>(),
                Squad = new List<string>(),
                AdvanceReady = new bool[2],
                LaunchReady = new bool[2],
                Log = new List<LogEntry>(),
                NextId = 0,
                Stash = new GearGrid { W = Runs.StashW, H = Runs.StashH },
                Upgrades = new Dictionary<string, int>(),
                Chapter = 1,
                ChaptersDone = 0,
                Run = null,
                NodesPlayed = 0,
            };
            // Runs.StartSoldiers a player (nota 10, cuadro 206: one each, none more at the base).
            for (var i = 0; i < (soldiers ?? players.Count * Runs.StartSoldiers); i++) Runs.NewSoldier(c, players[i % players.Count], rng);
            c.Squad = Runs.DefaultSquad(c, c.Players);
            Log(c, RunTexts.Welcome, LogTones.Good);
            c.Uid = Base36(Seed31(rng));
            return c;
        }

        // ------------------------------------------------------- for Runs (internal)

        /// <summary>A recruit as AddSoldier makes them, without the arms of before; `join` false takes them out of the soldiers again.</summary>
        internal static CampaignSoldier RunsRecruit(CampaignState c, int owner, Rng rng, bool join)
        {
            var s = AddSoldier(c, owner, rng, armed: false);
            if (!join) c.Soldiers.Remove(s);
            return s;
        }

        /// <summary>
        /// A Rescate's survivor (N2) as a recruit would be, but not one: a free soldier's name from `rng`, the bars given,
        /// a knife, the look of RunsSurvivorLook's seed in the first player's colours; no id, and `c` as it was.
        /// </summary>
        internal static CampaignSoldier RunsSurvivor(CampaignState c, Rng rng, SkillLines lines)
        {
            var (name, sex) = SoldierName(c, rng);
            return new CampaignSoldier
            {
                Id = "",
                Name = name,
                Owner = c.Players.Count > 0 ? c.Players[0] : 0,
                Skills = lines.Skills,
                Growth = lines.Growth,
                Board = new List<string>(),
                Alive = true,
                Loadout = new Loadout(),
                Nickname = "",
                Appearance = Appearances.DefaultAppearance(c.Players.Count > 0 ? c.Players[0] : 0, null, sex, RunsSurvivorLook(name), Appearances.Wardrobe),
                Traits = new List<string>(),
                Kit = new Kit { Melee = new Gear { Kind = GearKinds.Weapon, Type = FoundWeaponIds.Knife }, Pack = new GearGrid { W = Runs.PackW, H = Runs.PackH } },
            };
        }

        /// <summary>The seed of a survivor's look (head, build): by their name, so it stays once they join.</summary>
        internal static string RunsSurvivorLook(string name) => $"vip:{name}";

        internal static void RunsLog(CampaignState c, string text, string tone = LogTones.Info)
        {
            Log(c, text, tone);
        }

        internal static int RunsNeediest(CampaignState c)
        {
            return NeediestPlayer(c);
        }

        internal static int RunsSeed(Rng rng)
        {
            return Seed31(rng);
        }

        /// <summary>The commands of before a run campaign keeps (unlock, customize, vote, withdraw), as they are.</summary>
        internal static CampaignResult RunsBaseCommand(CampaignState c, CampaignCommand cmd, CampaignContext ctx)
        {
            return RunCampaignCommand(c, cmd, ctx);
        }
    }
}
