using System;
using System.Linq;
using Bastion.UI.Gear;
using Bastion.UI.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Strategy
{
    /// <summary>
    /// A soldier's kit on a side plate (the runs): the soldiers to choose as tabs, with their health in a run, and the
    /// chosen one's primary, melee weapon, pistol, vest, the belt's two and the pack, on the grids' board. Almacén's right
    /// plate, and the squad's on the map between stages. A soldier is chosen with OnSoldier, as in Soldados.
    /// </summary>
    public sealed class KitPanel
    {
        public readonly VisualElement Root;
        readonly TooltipLayer tips;
        readonly IStrategyHandlers handlers;
        readonly GearBoard board;
        readonly VisualElement chooser;
        readonly Label head;
        readonly Label name;
        readonly Label line;
        readonly VisualElement foot;
        readonly Label note;
        readonly VisualElement pack;
        readonly VisualElement[] holders = new VisualElement[6];
        string chooserKey;
        System.Collections.Generic.List<KitTabView> lastSoldiers;

        /// <summary>A soldier's bust by id (StrategyRoot's: Arte's Portraits); null, the silhouette.</summary>
        public System.Func<string, Texture> PortraitOf;

        /// <summary>The HUD's icons (the silhouette while a bust is drawn).</summary>
        public System.Func<string, Sprite> Icon;

        static readonly string[] Places = { "primary", "melee", "pistol", "vest", "belt0", "belt1" };

        /// <summary>
        /// The squad folded to its busts (the map on paper, cuadro 132): the chosen one's kit only once «Equipo ▸» is pressed,
        /// and back with «Mapa ◂». Folded changes go to `FoldChanged` (the map hides its stage card while the kit is open).
        /// </summary>
        public event System.Action<bool> FoldChanged;
        public bool Folded { get; private set; }
        readonly VisualElement body;
        readonly Button fold;
        string openWords, closeWords;

        /// <summary>The fold's key and its two words (null: never folded, as Almacén's); folded to start with.</summary>
        public void Foldable(string open, string close)
        {
            openWords = open;
            closeWords = close;
            Fold(true);
        }

        public void Fold(bool folded)
        {
            if (openWords == null) return;
            Folded = folded;
            Ui.Show(body, !folded);
            fold.text = (folded ? openWords : closeWords).ToUpperInvariant();
            Ui.Show(fold, true);
            FoldChanged?.Invoke(folded);
        }

        /// <summary>
        /// What is worn as six tiles alike in three rows of two, each under the name of what it holds (cuadro 210, as the
        /// combat's inventory; the expedition's map, cuadro 211): the main weapon and the second; the vest and the hand
        /// weapon; the belt's two. Else the places of the Almacén, each of its own size.
        /// </summary>
        readonly bool tiles;
        readonly Label[] tileNames = new Label[6];
        /// <summary>The tiles' order, and a tile's box in the board's cells.</summary>
        static readonly string[] TileOrder = { "primary", "pistol", "vest", "melee", "belt0", "belt1" };
        const int TileW = 3, TileH = 1;

        /// <summary>
        /// The characteristics (0.14.23, cuadros 222 and 224): in the base, always there, between the name and the board's
        /// key (what is worn and the pack are under the stash, `carry`); on the map, where the plate has no room for both,
        /// in place of what is worn while «Características» is pressed.
        /// </summary>
        readonly VisualElement stats;
        readonly VisualElement worn;
        readonly bool apart;
        bool statsOpen;
        KitView last;

        /// <summary>The segments' colours, as the battle's lines: health, actions, movement, armour.</summary>
        static readonly System.Collections.Generic.Dictionary<string, Color> UnitColours = new System.Collections.Generic.Dictionary<string, Color>
        {
            ["hp"] = new Color32(0x8f, 0xd0, 0x5a, 0xff), ["ap"] = new Color32(0xf2, 0xc2, 0x30, 0xff),
            ["move"] = new Color32(0x6f, 0xb7, 0xe6, 0xff), ["armor"] = new Color32(0xc9, 0xce, 0xd1, 0xff),
        };

        public KitPanel(VisualElement parent, string classes, TooltipLayer tips, IStrategyHandlers handlers, GearBoard board, bool tiles = false, VisualElement carry = null)
        {
            apart = carry != null;
            tiles = tiles || apart;
            this.tiles = tiles;
            this.tips = tips;
            this.handlers = handlers;
            this.board = board;
            Root = Ui.El(classes, parent);
            var top = Ui.El("kit-top", Root);
            head = Ui.Text("", "kit-head strat-head__text font-title", top);
            fold = new Button(() => Fold(!Folded)) { name = "kit-fold" };
            Ui.AddClasses(fold, "kit-fold font-title");
            top.Add(fold);
            Ui.Show(fold, false);
            chooser = Ui.El("stash-chooser", Root);
            // What folds away: the chosen one's name, board, places, pack and note.
            body = Ui.El("kit-body", Root);
            name = Ui.Text("", "stash-name font-title", body);
            line = Ui.Text("", "stash-line muted", body);
            // Soldados' «Tablero de habilidades» between stages under the chosen one's name (U10, Arturo 18/11 cuadro 56:
            // «B»), and its points to spend.
            foot = Ui.El("skill-foot kit-board", body);
            // (They scroll where the plate has no room for them all: a Duo's 669 points, the keys at a finger's size; 30/11.)
            var statsList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            statsList.AddToClassList("kit-stats");
            body.Add(statsList);
            stats = statsList;
            // What is worn and the pack: on this plate, or under the stash (the base's one view).
            worn = carry ?? Ui.El("kit-worn", body);
            var wornLeft = apart ? Ui.El("kit-worn__kit", worn) : worn;
            var wornRight = apart ? Ui.El("kit-worn__pack", worn) : worn;
            if (apart)
            {
                Ui.Text(StrategyText.Stats.Carried.ToUpperInvariant(), "stash-label muted font-title", wornLeft);
                // (In the base the board's key closes the plate, under the characteristics.)
                foot.PlaceInFront(stats);
            }
            if (tiles)
            {
                // (Each row its own element: left to wrap, two tiles could miss their row by a rounded pixel; 0.14.22.)
                var grid = Ui.El("kit-tiles", wornLeft);
                VisualElement tileRow = null;
                for (var i = 0; i < TileOrder.Length; i++)
                {
                    if (i % 2 == 0) tileRow = Ui.El("kit-tilerow", grid);
                    var tile = Ui.El("kit-tile", tileRow);
                    tileNames[i] = Ui.Text("", "kit-tile__name font-title", tile);
                    tileNames[i].pickingMode = PickingMode.Ignore;
                    holders[System.Array.IndexOf(Places, TileOrder[i])] = Ui.El("kit-tile__place", tile);
                    // (Over its tile, with no room of its own: seen only under the pointer. Cuadro 224.)
                    tileNames[i].BringToFront();
                }
            }
            var places = Ui.El("stash-places", wornLeft);
            Ui.Show(places, !tiles);
            // The primary on its own; the melee weapon and the pistol; the vest and the belt's two.
            var row1 = Ui.El("stash-row", places);
            if (!tiles) holders[0] = Ui.El("stash-place", row1);
            var row2 = Ui.El("stash-row", places);
            if (!tiles) holders[1] = Ui.El("stash-place", row2);
            if (!tiles) holders[2] = Ui.El("stash-place", row2);
            var row3 = Ui.El("stash-row", places);
            if (!tiles) holders[3] = Ui.El("stash-place", row3);
            var belt = Ui.El("stash-belt", row3);
            Ui.Text(GearText.Belt, "stash-label muted font-title", belt);
            var beltRow = Ui.El("stash-row stash-row--tight", belt);
            if (!tiles) holders[4] = Ui.El("stash-place stash-place--tight", beltRow);
            if (!tiles) holders[5] = Ui.El("stash-place stash-place--tight", beltRow);
            Ui.Text(GearText.Pack, "stash-label muted font-title", wornRight);
            pack = Ui.El("stash-pack", wornRight);
            note = Ui.Text("", "stash-note muted", body);
        }

        /// <summary>`soldiers` as tabs and `kit`'s places (null: only the tabs); `title` over them, if any.</summary>
        public void Set(System.Collections.Generic.List<KitTabView> soldiers, KitView kit, string title = null)
        {
            head.text = (title ?? "").ToUpperInvariant();
            Ui.Show(head, !string.IsNullOrEmpty(title));
            Chooser(soldiers);
            last = kit;
            Ui.Show(worn, kit != null && (apart || !statsOpen));
            Stats(kit);
            Ui.Show(name, kit != null);
            Ui.Show(line, kit != null && !string.IsNullOrEmpty(kit.Line));
            foreach (var h in holders) Ui.Show(h, false);
            Ui.Show(pack, kit != null);
            if (kit == null)
            {
                Ui.Show(note, false);
                Ui.Show(foot, false);
                return;
            }
            name.text = (kit.Name ?? "").ToUpperInvariant();
            line.text = string.IsNullOrEmpty(kit.Rank) ? kit.Line ?? "" : $"{kit.Rank} · {kit.Line}";
            for (var i = 0; i < Places.Length; i++)
            {
                var s = kit.Slots.FirstOrDefault(p => p.Slot == Places[i]);
                Ui.Show(holders[i], s != null);
                if (s == null) continue;
                if (!tiles)
                {
                    board.SetSlot(holders[i], s);
                    continue;
                }
                // A tile: the place as big as the others, the name of what it holds over it (or the place's, dimmer).
                var at = System.Array.IndexOf(TileOrder, Places[i]);
                tileNames[at].text = s.Gear != null ? (s.Gear.Name ?? "").ToUpperInvariant() : HudText.Pack.TileName(Places[i]);
                tileNames[at].parent.EnableInClassList("kit-tile--empty", s.Gear == null);
                board.SetSlot(holders[i], new GearSlotView { Owner = s.Owner, Slot = s.Slot, Label = "", W = TileW, H = TileH, Gear = s.Gear, Mine = s.Mine });
            }
            if (kit.Pack != null) board.SetGrid(pack, kit.Pack);
            note.text = kit.Note ?? "";
            Ui.Show(note, !string.IsNullOrEmpty(kit.Note));
            foot.Clear();
            Ui.Show(foot, kit.Board != null);
            if (kit.Board != null)
            {
                var id = kit.Soldier;
                var open = new Button(() => handlers.OnBoardFor(id)) { text = kit.Board.ToUpperInvariant() };
                Ui.AddClasses(open, "skill-board font-title");
                open.EnableInClassList("skill-board--pulse", kit.BoardPulse);
                foot.Add(open);
                if (!string.IsNullOrEmpty(kit.BoardPoints)) Ui.Text(kit.BoardPoints, "skill-foot__points font-title", foot);
            }
            // On the map: «Características» in place of what is worn, and back; its points to spend beside it.
            if (!apart && kit.Stats != null && kit.Stats.Count > 0)
            {
                Ui.Show(foot, true);
                foot.AddToClassList("skill-foot--two");
                var row = Ui.El("skill-foot__row", foot);
                var key = new Button(() =>
                {
                    statsOpen = !statsOpen;
                    Set(lastSoldiers, last, head.text);
                }) { text = (statsOpen ? StrategyText.Stats.Hide : StrategyText.Stats.Show).ToUpperInvariant(), name = "kit-stats-key" };
                Ui.AddClasses(key, "skill-board font-title");
                key.EnableInClassList("skill-board--pulse", kit.StatLeft > 0 && !statsOpen);
                row.Add(key);
                if (!statsOpen && !string.IsNullOrEmpty(kit.StatPoints)) Ui.Text(kit.StatPoints, "skill-foot__points font-title", row);
            }
        }

        /// <summary>
        /// The characteristics' rows: those in units as pieces (health, actions, movement, armour), then the head with the
        /// points left, then those in a percent, a row each (N9, cuadro 235: «A», as Dofus's list): Arte's symbol, the name,
        /// what the board's tiles, the gear and the rank add in green (red, what they take), the figure and «+», with what
        /// the rise takes in its corner when it is more than a point. «+» spends them; under the pointer, the figure shows in
        /// green what the rise makes it. The help one line, what it does (Lore's).
        /// </summary>
        void Stats(KitView kit)
        {
            // (Drawn anew with each point spent: where the list was scrolled to, kept.)
            var list = (ScrollView)stats;
            var scrolled = list.scrollOffset;
            stats.Clear();
            if (scrolled.y > 0)
            {
                EventCallback<GeometryChangedEvent> back = null;
                back = _ =>
                {
                    list.scrollOffset = scrolled;
                    list.contentContainer.UnregisterCallback(back);
                };
                list.contentContainer.RegisterCallback(back);
            }
            var on = kit?.Stats != null && kit.Stats.Count > 0 && (apart || statsOpen);
            Ui.Show(stats, on);
            if (!on) return;
            var soldier = kit.Soldier;
            Button Plus(VisualElement row, StatRowView r)
            {
                if (r.Cost <= 0)
                {
                    Ui.El("kstat__noplus", row);
                    return null;
                }
                var id = r.Id;
                var plus = new Button(() => handlers.OnSpendStat(soldier, id)) { text = "+", name = "kstat-plus-" + id };
                Ui.AddClasses(plus, "kstat__plus font-title");
                // Off while there aren't as many points left as the rise takes (Arturo's N16, 5/12).
                plus.SetEnabled(r.Raise);
                row.Add(plus);
                // What the rise takes when it is more than a point, in the corner of «+», as the grids' counts (cuadro 235).
                if (r.Cost > 1) Ui.Text(r.Cost.ToString(), "kstat-row__cost font-title", plus).pickingMode = PickingMode.Ignore;
                return plus;
            }
            foreach (var r in kit.Stats.Where(x => x.Units))
            {
                var row = Ui.El("kstat-unit", stats);
                Ui.Text((r.Name ?? "").ToUpperInvariant(), "kstat-unit__name font-title", row);
                var segs = Ui.El("kstat-unit__segs", row);
                var colour = UnitColours.TryGetValue(r.Id, out var c) ? c : Color.white;
                for (var i = 0; i < Mathf.Clamp(r.Value, 0, 24); i++) Ui.El("kstat-unit__seg", segs).style.backgroundColor = colour;
                Ui.Text(r.Value.ToString(), "kstat-unit__value font-title", row);
                Plus(row, r);
                tips.Attach(row, r.Tip);
            }
            var head = Ui.El("kstat-head", stats);
            Ui.Text(StrategyText.Stats.Head.ToUpperInvariant(), "kstat-head__name font-title", head);
            if (!string.IsNullOrEmpty(kit.StatPoints)) Ui.Text(kit.StatPoints, "kstat-head__points font-title", head);
            foreach (var r in kit.Stats.Where(x => !x.Units))
            {
                var box = Ui.El("kstat-row", stats);
                var line = Ui.El("kstat-row__line", box);
                var icon = Ui.El("kstat-row__icon", line);
                if (StatIcon(r.Id) is Texture2D t) icon.style.backgroundImage = new StyleBackground(t);
                Ui.Text(r.Name ?? "", "kstat-row__name", line);
                // (In green what tiles, gear and rank add; in red what they take: N13, Producto 5/12.)
                if (r.Extra != 0) Ui.Text((r.Extra > 0 ? "+" : "−") + System.Math.Abs(r.Extra), r.Extra > 0 ? "kstat-row__extra" : "kstat-row__extra kstat-row__extra--less", line);
                var figure = Ui.Text(Figure(r, r.Value), "kstat-row__figure font-title", line);
                var plus = Plus(line, r);
                // What the rise makes it, in green in the figure's place while «+» is under the pointer.
                if (plus != null && r.Next is int next)
                {
                    void Show(bool on)
                    {
                        figure.text = Figure(r, on ? next : r.Value);
                        figure.EnableInClassList("kstat-row__figure--next", on);
                    }
                    plus.RegisterCallback<PointerEnterEvent>(_ => Show(true));
                    plus.RegisterCallback<PointerLeaveEvent>(_ => Show(false));
                    if (hovered == r.Id) Show(true);
                }
                tips.Attach(box, r.Tip?.Split('\n')[0]);
            }
        }

        /// <summary>(A lab's BASTION_CARACT_PASA=<id>: that row's «+» as if hovered, for the photo.)</summary>
        static readonly string hovered = Application.isEditor ? Environment.GetEnvironmentVariable("BASTION_CARACT_PASA") : null;

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> statIcons = new System.Collections.Generic.Dictionary<string, Texture2D>();

        /// <summary>A characteristic's symbol by its id (Arte's, from Synty's Military Combat HUD: cuadro 235); null, none.</summary>
        static Texture2D StatIcon(string id)
        {
            if (!statIcons.TryGetValue(id, out var t)) statIcons[id] = t = Resources.Load<Texture2D>("Strategy/caract/" + id);
            return t;
        }

        /// <summary>A figure as it reads: «55 %», and the will bare («40»).</summary>
        static string Figure(StatRowView r, int n) => r.Id == "will" ? n.ToString() : n + " %";

        /// <summary>A bust came (StrategyRoot.Repaint): the tabs drawn again with it, the grids left as they are.</summary>
        public void Repaint()
        {
            if (lastSoldiers != null) Chooser(lastSoldiers);
        }

        /// <summary>
        /// The soldiers as tabs (anew only if they changed, or a bust came): a click chooses one. Each its bust on its
        /// studio's light as Soldados' (Arturo, 18/11 T5: «su icono igual que en soldados», not the name alone), its name
        /// under it, and in a run its health under that, every bar as wide as the next (T10: as wide as each name, a long
        /// name looked like more health).
        /// </summary>
        void Chooser(System.Collections.Generic.List<KitTabView> soldiers)
        {
            lastSoldiers = soldiers;
            var key = Ui.Key(soldiers) + "|" + StrategyRoot.PictureStamp;
            if (key == chooserKey) return;
            chooserKey = key;
            chooser.Clear();
            foreach (var s in soldiers)
            {
                var id = s.Id;
                var b = new Button(() => handlers.OnSoldier(id));
                Ui.AddClasses(b, "stash-tab font-title");
                // A thing let go over another's bust goes onto them (M12, Arturo 23/11: between stages too).
                board.SetSoldier(b, id, s.Mine);
                b.EnableInClassList("stash-tab--on", s.On);
                b.EnableInClassList("stash-tab--theirs", !s.Mine);
                b.EnableInClassList("stash-tab--hp", s.HpMax > 0);
                var face = Ui.El("stash-tab__face", b);
                face.pickingMode = PickingMode.Ignore;
                SoldiersScreen.Studio(face, s.Theirs);
                Bastion.Client.Portraits.Light(id, s.Theirs ? SoldiersScreen.TheirLight : SoldiersScreen.MineLight);
                var bust = Ui.El("stash-tab__bust", face);
                bust.pickingMode = PickingMode.Ignore;
                var portrait = PortraitOf?.Invoke(id);
                if (portrait is RenderTexture rt) bust.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(rt));
                else if (portrait is Texture2D t2) bust.style.backgroundImage = new StyleBackground(t2);
                else if (Icon?.Invoke("tab:barracks") is Sprite silhouette)
                {
                    var shape = Ui.El("stash-tab__silhouette", bust);
                    shape.style.backgroundImage = new StyleBackground(silhouette);
                }
                // A cell to learn now (U10): Soldados' «▲» on the bust, a mark only (the board is the key under the name).
                if (s.Points)
                {
                    var mark = Ui.Text("▲", "soldier-tile__points font-title", face);
                    tips.Attach(mark, s.PointsTip);
                }
                Ui.Text(s.Name, "stash-tab__label", b).pickingMode = PickingMode.Ignore;
                if (s.HpMax > 0)
                {
                    var bar = Ui.El("stash-tab__hp", b);
                    var fill = Ui.El("stash-tab__fill", bar);
                    fill.style.width = Length.Percent(100f * Mathf.Clamp01(s.Hp / (float)s.HpMax));
                    fill.EnableInClassList("stash-tab__fill--low", s.Hp * 3 <= s.HpMax);
                }
                tips.Attach(b, s.Tip);
                chooser.Add(b);
            }
        }
    }
}
