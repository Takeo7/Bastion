using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// 0.14.23 (nota 5 de Arturo, 29/11; cuadros 221 and 222; .dev-snapshots/gameplay/notas-29-11/CONTRATO-0.14.23.md): points,
    /// not bars; Defensa a percent off the damage; armour only from the vests.
    /// </summary>
    public class CharacteristicsTests
    {
        [Fact(DisplayName = "0.14.23 › each point is worth less than the one before, as Tougher Times: the contract's table")]
        public void EachPointIsWorthLess()
        {
            int[] At(string stat) => new[] { 0, 1, 5, 10, 20 }.Select((n) => Characteristics.Defs[stat].Base + Characteristics.Gain(stat, n)).ToArray();
            Assert.Equal(new[] { 55, 59, 68, 73, 78 }, At(StatIds.Aim));
            Assert.Equal(new[] { 55, 59, 68, 73, 78 }, At(StatIds.Melee));
            Assert.Equal(new[] { 0, 4, 13, 18, 23 }, At(StatIds.Crit));
            Assert.Equal(new[] { 0, 4, 13, 18, 23 }, At(StatIds.Evade));
            Assert.Equal(new[] { 0, 5, 17, 24, 30 }, At(StatIds.Guard));
            Assert.Equal(new[] { 40, 47, 61, 70, 78 }, At(StatIds.Will));
            Assert.Equal(new[] { 10, 15, 27, 34, 40 }, At(StatIds.Luck));
            Assert.Equal(new[] { 5, 6, 8, 9, 10 }, At(StatIds.Hp));
            Assert.Equal(new[] { 8, 9, 10, 10, 11 }, At(StatIds.Move));
            // Never the cap, and never less with one more.
            foreach (var stat in StatIds.All)
            {
                for (var n = 0; n < 200; n++) Assert.True(Characteristics.Gain(stat, n + 1) >= Characteristics.Gain(stat, n));
                Assert.True(Characteristics.Gain(stat, 200) <= Characteristics.Defs[stat].Cap);
            }
        }

        [Fact(DisplayName = "0.14.23 › a run's soldier fights with its points and its cells on top")]
        public void ASoldierFightsWithItsPoints()
        {
            var stats = new Dictionary<string, int> { [StatIds.Aim] = 5, [StatIds.Hp] = 5, [StatIds.Guard] = 5, [StatIds.Evade] = 1, [StatIds.Move] = 1, [StatIds.Will] = 1 };
            var st = Characteristics.FighterOf(stats, new[] { "steadyHand" });
            Assert.Equal(13 + 3, st.Mods.GunAim);
            Assert.Equal(Bars.BaseHp + 3, st.MaxHp);
            Assert.Equal(17, st.Mods.Dodge);
            Assert.Equal(4, st.Mods.Defense);
            Assert.Equal(1, st.Mods.Mobility);
            Assert.Equal(Bars.BaseWill + 7, st.Will);
            // Named on the weapon's card.
            Assert.Contains(Characteristics.SourcesOf(stats, new string[0]), (x) => x.Label == "Puntería al disparar" && x.Mods.GunAim == 13);
        }

        [Fact(DisplayName = "0.14.23 › a point is spent out of a fight, on its owner's soldier, while there are some")]
        public void APointIsSpent()
        {
            var c = Solo();
            var s = Soldier(c);
            s.StatPoints = 1;
            Refused(Characteristics.Texts.NotYours, c, new SpendStatCommand { Soldier = s.Id, Stat = StatIds.Aim }, 1, new[] { 0, 1 });
            Refused(Characteristics.Texts.NoStat, c, new SpendStatCommand { Soldier = s.Id, Stat = "ap" });
            Ok(c, new SpendStatCommand { Soldier = s.Id, Stat = StatIds.Aim });
            Assert.Equal((0, 1), (s.StatPoints, Characteristics.PointsIn(s, StatIds.Aim)));
            Refused(Characteristics.Texts.NoPoints, c, new SpendStatCommand { Soldier = s.Id, Stat = StatIds.Aim });
            s.StatPoints = 1;
            GoTo(c, NodeKinds.Normal);
            Refused(RunTexts.LearnInFight, c, new SpendStatCommand { Soldier = s.Id, Stat = StatIds.Aim });
        }

        [Fact(DisplayName = "0.14.25 › a point or a cell of health raises the health it has too, keeping the damage (cuadro 228)")]
        public void HealthRaisesTheHealthItHas()
        {
            var c = Solo();
            var s = Soldier(c);
            var run = Start(c);
            var max = Runs.MaxHp(s);
            // Whole: 5 of 5 → 6 of 6.
            run.Hp[s.Id] = max;
            s.StatPoints = 4;
            Ok(c, new SpendStatCommand { Soldier = s.Id, Stat = StatIds.Hp });
            Assert.Equal((max + 1, max + 1), (Runs.MaxHp(s), run.Hp[s.Id]));
            // Hurt: the damage kept (2 points for the second unit, 3 in all as the contract's table).
            run.Hp[s.Id] = max - 1;
            Ok(c, new SpendStatCommand { Soldier = s.Id, Stat = StatIds.Hp });
            Ok(c, new SpendStatCommand { Soldier = s.Id, Stat = StatIds.Hp });
            Assert.Equal((max + 2, max), (Runs.MaxHp(s), run.Hp[s.Id]));
            // Another characteristic leaves it.
            Ok(c, new SpendStatCommand { Soldier = s.Id, Stat = StatIds.Aim });
            Assert.Equal(max, run.Hp[s.Id]);
            // A cell of health (Fondista, +1) too.
            s.SkillPoints = 1000;
            s.Board = Board.Cells.Select((x) => x.Id).Where((id) => id != "longRunner").ToList();
            var before = Runs.MaxHp(s);
            Ok(c, new UnlockCommand { Soldier = s.Id, Cell = "longRunner" });
            Assert.Equal((before + 1, max + 1), (Runs.MaxHp(s), run.Hp[s.Id]));
        }

        [Fact(DisplayName = "0.14.23 › the board takes a run's soldier's skill points, not its bars")]
        public void TheBoardTakesThePoints()
        {
            var c = Solo();
            var s = Soldier(c);
            s.SkillPoints = 1;
            s.Board = new List<string>();
            var one = Board.Cells.First((x) => x.Ring == 1);
            Ok(c, new UnlockCommand { Soldier = s.Id, Cell = one.Id });
            Assert.Equal(0, Characteristics.SkillPointsLeft(s));
            var two = Board.Cells.First((x) => x.Ring == 2 && Board.WithinReach(s.Board, x.Id));
            Refused("No le quedan puntos de habilidad: se ganan al cumplir el objetivo de una parada.", c, new UnlockCommand { Soldier = s.Id, Cell = two.Id });
            s.SkillPoints = 2;
            Ok(c, new UnlockCommand { Soldier = s.Id, Cell = two.Id });
        }

        [Fact(DisplayName = "0.14.23 › a stop won: 2 skill points and 5 characteristic points to each who fought it and lives, and the bonuses")]
        public void AStopWonGivesPoints()
        {
            (CampaignState C, MissionReport R, List<CampaignSoldier> Squad, List<(int, int)> Before) Won(System.Action<GameState> play, string outcome = Outcomes.Victory)
            {
                var (c, s) = LaunchAt(NodeKinds.Normal, 3);
                var squad = Squad(c);
                var before = squad.Select((x) => (x.SkillPoints ?? 0, x.StatPoints ?? 0)).ToList();
                play(s);
                return (c, EndFight(c, s, outcome, outcome == Outcomes.Victory ? EndReasons.Objective : EndReasons.Wiped), squad, before);
            }
            List<(int, int)> Gained((CampaignState C, MissionReport R, List<CampaignSoldier> Squad, List<(int, int)> Before) w) =>
                w.Squad.Select((x, i) => ((x.SkillPoints ?? 0) - w.Before[i].Item1, (x.StatPoints ?? 0) - w.Before[i].Item2)).ToList();
            // Seen, few kills, nobody down: 2 and 5, and 2 more for none fallen.
            var plain = Won((s) => s.Concealed = false);
            Assert.All(Gained(plain), (g) => Assert.Equal((2, 7), g));
            Assert.Equal(new List<string> { StopBonuses.NoneFell }, plain.R.Run!.Bonuses);
            Assert.All(plain.R.Squad.Where((x) => x.Id != ""), (x) => Assert.Equal((2, 7), (x.SkillPoints, x.StatPoints)));
            Assert.Contains(plain.C.Log, (l) => l.Text == Characteristics.Texts.Earned(2, 5));
            // Unseen, 8 kills, one fallen: 2 + 1 + 1 and 5, to those standing only.
            var all = Won((s) =>
            {
                var ours = s.Units.Where((u) => u.Team == Teams.Xcom && u.CampaignId != null).ToList();
                ours[0].Kills = 8;
                ours[1].Alive = false;
                ours[1].Hp = 0;
            });
            var gained = Gained(all);
            Assert.Equal((4, 5), gained[0]);
            Assert.Equal((0, 0), gained[1]);
            Assert.Equal(new List<string> { StopBonuses.Kills, StopBonuses.Unseen }, all.R.Run!.Bonuses);
            Assert.Equal(8, all.R.Run.Kills);
            // Not met: nothing.
            var lost = Won((s) => { }, Outcomes.Defeat);
            Assert.All(Gained(lost), (g) => Assert.Equal((0, 0), g));
        }

        [Fact(DisplayName = "0.14.23 › Defensa takes its percent off what the armour lets through, the rest of a point at random; no grazes")]
        public void DefensaTakesItsPercentOff()
        {
            var s = Step1Helpers.StateFrom(Enumerable.Range(0, 12).Select((_) => new string('.', 12)).ToArray());
            var target = Step1Helpers.AddUnit(s, "s1", TemplateIds.Rookie, 2, 2, extra: (u) => u.Mods = Content.AddMods(u.Mods, new UnitMods { Dodge = 50 }));
            Step1Helpers.AddUnit(s, "a1", TemplateIds.Zombie, 3, 2);
            Assert.Equal(50, Characteristics.GuardOf(target));
            // A bite of 2 to 4, half off: 1 to 2.
            var bite = Aim.ShotDamage(s.Units[1], AbilityIds.Claw, target);
            Assert.Equal((1, 2), (bite.Hit.Min, bite.Hit.Max));
            var cuts = new HashSet<int>();
            for (var seed = 1; seed <= 40; seed++)
            {
                var t = Step1Helpers.StateFrom(Enumerable.Range(0, 12).Select((_) => new string('.', 12)).ToArray());
                var u = Step1Helpers.AddUnit(t, "s1", TemplateIds.Rookie, 2, 2, extra: (x) => { x.Mods = Content.AddMods(x.Mods, new UnitMods { Dodge = 50 }); x.Hp = 9; x.MaxHp = 9; x.Armor = 1; });
                var sim = Step2Helpers.NewSim(t, seed, 0);
                sim.Damage(u, 4, 0);
                var hit = sim.Events.OfType<DamagedEvent>().Single();
                Assert.Equal(1, hit.Mitigated);
                Assert.Equal(3, hit.Amount + (hit.Guarded ?? 0));
                cuts.Add(hit.Guarded ?? 0);
            }
            // 3 through the armour, half of it off: 1 or 2.
            Assert.Equal(new HashSet<int> { 1, 2 }, cuts);
            // At most 75 %, whatever adds up.
            target.Mods = Content.AddMods(target.Mods, new UnitMods { Dodge = 60 });
            target.Hunkered = true;
            Assert.Equal(Characteristics.GuardMax, Characteristics.GuardOf(target));
            Assert.Equal(0, Aim.PreviewShot(s, s.Units[1], target)?.Graze ?? 0);
        }

        [Fact(DisplayName = "0.14.23 › a save of before: each filled bar a characteristic point to spend, the skill points and the board kept")]
        public void ASaveOfBefore()
        {
            var c = Solo();
            var s = Soldier(c);
            s.SkillPoints = null;
            s.StatPoints = null;
            s.Stats = null;
            s.Skills = Bars.NoSkills();
            s.Skills[SkillIds.Shooting] = Bars.BarsCost(4);
            s.Skills[SkillIds.Fitness] = Bars.BarsCost(2);
            s.Growth[SkillIds.Shooting] = 16;
            s.Board = new List<string> { Board.Cells.First((x) => x.Ring == 1).Id };
            // A run under way kept the health of a vest that gave it (+2 then): no more than the most now.
            InSlot(c, s, KitSlots.Vest, GearKinds.Vest, VestIds.Vest);
            var run = Start(c);
            run.Hp[s.Id] = Runs.MaxHp(s) + 2;
            var other = Soldier(c, 0, 1);
            run.Hp[other.Id] = 1;
            c.Version = 30;
            var back = Campaign.MigrateRuns(c);
            Assert.Equal((Runs.MaxHp(s), 1), (run.Hp[s.Id], run.Hp[other.Id]));
            Assert.Equal(Campaign.RunsCampaignVersion, back.Version);
            Assert.Equal((6, 6, 5), (s.SkillPoints, s.StatPoints, Characteristics.SkillPointsLeft(s)));
            Assert.Equal(0, Bars.TotalBars(s.Skills));
            Assert.Equal(0, s.Growth[SkillIds.Shooting]);
            Assert.Single(s.Board);
            // Once only.
            Characteristics.FromBars(s);
            Assert.Equal((6, 6), (s.SkillPoints, s.StatPoints));
        }

        [Fact(DisplayName = "0.14.23 › the sheet: the characteristics with everything, then actions and armour")]
        public void TheSheet()
        {
            var c = Solo();
            var s = Soldier(c);
            s.Stats = new Dictionary<string, int> { [StatIds.Aim] = 5, [StatIds.Hp] = 1 };
            InSlot(c, s, KitSlots.Vest, GearKinds.Vest, VestIds.HeavyVest);
            var rows = Characteristics.SheetOf(c, s);
            Assert.Equal(StatIds.All.Concat(new[] { "ap", "armor" }), rows.Select((r) => r.Id));
            var aim = rows.Single((r) => r.Id == StatIds.Aim);
            Assert.Equal((5, 13, 85, 100), (aim.Points, aim.FromPoints, aim.Ceiling, aim.Max));
            Assert.Equal(aim.Value - 13 + 14, aim.Next);
            var hp = rows.Single((r) => r.Id == StatIds.Hp);
            Assert.Equal(Runs.MaxHp(s), hp.Value);
            Assert.True(hp.Units);
            Assert.Equal(2, rows.Single((r) => r.Id == "armor").Value);
            Assert.Null(rows.Single((r) => r.Id == "ap").Next);
        }
    }
}
