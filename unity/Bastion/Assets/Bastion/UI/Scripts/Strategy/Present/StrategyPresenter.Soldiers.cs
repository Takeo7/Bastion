using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;

namespace Bastion.UI.Strategy
{
    /// <summary>What Soldados has open, which only this screen knows (screen.ts: soldier, picking).</summary>
    public sealed class SoldiersPick
    {
        /// <summary>The soldier whose sheet is open; null, the first of one's own (set to the one shown).</summary>
        public string Soldier;
        /// <summary>Personalizar open on that soldier: its draft, in place of the sheet; null, the sheet.</summary>
        public CustomDraft Draft;
    }

    /// <summary>Personalizar's draft (screen.ts custom): saved only when the player says so.</summary>
    public sealed class CustomDraft
    {
        public string Soldier;
        public string Name;
        public string Nickname;
        public Appearance Look;
        /// <summary>«Copiar a todos mis soldados» pressed once: the next press paints them.</summary>
        public bool CopyArmed;

        /// <summary>A look's copy, to change without touching the campaign's.</summary>
        public static Appearance Copy(Appearance a) => a == null ? null : new Appearance
        {
            Primary = a.Primary, Secondary = a.Secondary, Visor = a.Visor, Head = a.Head, Build = a.Build, Sex = a.Sex,
            Helmet = a.Helmet, Torso = a.Torso, Arms = a.Arms, Legs = a.Legs, Character = a.Character, Wardrobe = a.Wardrobe,
        };
    }

    public sealed partial class StrategyPresenter
    {
        // ------------------------------------------------------------ in missions

        /// <summary>Days counted in missions (screen.ts missionsFor): each takes DAYS_PER_MISSION, a day left is one more.</summary>
        static int MissionsFor(int days) => System.Math.Max(1, (int)System.Math.Ceiling((double)days / Campaign.DaysPerMission));

        /// <summary>«1 misión», «3 misiones».</summary>
        static string MissionsText(int n) => n == 1 ? "1 misión" : $"{n} misiones";

        /// <summary>How far off `day` is, for a chip: «ahora», «próxima», «en 3».</summary>
        static string AheadChip(CampaignState c, int day)
        {
            var left = day - c.Day;
            if (left <= 0) return "ahora";
            var n = MissionsFor(left);
            return n == 1 ? "próxima" : $"en {n}";
        }

        /// <summary>The same in words: «ya», «tras la próxima misión», «dentro de 3 misiones».</summary>
        static string AheadText(CampaignState c, int day)
        {
            var left = day - c.Day;
            return left <= 0 ? "ya" : Lore.InMissions(MissionsFor(left));
        }

        /// <summary>Whether this player gives orders to `owner`'s soldiers (commandsFor): its own, and the partner's while away.</summary>
        bool Commands(int owner) => Content.CommandsFor(Slot, owner, Connected);

        static bool Female(CampaignSoldier s) => s.Appearance?.Sex == "f";

        /// <summary>For the hexagon by the name: the cells bought of each line of the board (Arturo, 29/10).</summary>
        static float[] SkillsOf(CampaignSoldier s) => Hud.SkillHex.Branches(s.Board);

        /// <summary>Why spending the common stores waits, with the other one here (pendingWhy); '' otherwise.</summary>
        string PendingWhy(CampaignState c)
        {
            if (!Voting || c.Proposal == null) return "";
            return c.Proposal.By == Slot ? $"Esperando a que {Partner.Name} conteste." : "Hay una propuesta pendiente: contesta arriba.";
        }

        /// <summary>«Faltan 20 suministros», or '' when it is affordable (shortfall).</summary>
        static string Shortfall(CampaignState c, int cost)
        {
            var missing = cost - c.Credits;
            return missing > 0 ? $"Faltan {missing} suministros" : "";
        }

        static string First(params (bool on, string text)[] checks) => checks.FirstOrDefault(x => x.on && !string.IsNullOrEmpty(x.text)).text;

        // -------------------------------------------------------------- Soldados

        /// <summary>
        /// Soldados (renderBarracks): one's own soldiers by their faces, the recruit's card, the partner's while away (to
        /// prepare them); on the right the picked one's sheet. Personalizar is the screen's own (CustomizerView), not here.
        /// </summary>
        /// <summary>
        /// Nobody can go out (screen.ts waitEl; Campaign.MustWait, docs/FASE12.md §11.6): only the hurt left and nothing to
        /// recruit with. The days go by at the Bastión, both agreeing, as «Esperar un día» (advance); null while someone can.
        /// </summary>
        WaitDayView MustWait(CampaignState c)
        {
            if (!Campaign.MustWait(c)) return null;
            var ready = c.AdvanceReady[Slot];
            var partner = Partner;
            var together = partner != null && partner.Connected && c.Players.Count > 1;
            var asked = together && !ready && c.AdvanceReady[partner.Slot];
            return new WaitDayView
            {
                Label = ready ? "ESPERANDO…" : asked ? $"ESPERAR CON {partner.Name.ToUpperInvariant()}" : "ESPERAR A QUE SE CUREN",
                Ready = ready,
                Asked = asked,
                Note = ready && together ? $"Esperando a {partner.Name}" : asked ? $"{partner.Name} quiere esperar a que se curen" : "Nadie puede salir: pasan los días hasta que alguien se cure o haya suministros para reclutar.",
            };
        }

        public SoldiersView Soldiers(SoldiersPick pick)
        {
            pick = pick ?? new SoldiersPick();
            var c = State;
            // With a Camposanto the fallen rest there, out of this list.
            bool Listed(CampaignSoldier s) => s.Alive || Campaign.FacilityCount(c, "memorial") == 0;
            IEnumerable<CampaignSoldier> Order(IEnumerable<CampaignSoldier> list) =>
                list.OrderByDescending(s => s.Alive ? 1 : 0).ThenByDescending(s => Bars.Spent(s.Board)).ThenByDescending(s => Bars.TotalBars(s.Skills));
            var mine = Order(c.Soldiers.Where(s => s.Owner == Slot && Listed(s))).ToList();
            // The other player's only while they are away, to prepare them (Ana, 21/10 #30: each sees their own).
            var theirs = Order(c.Soldiers.Where(s => s.Owner != Slot && Listed(s) && Commands(s.Owner))).ToList();
            var picked = pick.Soldier;
            if (picked == null || !mine.Concat(theirs).Any(s => s.Id == picked))
                picked = mine.FirstOrDefault(s => s.Alive)?.Id ?? mine.FirstOrDefault()?.Id ?? theirs.FirstOrDefault()?.Id;
            pick.Soldier = picked;
            // One grid, no heads (Arturo, 14/11): the partner's with their own light, and who they are on hover.
            var v = new SoldiersView();
            foreach (var s in mine) v.Mine.Add(Tile(c, s, picked));
            foreach (var s in theirs) v.Partner.Add(Tile(c, s, picked));
            // (No «Reclutar»: cuadro 224.)
            v.Recruit = null;
            v.MustWait = MustWait(c);
            var soldier = c.Soldiers.FirstOrDefault(s => s.Id == picked);
            if (soldier != null && pick.Draft != null && pick.Draft.Soldier == soldier.Id) v.Customizer = Customizer(soldier, pick.Draft);
            else if (soldier != null) v.Sheet = Sheet(c, soldier);
            // The runs: the kit is Almacén's, and nobody is recruited (the free one comes alone). Round the figure what they
            // carry (Arturo, 18/11 T3: «en soldados quiero saber qué equipamiento llevan»); one's own places, a click opens
            // what can go there (U4, 25/11).
            if (c.Stash != null)
            {
                v.Recruit = null;
                if (v.Sheet != null)
                {
                    v.Sheet.Arms.Clear();
                    v.Sheet.Armor = null;
                    v.Sheet.Belt.Clear();
                    v.Sheet.Care = null;
                    if (soldier?.Kit is Kit kit)
                    {
                        // Its weapons as it has them (O7); one's own places open a list of what can go there (U4).
                        var who = Against(c, soldier);
                        var ownPlaces = Runs.Controls(c, Slot, Connected, soldier);
                        foreach (var slot in new[] { KitSlots.Primary, KitSlots.Melee, KitSlots.Pistol }) v.Sheet.Arms.Add(KitPick(kit, slot, who, ownPlaces ? PlaceOptions(c, soldier, slot, who) : null));
                        v.Sheet.Belt.Add(KitPick(kit, KitSlots.Vest, who, ownPlaces ? PlaceOptions(c, soldier, KitSlots.Vest, who) : null));
                        foreach (var slot in new[] { KitSlots.Belt0, KitSlots.Belt1 }) v.Sheet.Belt.Add(KitPick(kit, slot, who, ownPlaces ? PlaceOptions(c, soldier, slot, who) : null));
                    }
                }
            }
            return v;
        }

        /// <summary>A place of a run's kit round the figure (T3): its name, what is in it with its picture and its help; empty, «Nada».</summary>
        static PickView KitPick(Kit kit, string slot, Wielder who = null, List<PickOptionView> options = null)
        {
            var g = Gears.InSlot(kit, slot);
            var item = g != null ? Item(g, who) : null;
            var label = Bastion.UI.Gear.GearText.SlotLabel(slot);
            var v = new PickView { Id = slot, Label = label != "" ? label : Bastion.UI.Gear.GearText.Belt, Value = item != null ? (item.Count > 1 ? $"{item.Name} ×{item.Count}" : item.Name) : StrategyText.Stash.Nothing, Icon = item?.Icon, Editable = options != null };
            if (!string.IsNullOrEmpty(item?.Tip)) v.Lines.Add(item.Tip);
            if (options != null)
            {
                v.Options = options;
                if (!options.Any(o => o.Id != "none")) v.Empty = Bastion.UI.Gear.GearText.NothingFits;
            }
            return v;
        }

        /// <summary>
        /// A run soldier's kit place's list (U4, Arturo 25/11): what can go there from the stash and its pack (the engine's
        /// MoveRefusal, the drag's own), each its name and what it changes against what is there (BriefOf); last, Quitar,
        /// back to the stash where it first fits (BaseController.OnPick, «none»).
        /// </summary>
        List<PickOptionView> PlaceOptions(CampaignState c, CampaignSoldier s, string slot, Wielder who)
        {
            var list = new List<PickOptionView>();
            var pool = (c.Stash?.Items ?? new List<Placed>()).Concat(s.Kit?.Pack?.Items ?? new List<Placed>()).Select(p => p.Gear);
            foreach (var g in pool)
            {
                if (Gears.MoveRefusal(c, Slot, Connected, new MoveGearCommand { Gear = g.Id, To = s.Id, Slot = slot }) != null) continue;
                var item = Item(g, who);
                list.Add(new PickOptionView { Id = g.Id, Name = g.Count > 1 ? $"{item.Name} ×{g.Count}" : item.Name, Icon = item.Icon, Note = item.Brief, Tip = item.Tip });
            }
            var now = s.Kit != null ? Gears.InSlot(s.Kit, slot) : null;
            if (now != null)
            {
                var room = c.Stash != null && Gears.FirstFit(c.Stash, now) != null;
                list.Add(new PickOptionView { Id = "none", Name = Bastion.UI.Gear.GearText.TakeOff, Enabled = room, Tip = room ? null : Bastion.UI.Gear.GearText.NoRoomOff });
            }
            return list;
        }

        /// <summary>
        /// Personalizar (screen.ts customizer): name and nickname; Ropa (Arte's wardrobe: «Al azar» and the outfits of the
        /// soldier's sex), Cabeza and Complexión; a colour for the whole armour, each piece (which follows the armour, or
        /// the trim for a beret, cap or hood, until it has its own: «↺ como…»), the trim, and the player's mark, always in
        /// their colour; Aleatorio, Restablecer, «Copiar a todos mis soldados» (asked twice), Guardar with its why.
        /// </summary>
        CustomizerView Customizer(CampaignSoldier s, CustomDraft d)
        {
            var c = State;
            var look = d.Look;
            var v = new CustomizerView
            {
                Kicker = $"Personalizar · {Campaign.VeterancyName(s)}",
                Title = Appearances.DisplayName(string.IsNullOrWhiteSpace(d.Name) ? s.Name : d.Name.Trim(), (d.Nickname ?? "").Trim()),
                Name = d.Name, NameMax = Appearances.NameMax, Nickname = d.Nickname, NicknameMax = Appearances.NicknameMax,
                ColorsHead = "Colores", ColorsOff = Tinted ? null : TintOff,
                CanSave = !string.IsNullOrWhiteSpace(d.Name), SaveWhy = "Ponle un nombre",
                CopyArmed = d.CopyArmed,
            };
            var others = c.Soldiers.Count(x => x.Owner == s.Owner && x.Alive && x.Id != s.Id);
            v.CopyCount = others + 1;
            v.CanCopy = v.CanSave && others > 0 && Tinted;
            v.CopyTip = Tinted ? "Guarda a este soldado y pinta a todos tus soldados con estos colores; cada uno conserva su nombre, su cabeza y su complexión." : TintOff;
            // The clothes: among those of the soldier's sex; unset, the ones their id picks, the same in every screen.
            var worn = Client.Units.Dress.OutfitOf(look.Character);
            var outfit = new ChoiceGroupView { Id = "outfit", Title = "Ropa" };
            outfit.Choices.Add(new ChoiceView { Id = "", Label = "Al azar", On = worn == null, Tip = "Una al azar, y no cambia." });
            foreach (var id in Client.Units.Dress.OutfitsFor(Client.Units.Dress.SexOf(look, s.Id)))
                outfit.Choices.Add(new ChoiceView { Id = id, Label = Lore.OutfitNames.TryGetValue(id, out var n) ? n : id, On = worn == id });
            v.Groups.Add(outfit);
            var heads = new ChoiceGroupView { Id = "head", Title = "Cabeza" };
            foreach (var id in HeadIds.All) heads.Choices.Add(new ChoiceView { Id = id, Label = Appearances.Heads[id].Name, On = look.Head == id });
            v.Groups.Add(heads);
            var builds = new ChoiceGroupView { Id = "build", Title = "Complexión" };
            foreach (var id in BuildIds.All) builds.Choices.Add(new ChoiceView { Id = id, Label = Appearances.Builds[id].Name, On = look.Build == id });
            v.Groups.Add(builds);
            var swatches = Appearances.ArmorColors.ToList();
            var hat = Appearances.Heads.TryGetValue(look.Head ?? "", out var head) ? head.Paint : null;
            string Follows(string piece)
            {
                var bare = CustomDraft.Copy(look);
                SetPart(bare, piece, null);
                return Appearances.PartColor(bare, piece);
            }
            ColorRowView Piece(string piece, string label)
            {
                var leader = piece == ArmorParts.Helmet && hat == "trim" ? "los detalles" : "la armadura";
                var mine = Appearances.PartOf(look, piece);
                var own = mine != null && !string.Equals(mine, Follows(piece), System.StringComparison.OrdinalIgnoreCase);
                return new ColorRowView { Id = piece, Label = label, Color = mine ?? Follows(piece), Swatches = swatches, Reset = own ? $"↺ como {leader}" : null, ResetTip = $"Que vuelva a ir como {leader}", Note = own ? null : $"como {leader}" };
            }
            v.Colors.Add(new ColorRowView { Id = "all", Label = "Toda la armadura", Color = look.Primary, Swatches = swatches, Note = "todas las piezas" });
            v.Colors.Add(hat != null ? Piece(ArmorParts.Helmet, hat == "armour" ? "Casco" : head.Name)
                : new ColorRowView { Id = ArmorParts.Helmet, Label = "Casco", Note = $"{head?.Name}: nada que pintar", Locked = true });
            v.Colors.Add(Piece(ArmorParts.Torso, "Torso"));
            v.Colors.Add(Piece(ArmorParts.Arms, "Brazos"));
            v.Colors.Add(Piece(ArmorParts.Legs, "Piernas"));
            v.Colors.Add(new ColorRowView { Id = "trim", Label = "Detalles", Color = look.Secondary, Swatches = swatches, Note = "gorras, gorros, capuchas, boina y pañuelo" });
            v.Colors.Add(new ColorRowView { Id = "mark", Label = "Marca de jugador", Color = PlayerColor(s.Owner), Note = "siempre en tu color", Locked = true, Tip = "La marca brilla siempre en el color de su jugador, para que se sepa de quién es cada soldado." });
            return v;
        }

        /// <summary>The clothes take the colours (Ajustes' «Ropa con el color del jugador», off by default): else the rows wait, dimmed.</summary>
        static bool Tinted => App.GameSettings.SquadTint;

        /// <summary>Over the dimmed colours while the clothes don't take them (screen.ts TINT_OFF).</summary>
        const string TintOff = "Para teñir la ropa, activa «Ropa con el color del jugador» en Ajustes.";

        /// <summary>A piece's own colour set (null: it follows again).</summary>
        public static void SetPart(Appearance a, string piece, string color)
        {
            if (piece == ArmorParts.Helmet) a.Helmet = color;
            else if (piece == ArmorParts.Torso) a.Torso = color;
            else if (piece == ArmorParts.Arms) a.Arms = color;
            else if (piece == ArmorParts.Legs) a.Legs = color;
        }

        /// <summary>A soldier by the face (Ana, 22/10 #49): the name they go by, the rank, ▲ for points, what keeps them in.</summary>
        SoldierTileView Tile(CampaignState c, CampaignSoldier s, string picked)
        {
            var spent = Bars.Spent(s.Board);
            var rank = Bars.VeterancyRank(spent);
            var t = new SoldierTileView
            {
                Id = s.Id, Name = string.IsNullOrEmpty(s.Nickname) ? s.Name.Split(' ')[0] : s.Nickname, Theirs = s.Owner != Slot,
                Rank = rank, RankTip = RankTip(s), Dead = !s.Alive, Selected = s.Id == picked,
                Points = s.Owner == Slot && s.Alive && Campaign.CanSpendPoints(c, s), PointsTip = "Puntos por gastar en el tablero",
                FullName = Appearances.DisplayName(s.Name, s.Nickname) + (s.Owner == Slot ? "" : Partner?.Connected == true ? $" · de {PlayerName(s.Owner)}" : $" · de {PlayerName(s.Owner)}, que no está: {(Female(s) ? "la" : "lo")} preparas tú"),
            };
            if (!s.Alive || s.WoundedDays > 0)
            {
                var (text, tone, tip) = Health(c, s, true);
                t.Tag = text;
                t.TagTone = tone;
                t.TagTip = tip;
            }
            return t;
        }

        /// <summary>The rank's name and the points spent (veterancyBadge's title).</summary>
        static string RankTip(CampaignSoldier s)
        {
            var spent = Bars.Spent(s.Board);
            var def = Bars.Veterancy[Bars.VeterancyRank(spent)];
            return $"{(Female(s) ? def.Female : def.Name)} · {spent} {(spent == 1 ? "punto gastado" : "puntos gastados")} en el tablero";
        }

        /// <summary>
        /// How a soldier is (healthTag): fallen, wounded, or ready (no fever since 7/11: Arturo took the bite's contagion
        /// out); `brief` for the tile. In the feminine for a woman (Lore, C2).
        /// </summary>
        (string text, string tone, string tip) Health(CampaignState c, CampaignSoldier s, bool brief)
        {
            if (!s.Alive) return (s.FellCause == FellCauses.Turned ? Campaign.TurnedCause : s.FellCause == FellCauses.Lost ? Lore.EvacText.Lost : Female(s) ? "Caída" : "Caído", "bad", null);
            if (s.WoundedDays > 0) return (brief ? MissionsText(MissionsFor(s.WoundedDays)) : $"Heridas · {MissionsText(MissionsFor(s.WoundedDays))}", "warn", null);
            return (Female(s) ? "Lista" : "Listo", brief ? null : "good", null);
        }

        /// <summary>Recruiting, a tile of the grid: what it costs; what it is, what it needs and why not on hover (renderBarracks).</summary>
        RecruitView Recruit(CampaignState c, int count)
        {
            var cap = Campaign.SoldierCap(c);
            var price = Campaign.RecruitCost(c);
            var free = Campaign.BedsFree(c);
            var why = First(
                (count >= cap, $"Ya tienes tus {cap} soldados: es el máximo por jugador"),
                (free <= 0, "No quedan camas: para reclutar más, construid un Barracón."),
                (true, PendingWhy(c)),
                (true, Shortfall(c, price)));
            // Where the Armería counts the pistols (a campaign since the 0.11.5), a recruit comes with the knife and one of the
            // start's weapons at random (Campaign.AddSoldier, StartArms; Arturo, 5/11).
            var blurb = c.Pistols == true ? "Un recluta nuevo: sale con el cuchillo y un arma al azar (una pistola, un machete o una palanca), y con algo de práctica en una o dos habilidades. Llega al momento."
                : "Un recluta nuevo: sale con cuchillo y pistola y con algo de práctica en una o dos habilidades. Llega al momento.";
            // Lore, C4: the caravan's eight beds, not the old bunker's.
            return new RecruitView
            {
                Label = "Reclutar",
                Cost = Campaign.CostText(price),
                Tip = $"{blurb}\nTus soldados: {count} de {cap}. Camas libres: {System.Math.Max(0, free)}. Cada soldado necesita una cama: la autocaravana tiene 8, y cada Barracón suma más.",
                Enabled = why == null,
                Why = why,
            };
        }

        /// <summary>The picked soldier's sheet (renderBarracks, skillSheet.ts skillsBlock, arms.ts weaponPick).</summary>
        SoldierSheetView Sheet(CampaignState c, CampaignSoldier s)
        {
            var own = s.Owner == Slot;
            var isMine = Commands(s.Owner);
            var stats = Campaign.SquadMember(c, s);
            var aim = Content.Templates[TemplateIds.Rookie].Aim;
            // The strip of figures is out (Arturo, 14/11): both aims (the soldier's own, without the weapon), the will and the
            // dodge (Forma física's: Arturo, 6/11) go on the name's help.
            var dodge = Content.Templates[stats.Template].Dodge + stats.Mods.Dodge;
            var rank = Bars.VeterancyRank(Bars.Spent(s.Board));
            var moves = (int)System.Math.Round((Content.Templates[stats.Template].Mobility + stats.Mods.Mobility) * Paths.CostOrtho) / Paths.CostOrtho;
            var ap = rank >= Content.ThirdActionRank ? Content.ApPerTurn + 1 : Content.ApPerTurn;
            var v = new SoldierSheetView
            {
                Name = Appearances.DisplayName(s.Name, s.Nickname),
                NameTip = $"Misiones: {s.Missions} · Bajas: {s.Kills}\nPuntería al disparar {aim + stats.Mods.Aim + stats.Mods.GunAim} · cuerpo a cuerpo {aim + stats.Mods.Aim + stats.Mods.MeleeAim}\nVoluntad {stats.Will} · Defensa {dodge}",
                Hp = stats.MaxHp, HpTip = $"Salud: {stats.MaxHp}",
                Ap = ap, ApTip = $"{ap} acciones por turno",
                Moves = moves, MovesTip = $"Movimiento: {moves} casillas por turno",
                Note = !own && isMine && s.Alive ? $"{PlayerName(s.Owner)} no está: {(Female(s) ? "la" : "lo")} preparas tú hasta que vuelva." : null,
                // Personalizar is out (Arturo, 29/11: «personalizar al soldado lo quitamos»): nothing opens it.
                Customizable = false,
            };
            var (health, tone, tip) = Health(c, s, false);
            // Ready says nothing (Arturo, 14/11: no «Listo»); hurt or fallen, it does.
            if (tone != "good")
            {
                v.Health = health;
                v.HealthTone = tone;
                v.HealthTip = tip;
            }
            v.Care = Care(c, s);
            foreach (var t in s.Traits ?? new List<string>())
                if (Quests.Traits.TryGetValue(t, out var def)) v.Traits.Add(new ChipView { Text = def.Name, Tip = def.Description });
            v.Arms.Add(WeaponPick(c, s, Hand, isMine && s.Alive));
            // The pistol in its own place where the Armería counts them (CampaignState.Pistols: Arturo, 01/11 #10).
            if (c.Pistols == true) v.Arms.Add(WeaponPick(c, s, Side, isMine && s.Alive));
            v.Arms.Add(WeaponPick(c, s, Belt, isMine && s.Alive));
            // The armour the Taller has made is for everyone (docs/FASE9.md §5); what the next one waits for, on its chip.
            var tier = Progression.ArmorTier(c, s);
            var blocker = s.Alive ? Progression.NextTierBlocker(c, s, "armor") : null;
            var next = tier < Progression.ArmorTiers.Count ? Progression.ArmorTiers[tier] : null;
            v.Armor = new ArmorView
            {
                Tier = tier, Name = Progression.ArmorTiers[tier - 1].Name,
                Figures = $"{stats.MaxHp} de salud{(stats.Armor != 0 ? $" · {stats.Armor} de blindaje" : "")}",
                Next = blocker != null && next != null ? $"→ {next.Name}" : null, NextTip = blocker,
            };
            v.Belt.Add(BeltPick(c, s, "utility", "Hueco 1", "slot0", isMine && s.Alive));
            v.Belt.Add(BeltPick(c, s, "ammo", "Hueco 2", "slot1", isMine && s.Alive));
            v.Experience = Experience(s, own && s.Alive);
            return v;
        }

        /// <summary>Medicines on a sheet (careActions; docs/FASE3.md): healing a wound faster, one click.</summary>
        CareView Care(CampaignState c, CampaignSoldier s)
        {
            if (!s.Alive) return null;
            var have = c.Medicines ?? 0;
            if (s.WoundedDays > 0)
            {
                var v = new CareView();
                v.Buttons.Add($"Curar ({Campaign.MedicateCost} ✚): vuelve antes");
                v.Enabled.Add(have >= Campaign.MedicateCost);
                v.Tip = have < Campaign.MedicateCost ? "No quedan medicinas." : $"Gasta {Campaign.MedicateCost} ✚ de las {have} que tenéis.";
                return v;
            }
            return null;
        }

        /// <summary>
        /// The order behind the care card's button `index`, as Care lays them out (screen.ts careBlock): a wound's medicine
        /// (no bite's treatment since 7/11); null, none.
        /// </summary>
        public CampaignCommand CareOrder(string soldier, int index)
        {
            var c = State;
            var s = c.Soldiers.FirstOrDefault(x => x.Id == soldier);
            if (s == null) return null;
            return s.WoundedDays > 0 && index == 0 ? new MedicateCommand { Soldier = s.Id } : null;
        }

        // --------------------------------------------------------------- the arms

        /// <summary>A weapon in a line (arms.ts weaponLine): its damage and, for a firearm, its reach.</summary>
        static string WeaponLine(WeaponProfile p)
        {
            var damage = p.Damage.Min == p.Damage.Max ? p.Damage.Min.ToString() : $"{p.Damage.Min}–{p.Damage.Max}";
            return $"{Lore.WeaponLabels.Damage} {damage}" + (p.Melee ? "" : $" · {Lore.WeaponLabels.Reach} {Lore.Reaches[p.Reach].Name.ToLowerInvariant()}");
        }

        /// <summary>The sheet's places for a weapon: the hand, the side (the pistol, where the Armería counts them) and the belt.</summary>
        const string Hand = "hand", Side = "side", Belt = "belt";

        /// <summary>The Armería's weapon a soldier carries in `place`, if any.</summary>
        static FoundWeapon WeaponIn(CampaignState c, CampaignSoldier s, string place) =>
            place == Belt ? Progression.MeleeWeaponOf(c, s) : place == Side ? Progression.PistolOf(c, s) : Progression.FoundWeaponOf(c, s);

        /// <summary>
        /// A soldier's hand (or belt, `melee`) as it fights (carriedProfile): a weapon of the Armería, or with none in the hand
        /// the pistol (the Armería's at the side, where they are counted) or, with no pistol either, the knife; at the belt
        /// the machete or the knife.
        /// </summary>
        static WeaponProfile Carried(CampaignState c, CampaignSoldier s, bool melee)
        {
            var w = melee ? Progression.MeleeWeaponOf(c, s) : Progression.FoundWeaponOf(c, s);
            if (w != null) return Aim.WeaponProfileOf(w.Kind, w.Condition ?? 100, w.Mods);
            if (melee) return Aim.BaseWeaponProfile(WeaponIds.Knife);
            if (c.Pistols != true) return Aim.BaseWeaponProfile(WeaponIds.Pistol);
            var pistol = Progression.PistolOf(c, s);
            return pistol != null ? Aim.WeaponProfileOf(pistol.Kind, pistol.Condition ?? 100, pistol.Mods) : Aim.BaseWeaponProfile(WeaponIds.Knife);
        }

        /// <summary>A weapon's condition in words (conditionEl): «Estado 64», «Gastada · 22», «Rota».</summary>
        static string ConditionText(double condition) =>
            condition <= 0 ? "Rota" : condition < Content.WornBelow ? $"Gastada · {Js.Round(condition)}" : $"Estado {Js.Round(condition)}";

        /// <summary>
        /// A soldier's hand, side or belt as a picker (arms.ts weaponPick; Arturo, 17/10): the Armería's weapons for that
        /// place, free first, then one's own soldiers' (taking it from them), then the partner's (off), and none first of
        /// all. Where the Armería counts the pistols (Arturo, 01/11 #10) the side has its own, and with nothing in the hand
        /// nor at the side the soldier has the knife alone.
        /// </summary>
        PickView WeaponPick(CampaignState c, CampaignSoldier s, string place, bool editable)
        {
            var melee = place == Belt;
            var side = place == Side;
            var counted = c.Pistols == true;
            var current = WeaponIn(c, s, place);
            var pistol = counted ? Progression.PistolOf(c, s) : null;
            var slot = melee ? FoundWeaponSlots.Melee : side ? FoundWeaponSlots.Sidearm : FoundWeaponSlots.Primary;
            // What is there with nothing of the Armería's: the knife at the belt; the pistol in the hand (counted: the one at
            // the side, or nothing); nothing at the side.
            var none = melee ? Content.Weapons[WeaponIds.Knife].Name : side ? "Nada" : !counted || pistol != null ? Content.Weapons[WeaponIds.Pistol].Name : "Nada";
            var v = new PickView { Id = place, Label = melee ? "Cinto" : side ? "Costado" : "Mano", Value = current != null ? Content.FoundWeapons[current.Kind].Name : none, Editable = editable };
            // Its tile's picture: what is there, or what it falls back on (the knife, the pistol); the side with nothing, none.
            v.Icon = current != null ? WeaponIcon(Content.FoundWeapons[current.Kind].Weapon) : side ? null : none == "Nada" ? null : WeaponIcon(melee || (counted && pistol == null) ? WeaponIds.Knife : WeaponIds.Pistol);
            if (side) v.Lines.Add(current != null ? WeaponLine(Aim.WeaponProfileOf(current.Kind, current.Condition ?? 100, current.Mods)) : "Sin pistola");
            else v.Lines.Add(WeaponLine(Carried(c, s, melee)));
            if (place == Hand && !counted) v.Lines.Add(current != null ? "y la pistola al costado" : "sin arma: la pistola");
            if (place == Hand && counted) v.Lines.Add(current != null ? (pistol != null ? "y la pistola al costado" : "sin pistola al costado") : pistol != null ? "sin arma en la mano: la pistola" : "sin arma de fuego: solo el cuchillo");
            if (side && current != null) v.Lines.Add(Progression.FoundWeaponOf(c, s) != null ? "al costado, con su munición" : "su arma, sin otra en la mano");
            if (current != null && !melee)
            {
                var condition = current.Condition ?? 100;
                v.Condition = (int)System.Math.Max(0, System.Math.Min(100, condition));
                v.ConditionText = ConditionText(condition);
                foreach (var m in current.Mods ?? new List<string>()) v.Tags.Add(Content.WeaponMods[m].Name);
            }
            if (!editable) return v;
            // Each against what it carries now, in green and red (weaponDiff); the pistol or the knife too, once there is a
            // weapon to leave (the side's against its pistol, or none).
            var now = side ? (current != null ? Aim.WeaponProfileOf(current.Kind, current.Condition ?? 100, current.Mods) : null) : Carried(c, s, melee);
            var bare = melee || (counted && pistol == null) ? WeaponIds.Knife : WeaponIds.Pistol;
            v.Options.Add(new PickOptionView
            {
                Id = "none", Name = melee ? "Sin arma: el cuchillo" : side ? "Sin pistola" : bare == WeaponIds.Knife ? "Sin arma de fuego: el cuchillo" : "Sin arma: la pistola",
                Icon = side ? null : WeaponIcon(bare),
                Note = current != null ? $"{Content.FoundWeapons[current.Kind].Name} vuelve a la Armería" : null, Current = current == null,
                Diff = current != null && !side ? Diff(Aim.BaseWeaponProfile(bare), now) : new List<ChipView>(),
            });
            CampaignSoldier HolderOf(FoundWeapon w) => w.Holder != null ? c.Soldiers.FirstOrDefault(x => x.Id == w.Holder) : null;
            bool Theirs(FoundWeapon w) => HolderOf(w) is CampaignSoldier h && !Content.CommandsFor(Slot, h.Owner, Connected);
            int Rank(FoundWeapon w) => w.Holder == null ? 0 : Theirs(w) ? 2 : 1;
            var options = (c.FoundWeapons ?? new List<FoundWeapon>()).Where(w => w.Id != current?.Id && Content.FoundWeapons[w.Kind].Slot == slot).OrderBy(Rank).ToList();
            foreach (var w in options)
            {
                var holder = HolderOf(w);
                var theirs = Theirs(w);
                var note = holder == null ? "En la Armería" : theirs ? $"La lleva {holder.Name}, de {PlayerName(holder.Owner)}" : $"La lleva {holder.Name}: se la quitas";
                v.Options.Add(new PickOptionView
                {
                    Id = w.Id, Name = Content.FoundWeapons[w.Kind].Name, Icon = WeaponIcon(Content.FoundWeapons[w.Kind].Weapon), Note = note, Enabled = !theirs,
                    Tags = WearTags(w), Tip = theirs ? note : null,
                    // To one with the knife alone, a gun is a first one: its figures against a knife's say nothing useful.
                    Diff = theirs || now == null ? new List<ChipView>() : place == Hand && counted && current == null && pistol == null ? new List<ChipView> { new ChipView { Text = "Su primera arma de fuego", Tone = "good" } } : Diff(Aim.WeaponProfileOf(w.Kind, w.Condition ?? 100, w.Mods), now),
                });
            }
            if (options.Count == 0) v.Empty = melee ? "No hay armas de cuerpo a cuerpo en la Armería." : side ? "No hay pistolas en la Armería: se hacen en el Taller." : "No hay armas en la Armería.";
            return v;
        }

        /// <summary>
        /// A belt's place (screen.ts loadout): either takes any accessory (docs/FASE9.md §4); the choices are those with
        /// copies free, and the one there.
        /// </summary>
        static PickView BeltPick(CampaignState c, CampaignSoldier s, string slot, string title, string id, bool editable)
        {
            var current = slot == "utility" ? s.Loadout.Utility : s.Loadout.Ammo;
            var v = new PickView { Id = id, Label = title, Value = current != null ? Content.Items[current].Name : editable ? "Nada" : "—", Icon = current != null ? ItemIcon(current) : null, Editable = editable };
            if (!editable) return v;
            v.Options.Add(new PickOptionView { Id = "none", Name = "Nada", Current = current == null });
            foreach (var item in Content.Items.Values.Where(i => i.Slot == ItemSlots.Utility))
            {
                var free = Campaign.ItemsFree(c, item.Id) + (current == item.Id ? 1 : 0);
                if (free <= 0 && current != item.Id) continue;
                v.Options.Add(new PickOptionView { Id = item.Id, Name = item.Name, Note = current == item.Id ? null : $"{free} libres", Current = current == item.Id });
            }
            return v;
        }

        /// <summary>
        /// The skill board of a soldier (skillSheet.ts treePanel): who, the veterancy, the points left; only its own
        /// commander buys, the partner here or not (Arturo, 18/10 #42). Null for an unknown soldier.
        /// </summary>
        public SkillBoardView SkillBoard(string soldier)
        {
            var s = State.Soldiers.FirstOrDefault(x => x.Id == soldier);
            return s == null ? null : BoardOf(s, s.Owner == Slot && s.Alive, State);
        }

        /// <summary>
        /// A campaign soldier's board as the window shows it; `editable`, its cells can be bought (the battle's sheet: never).
        /// With its campaign (`c`), its totals and what each cell it can buy now changes of them (N6).
        /// </summary>
        public static SkillBoardView BoardOf(CampaignSoldier s, bool editable, CampaignState c = null)
        {
            var spent = Bars.Spent(s.Board);
            var rank = Bars.VeterancyRank(spent);
            var def = Bars.Veterancy[rank];
            var reward = Lore.RankReward(rank, Female(s) ? "f" : "m");
            var name = Female(s) ? def.Female : def.Name;
            var v = new SkillBoardView
            {
                Kicker = $"Tablero de habilidades · {name}", SoldierId = s.Id, Name = Appearances.DisplayName(s.Name, s.Nickname), Rank = name,
                RankFilled = reward != null ? spent - def.From : Bars.RankStep, RankTotal = Bars.RankStep, Will = reward?.Short ?? "Rango máximo",
                Points = Characteristics.SkillPointsLeft(s), Editable = editable,
            };
            v.Board.AddRange(s.Board);
            if (c != null) BoardTotals(c, s, v);
            return v;
        }

        /// <summary>
        /// N6 (Arturo, 22/11: «quiero que aparezca cuánto vas a tener en total al cogerlo. No puedo saber por ejemplo cuánta
        /// esquiva tengo»): the soldier's totals (TotalsOf: the core ones always, the rest when it has any), and for each cell
        /// open to buy, the totals it would change: the soldier worked out again with it (a copy, Campaign.SquadMember), so
        /// whatever the rules make of a cell is what shows. What a cell does besides (a grenade's reach, the luck in boxes)
        /// its card's line says.
        /// </summary>
        static void BoardTotals(CampaignState c, CampaignSoldier s, SkillBoardView v)
        {
            var now = TotalsOf(c, s);
            foreach (var (key, value, unit, shown) in now)
                if (shown) v.Totals.Add(new BoardStatView { Key = key, Label = StrategyText.Board.Stats[key], Value = value, Unit = unit, Signed = StrategyText.Board.Signed.Contains(key), Tip = key == "hp" ? VestTip(c, s, value) : GuardTip(key, value) });
            foreach (var id in Board.BoardCells.Keys)
            {
                if (Bars.CellState(s.Board, id) != "open") continue;
                var copy = Bastion.Net.Json.Read<CampaignSoldier>(Bastion.Net.Json.Write(s));
                copy.Board.Add(id);
                var after = TotalsOf(c, copy);
                for (var i = 0; i < now.Count; i++)
                    if (after[i].value != now[i].value)
                        v.Gains.Add(new BoardGainView { Cell = id, Key = now[i].key, Label = StrategyText.Board.Stats[now[i].key], From = now[i].value, To = after[i].value, Unit = now[i].unit, Signed = StrategyText.Board.Signed.Contains(now[i].key) });
            }
        }

        /// <summary>
        /// A soldier's totals as the battle will have them (Campaign.SquadMember; the aims, dodge and actions as its sheet's
        /// name help): key, value, unit, and whether it shows on its own (health, actions, movement, both aims, dodge and will
        /// always; armour, crits, defence, sight more and healing more when it has some).
        /// </summary>
        /// <summary>The health with a vest in a run, said whole: «Salud 7: 5 + 2 del chaleco»; null without one.</summary>
        static string VestTip(CampaignState c, CampaignSoldier s, int hp)
        {
            var bare = Campaign.SquadMember(c, s).MaxHp;
            // (Only a vest that gives health: since the 0.14.23 they give armour, and what is over the bare health is the points'.)
            return s.Kit?.Vest != null && hp > bare && Content.Vests.TryGetValue(s.Kit.Vest.Type ?? "", out var worn) && worn.Hp > 0 ? StrategyText.Board.HpWithVest(hp, bare, hp - bare, Lore.GearName(s.Kit.Vest.Kind, s.Kit.Vest.Type)) : null;
        }

        /// <summary>What a soldier's dodge or defence does, with its number (M6, Lore.GuardText); null for the other totals.</summary>
        public static string GuardTip(string key, int value) =>
            key == "dodge" ? Lore.GuardText.Dodge(value)
            : key == "defense" ? Lore.GuardText.Defense(value)
            : null;

        static List<(string key, int value, string unit, bool shown)> TotalsOf(CampaignState c, CampaignSoldier s)
        {
            var m = Campaign.SquadMember(c, s);
            var t = Content.Templates[m.Template];
            var aim = Content.Templates[TemplateIds.Rookie].Aim;
            var rank = Bars.VeterancyRank(Bars.Spent(s.Board));
            var moves = (int)System.Math.Round((t.Mobility + m.Mods.Mobility) * Paths.CostOrtho) / Paths.CostOrtho;
            var gunCrit = t.Crit + m.Mods.Crit + m.Mods.GunCrit;
            var meleeCrit = t.Crit + m.Mods.Crit + m.Mods.MeleeCrit;
            var defense = t.Defense + m.Mods.Defense;
            // In a run its vest counts (Producto, 24/11: «7, no 5», as Salir and the battle show it): the health and the
            // heavy vest's armour of its kit.
            var hp = s.Kit != null ? Runs.MaxHp(s) : m.MaxHp;
            var armor = s.Kit != null ? System.Math.Max(m.Armor, Runs.ArmorOf(s)) : m.Armor;
            // A run's soldier (0.14.23): as its sheet has them, with the points of characteristic spent (Pruebas, 29/11: 59 on
            // the sheet and 55 here; Campaign.SquadMember doesn't count them). Each weapon's crit, the sheet's and its own.
            if (s.Kit != null)
            {
                var sheet = Characteristics.SheetOf(c, s).ToDictionary(r => r.Id, r => r.Value);
                int Of(string id, int or) => sheet.TryGetValue(id, out var value) ? value : or;
                var crit = Of(StatIds.Crit, t.Crit + m.Mods.Crit);
                gunCrit = crit + m.Mods.GunCrit;
                meleeCrit = crit + m.Mods.MeleeCrit;
                return new List<(string, int, string, bool)>
                {
                    ("hp", Of(StatIds.Hp, hp), "", true),
                    ("armor", Of("armor", armor), "", Of("armor", armor) != 0),
                    ("ap", Of("ap", rank >= Content.ThirdActionRank ? Content.ApPerTurn + 1 : Content.ApPerTurn), "", true),
                    ("moves", Of(StatIds.Move, moves), "", true),
                    ("gunAim", Of(StatIds.Aim, aim + m.Mods.Aim + m.Mods.GunAim), "", true),
                    ("meleeAim", Of(StatIds.Melee, aim + m.Mods.Aim + m.Mods.MeleeAim), "", true),
                    ("gunCrit", gunCrit, " %", gunCrit != 0),
                    ("meleeCrit", meleeCrit, " %", meleeCrit != 0),
                    // (The code's Dodge is the player's «Defensa», the sheet's guard; its Defense, «Esquiva», evade.)
                    ("dodge", Of(StatIds.Guard, t.Dodge + m.Mods.Dodge), "", true),
                    ("defense", Of(StatIds.Evade, defense), "", true),
                    ("will", Of(StatIds.Will, m.Will), "", true),
                    ("sight", t.Sight + m.Mods.Sight, "", m.Mods.Sight != 0),
                    ("heal", m.Mods.Heal, "", m.Mods.Heal != 0),
                };
            }
            return new List<(string, int, string, bool)>
            {
                ("hp", hp, "", true),
                ("armor", armor, "", armor != 0),
                ("ap", rank >= Content.ThirdActionRank ? Content.ApPerTurn + 1 : Content.ApPerTurn, "", true),
                ("moves", moves, "", true),
                ("gunAim", aim + m.Mods.Aim + m.Mods.GunAim, "", true),
                ("meleeAim", aim + m.Mods.Aim + m.Mods.MeleeAim, "", true),
                ("gunCrit", gunCrit, " %", gunCrit != 0),
                ("meleeCrit", meleeCrit, " %", meleeCrit != 0),
                ("dodge", t.Dodge + m.Mods.Dodge, "", true),
                // (Shown always, as the dodge, M6: Arturo, 23/11, «no me queda claro que aporta la esquiva ni defensa».)
                ("defense", defense, "", true),
                ("will", m.Will, "", true),
                ("sight", t.Sight + m.Mods.Sight, "", m.Mods.Sight != 0),
                ("heal", m.Mods.Heal, "", m.Mods.Heal != 0),
            };
        }

        // ------------------------------------------------------------ experience

        /// <summary>
        /// The experience (skillSheet.ts skillsBlock): the six bars, the veterancy and the board's button, which calls for
        /// attention while there are points to spend if the soldier is this player's.
        /// </summary>
        static SkillsView Experience(CampaignSoldier s, bool mine)
        {
            var points = Characteristics.SkillPointsLeft(s);
            var spent = Bars.Spent(s.Board);
            var rank = Bars.VeterancyRank(spent);
            var def = Bars.Veterancy[rank];
            var reward = Lore.RankReward(rank, Female(s) ? "f" : "m");
            var v = new SkillsView
            {
                Head = "Experiencia",
                RankLabel = "Rango",
                Rank = Female(s) ? def.Female : def.Name,
                RankFilled = reward != null ? spent - def.From : Bars.RankStep,
                RankTotal = Bars.RankStep,
                // Its old lines, on its help: what the rank gives now, and the next one.
                RankTip = $"{def.Line}\nVoluntad {Bars.VeteranWill(rank)} · {(rank >= Content.ThirdActionRank ? 3 : 2)} acciones por turno\n{(reward != null ? $"Siguiente rango: {reward.Long}" : "No hay rango más alto.")}",
                Board = "Tablero de habilidades",
                BoardPoints = points > 0 ? $"{points} {(points == 1 ? "punto" : "puntos")} por gastar" : null,
                BoardPulse = points > 0 && mine,
            };
            for (var i = 0; i < SkillIds.All.Count; i++)
            {
                var id = SkillIds.All[i];
                var skill = Bars.SkillDefs[id];
                var bars = Bars.BarsOf(s.Skills.TryGetValue(id, out var xp) ? xp : 0);
                var grown = s.Growth != null && s.Growth.TryGetValue(id, out var g) ? g : 0;
                var r = Lore.BarReward(id);
                // Forma física's growth as the dodge it adds, in points (Arturo, 6/11): its percent is of a base of 50
                // nobody sees (Bars.DodgeBase); the other lines', as a percent of their stat.
                var dodge = id == SkillIds.Fitness ? Bars.GrowthDeltaOf(id, 0, grown).Mods.Dodge : 0;
                // The experience into the bar being filled, of what it needs (Arturo, 14/11: the figure right, the bar under).
                v.Rows.Add(new SkillRowView
                {
                    Name = skill.Name, Tip = $"{skill.Line}\n{bars.Into} de {bars.Need} para la siguiente barra. {r.Long}",
                    // Its stat with it (B10): «+10 %» alone didn't say of what.
                    Growth = grown == 0 ? null : id == SkillIds.Fitness ? $"{skill.Stat} +{dodge}" : $"{skill.Stat} +{grown} %",
                    GrowthTip = id == SkillIds.Fitness ? $"{skill.Stat}: +{dodge} de sus barras" : null,
                    Value = bars.Into, Share = bars.Need > 0 ? (float)bars.Into / bars.Need : 1,
                });
            }
            return v;
        }
    }
}
