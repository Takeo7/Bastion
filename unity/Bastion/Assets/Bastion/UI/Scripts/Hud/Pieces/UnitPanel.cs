using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Hud
{
    /// <summary>
    /// The picked soldier's sheet, one row over the squad's cards (UI-COMBATE UI-02; hud.ts setSelected; docs/UNITY-UI.md
    /// §2.2; Ana, 7/11 #13: one row, a thin line between its groups): veterancy, its best line's hexagon, name, rank or
    /// whose; its weapon with its wear and improvements; its rounds (the spare magazines red at none); its figures as
    /// icons with numbers (words in the tooltips), health and actions only when it has no card (its card shows them); at
    /// its end the backpack's mark, what the squad carries in its help, which opens the pockets over it (Backpack; #13:
    /// only then). A soldier's head opens its sheet (H). Null hides it.
    /// </summary>
    public sealed class UnitPanel
    {
        /// <summary>Whether the soldier's sheet is in Unity yet (Lore, 24/10: the panel mustn't promise a key that does nothing).</summary>
        const bool SheetExists = true;

        readonly VisualElement host;
        readonly VisualElement packHost;
        readonly IHudHandlers handlers;
        readonly TooltipLayer tips;
        readonly System.Func<string, Sprite> icon;
        readonly Backpack backpack;
        string key;
        string shownId;

        /// <summary>
        /// With the mouse the sheet is inside the picked soldier's card (Arturo, cuadro 179: no loose line over the busts;
        /// SquadList puts it there): its gun's picture and name, its health and actions as bars, its rounds, its cover and
        /// «MOCHILA». Its whole name, its rank and its aims are the card's help, and a click on the sheet in the card (not
        /// on the bust: Arturo, cuadro 180) opens the soldier's whole sheet. With the finger, the line as it was.
        /// </summary>
        public static bool InCard => !Bastion.Client.GameInput.Touch;

        /// <summary>For the picked soldier's card (SquadList): what its help says more.</summary>
        public string Help { get; private set; }
        /// <summary>Whether a click on the sheet in the card opens the soldier's whole sheet.</summary>
        public bool Opens { get; private set; }
        bool listens;

        /// <param name="packHost">Where the backpack's slots go: over the sheet's end.</param>
        public UnitPanel(VisualElement host, VisualElement packHost, IHudHandlers handlers, TooltipLayer tips, System.Func<string, Sprite> icon = null)
        {
            this.host = host;
            this.packHost = packHost;
            this.handlers = handlers;
            this.tips = tips;
            this.icon = icon;
            backpack = new Backpack(handlers, tips, icon);
        }

        /// <summary>The backpack's menu: open, and the swap opened for a thing on the floor (the notice's «Cambiar»).</summary>
        public bool PackMenuOpen => backpack.MenuOpen;
        /// <summary>The runs' pack's grids (HudRoot's), for the backpack.</summary>
        public Bastion.UI.Gear.GearBoard Gear { set => backpack.Gear = value; }
        /// <summary>The pockets shown or hidden, as the backpack's mark's click does (the labs: PackSteps «pack»).</summary>
        public void TogglePockets() => backpack.Pockets = !backpack.Pockets;
        public void OpenPockets() => backpack.Pockets = true;
        public void OpenSwap(string unit, string id) => backpack.OpenSwap(unit, id);
        public bool ClosePackMenu() => backpack.Close();
        public void PressedAt(VisualElement target) => backpack.PressedAt(target);

        public void Set(UnitPanelView view)
        {
            var k = Ui.Key(view);
            if (k == key) return;
            key = k;
            host.Clear();
            // With the mouse there is no sheet at the foot since the 0.14.19 (Arturo's note 6, 28/11): what it said is the
            // picked one's card's help (Help), its gun in the inventory's «ARMA PRINCIPAL», its pack always open beside it.
            Ui.Show(host, view != null && !InCard);
            Help = null;
            Opens = false;
            if (view == null)
            {
                backpack.Set(packHost, null, null);
                return;
            }
            shownId = view.Id;
            Ui.CloneInto("UnitPanel", host);
            var tree = host;

            var head = tree.Q("head");
            // The soldier's sheet (H, a click on the name) only once it exists in Unity: till then nothing says it opens.
            var opens = view.Soldier && SheetExists;
            head.EnableInClassList("unit-head--opens", opens);
            tips.Attach(head, opens ? view.RankName + HudText.Squad.SheetTip : view.RankName);
            // (In the card the whole sheet opens it, below: not twice.)
            if (opens) head.RegisterCallback<ClickEvent>(_ =>
            {
                if (!host.ClassListContains("unit-panel--in-card")) handlers.OnSheet(shownId);
            });
            var rank = tree.Q("rank");
            for (var i = 0; i < view.Rank; i++) Ui.El("rank__chevron", rank);
            Ui.Show(rank, view.Rank > 0 && !InCard);
            Opens = opens;
            Help = string.Join("\n", new[]
            {
                string.IsNullOrEmpty(view.RankName) ? view.Name : $"{view.Name} · {view.RankName}",
                InCard && !string.IsNullOrEmpty(view.Weapon) ? HudText.Squad.Weapon(view.Weapon) : null,
                view.Stats.Find(s => s.Kind == "aim")?.Tip,
                view.Stats.Find(s => s.Kind == "melee")?.Tip,
            }.Where(x => !string.IsNullOrEmpty(x)));
            // In the card, a click anywhere on the sheet (the gun, the bars) opens the whole one; «MOCHILA» is its own key.
            host.EnableInClassList("unit-panel--opens", InCard && opens);
            if (InCard && !listens)
            {
                listens = true;
                host.RegisterCallback<ClickEvent>(e =>
                {
                    if (!Opens || !host.ClassListContains("unit-panel--in-card")) return;
                    for (var x = e.target as VisualElement; x != null && x != host; x = x.parent)
                        if (x.name == "pack-mark") return;
                    handlers.OnSheet(shownId);
                });
            }
            if (InCard && opens) tips.Attach(host, HudText.Squad.SheetTip.TrimStart(' ', '·'));
            if (view.Skills.Length > 0)
            {
                var hex = new SkillHex();
                hex.Set(view.Skills, tips);
                tree.Q("name-row").Insert(0, hex);
            }
            tree.Q<Label>("name").text = view.Name;

            // The partner's soldier says whose, in the partner's colour, where the veterancy goes.
            var whose = tree.Q<Label>("whose");
            var cls = tree.Q<Label>("class");
            var theirs = !string.IsNullOrEmpty(view.Whose);
            Ui.Show(whose, theirs);
            // With the mouse the veterancy's word goes (cuadro 177: less to read): it is the name's help, and its chevrons.
            Ui.Show(cls, !theirs && Bastion.Client.GameInput.Touch);
            if (theirs)
            {
                whose.text = HudText.Squad.Whose(view.Whose);
                whose.style.color = Ui.Hex(view.WhoseColor, Color.white);
            }
            else cls.text = view.RankName;
            // Its states in full after its name, when the busts show them as icons (SquadList.StateIcons).
            var stateRow = tree.Q("head");
            stateRow.Query(className: "unit-state").ForEach(e => e.RemoveFromHierarchy());
            foreach (var t in view.States)
                tips.Attach(Ui.Text(t.Text, "tag unit-state tag--" + t.Kind, stateRow), t.Tip);
            // Its cover's shield in its colour, after its name (Arturo, 7/11: here, not by its health).
            if (view.Cover >= 0)
            {
                var shield = new CoverShield(icon?.Invoke("stat:armor")) { Level = view.Cover };
                head.Add(shield);
                var title = view.CoverTitle;
                var words = view.CoverTip;
                tips.Attach(shield, () =>
                {
                    var tip = new VisualElement();
                    var name = Ui.Text(title, "font-title", tip);
                    name.style.color = Color.white;
                    name.style.fontSize = 12;
                    name.style.letterSpacing = 1;
                    var line = Ui.Text(words, "", tip);
                    line.style.whiteSpace = WhiteSpace.Normal;
                    line.style.maxWidth = 300;
                    return tip;
                });
            }

            var stats = tree.Q("stats");
            // A thin line before the figures that aren't rounds (Ana, 7/11 #13: rounds, then the rest).
            var rounds = true;
            foreach (var s in view.Stats)
            {
                var e = Stat(s);
                var round = s.Kind == "ammo" || s.Kind == "sidearm" || s.Kind == "hp" || s.Kind == "ap" || s.Kind == "moves";
                if (rounds && !round && stats.childCount > 0) e.AddToClassList("stat--group");
                rounds &= round;
                stats.Add(e);
            }
            var weaponIcon = tree.Q(className: "stat-icon--weapon");
            // The one in the hand's own (U29, Producto 21/11: the crossbow's by «Ballesta», not a gun's).
            var weaponSprite = icon?.Invoke(view.WeaponIcon ?? "stat:weapon") ?? icon?.Invoke("stat:weapon");
            if (weaponSprite != null) weaponIcon.style.backgroundImage = new StyleBackground(weaponSprite);
            // «Sin cuchillo» beside the knife's picture said two things (Lore, 24/11): dimmed, as what it strikes like.
            weaponIcon.style.opacity = view.WeaponBare ? 0.3f : 1f;
            tree.Q<Label>("weapon-name").text = view.Weapon;
            tips.Attach(tree.Q("weapon"), view.WeaponTip);
            // Its state and improvements (docs/FASE9.md §5): «GASTADA», «ROTA», «+2», each with its line.
            var marks = tree.Q("weapon-marks");
            foreach (var m in view.WeaponMarks)
                tips.Attach(Ui.Text(m.Text, "weapon-mark weapon-mark--" + m.Kind, marks), m.Tip);
            Ui.Show(marks, view.WeaponMarks.Count > 0);
            // The rounds left in its guns, for their tiles of the inventory (Arturo, 29/11: «con un símbolo de bala y un
            // número»): the main gun's clip and the pistol's beside it, as the sheet counted them.
            var main = view.Stats.Find(s => s.Kind == "ammo");
            var side = view.Stats.Find(s => s.Kind == "sidearm");
            backpack.Rounds = main != null && main.Total > 0 ? main.Filled : -1;
            backpack.RoundsTip = main?.Tip;
            backpack.SideRounds = side != null ? side.Filled : -1;
            backpack.SideRoundsTip = side?.Tip;
            backpack.Set(packHost, view.Id, view.Pack);
            // The backpack's mark at the line's end, its slots over it: in its help, what it carries and what the squad does.
            var packMark = tree.Q("pack-mark");
            Ui.Show(packMark, view.Pack != null);
            if (view.Pack != null)
            {
                // Synty's backpack, as on the bar's key to search; a click opens the pockets over it, again shuts them (Ana,
                // 7/11 #13).
                Ui.Icon(icon, "search", "unit-pack-mark__icon", packMark);
                // A key with its word, not a loose picture (Arturo, 18/11 T11: «no parece un botón»).
                Ui.Text(HudText.Pack.PackHead, "unit-pack-mark__label font-title", packMark).pickingMode = PickingMode.Ignore;
                tips.Attach(packMark, backpack.Haul);
                packMark.EnableInClassList("unit-pack-mark--open", backpack.Pockets);
                packMark.RegisterCallback<ClickEvent>(_ =>
                {
                    backpack.Pockets = !backpack.Pockets;
                    packMark.EnableInClassList("unit-pack-mark--open", backpack.Pockets);
                });
            }
            if (InCard) Arrange(tree, view);
        }

        /// <summary>
        /// The pieces as the card has them (InCard), top to bottom: the gun, its picture big; the health and the actions, a
        /// bar each with its icon; the rounds with the cover's shield and the states; «MOCHILA».
        /// </summary>
        void Arrange(VisualElement tree, UnitPanelView view)
        {
            var weapon = tree.Q("weapon");
            var stats = tree.Q("stats");
            var picture = view.WeaponPicture != null ? icon?.Invoke(view.WeaponPicture) : null;
            if (picture != null && tree.Q(className: "stat-icon--weapon") is VisualElement small)
            {
                small.AddToClassList("unit-gun");
                small.style.backgroundImage = new StyleBackground(picture);
            }
            // (One with no card of its own has them among its figures already: the partner's, a turret.)
            var bars = Ui.El("unit-bars");
            if (!view.Stats.Exists(s => s.Kind == "hp"))
            {
                if (view.MaxHp > 0) bars.Add(Stat(new StatView { Kind = "hp", Tip = $"Salud {view.Hp}/{view.MaxHp}", Filled = view.Hp, Total = view.MaxHp }));
                if (view.ApMax > 0) bars.Add(Stat(new StatView { Kind = "ap", Tip = $"Acciones {view.Ap}/{view.ApMax}", Filled = view.Ap, Total = view.ApMax }));
            }
            tree.Insert(tree.IndexOf(weapon) + 1, bars);
            var has = Ui.El("unit-has");
            tree.Insert(tree.IndexOf(stats), has);
            has.Add(stats);
            has.Add(tree.Q("head"));
        }

        VisualElement Stat(StatView s)
        {
            var e = Ui.El("stat stat--" + s.Kind);
            var pic = Ui.Icon(icon, "stat:" + s.Kind, "stat-icon stat-icon--" + s.Kind, e);
            // Our own drawing where Synty has no icon (the molotovs: Arturo, 01/11 #10).
            if (icon?.Invoke("stat:" + s.Kind) == null && LineIcon.Has(s.Kind)) pic.Add(new LineIcon(s.Kind));
            if (s.Total > 0)
            {
                var pips = Ui.El("pips pips--" + (s.Kind == "ap" || s.Kind == "moves" ? s.Kind : s.Kind == "ammo" || s.Kind == "sidearm" ? "ammo" : "hp"), e);
                Ui.Pips(pips, s.Filled, s.Total);
            }
            if (!string.IsNullOrEmpty(s.Word)) Ui.Text(s.Word, s.Spare ? "stat__word stat__word--spare" : "stat__word", e);
            if (!string.IsNullOrEmpty(s.Value)) Ui.Text(s.Value, s.ValueBad ? "stat__value stat__value--bad" : "stat__value", e);
            tips.Attach(e, s.Tip);
            return e;
        }
    }
}
