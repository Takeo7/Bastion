using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;

namespace Bastion.UI.Strategy
{
    public sealed partial class StrategyPresenter
    {
        // --------------------------------------------------------------- Escuadra

        /// <summary>
        /// Escuadra (renderSquad): one's own soldiers to pick on the left, the partner's to see on the right, who is ready,
        /// the mission and LANZAR under the row, a card under each figure of it. In a siege the left is one's defenders to
        /// post on the clearing (postsPanel, #58): `postPick`, the one in hand.
        /// </summary>
        public SquadView Squad(string postPick = null)
        {
            var c = State;
            var offer = c.ActiveMission != null ? c.Offers.FirstOrDefault(o => o.Id == c.ActiveMission) : null;
            if (offer == null) return new SquadView { Empty = "No hay ninguna misión elegida." };
            // The siege (docs/FASE12.md §11.5): every soldier fit to fight defends; nobody picks, nobody leaves.
            var siege = offer.Siege == true;
            var squad = c.Squad.Select(id => c.Soldiers.FirstOrDefault(s => s.Id == id)).Where(s => s != null).ToList();
            var limit = Campaign.SquadLimit(c, Connected);
            var myCount = squad.Count(s => s.Owner == Slot);
            var partner = Partner;
            var v = new SquadView
            {
                MineHead = siege ? $"Tus soldados · {myCount}" : $"Tus soldados · {myCount}/{limit}",
                // Lore, C3: the partner by name, not «él»; alone, nothing about a partner (Lore, 26/10).
                MineTip = siege ? Lore.BaseSiegeText.Defenders
                    : partner != null ? $"Pulsa un soldado para meterlo o sacarlo. Los de {partner.Name} los elige {partner.Name}; los huecos que no llene se quedan vacíos. El equipo se cambia en Soldados."
                    : "Pulsa un soldado para meterlo o sacarlo. El equipo se cambia en Soldados.",
                Title = offer.Name,
                Night = offer.Night == true ? Lore.NightText.Label : null,
                Briefing = Campaign.OfferBriefing(c, offer),
                Warning = offer.Living == true ? Lore.LivingTip : null,
            };
            if (siege) Posts(c, squad, postPick, v);
            else
            {
                foreach (var s in c.Soldiers.Where(s => s.Owner == Slot && s.Alive)) v.Mine.Add(PickRow(c, s, siege));
                // The other player's, to see but not to pick: each puts in and takes out only their own (playtest 18/10 #43).
                var lent = c.Soldiers.Where(s => s.Owner != Slot && s.Alive).ToList();
                if (lent.Count > 0)
                {
                    v.PartnerHead = $"De {PlayerName(lent[0].Owner)} · {squad.Count - myCount}";
                    v.PartnerTip = "Los elige su jugador";
                    foreach (var s in lent) v.Partner.Add(PickRow(c, s, siege));
                }
            }
            var ready = c.LaunchReady[Slot];
            var together = c.Players.Count > 1 && partner != null && partner.Connected;
            if (together)
                foreach (var slot in new[] { Slot, partner.Slot })
                    v.Ready.Add(new ReadyView
                    {
                        Name = PlayerName(slot), Color = PlayerColor(slot), Ready = c.LaunchReady[slot],
                        Tip = c.LaunchReady[slot] ? (siege ? "A punto para defender" : "A punto para salir") : "Aún elige la escuadra",
                    });
            v.Launch = ready ? "A punto" : siege ? "Defender el Bastion" : "Lanzar misión";
            v.LaunchReady = ready;
            v.LaunchWaiting = together && !ready && c.LaunchReady[partner.Slot];
            v.LaunchEnabled = c.Squad.Count > 0;
            // The first mission is the only way in: no going back to the base before it (Ana, 22/10).
            v.Back = c.Story.Done == 0 && offer.Story == 1 ? null : "Volver al Bastion";
            // One card under each pad of the row; a free one this player could take but has nobody for: recruit into it (#39).
            // In a siege there is no row: each defender stands on the clearing where they will start (#58).
            var pads = siege ? new List<CampaignSoldier>() : Campaign.SquadPads(c).Select(id => squad.FirstOrDefault(s => s.Id == id)).ToList();
            var roster = c.Soldiers.Where(s => s.Owner == Slot && s.Alive).ToList();
            var spare = roster.Any(s => Campaign.SoldierReady(s) && !c.Squad.Contains(s.Id));
            var room = !siege && !spare && roster.Count < Campaign.SoldierCap(c) && Campaign.SquadPlace(c, Slot, Connected).Error == null;
            // (Nobody is recruited any more: soldiers come from the stops alone. Arturo, 29/11, cuadro 224.)
            var recruitable = false && room && Campaign.BedsFree(c) > 0;
            var cost = Campaign.RecruitCost(c);
            for (var i = 0; i < pads.Count; i++)
            {
                var s = pads[i];
                if (s != null)
                {
                    v.Cards.Add(new LineupCardView
                    {
                        Id = s.Id, Name = Appearances.DisplayName(s.Name, s.Nickname), Accent = PlayerColor(s.Owner),
                        Lines = { Campaign.VeterancyName(s) }, Removable = s.Owner == Slot && !siege, Ready = together && c.LaunchReady[s.Owner],
                    });
                    continue;
                }
                if (recruitable)
                {
                    var pending = PendingWhy(c);
                    var afford = Campaign.CanAfford(c, cost);
                    v.Cards.Add(new LineupCardView { EmptyLabel = "Libre", Recruit = $"Reclutar · {cost} §", RecruitEnabled = afford && pending == "", Tip = pending != "" ? pending : afford ? "Un recluta nuevo, directo a la escuadra." : Shortfall(c, cost) });
                    continue;
                }
                v.Cards.Add(new LineupCardView
                {
                    EmptyLabel = "Libre",
                    EmptyHint = room && PadSide(c, i) == Slot ? "Para reclutar más soldados, construid un Barracón" : null,
                    Tip = spare ? "Elige un soldado a la izquierda" : null,
                });
            }
            return v;
        }

        /// <summary>
        /// The siege's defenders (Arturo, 18/10 #58; screen.ts postsPanel): this player's to post on the clearing, one at a
        /// time (picked here or on the clearing, then a click on a tile); the other's as they stand. Whoever has no post
        /// starts by the Bastión.
        /// </summary>
        void Posts(CampaignState c, List<CampaignSoldier> squad, string postPick, SquadView v)
        {
            var posts = c.SiegePosts ?? new Dictionary<string, Vec2>();
            var mine = squad.Where(s => s.Owner == Slot).ToList();
            var theirs = squad.Where(s => s.Owner != Slot).ToList();
            var picked = mine.FirstOrDefault(s => s.Id == postPick);
            v.MineHead = $"Tus defensores · {mine.Count}";
            v.PostHelp = picked != null
                ? $"{Appearances.DisplayName(picked.Name, picked.Nickname)}: clic para elegir su puesto, Esc para soltar."
                : "Elige un soldado y haz clic en el claro donde empezará el asedio. Si no tiene puesto, empieza junto al Bastion.";
            if (picked != null && posts.ContainsKey(picked.Id)) v.PostHome = "Que empiece junto al Bastion";
            PickRowView Row(CampaignSoldier s)
            {
                var row = new PickRowView
                {
                    Id = s.Id, Name = Appearances.DisplayName(s.Name, s.Nickname), Accent = PlayerColor(s.Owner), Skills = SkillsOf(s),
                    Rank = Bars.VeterancyRank(Bars.Spent(s.Board)), RankTip = RankTip(s), Enabled = s.Owner == Slot, Picked = s.Id == postPick,
                    Peek = Peek(c, s),
                };
                if (posts.ContainsKey(s.Id)) (row.Chip, row.ChipTone, row.ChipTip) = ("Puesto", "good", "Empieza el asedio donde está en el claro");
                else (row.Chip, row.ChipTone, row.ChipTip) = ("Junto al Bastion", null, "Sin puesto: empieza junto al Bastion");
                return row;
            }
            foreach (var s in mine) v.Mine.Add(Row(s));
            if (theirs.Count > 0)
            {
                v.PartnerHead = $"De {PlayerName(theirs[0].Owner)} · {theirs.Count}";
                foreach (var s in theirs) v.Partner.Add(Row(s));
            }
        }

        /// <summary>A soldier's row in a squad list (pickRow): in it framed, out with what keeps it in, the partner's off.</summary>
        PickRowView PickRow(CampaignState c, CampaignSoldier s, bool siege)
        {
            var on = c.Squad.Contains(s.Id);
            // In a siege the wounded defend when nobody is fit; the bitten stay inside (Arturo, 2/11).
            var ready = siege ? Campaign.Defends(c, s) : Campaign.SoldierReady(s);
            var row = new PickRowView
            {
                Id = s.Id, Name = Appearances.DisplayName(s.Name, s.Nickname), Accent = PlayerColor(s.Owner), Skills = SkillsOf(s),
                Rank = Bars.VeterancyRank(Bars.Spent(s.Board)), RankTip = RankTip(s), In = on,
                Enabled = !(siege || s.Owner != Slot || (!ready && !on)),
                // The belt, once a tip over the row, is on the sheet in short by the list now (Arturo, 1/11 #2).
                Peek = Peek(c, s),
            };
            // In it: a worn white frame round the row (Arturo's report of 7/11), no green ✓; its words on the row.
            if (on) row.Tip = StrategyText.Squad.InTip;
            else if (ready) { }
            // Lore, C2: «Heridas» (no fever since 7/11: Arturo took the bite's contagion out).
            else (row.Chip, row.ChipTone, row.ChipTip) = (MissionsText(MissionsFor(s.WoundedDays)), "warn", "Heridas");
            return row;
        }

        /// <summary>
        /// A soldier's sheet in short, by the squad's lists (Arturo, 1/11 #2): what the sheet in Soldados says of them, the
        /// aim with firearms, the movement in tiles, the weapon, the belt, the board's abilities and how they are.
        /// </summary>
        SoldierPeekView Peek(CampaignState c, CampaignSoldier s)
        {
            var stats = Campaign.SquadMember(c, s);
            var template = Content.Templates.TryGetValue(stats.Template ?? "", out var t) ? t : Content.Templates[TemplateIds.Rookie];
            var move = template.Mobility + stats.Mods.Mobility;
            var v = new SoldierPeekView
            {
                Name = Appearances.DisplayName(s.Name, s.Nickname),
                Kicker = $"{Campaign.VeterancyName(s)} · {(s.Owner == Slot ? (Female(s) ? "tuya" : "tuyo") : $"de {PlayerName(s.Owner)}")}",
                Weapon = Campaign.WeaponLabel(c, s),
                Belt = string.Join(" · ", new[] { s.Loadout.Utility, s.Loadout.Ammo }.Where(g => g != null).Select(g => Content.Items[g].Name)),
            };
            v.Stats.Add(new PeekStatView { Name = "Salud", Value = stats.MaxHp.ToString() });
            v.Stats.Add(new PeekStatView { Name = "Puntería", Value = (template.Aim + stats.Mods.Aim + stats.Mods.GunAim).ToString() });
            v.Stats.Add(new PeekStatView { Name = "Movimiento", Value = move.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) });
            if (v.Belt == "") v.Belt = null;
            foreach (var id in s.Board)
                if (Board.BoardCells.TryGetValue(id, out var cell) && (cell.Kind == CellKinds.Passive || cell.Kind == CellKinds.Active)) v.Abilities.Add(cell.Name);
            var (health, tone, _) = Health(c, s, false);
            // Ready: what Arturo asked for is the wounds, so it says there are none.
            if (tone == "good") (health, tone) = ("Sin heridas", null);
            v.Health = health;
            v.HealthTone = tone;
            return v;
        }

        /// <summary>Whose half of the hangar a pad is in (padSide).</summary>
        static int PadSide(CampaignState c, int pad) => c.Players.Count < 2 || pad < (int)System.Math.Ceiling(Campaign.SquadMax(c) / 2.0) ? c.Players[0] : c.Players[1];

        // ----------------------------------------------------------------- Parte

        /// <summary>
        /// The debrief (renderDebrief): the result, the mission, what came back in tiles and what changed as chips, the few
        /// lines pictures can't say, the story's page and CONTINUAR; a card under each figure with how they came back and
        /// what they learnt. Null without a report.
        /// </summary>
        /// <summary>
        /// Who stands by La Lata (screen.ts lineup; Arte's Settlement.SetLineup), in the order of the cards: the debrief's
        /// squad as it came back (one left behind, fallen), or the Escuadra's pads (null, a free one); none in a siege,
        /// nor without a mission or a debrief.
        /// </summary>
        public List<Bastion.Client.Settlement.LineupEntry> Lineup(bool report)
        {
            var c = State;
            var out_ = new List<Bastion.Client.Settlement.LineupEntry>();
            if (report && c.LastReport != null)
            {
                // One left outside La Lata is alive and not on the road: their pad empty, no figure nor cross (Producto's
                // cuadro, 24/11; their card says «SE QUEDÓ FUERA»). The scene draws a cross for one it can't find.
                foreach (var e in ReportOrder(c, c.LastReport))
                    out_.Add(e.Status == ReportStatuses.Lost ? null : new Bastion.Client.Settlement.LineupEntry { SoldierId = e.Id, Colour = PlayerColor(e.Owner), Status = e.Status });
                return out_;
            }
            // The runs: La Lata's seats, the squad that goes out and the free ones.
            if (c.Stash != null)
            {
                foreach (var s in RunPads()) out_.Add(s == null ? null : new Bastion.Client.Settlement.LineupEntry { SoldierId = s.Id, Colour = PlayerColor(s.Owner) });
                return out_;
            }
            var offer = Campaign.ActiveOffer(c);
            if (offer == null || offer.Siege == true) return out_;
            foreach (var id in Campaign.SquadPads(c))
            {
                var s = id == null ? null : c.Soldiers.FirstOrDefault(x => x.Id == id);
                out_.Add(s == null ? null : new Bastion.Client.Settlement.LineupEntry { SoldierId = s.Id, Colour = PlayerColor(s.Owner) });
            }
            return out_;
        }

        /// <summary>
        /// The row mirrored (two commanders, this one the second: each sees their own on their left) and in halves (two of
        /// them). The debrief's (`report`) too (Arturo, 2/11 A6: it came mixed), its step in the middle only when each
        /// brought back as many: the row splits at its middle (Settlement.SetLineup).
        /// </summary>
        public (bool mirror, bool halves) LineupSides(bool report = false)
        {
            var c = State;
            var two = c.Players.Count > 1;
            var mirror = two && c.Players.IndexOf(Slot) == 1;
            if (!report || c.LastReport == null) return (mirror, two);
            var first = c.LastReport.Squad.Count(e => e.Owner == c.Players[0]);
            return (mirror, two && first * 2 == c.LastReport.Squad.Count);
        }

        /// <summary>
        /// The debrief's squad as the row and its cards stand: the first commander's, then the second's, each in the
        /// report's order (mirrored on the second's screen: LineupSides), so each has their own on their left.
        /// </summary>
        static List<ReportSoldier> ReportOrder(CampaignState c, MissionReport report)
        {
            int Side(ReportSoldier e)
            {
                var i = c.Players.IndexOf(e.Owner);
                return i < 0 ? int.MaxValue : i;
            }
            return report.Squad.OrderBy(Side).ToList();
        }

        public DebriefView Debrief()
        {
            var c = State;
            var report = c.LastReport;
            if (report == null) return null;
            // A stage of an expedition (H3): its own (RunDebrief).
            if (report.Run != null) return RunDebrief(c, report);
            var v = new DebriefView { Victory = report.Victory, Result = report.Victory ? "Misión cumplida" : "Misión fracasada", Mission = report.MissionName, Continue = "Continuar" };
            v.Haul.AddRange(Haul(report));
            if (report.LevelTo > report.LevelFrom)
                v.Events.Add(new ChipView { Text = $"¡{Lore.BastionLevelName(report.LevelTo)}!", Tone = "good", Tip = string.Join(" ", Enumerable.Range(report.LevelFrom + 1, report.LevelTo - report.LevelFrom).Select(UnlocksText)) });
            // Lore, C9: the doom by its name at the level, never «Reloj».
            if (report.DoomChange != 0)
            {
                var line = Lore.DoomChangeText(report.LevelTo, report.DoomChange);
                var known = report.LevelTo >= Lore.PartituraLevel;
                v.Events.Add(new ChipView
                {
                    Text = known ? line.TrimEnd('.') : $"Infestación {(report.DoomChange > 0 ? "+" : "−")}{System.Math.Abs(report.DoomChange)}",
                    Tone = report.DoomChange > 0 ? "bad" : "good", Tip = line,
                });
            }
            if (report.Fallen == true) v.Lines.Add(new DebriefLineView { Text = $"<b>{Lore.BaseSiegeText.Fallen}.</b> {Lore.BaseSiegeText.FallenLine}", Bad = true });
            var damage = DamageLine(report.Damage);
            if (damage != null) v.Lines.Add(damage);
            if (report.Night == true) v.Lines.Add(new DebriefLineView { Text = Lore.NightText.Report });
            if (report.Victory && report.Story is int chapter && chapter >= 1 && chapter <= Lore.Story.Count) v.Story = Lore.Story[chapter - 1].After;
            if (Joined != null) v.Lines.Add(new DebriefLineView { Text = Joined });
            foreach (var e in ReportOrder(c, report)) v.Cards.Add(ReportCard(c, report, e));
            return v;
        }

        /// <summary>The free recruit's line while the debrief is to be read (FreeRecruit; BaseController keeps it).</summary>
        public string Joined;

        /// <summary>What came home with the squad while the debrief is to be read (HomeLines; BaseController keeps it).</summary>
        public string BackHome;

        /// <summary>
        /// What came home with an expedition ended since `before` (cuadro 165), the lines the engine logs as it ends
        /// (Runs.EndRun), in their order: La Lata's trunk into the stash (RunTexts.TrunkHome, with what was lost) and the
        /// Huerto's § (RunTexts.Garden, with what fit). Only those logged since `before` (an expedition with the trunk
        /// empty logs none, and an older one's is still there); with no state of before, the report to read (`pending`) of
        /// the fight that ended it, among the lines since it set out. One a line; null if none, or on an expedition.
        /// </summary>
        public string HomeLines(CampaignState before, bool pending)
        {
            var c = State;
            if (c.Stash == null || c.Run != null) return null;
            List<LogEntry> fresh;
            if (before?.Run != null) fresh = FreshLog(c, before);
            // (With none, those since it set out, RunTexts.RunStarted: after the squad fell, recruits' lines come after the
            // trunk's; the 0.14.10's independent review, 5.)
            else if (before == null && pending && c.LastReport?.Run?.Ended != null) fresh = c.Log.TakeWhile(e => !Enumerable.Range(1, 20).Any(k => e.Text == RunTexts.RunStarted(k))).ToList();
            else return null;
            var texts = fresh.Select(e => e.Text).Where(t => t != null).ToList();
            var lines = new List<string>();
            // (Oldest first, as they happened: the trunk, then the Huerto.)
            var trunk = texts.LastOrDefault(t => Enumerable.Range(0, 33).Any(k => t == RunTexts.TrunkHome(k)));
            if (trunk != null) lines.Add(trunk);
            var garden = texts.LastOrDefault(t => Enumerable.Range(0, Runs.GardenSupplies.Max() + 1).Any(k => t == RunTexts.Garden(k)));
            if (garden != null) lines.Add(garden);
            return lines.Count > 0 ? string.Join("\n", lines) : null;
        }

        /// <summary>
        /// The log's entries since `before` (newest first): those over where before's newest three are now. The log is cut at
        /// 40 and its lines repeat, so neither a count nor one line's text tells where the new ones end.
        /// </summary>
        static List<LogEntry> FreshLog(CampaignState c, CampaignState before)
        {
            var old = before.Log;
            if (old.Count == 0) return c.Log.ToList();
            var w = System.Math.Min(3, old.Count);
            for (var k = 0; k + w <= c.Log.Count; k++)
            {
                var same = true;
                for (var i = 0; i < w && same; i++) same = c.Log[k + i].Text == old[i].Text && c.Log[k + i].Day == old[i].Day;
                if (same) return c.Log.Take(k).ToList();
            }
            return c.Log.ToList();
        }

        /// <summary>
        /// The recruit a commander left with nobody alive gets for nothing (Campaign.NobodyLeft; Arturo, 2/11), who came
        /// since `before` and is the only one of their owner's alive: the campaign's line for them, as Lore wrote it, or null.
        /// </summary>
        public string FreeRecruit(CampaignState before)
        {
            var c = State;
            var known = new HashSet<string>(before.Soldiers.Select(s => s.Id));
            var came = c.Soldiers.FirstOrDefault(s => s.Alive && !known.Contains(s.Id) && !c.Soldiers.Any(o => o != s && o.Owner == s.Owner && o.Alive));
            return came == null ? null : c.Log.FirstOrDefault(e => e.Text.Contains(came.Name))?.Text;
        }

        /// <summary>
        /// The recruits a stage's report names (RunReport.Recruits: the squad fallen, or back without the boss; Red's N9,
        /// 17/11), each with the line the log has for them (RunTexts.Recruit, as FreeRecruit finds it), one a line; null if none.
        /// </summary>
        public string ReportRecruits()
        {
            var c = State;
            var ids = c.LastReport?.Run?.Recruits;
            if (ids == null || ids.Count == 0) return null;
            var lines = ids.Select(id => c.Soldiers.FirstOrDefault(s => s.Id == id)).Where(s => s != null).Select(s => RunTexts.Recruit(s.Name)).ToList();
            return lines.Count > 0 ? string.Join("\n", lines) : null;
        }

        /// <summary>«Desbloquea: Sala de mapas · Mina.» (unlocksText).</summary>
        static string UnlocksText(int level)
        {
            var list = Progression.LevelUnlocks(level);
            return list.Count > 0 ? $"Desbloquea: {string.Join(" · ", list)}." : "Sin desbloqueos nuevos.";
        }

        /// <summary>The base after a siege (damageLine): what broke, what was touched, what was spent; «Construir» to it.</summary>
        static DebriefLineView DamageLine(SiegeDamage d)
        {
            if (d == null) return null;
            var parts = new List<string>();
            if (d.Broken != 0) parts.Add($"{d.Broken} {(d.Broken == 1 ? "rota" : "rotas")}");
            if (d.Hurt != 0) parts.Add($"{d.Hurt} {(d.Hurt == 1 ? "tocada" : "tocadas")}");
            if (d.Spent != 0) parts.Add($"{d.Spent} {Lore.PieceState.Spent}");
            if (parts.Count == 0) return new DebriefLineView { Text = "En la base: todo en pie." };
            return new DebriefLineView { Text = $"En la base: {string.Join(", ", parts)}.", Button = Lore.BuildText.Build };
        }

        /// <summary>
        /// What came back, as tiles of one size (haulTiles; Ana, 22/10 #40): the mission's own thing first and bigger, the
        /// supplies (reward, bodies and haul in one), rations, medicines, parts, each weapon, each accessory, a recruit, La
        /// Lata's new vehicle.
        /// </summary>
        static List<HaulView> Haul(MissionReport report)
        {
            var out_ = new List<HaulView>();
            var reward = report.Reward ?? new MissionReward();
            var loot = report.Loot;
            var goal = report.Victory && report.Story is int chapter && chapter >= 1 && chapter <= Lore.Story.Count ? Lore.Story[chapter - 1].Item : null;
            if (goal != null) out_.Add(new HaulView { Icon = goal == "la insulina" ? "store:medicines" : "map:zone", Figure = Lore.ItemTag(goal), Big = true, Tip = Capital(goal) });
            var credits = (reward.Credits ?? 0) + report.Salvage + (loot?.Supplies ?? 0);
            var why = string.Join(" · ", new[]
            {
                reward.Credits is int r && r != 0 ? $"Recompensa: {r}" : "",
                report.Bodies != 0 ? $"{report.Bodies} cuerpos registrados: {report.Salvage}" : "",
                loot != null && loot.Supplies != 0 ? $"Botín: {loot.Supplies}" : "",
            }.Where(x => x != ""));
            if (credits != 0) out_.Add(new HaulView { Icon = "store:credits", Figure = $"+{credits}", Tip = $"Suministros · {why}" });
            var food = (reward.Food ?? 0) + (loot?.Food ?? 0);
            if (food != 0) out_.Add(new HaulView { Icon = "store:food", Figure = $"+{food}", Tip = "Raciones" });
            var medicines = (reward.Medicines ?? 0) + (loot?.Medicines ?? 0);
            if (medicines != 0) out_.Add(new HaulView { Icon = "store:medicines", Figure = $"+{medicines}", Tip = "Medicinas" });
            var parts = (reward.Parts ?? 0) + (loot?.Parts ?? 0) + (report.Scrap ?? 0);
            if (parts != 0) out_.Add(new HaulView { Icon = "store:parts", Figure = $"+{parts}", Tip = "Piezas" });
            foreach (var w in loot?.Weapons ?? new List<string>())
            {
                var def = Content.FoundWeapons[w];
                out_.Add(new HaulView { Icon = WeaponIcon(def.Weapon), Figure = "", Tip = def.Name, Better = def.Better == true });
            }
            foreach (var g in (loot?.Items ?? new List<string>()).GroupBy(x => x))
                out_.Add(new HaulView { Icon = ItemIcon(g.Key), Figure = g.Count() > 1 ? $"×{g.Count()}" : "", Tip = Content.Items[g.Key].Name });
            if (reward.Recruit != null && !(reward.Recruit is bool b && !b)) out_.Add(new HaulView { Icon = "tab:barracks", Figure = "+1", Tip = "Un recluta" });
            if (reward.Vehicle is int vehicle && vehicle > 0)
                out_.Add(new HaulView { Icon = "map:lata", Figure = "", Tip = Capital(vehicle < Lore.Vehicles.Count ? Lore.Vehicles[vehicle].The : Lore.Bus.Name) });
            return out_;
        }

        /// <summary>A weapon's silhouette among the HUD's icons (the bar's: rifle, shotgun…, the found ones; a blade's).</summary>
        static string WeaponIcon(string weapon) => Ui.WeaponIcon(weapon);

        /// <summary>An accessory's icon among the HUD's (its ability's).</summary>
        static string ItemIcon(string item)
        {
            switch (item)
            {
                case ItemIds.FragGrenade: return "grenade";
                case ItemIds.SmokeGrenade: return "smoke";
                case ItemIds.Flashbang: return "flashbang";
                case ItemIds.FirstAid: return "firstAid";
                default: return "search";
            }
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>
        /// A soldier's card in the debrief: how they came back (in the feminine for a woman, and «SE QUEDÓ FUERA» for one
        /// left behind: Lore, C2), their kills, what they learnt (learnedTags); only the living bring it home.
        /// </summary>
        LineupCardView ReportCard(CampaignState c, MissionReport report, ReportSoldier e)
        {
            var s = c.Soldiers.FirstOrDefault(x => x.Id == e.Id && e.Id != "");
            // (A survivor who never became a soldier, Id «»: by their name, the engine's own, Campaign.SexOfPerson.)
            var female = s != null ? Female(s) : Campaign.SexOfPerson(e.Name) == "f";
            var status = e.Status == "dead" ? (female ? "CAÍDA EN COMBATE" : "CAÍDO EN COMBATE")
                : e.Status == "lost" ? "SE QUEDÓ FUERA"
                : e.Status == "wounded" ? $"HERIDAS · {MissionsText(MissionsFor(e.WoundedDays)).ToUpperInvariant()}"
                : female ? "ILESA" : "ILESO";
            var v = new LineupCardView
            {
                Id = e.Id, Name = Appearances.DisplayName(e.Name, s?.Nickname), Accent = PlayerColor(e.Owner), Fallen = e.Status == "dead", Female = female,
                Lines = { status, $"{e.Kills} baja{(e.Kills == 1 ? "" : "s")}" },
            };
            if (e.Status == "dead" || e.Status == "lost") return v;
            // (An expedition has no bars any more, 0.14.23: a report saved by an older version doesn't show them either.
            // Pruebas, 29/11.)
            var bars = c.Stash == null;
            for (var i = 0; bars && i < SkillIds.All.Count; i++)
            {
                var id = SkillIds.All[i];
                var gained = e.Learned != null && e.Learned.TryGetValue(id, out var g) ? g : 0;
                if (gained > 0) v.Learned.Add(new LearnedView { Kind = "skill", Line = i, Text = $"+{gained} {Bars.SkillDefs[id].Name}", Tip = Lore.LearnedLine(id, gained, (IReadOnlyDictionary<string, int>)e.Deeds ?? new Dictionary<string, int>()) });
            }
            foreach (var bar in bars ? e.Bars ?? new List<BarFilled>() : new List<BarFilled>())
            {
                // From the line's growth before these bars (BarFilled.From): Forma física's dodge depends on it, by the rounding (Lore).
                var sum = bar.Growth.Sum();
                v.Learned.Add(new LearnedView { Kind = "bar", Line = SkillIds.All.ToList().IndexOf(bar.Skill), Text = $"▲ {Lore.BarFillFloat(bar.Skill, sum, bar.From ?? 0)}", Tip = Lore.BarLine(e.Name, bar.Skill, bar.Growth, bar.From ?? 0) });
            }
            var points = bars ? (e.Bars ?? new List<BarFilled>()).Sum(b => b.Growth.Count) : 0;
            // An expedition's stop with its objective met (0.14.23, cuadro 222): the points it gave, no bars; the skill's
            // as ever («+2 Habilidades»), the characteristic's beside them.
            points += e.SkillPoints ?? 0;
            if (points > 0) v.Learned.Add(new LearnedView { Kind = "point", Count = points });
            if ((e.StatPoints ?? 0) > 0) v.Learned.Add(new LearnedView { Kind = "skill", Text = StrategyText.Stats.Earned(e.StatPoints.Value), Tip = StrategyText.Stats.EarnedTip });
            // In an expedition, one's own with a cell to learn now: its board from here (U10; Soldados' words).
            if (s != null && s.Alive && s.Owner == Slot && c.Run != null && Campaign.CanSpendPoints(c, s))
            {
                var left = Characteristics.SkillPointsLeft(s);
                v.Learn = $"{left} {(left == 1 ? "punto" : "puntos")} por gastar";
            }
            return v;
        }
    }
}
