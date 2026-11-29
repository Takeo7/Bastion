using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Hud
{
    /// <summary>
    /// The backpack over the end of the soldier's sheet (hud.ts backpack, packMenuEl; docs/FASE2.md, FASE8.md §C; where
    /// UI-COMBATE v1.0 has it, its rules as they were): one slot per thing carried, § for suministros, the thing's icon
    /// otherwise; over them what lies on its tile, a fallen soldier's rucksack with one order that takes what fits. What
    /// the whole squad carries is the help of the backpack's mark on the sheet (Haul). One of the player's own takes clicks:
    /// a slot opens its menu over it (Soltar, Usar, Curar a, Dar a, Equipar, Ponerse, Al cinturón), a thing on the floor
    /// is picked up, or, with the backpack full, asks which slot to leave for it. The menu closes with ✕, its slot again,
    /// an order, Esc (Close) or a press anywhere else.
    /// </summary>
    public sealed class Backpack
    {
        readonly IHudHandlers handlers;
        readonly TooltipLayer tips;
        readonly Func<string, Sprite> icon;
        VisualElement host;
        string unit;
        PackView pack;
        /// <summary>The menu open: a slot's (its index), or the swap for a thing on the floor (its id); neither, -1 and null.</summary>
        int menuSlot = -1;
        string menuSwap;
        VisualElement menu;

        public Backpack(IHudHandlers handlers, TooltipLayer tips, Func<string, Sprite> icon)
        {
            this.handlers = handlers;
            this.tips = tips;
            this.icon = icon;
        }

        /// <summary>The runs' pack's grids (HudRoot's GearBoard, 40 points a cell).</summary>
        public Bastion.UI.Gear.GearBoard Gear;

        /// <summary>
        /// The rounds left in the gun in hand and in the pistol carried beside it (UnitPanel, from the sheet's figures); -1,
        /// none to show. On their tiles, a bullet and the number (0.14.22).
        /// </summary>
        public int Rounds = -1, SideRounds = -1;
        public string RoundsTip, SideRoundsTip;

        /// <summary>Whether its menu is open.</summary>
        public bool MenuOpen => menu != null;

        static bool pockets = Always;

        /// <summary>With the mouse the inventory is always there, bottom left (Arturo's note 7, 28/11): no key opens it.</summary>
        public static bool Always => !Bastion.Client.GameInput.Touch;

        /// <summary>
        /// The pockets' slots shown (Ana, 7/11 #13: only once the backpack's mark is pressed, and bigger); kept from soldier
        /// to soldier and mission to mission. What lies on the floor shows either way.
        /// </summary>
        public bool Pockets
        {
            get => pockets;
            set
            {
                if (Always) value = true;
                if (pockets == value) return;
                pockets = value;
                if (!pockets) Shut();
                Draw();
            }
        }

        /// <summary>`pack` of `unit` drawn into `into` (the panel's own holder, made anew with the panel); null, nothing.</summary>
        public void Set(VisualElement into, string unit, PackView pack)
        {
            // A menu open on another soldier closes when this one is shown.
            if (this.unit != unit) Shut();
            host = into;
            this.unit = unit;
            this.pack = pack;
            Draw();
        }

        /// <summary>The swap for `id` on the floor opened (the notice's «Cambiar»): what to leave to take it.</summary>
        public void OpenSwap(string unit, string id)
        {
            if (unit != this.unit) return;
            menuSlot = -1;
            menuSwap = id;
            // What to leave for it is chosen among the pockets: they open.
            pockets = true;
            Draw();
        }

        /// <summary>Closes the menu (Esc); whether one was open.</summary>
        public bool Close()
        {
            if (menu == null) return false;
            Shut();
            Draw();
            return true;
        }

        /// <summary>A press on the HUD (its root's) or the map (null): outside the backpack, its menu closes.</summary>
        public void PressedAt(VisualElement target)
        {
            if (menu == null || host == null) return;
            for (var e = target; e != null; e = e.parent)
                if (e == host) return;
            Close();
        }

        void Shut()
        {
            menuSlot = -1;
            menuSwap = null;
        }

        void Draw()
        {
            if (host == null) return;
            host.Clear();
            menu = null;
            Ui.Show(host, pack != null);
            if (pack == null) return;
            tips.Attach(host, pack.Tip);
            if (pack.Run != null && Gear != null)
            {
                DrawRun(pack.Run);
                return;
            }
            var full = pack.Slots.Count >= pack.Size;

            // What lies on its tile: a click picks it up, or, with the backpack full, asks what to leave for it.
            if (pack.Live && pack.Floor.Count > 0)
            {
                var floor = Ui.El("pack-floor", host);
                Ui.Text(HudText.Pack.Floor, "pack-floor__title", floor);
                // A fallen soldier's rucksack (#49): its name, and one order that takes what fits.
                foreach (var f in pack.Fallen)
                {
                    var row = Ui.El("pack-fallen", floor);
                    Ui.Text(f.Mark, "pack-fallen__mark font-title", row);
                    var ids = f.Ids;
                    var take = new Button(() =>
                    {
                        Shut();
                        Draw();
                        handlers.OnTakeAll(ids);
                    }) { text = f.Action };
                    take.AddToClassList("pack-fallen__take");
                    take.SetEnabled(!f.Off);
                    tips.Attach(take, f.Tip);
                    row.Add(take);
                }
                foreach (var f in pack.Floor)
                {
                    var thing = f;
                    var swapping = menuSwap == thing.Id;
                    var item = new Button(() =>
                    {
                        if (!full)
                        {
                            Shut();
                            Draw();
                            handlers.OnItem(new PackOrder { Action = "take", Id = thing.Id });
                            return;
                        }
                        menuSlot = -1;
                        menuSwap = swapping ? null : thing.Id;
                        Draw();
                    });
                    item.AddToClassList("pack-floor-item");
                    item.AddToClassList("pack-floor-item--" + thing.Kind);
                    item.EnableInClassList("pack-floor-item--open", swapping);
                    Ui.Text(thing.Label, "pack-floor-item__label", item);
                    Ui.Text(full ? HudText.Pack.Swap : HudText.Pack.Take, "pack-floor-item__act", item);
                    // The partner holds the command: it can't be picked up yet, and says why.
                    item.SetEnabled(string.IsNullOrEmpty(pack.Locked));
                    tips.Attach(item, string.IsNullOrEmpty(pack.Locked) ? HudText.Pack.FloorTip(thing.Label, full) : pack.Locked);
                    floor.Add(item);
                }
            }

            if (pockets)
            {
                var slots = Ui.El("pack-slots", host);
                for (var i = 0; i < pack.Size; i++) slots.Add(Slot(i));
            }

            menu = Menu();
            if (menu != null) host.Add(menu);
        }

        /// <summary>
        /// A run's pack (H3): what lies at its feet always (dragged to the pack, picked up); with the pockets open, the pack's
        /// grid, the kit's places (a thing let go on one is put on: «equip») and the partners beside (given). The orders and
        /// why not are the controller's (RunPack.Refusal); a click on a thing opens its others (use, drop, give).
        /// </summary>
        void DrawRun(RunPackView run)
        {
            if (run.Floor != null && run.Floor.Items.Count > 0)
            {
                var floor = Ui.El("runpack-section runpack-floor", host);
                Ui.Text(HudText.Pack.Floor, "runpack-label font-title", floor);
                Gear.SetGrid(Ui.El("runpack-grid", floor), run.Floor);
            }
            if (!pockets) return;
            if (Always)
            {
                // One plate (the maqueta of 28/11), the pack under what is worn, not to its right (Arturo, cuadro 209 of
                // 29/11: «la mochila ocupa mucho espacio hacia la derecha»): Equipo on top; under it Mochila, and beside it
                // Dar a and the survivor's trade when there is either.
                var plate = Ui.El("runpack-section runpack-bar", host);
                // What is worn, six tiles alike in three rows of two (cuadro 210, Arturo's own order): the main weapon and
                // the second one; the vest and the hand weapon; the belt's two. Over each, the name of what it holds, or of
                // the place while empty, with the shape of what goes there.
                // (Each row its own element, two tiles in it: left to wrap, at a window of 2000 × 1125 the two didn't fit their
                // row by a rounded pixel and all six stood in one column; Arturo's capture of 29/11.)
                var equip = Ui.El("runpack-tiles", plate);
                VisualElement tileRow = null;
                foreach (var slot in TileOrder)
                {
                    var s = run.Kit.Find(k => k.Slot == slot);
                    if (s == null) continue;
                    if (tileRow == null || tileRow.childCount >= 2) tileRow = Ui.El("runpack-tilerow", equip);
                    var tile = Ui.El("runpack-tile", tileRow);
                    tile.EnableInClassList("runpack-tile--empty", s.Gear == null);
                    var name = Ui.Text(s.Gear != null ? (s.Gear.Name ?? "").ToUpperInvariant() : HudText.Pack.TileName(slot), "runpack-tile__name font-title", tile);
                    name.pickingMode = PickingMode.Ignore;
                    var place = Ui.El("runpack-tile__place runpack-place--" + s.Slot, tile);
                    Gear.SetSlot(place, s);
                    // (The name over its tile, with no room of its own: seen only under the pointer. Cuadro 224.)
                    name.BringToFront();
                    // The rounds left, in the gun's own tile: a bullet and the number, red at none. The gun in hand is the
                    // main one, or the pistol with no main gun; the pistol beside a main gun has its own.
                    if (s.Gear != null && (slot == "primary" || slot == "pistol"))
                    {
                        var alone = slot == "pistol" && run.Kit.Find(k => k.Slot == "primary")?.Gear == null;
                        var left = slot == "primary" || alone ? Rounds : SideRounds;
                        if (left >= 0)
                        {
                            var rounds = Ui.El(left == 0 ? "runpack-tile__rounds runpack-tile__rounds--none" : "runpack-tile__rounds", place);
                            Ui.Icon(icon, "stat:ammo", "runpack-tile__bullet", rounds);
                            Ui.Text(left.ToString(), "runpack-tile__count font-title", rounds);
                            rounds.Query<VisualElement>().ForEach(x => x.pickingMode = PickingMode.Ignore);
                            rounds.pickingMode = PickingMode.Ignore;
                            tips.Attach(tile, slot == "primary" || alone ? RoundsTip : SideRoundsTip);
                        }
                    }
                    if (s.Gear == null && Bastion.Client.GearPictures.Of(GhostOf(slot).kind, GhostOf(slot).type) is Texture shape)
                    {
                        var ghost = Ui.El("runpack-tile__ghost", place);
                        ghost.pickingMode = PickingMode.Ignore;
                        ghost.style.backgroundImage = shape is Texture2D flat ? new StyleBackground(flat) : new StyleBackground(Background.FromRenderTexture(shape as RenderTexture));
                    }
                }
                var bar = Ui.El("runpack-row", plate);
                if (run.Pack != null)
                {
                    var sack = Ui.El("runpack-group", bar);
                    Ui.Text(HudText.Pack.PackHead, "runpack-label font-title", sack);
                    Gear.SetGrid(Ui.El("runpack-grid", sack), run.Pack);
                }
                if (run.Give.Count > 0)
                {
                    var to = Ui.El("runpack-group", bar);
                    Ui.Text(HudText.Pack.GiveHead, "runpack-label font-title", to);
                    var give = Ui.El("runpack-give", to);
                    foreach (var s in run.Give) Gear.SetSlot(Ui.El("runpack-place", give), s);
                }
                TradeGroup(run, Ui.El("runpack-group", bar));
                return;
            }
            var body = Ui.El("runpack-section", host);
            Ui.Text(HudText.Pack.KitHead, "runpack-label font-title", body);
            var kit = Ui.El("runpack-kit", body);
            foreach (var s in run.Kit) Gear.SetSlot(Ui.El("runpack-place runpack-place--" + s.Slot, kit), s);
            Ui.Text(HudText.Pack.PackHead, "runpack-label font-title", body);
            if (run.Pack != null) Gear.SetGrid(Ui.El("runpack-grid", body), run.Pack);
            if (run.Give.Count > 0)
            {
                Ui.Text(HudText.Pack.GiveHead, "runpack-label font-title", body);
                var give = Ui.El("runpack-give", body);
                foreach (var s in run.Give) Gear.SetSlot(Ui.El("runpack-place", give), s);
            }
            // (No «Cómo mover» nor its help since the 0.14.19: Arturo's note 8, 28/11.)
            TradeGroup(run, body);
        }

        /// <summary>The tiles' order, by rows of two (cuadro 210).</summary>
        static readonly string[] TileOrder = { "primary", "pistol", "vest", "melee", "belt0", "belt1" };

        /// <summary>The shape an empty tile shows: a thing that goes there.</summary>
        static (string kind, string type) GhostOf(string slot)
        {
            switch (slot)
            {
                case "primary": return ("weapon", "assaultRifle");
                case "pistol": return ("weapon", "pistol");
                case "vest": return ("vest", "vest");
                case "melee": return ("weapon", "knife");
                default: return ("item", "firstAid");
            }
        }

        /// <summary>
        /// The survivor with no seat's trade (note 2, 28/11), after «Dar a»: under their name, the place a thing of the pack
        /// is let go on for supplies (what they give for it, in the thing's own orders), and the key that sends them off.
        /// </summary>
        void TradeGroup(RunPackView run, VisualElement into)
        {
            if (run.Trade == null)
            {
                if (into.childCount == 0) into.RemoveFromHierarchy();
                return;
            }
            Ui.Text(HudText.Pack.TradeHead(run.TradeName), "runpack-label font-title", into);
            var place = Ui.El("runpack-place runpack-place--trade", into);
            Gear.SetSlot(place, run.Trade);
            tips.Attach(place, HudText.Pack.TradeTip);
            var to = run.TradeTo;
            var off = new Button(() => handlers.OnItem(new PackOrder { Action = "farewell", To = to })) { text = HudText.Pack.Farewell };
            off.AddToClassList("runpack-farewell");
            off.SetEnabled(string.IsNullOrEmpty(pack.Locked));
            tips.Attach(off, HudText.Pack.FarewellTip(run.TradeName));
            into.Add(off);
        }

        /// <summary>
        /// The help of the backpack's mark on the sheet: how full it is, and what the whole squad carries («ESCUADRA 12§
        /// 3▣ ×2») with what that means.
        /// </summary>
        public VisualElement Haul()
        {
            var card = Ui.El("pack-haul");
            if (pack == null) return card;
            Ui.Text(pack.Tip, "pack-haul__line", card);
            var squad = Ui.El("pack-squad", card);
            Ui.Text(HudText.Pack.Squad, "pack-squad__title", squad);
            if (pack.Totals.Count == 0) Ui.Text(HudText.Pack.Nothing, "pack-squad__none", squad);
            else
            {
                var totals = Ui.El("pack-totals", squad);
                foreach (var t in pack.Totals)
                {
                    var e = Ui.El("pack-total pack-total--" + t.Kind, totals);
                    if (!t.IconAfter && !string.IsNullOrEmpty(t.Icon)) Ui.Icon(icon, t.Icon, "pack-total__icon", e);
                    Ui.Text(t.Text, "pack-total__n font-title", e);
                    if (t.IconAfter && !string.IsNullOrEmpty(t.Icon)) Ui.Icon(icon, t.Icon, "pack-total__icon pack-total__icon--after", e);
                }
            }
            if (!string.IsNullOrEmpty(pack.SquadTip)) Ui.Text(pack.SquadTip, "pack-haul__line pack-haul__line--muted", card);
            Ui.Text(HudText.Pack.Pockets, "pack-haul__line pack-haul__line--muted", card);
            return card;
        }

        /// <summary>Slot `i`: its thing (a button on one's own, opening its menu), or a free one.</summary>
        VisualElement Slot(int i)
        {
            var s = i < pack.Slots.Count ? pack.Slots[i] : null;
            var look = Ui.El("pack-slot");
            if (s == null)
            {
                look.AddToClassList("pack-slot--empty");
                tips.Attach(look, HudText.Pack.Free);
                return look;
            }
            look.AddToClassList("pack-slot--" + s.Kind);
            look.pickingMode = PickingMode.Ignore;
            // The number and a drawn icon: rations and parts the number first; supplies only theirs («12§»).
            var after = s.Kind == "food" || s.Kind == "parts";
            if (!after && !string.IsNullOrEmpty(s.Icon)) Ui.Icon(icon, s.Icon, "pack-slot__icon pack-slot__icon--" + s.Kind, look);
            if (!string.IsNullOrEmpty(s.Text)) Ui.Text(s.Text, "pack-slot__n font-title", look).pickingMode = PickingMode.Ignore;
            if (after && !string.IsNullOrEmpty(s.Icon)) Ui.Icon(icon, s.Icon, "pack-slot__icon pack-slot__icon--small", look);
            foreach (var child in look.Children()) child.pickingMode = PickingMode.Ignore;
            if (!pack.Live)
            {
                look.pickingMode = PickingMode.Position;
                tips.Attach(look, s.Tip);
                return look;
            }
            // Its own soldier's: a click opens what can be done with it.
            var open = menuSlot == i;
            var button = new Button(() =>
            {
                menuSwap = null;
                menuSlot = open ? -1 : i;
                Draw();
            });
            button.AddToClassList("pack-slot-btn");
            button.EnableInClassList("pack-slot-btn--open", open);
            button.Add(look);
            var verbs = string.Join(", ", s.Acts.Select(a => a.Label.Split(' ')[0].ToLowerInvariant()).Distinct());
            tips.Attach(button, $"{s.Tip}{(verbs.Length > 0 ? $" · {verbs}" : "")}");
            return button;
        }

        /// <summary>The open menu, over the backpack: a slot's orders, or which slot to leave for a thing on the floor.</summary>
        VisualElement Menu()
        {
            if (!pack.Live || (menuSlot < 0 && menuSwap == null)) return null;
            var box = Ui.El("pack-menu");
            var head = Ui.El("pack-menu__head", box);
            var title = Ui.Text("", "pack-menu__title font-title", head);
            var x = new Button(() =>
            {
                Shut();
                Draw();
            }) { text = "✕" };
            x.AddToClassList("pack-menu__x");
            tips.Attach(x, HudText.Pack.Close);
            head.Add(x);
            if (menuSlot >= 0)
            {
                if (menuSlot >= pack.Slots.Count) return null;
                var s = pack.Slots[menuSlot];
                title.text = s.Label;
                foreach (var a in s.Acts)
                {
                    var act = a;
                    Act(box, act.Label, string.IsNullOrEmpty(act.Off) ? act.Cost : act.Off, act.Main, string.IsNullOrEmpty(act.Off), () =>
                    {
                        Shut();
                        Draw();
                        handlers.OnItem(act.Order);
                    });
                }
            }
            else
            {
                var f = pack.Floor.FirstOrDefault(t => t.Id == menuSwap);
                if (f == null) return null;
                title.text = HudText.Pack.SwapTitle(f.Name);
                var take = f.Id;
                for (var i = 0; i < pack.Slots.Count; i++)
                {
                    var drop = i;
                    Act(box, HudText.Pack.Leave(pack.Slots[i].Name), HudText.Pack.Gratis, false, true, () =>
                    {
                        Shut();
                        Draw();
                        handlers.OnSwap(take, drop);
                    });
                }
            }
            // Riveted steel, as the bar's menus (mixta-hud.css .pack-menu).
            PlateFrame.Dress(box, false);
            return box;
        }

        static void Act(VisualElement box, string label, string cost, bool main, bool on, Action pick)
        {
            var b = new Button(pick);
            b.AddToClassList("pack-act");
            b.EnableInClassList("pack-act--main", main);
            Ui.Text(label, "pack-act__label", b);
            Ui.Text(cost, "pack-act__cost", b);
            b.SetEnabled(on);
            box.Add(b);
        }
    }
}
