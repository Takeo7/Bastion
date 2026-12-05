using System;
using System.Linq;
using Bastion.UI.Gear;
using Bastion.UI.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Strategy
{
    /// <summary>
    /// A stop on the way (H4; .dev-snapshots/gameplay/runs/PLAN-RUNS.md §3.6, Lore's SUCESOS.md), a plate over the map:
    /// - **Refugio:** the rest, already had (everyone healed), and «Seguir».
    /// - **Trueque:** the wares, each with what it costs and «Cambiar» (OnBuy), into the pack of the soldier chosen on the
    ///   right; the supplies the player's soldiers carry.
    /// - **Suceso:** its text and two options, each with what it does beside it (OnOption: a vote with two); then what
    ///   happened.
    /// - **Superviviente:** who asks to come, and yes or no (OnOption 0 or 1).
    /// «Seguir» (OnLeaveStop) once answered; with two, it waits for both.
    /// </summary>
    public sealed class StopPlate
    {
        public readonly VisualElement Root;
        readonly TooltipLayer tips;
        readonly Func<string, Sprite> icon;
        readonly IStrategyHandlers handlers;
        string key;
        StopView last;
        /// <summary>The worn thing whose sale is being asked about in its row (M10, Producto 24/11); null, none.</summary>
        string confirming;
        /// <summary>
        /// When the question opened, or the last thing was bought or sold (the real clock): its «Cambiar» heeds no press for
        /// AskGrace after it, so the second click
        /// of a double click, landing on the plate drawn again, doesn't sell unasked (the 0.14.3's independent review, 4).
        /// </summary>
        float askedAt;
        const float AskGrace = 0.5f;
        /// <summary>
        /// The Trueque's whole words, scrolling when the plate is taller than the room (runstop__body), as it was scrolled, for
        /// the plate drawn again (a question opened or closed: it went back to the top, and the second click of a double click
        /// landed on another tile; the 0.14.4's independent review, 1). By whose the offers are: another's, from the top.
        /// </summary>
        ScrollView bodyList;
        Vector2 bodyAt;
        string offersOf;

        public StopPlate(VisualElement parent, TooltipLayer tips, Func<string, Sprite> icon, IStrategyHandlers handlers)
        {
            this.tips = tips;
            this.icon = icon;
            this.handlers = handlers;
            Root = Ui.El("runstop", parent);
            Ui.Show(Root, false);
            parent.RegisterCallback<GeometryChangedEvent>(_ => FitHeight());
            Root.RegisterCallback<GeometryChangedEvent>(_ => FitHeight());
        }

        /// <summary>
        /// The Trueque's plate no lower than the map's foot (the 0.14.4's review, 5: at 130 % on 1280 × 800 its two sides went one
        /// under the other and the second ran off the screen): its words scroll inside it. Other plates as they were.
        /// </summary>
        void FitHeight()
        {
            var parent = Root.parent;
            if (!Root.ClassListContains("runstop--trade") || parent == null || float.IsNaN(parent.layout.height) || float.IsNaN(Root.layout.y))
            {
                if (fitRoom >= 0) Root.style.maxHeight = StyleKeyword.Null;
                fitRoom = -1;
                return;
            }
            var foot = parent.layout.height - 8;
            // Over the next stages only when that takes little off it (FloorTrim): with the Trueque high on the map they are at
            // its top, and the plate would be left too small to use; it covers them then, as before.
            if (Floor?.Invoke() is float floor && !float.IsNaN(floor) && floor < foot && bodyList != null)
            {
                var s = Root.resolvedStyle;
                var natural = s.paddingTop + s.paddingBottom + s.borderTopWidth + s.borderBottomWidth;
                foreach (var child in Root.Children())
                    natural += child == bodyList ? bodyList.contentContainer.layout.height : child.layout.height + child.resolvedStyle.marginTop + child.resolvedStyle.marginBottom;
                if (!float.IsNaN(natural) && Root.layout.y + natural - floor <= FloorTrim) foot = floor;
            }
            var room = Mathf.Round(foot - Root.layout.y);
            if (room <= 0 || Mathf.Abs(room - fitRoom) < 1) return;
            fitRoom = room;
            Root.style.maxHeight = room;
        }

        float fitRoom = -1;

        /// <summary>The most the Trueque's plate gives up (scrolled) to stay over the next stages (Floor).</summary>
        const float FloorTrim = 80;

        /// <summary>Fitted again: the map laid out anew, its next stages elsewhere (Floor).</summary>
        public void Refit() => FitHeight();

        /// <summary>Where the Trueque's plate must end over (the map's next stages: RunMapScreen.NextRowTop), in its parent's pixels; NaN, nowhere.</summary>
        public Func<float> Floor;

        public void Set(StopView v)
        {
            Ui.Show(Root, v != null);
            last = v;
            // (Gone, or the stop over: no question left open.)
            if (confirming != null && (v?.Offers == null || !v.Offers.Exists(o => o.Gear.Id == confirming))) confirming = null;
            var k = Ui.Key(v) + "|" + confirming;
            if (k == key) return;
            key = k;
            if (bodyList != null) bodyAt = bodyList.scrollOffset;
            bodyList = null;
            if (v?.OffersFrom != offersOf) bodyAt = Vector2.zero;
            offersOf = v?.OffersFrom;
            Root.Clear();
            if (v == null) return;
            // The Trueque (M10): its words in a list that scrolls when the plate is taller than the room (FitHeight).
            var trade = v.Offers != null;
            Root.EnableInClassList("runstop--trade", trade);
            VisualElement into = Root;
            if (trade)
            {
                var body = new ScrollView(ScrollViewMode.Vertical);
                body.AddToClassList("runstop__body");
                body.AddToClassList("settle-scroll");
                body.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                Root.Add(body);
                into = body.contentContainer;
                bodyList = body;
                KeepScroll(body, bodyAt);
            }
            // The small line over the title only when it says something else (Arturo, 17/11: «TRUEQUE / Trueque» said it
            // twice); a Suceso's name under its kind keeps it.
            if (!string.IsNullOrEmpty(v.Kicker) && !string.Equals(v.Kicker, v.Title, System.StringComparison.OrdinalIgnoreCase))
                Ui.Text(v.Kicker.ToUpperInvariant(), "runstop__kicker font-title", into);
            Ui.Text(v.Title ?? "", "runstop__title font-title", into);
            if (!string.IsNullOrEmpty(v.Text)) Ui.Text(v.Text, "runstop__text", into);

            if (trade) Trade(v, into);
            // (A Trueque with no soldier to buy for: what the trader has, as a list.)
            else if (v.Wares.Count > 0 || !string.IsNullOrEmpty(v.Purse))
            {
                Purse(v, into);
                var list = Ui.El("runstop__wares", into);
                foreach (var w in v.Wares) Ware(list, w);
            }

            if (v.Options.Count > 0)
            {
                var options = Ui.El("runstop__options", into);
                foreach (var o in v.Options)
                {
                    var index = o.Index;
                    var b = new Button(() => handlers.OnOption(index));
                    Ui.AddClasses(b, "runstop__option");
                    Ui.Text(o.Label, "runstop__option-label font-title", b);
                    if (!string.IsNullOrEmpty(o.Short)) Ui.Text(o.Short, "runstop__option-short", b);
                    options.Add(b);
                    if (o.Why != null)
                    {
                        b.SetEnabled(false);
                        tips.Attach(b, o.Why);
                    }
                }
            }
            if (!string.IsNullOrEmpty(v.Vote)) Ui.Text(v.Vote, "runstop__vote muted", into);
            if (!string.IsNullOrEmpty(v.Outcome)) Ui.Text(v.Outcome, "runstop__outcome", into);

            if (!string.IsNullOrEmpty(v.Leave))
            {
                // (In the Trueque, «Seguir» under its words that scroll, always in sight: the 0.14.4's pass, 1920.)
                var foot = Ui.El("runstop__foot", Root);
                // An event not answered yet: no «Seguir» greyed under its two cards, which are what is pressed (Producto's
                // review, 23/11, B19); why, in its place.
                if (v.LeaveWhy != null && v.Options.Count > 0) Ui.Text(v.LeaveWhy, "runstop__waiting muted", foot);
                else
                {
                    var leave = new Button(() => handlers.OnLeaveStop());
                    Ui.AddClasses(leave, "runstop__leave font-title");
                    leave.EnableInClassList("runstop__leave--on", v.LeaveOn);
                    leave.text = v.Leave.ToUpperInvariant();
                    foot.Add(leave);
                    if (v.LeaveWhy != null)
                    {
                        leave.SetEnabled(false);
                        tips.Attach(leave, v.LeaveWhy);
                    }
                }
                // A Refugio's way home (G22, U21), after «Seguir la expedición»: OnEndRun asks first (EndAsk), never at once.
                if (!string.IsNullOrEmpty(v.Home))
                {
                    var home = new Button(() => handlers.OnEndRun());
                    Ui.AddClasses(home, "runstop__home font-title");
                    home.text = v.Home.ToUpperInvariant();
                    home.SetEnabled(v.HomeWhy == null);
                    tips.Attach(home, v.HomeWhy ?? v.HomeTip);
                    foot.Add(home);
                }
                if (!string.IsNullOrEmpty(v.Waiting)) Ui.Text(v.Waiting, "runstop__waiting muted", foot);
            }
        }

        /// <summary>«Tus soldados llevan [95 and the crate].», what pays (only what they carry, on hover).</summary>
        void Purse(StopView v, VisualElement into)
        {
            var purse = Ui.El("runstop__purse", into);
            // «Tus soldados llevan [95 and the crate].»: a stop after it, close to the crate.
            var line = Ui.El("runstop__purse-line", purse);
            var tail = StrategyText.Runs.PurseAfter;
            Ui.Text(StrategyText.Runs.PurseBefore, "runstop__purse-text font-title", line);
            string End(string after) => after.Length > 0 && char.IsPunctuation(after[0]) ? " runstop__purse-amount--end" : "";
            var end = End(tail);
            // («…, y el baúl, [30 and the crate].»: La Lata's trunk's, which pay too; cuadro 167. Each crate close to the
            // comma or the stop after it.)
            SuppliesMark.Make(line, v.Purse, "supplies-mark--small runstop__purse-amount" + (v.PurseTrunk != null ? End(StrategyText.Runs.PurseTrunk) : end));
            if (v.PurseTrunk != null)
            {
                Ui.Text(StrategyText.Runs.PurseTrunk, "runstop__purse-text font-title", line);
                SuppliesMark.Make(line, v.PurseTrunk, "supplies-mark--small runstop__purse-amount" + end);
            }
            Ui.Text(StrategyText.Runs.PurseAfter, "runstop__purse-text font-title", line);
            // (U2: that only what they carry counts, on hover; whose pack it goes to, by the wares' head.)
            if (!string.IsNullOrEmpty(v.PurseNote)) tips.Attach(line, v.PurseNote);
        }

        /// <summary>
        /// The Trueque as Baldur's Gate 3's trades (Arturo's N17, 5/12: «la vista de trueque debería ser como en Baldur's Gate
        /// los intercambios»; cuadro 235, «A»): the two sides as grids of tiles alike, the soldier's on the left and the
        /// trader's on the right; each tile its picture, how many, its price at its foot (what it pays, in green; red, what
        /// the squad can't pay), and on hover its card. A tile pressed trades at once; what is worn asked first, under its
        /// side.
        /// </summary>
        void Trade(StopView v, VisualElement into)
        {
            // (A lab's BASTION_TRUEQUE_PREGUNTA=o0: the question for that offer, once.)
            if (!questionLaid && Application.isEditor && Environment.GetEnvironmentVariable("BASTION_TRUEQUE_PREGUNTA") is string q
                && q.Length > 1 && q[0] == 'o' && int.TryParse(q.Substring(1), out var qi) && qi < v.Offers.Count)
                confirming = v.Offers[qi].Gear.Id;
            questionLaid = true;
            Purse(v, into);
            var sides = Ui.El("runstop__sides trade-sides", into);
            // The soldier's, on the left.
            var mine = Ui.El("runstop__side trade-side", sides);
            var mineHead = Ui.Text(StrategyText.Runs.Offers.ToUpperInvariant(), "runstop__side-head font-title", mine);
            // (U2: whose things and how to offer another's, on hover; with nothing to offer, said.)
            var about = string.Join(" ", new[] { v.OffersFrom, v.OffersOther }.Where(x => !string.IsNullOrEmpty(x)));
            if (v.Offers.Count == 0 && !string.IsNullOrEmpty(v.OffersFrom)) Ui.Text(v.OffersFrom, "runstop__for muted", mine);
            else if (about.Length > 0) tips.Attach(mineHead, about);
            var mineGrid = Ui.El("trade-grid", mine);
            foreach (var w in v.Offers) Tile(mineGrid, w, true);
            // What is worn goes for good: asked under its side before it goes, its price with the supplies' crate as on the
            // tiles («…por 55 [crate]?»; Producto, cuadro 235).
            if (confirming != null && v.Offers.Find(o => o.Gear.Id == confirming) is WareView asked)
            {
                var below = Ui.El("trade-ask", mine);
                var line = Ui.El("trade-ask__line", below);
                Ui.Text(StrategyText.Runs.SellWornAsk(asked.Gear.Kind, asked.Gear.Type, asked.Gear.Count), "trade-ask__text", line);
                SuppliesMark.Make(line, (asked.Price ?? "").TrimStart('+'), "supplies-mark--small trade-ask__amount");
                Ui.Text(StrategyText.Runs.SellWornEnd, "trade-ask__text", line);
                var yes = new Button(() =>
                {
                    if (Time.realtimeSinceStartup - askedAt < AskGrace) return;
                    var id = confirming;
                    confirming = null;
                    askedAt = Time.realtimeSinceStartup;
                    handlers.OnSell(id);
                }) { text = StrategyText.Runs.Swap };
                Ui.AddClasses(yes, "runstop__buy font-title");
                below.Add(yes);
                var no = new Button(() => Ask(null)) { text = StrategyText.Runs.SellNo };
                Ui.AddClasses(no, "runstop__buy runstop__no font-title");
                below.Add(no);
            }
            // The trader's, on the right.
            var theirs = Ui.El("runstop__side trade-side", sides);
            var heads = Ui.El("runstop__side-heads", theirs);
            Ui.Text(StrategyText.Runs.Wares.ToUpperInvariant(), "runstop__side-head font-title", heads);
            if (!string.IsNullOrEmpty(v.ForName)) tips.Attach(Ui.Text("→ " + v.ForName, "runstop__side-for font-title", heads), v.For);
            var theirGrid = Ui.El("trade-grid", theirs);
            foreach (var w in v.Wares) Tile(theirGrid, w, false);
        }

        /// <summary>The lab's question laid (BASTION_TRUEQUE_PREGUNTA): once, not on every drawing.</summary>
        bool questionLaid;

        /// <summary>A side's tile (`offered`, the soldier's): its picture, how many, its price at its foot, its marks; its card on hover.</summary>
        void Tile(VisualElement grid, WareView w, bool offered)
        {
            if (w == null) return;
            var ware = w.Gear.Id;
            var worn = offered && w.Note != null;
            var tile = new Button(() =>
            {
                // For a moment after a question opens or closes, or a trade, no tile trades: the second click of a double
                // click lands on the plate drawn again, on whatever tile is there (the 0.14.4's independent review, 1).
                if (Time.realtimeSinceStartup - askedAt < AskGrace) return;
                // What is worn goes only by its question's «Cambiar» (cuadro 241): its tile pressed again, by a double click
                // or the finger, leaves the question open as it is and sells nothing.
                if (worn && confirming == ware) return;
                // Not for sale (given by the base, a unique: no price, its why on hover): nothing asked, nothing sent.
                if (offered && w.Price == null) return;
                askedAt = Time.realtimeSinceStartup;
                if (!offered) handlers.OnBuy(ware);
                else if (worn) Ask(ware);
                else
                {
                    confirming = null;
                    handlers.OnSell(ware);
                }
            });
            Ui.AddClasses(tile, "trade-tile gear-item--" + (w.Gear.Kind ?? "thing"));
            Ui.TierEdge(tile, w.Gear.Tier);
            tile.EnableInClassList("trade-tile--asking", confirming == ware);
            grid.Add(tile);
            if (Bastion.Client.GearPictures.Of(w.Gear.Kind, w.Gear.Type, w.Gear.Unique) is Texture2D art)
            {
                var pic = Ui.El("trade-tile__art", tile);
                pic.pickingMode = PickingMode.Ignore;
                pic.style.backgroundImage = new StyleBackground(art);
            }
            else if (w.Gear.Icon != null && w.Gear.Icon.Length == 1) Ui.Text(w.Gear.Icon, "runstop__glyph font-title", tile);
            else if (LineIcon.Has(w.Gear.Icon)) tile.Add(new LineIcon(w.Gear.Icon) { pickingMode = PickingMode.Ignore });
            else Ui.Icon(icon, w.Gear.Icon, "runstop__icon", tile);
            if (w.Gear.Count > 1) Ui.Text(w.Gear.Count.ToString(), "trade-tile__count font-title", tile).pickingMode = PickingMode.Ignore;
            if (w.Note != null) Ui.Text(StrategyText.Runs.WornTag, "trade-tile__tag font-title", tile).pickingMode = PickingMode.Ignore;
            else if (w.Tag != null) Ui.Text(w.Tag, "trade-tile__tag font-title", tile).pickingMode = PickingMode.Ignore;
            if (w.Price != null)
                SuppliesMark.Make(tile, w.Price, "supplies-mark--small trade-tile__price" + (offered ? " runstop__price--gain" : "") + (w.Short ? " runstop__price--short" : "")).pickingMode = PickingMode.Ignore;
            // Can't be had for another reason than the supplies (no room, given by the base): faint, why on hover.
            if (w.Why != null && !w.Short) tile.AddToClassList("trade-tile--off");
            tips.Attach(tile, () =>
            {
                var card = new VisualElement();
                card.AddToClassList("trade-card");
                // Its short words (TradeTip; else its help): the first line the name (with how many), then what it is and its
                // figures in their colours.
                var tip = w.Gear.TradeTip ?? w.Gear.Tip ?? "";
                var cut = tip.IndexOf('\n');
                Ui.Text(cut > 0 ? tip.Substring(0, cut) : tip.Length > 0 ? tip : w.Gear.Name, "trade-card__name font-title", card);
                if (cut > 0) Ui.Text(tip.Substring(cut + 1), "trade-card__tip", card);
                else if (!string.IsNullOrEmpty(w.Gear.Brief)) Ui.Text(w.Gear.Brief, "trade-card__brief", card);
                if (w.Note != null) Ui.Text(w.Note, "trade-card__note", card);
                if (w.Why != null) Ui.Text(w.Why, "trade-card__why", card);
                return card;
            });
        }

        /// <summary>A list drawn again where it was scrolled to, once laid out (before, the offset is clamped to nothing).</summary>
        static void KeepScroll(ScrollView list, Vector2 at)
        {
            if (at == Vector2.zero) return;
            void Back(GeometryChangedEvent e)
            {
                list.scrollOffset = at;
                list.UnregisterCallback<GeometryChangedEvent>(Back);
            }
            list.RegisterCallback<GeometryChangedEvent>(Back);
        }

        /// <summary>A ware as a row (a Trueque with no soldier to buy for): its picture, name, what it costs and «Cambiar».</summary>
        void Ware(VisualElement list, WareView w)
        {
            var row = Ui.El("runstop__ware", list);
            var tile = Ui.El("runstop__tile gear-item--" + (w.Gear.Kind ?? "thing"), row);
            var id = w.Gear.Icon;
            // Arte's picture, as in the grids; else the HUD's icon.
            if (Bastion.Client.GearPictures.Of(w.Gear.Kind, w.Gear.Type, w.Gear.Unique) is Texture2D art)
            {
                var pic = Ui.El("runstop__art", tile);
                pic.pickingMode = PickingMode.Ignore;
                pic.style.backgroundImage = new StyleBackground(art);
            }
            else if (id != null && id.Length == 1) Ui.Text(id, "runstop__glyph font-title", tile);
            else if (LineIcon.Has(id)) tile.Add(new LineIcon(id) { pickingMode = PickingMode.Ignore });
            else Ui.Icon(icon, id, "runstop__icon", tile);
            // The name, and under it why it can't be had now (B18: «Faltan 25 §.», «No cabe en las mochilas de tus soldados ni en el
            // baúl.»; the engine's RunTexts, cuadro 167), not only on
            // the greyed key's help.
            var words = Ui.El("runstop__ware-words", row);
            var nameRow = Ui.El("runstop__ware-name-row", words);
            var name = Ui.Text(w.Gear.Name, "runstop__ware-name", nameRow);
            tips.Attach(name, w.Gear.Tip);
            // Worn (U2): a mark by its name, «Lo lleva puesto» on hover.
            if (w.Note != null) tips.Attach(Ui.Text(StrategyText.Runs.WornTag, "runstop__worn font-title", nameRow), w.Note);
            // In La Lata's trunk (cuadro 167): its mark the same way, its place on hover.
            if (w.Tag != null) tips.Attach(Ui.Text(w.Tag, "runstop__worn font-title", nameRow), w.TagTip);
            // Given by the base (cuadro 165): its lock, why on hover.
            if (w.Gear.Issued) tips.Attach(Ui.Icon(icon, "lock", "runstop__issued", nameRow), StrategyText.Stash.Issued);
            // A weapon's damage and aim, a vest's health and armour, against what the soldier wears in its place, green better
            // and red worse (Arturo's J06, 5/12: «para comparar»; the Almacén's line, U4).
            if (!string.IsNullOrEmpty(w.Gear.Brief)) Ui.Text(w.Gear.Brief, "runstop__ware-brief", words);
            // Short of supplies (U2): its price red, the reason on hover; another reason stays written (B18).
            if (w.Why != null && !w.Short) Ui.Text(w.Why, "runstop__ware-why", words);
            // (No price for what the base gave, cuadro 165: it isn't offered.)
            if (w.Price != null)
            {
                var price = SuppliesMark.Make(row, w.Price, "supplies-mark--small runstop__price" + (w.Short ? " runstop__price--short" : ""));
                if (w.Short && w.Why != null) tips.Attach(price, w.Why);
            }
            else Ui.El("runstop__price", row);
            var ware = w.Gear.Id;
            var b = new Button(() =>
            {
                // (After a buy the rows under the pointer move up: no second buy from a double click; the 0.14.10's
                // independent review, 3.)
                if (Time.realtimeSinceStartup - askedAt < AskGrace) return;
                askedAt = Time.realtimeSinceStartup;
                handlers.OnBuy(ware);
            }) { text = StrategyText.Runs.Swap };
            Ui.AddClasses(b, "runstop__buy font-title");
            row.Add(b);
            if (w.Why != null)
            {
                b.SetEnabled(false);
                tips.Attach(b, w.Why);
            }
        }

        /// <summary>The question for a worn thing (`id`), or none: the plate drawn again as it is.</summary>
        void Ask(string id)
        {
            confirming = id;
            askedAt = Time.realtimeSinceStartup;
            Set(last);
        }
    }
}
