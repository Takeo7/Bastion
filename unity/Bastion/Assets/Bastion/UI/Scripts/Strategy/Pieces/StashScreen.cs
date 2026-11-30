using System;
using Bastion.UI.Gear;
using Bastion.UI.Hud;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Strategy
{
    /// <summary>
    /// Almacén, the runs' base (H2; .dev-snapshots/gameplay/runs/PLAN-RUNS.md): on the left the shared stash in its grid,
    /// with the supplies it holds, how to handle things and the bin; on the right the soldiers to choose and the chosen
    /// one's kit (KitPanel). Between them, the clearing shows that soldier (Arte). Things go from one to another with the
    /// grids' board (GearBoard).
    /// </summary>
    public sealed class StashScreen
    {
        readonly VisualElement left;
        readonly KitPanel right;
        /// <summary>The soldiers' tabs and kit on the right (their busts: StrategyRoot).</summary>
        public KitPanel Kits => right;
        readonly TooltipLayer tips;
        readonly GearBoard board;
        readonly Label head;
        readonly VisualElement supplies;
        readonly VisualElement stash;
        readonly Label hint;
        readonly VisualElement bin;
        bool shown;
        /// <summary>The kit on the right: not on the Taller's tab, whose plate is there (cuadro 165).</summary>
        bool withKit = true;
        StashScreenView view;

        public StashScreen(VisualElement view, TooltipLayer tips, Func<string, Sprite> icon, IStrategyHandlers handlers, GearBoard board)
        {
            this.tips = tips;
            this.board = board;
            left = Ui.El("strat-side strat-side--left panel stash-left", view);
            var top = Ui.El("stash-top", left);
            head = Ui.Text("", "strat-head__text font-title", top);
            supplies = Ui.El("stash-supplies", top);
            stash = Ui.El("stash-grid", left);
            hint = Ui.Text("", "stash-hint muted", left);
            bin = Ui.El("stash-bin", left);
            // The chosen soldier's worn things and pack, under the stash (the base's one view: Arturo, 29/11, cuadro 224).
            var carry = Ui.El("stash-carry", left);
            // (gear-anchor: a kit place's list opens to its left, over the scene; U4, cuadro 163.)
            right = new KitPanel(view, "strat-side strat-side--right panel stash-right gear-anchor", tips, handlers, board, true, carry) { Icon = icon };
            Show(false);
            left.RegisterCallback<GeometryChangedEvent>(_ => Fit());
            view.RegisterCallback<GeometryChangedEvent>(_ => Fit());
        }

        /// <summary>The stash's rows that fit in view (0, not known yet), and how many it has.</summary>
        int roomRows, fullRows, saidRows;

        /// <summary>
        /// How many of the stash's rows the plate has room for: the view's height (the plate takes up to 98 % of it, from 12
        /// px down) less what the plate holds besides the grid. Drawn again when that changes.
        /// </summary>
        void Fit()
        {
            var host = left.parent;
            if (!shown || host == null || view?.Stash == null || float.IsNaN(host.layout.height) || float.IsNaN(left.layout.height) || float.IsNaN(stash.layout.height) || left.layout.height <= 0) return;
            // (Summed, not the plate's height less the grid's: a plate too tall is cut at its most, its things past its foot.)
            var style = left.resolvedStyle;
            var others = style.paddingTop + style.paddingBottom + style.borderTopWidth + style.borderBottomWidth;
            foreach (var child in left.Children())
            {
                if (child == stash || child.resolvedStyle.display == DisplayStyle.None || child.resolvedStyle.position == Position.Absolute) continue;
                others += child.layout.height + child.resolvedStyle.marginTop + child.resolvedStyle.marginBottom;
            }
            if (float.IsNaN(others)) return;
            var rows = Mathf.Clamp(Mathf.FloorToInt((host.layout.height * 0.98f - 12 - others) / board.Cell), 2, Mathf.Max(2, fullRows));
            if (rows == roomRows) return;
            roomRows = rows;
            Rows();
        }

        /// <summary>The stash drawn with the rows in view that fit (no more than its view said, if it said).</summary>
        void Rows()
        {
            var rows = roomRows > 0 ? roomRows : fullRows;
            if (saidRows > 0) rows = Mathf.Min(rows, saidRows);
            view.Stash.Rows = rows >= fullRows ? 0 : rows;
            board.SetGrid(stash, view.Stash);
        }

        public void Show(bool on, bool kit = true)
        {
            shown = on;
            withKit = kit;
            Ui.Show(left, on);
            Ui.Show(right.Root, on && kit && view?.Kit != null);
        }

        public void Set(StashScreenView v)
        {
            view = v;
            if (v == null)
            {
                Show(shown);
                return;
            }
            head.text = (v.Head ?? "").ToUpperInvariant();
            supplies.Clear();
            if (!string.IsNullOrEmpty(v.Supplies))
            {
                SuppliesMark.Make(supplies, v.Supplies);
                tips.Attach(supplies, v.SuppliesTip);
            }
            if (v.Stash != null)
            {
                // No more rows in view than the plate has room for (the Duo's 669 points, 30/11: the stash's last row lay
                // under «EQUIPADO» and «MOCHILA»): the rest scroll, as La Lata's trunk on the map.
                fullRows = v.Stash.H;
                saidRows = v.Stash.Rows;
                Rows();
            }
            // (U2: four words, the sentence on hover.)
            // (No «Cómo mover» nor its help since the 0.14.19: Arturo's note 2, 28/11.)
            Ui.Show(hint, false);
            board.SetBin(bin);
            right.Set(v.Soldiers, v.Kit);
            Ui.Show(right.Root, shown && withKit && v.Kit != null);
        }
    }
}
