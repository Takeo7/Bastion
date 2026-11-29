using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Hud
{
    /// <summary>
    /// The log under the objective (hud.ts log/renderLog; docs/UNITY-UI.md §2.8): what happened, a line each, the newest
    /// on top, the words in the log's own (styles.css .log-line), without the stroke of its tone's colour at its left
    /// that it had until the 0.12.23 (Arturo, 14/11: «la línea roja decorativa»). Folded it
    /// shows the last two and «▾ 3 más»; open, the last thirty and «▴ Plegar». Lines come from the events, in Lore's words;
    /// what the partner found, with «Ver» at its end (Arturo's B2 of 2/11: no longer a notice over the bar).
    /// </summary>
    public sealed class Log
    {
        const int Keep = 30;
        /// <summary>Folded, no line at all, only its key with how many there are (Arturo's note 17, 28/11).</summary>
        const int Folded = 0;

        readonly VisualElement host;
        readonly ScrollView lines;
        readonly Button toggle;
        readonly Triangle toggleArrow;
        readonly Label toggleText;
        /// <summary>Newest first.</summary>
        readonly List<VisualElement> kept = new List<VisualElement>();
        bool open;

        public Log(VisualElement host, System.Func<string, Sprite> icon = null)
        {
            this.host = host;
            lines = new ScrollView(ScrollViewMode.Vertical);
            lines.AddToClassList("log__lines");
            lines.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            host.Add(lines);
            toggle = new Button(() =>
            {
                open = !open;
                Draw();
            });
            toggle.AddToClassList("log__toggle");
            toggleArrow = new Triangle(false);
            toggleArrow.AddToClassList("log__arrow");
            toggle.Add(toggleArrow);
            toggleText = Ui.Text("", "log__toggle-text", toggle);
            toggleText.pickingMode = PickingMode.Ignore;
            host.Add(toggle);
            Draw();
        }

        /// <summary>A line; `color`, its tone, isn't drawn any more (the stroke out, 14/11), kept for whoever calls.</summary>
        public void Add(string text, string color = null, System.Action see = null)
        {
            VisualElement line;
            if (see == null) line = Ui.Text(text, "log__line");
            else
            {
                line = Ui.El("log__line log__line--see");
                Ui.Text(text, "log__text", line);
                var button = new Button(see) { text = HudText.Log.See };
                button.AddToClassList("log__see");
                line.Add(button);
            }
            kept.Insert(0, line);
            lines.Insert(0, line);
            while (kept.Count > Keep)
            {
                kept[kept.Count - 1].RemoveFromHierarchy();
                kept.RemoveAt(kept.Count - 1);
            }
            Draw();
        }

        public void Clear()
        {
            kept.Clear();
            lines.Clear();
            open = false;
            Draw();
        }

        void Draw()
        {
            host.EnableInClassList("log--open", open);
            // Its scrollbar only open, when thirty lines may not fit.
            lines.verticalScrollerVisibility = open ? ScrollerVisibility.Auto : ScrollerVisibility.Hidden;
            Ui.Show(host, kept.Count > 0);
            for (var i = 0; i < kept.Count; i++) Ui.Show(kept[i], open || i < Folded);
            var more = kept.Count - Folded;
            Ui.Show(toggle, more > 0 || open);
            toggleText.text = open ? HudText.Log.Fold : HudText.Log.Name(kept.Count);
            toggleArrow.Up = open;
            if (open) lines.scrollOffset = Vector2.zero;
        }
    }
}
