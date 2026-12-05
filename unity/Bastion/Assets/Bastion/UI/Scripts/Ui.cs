using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI
{
    /// <summary>
    /// Small helpers to build the HUD in code, as ui/dom.ts h() did on the web: elements with their classes, a line of
    /// pips, a template from Resources/Hud, and the key a view is compared by (JSON, as hud.ts compared its views).
    /// </summary>
    public static class Ui
    {
        /// <summary>
        /// A weapon's picture among the HUD's icons (HudIcons): the guns', and the frying pan's, the bat's, the crowbar's
        /// and the chainsaw's found in the field (Ana's notes, Arturo 29/10); a blade's for the knife, the machete, the rest.
        /// </summary>
        public static string WeaponIcon(string weapon)
        {
            switch (weapon)
            {
                case Bastion.Engine.WeaponIds.Rifle: case Bastion.Engine.WeaponIds.Pistol: case Bastion.Engine.WeaponIds.Shotgun:
                case Bastion.Engine.WeaponIds.Sniper: case Bastion.Engine.WeaponIds.Cannon: case Bastion.Engine.WeaponIds.Pan:
                case Bastion.Engine.WeaponIds.Bat: case Bastion.Engine.WeaponIds.Crowbar: case Bastion.Engine.WeaponIds.Chainsaw:
                // The bolt-action rifle, a weapon of its own since 18/11 (T14): its picture, not the blade's.
                case Bastion.Engine.WeaponIds.HuntingRifle:
                // Arco y ballesta (U29, cuadros 101–106): their own pictures.
                case Bastion.Engine.WeaponIds.Crossbow: case Bastion.Engine.WeaponIds.Bow:
                    return "weapon:" + weapon;
                default:
                    return "overwatchMelee";
            }
        }

        /// <summary>A plain element with `classes` (space-separated), added to `parent` if given.</summary>
        public static VisualElement El(string classes = null, VisualElement parent = null)
        {
            var e = new VisualElement();
            AddClasses(e, classes);
            parent?.Add(e);
            return e;
        }

        /// <summary>A label with its text (Lore's marks, Marks) and `classes`, added to `parent` if given.</summary>
        public static Label Text(string text, string classes = null, VisualElement parent = null)
        {
            var l = new Label(Marks(text) ?? "");
            AddClasses(l, classes);
            parent?.Add(l);
            return l;
        }

        /// <summary>What gives more (Mixta's good) and what gives less (its danger): Arturo's N13, 5/12.</summary>
        public const string Good = "#8fd05a", Bad = "#f0503c";

        /// <summary>
        /// A weapon's or a vest's level by its colour (N18, cuadro 237; Tiers.White to Tiers.Red), on its tile's edge and its
        /// name, never on a figure's line: other tones than Good and Bad, which there say «more» and «less». White, none.
        /// </summary>
        public static readonly string[] TierColors = { null, "#4fc46a", "#4d9de0", "#e8c13a", "#c8373c" };

        /// <summary>
        /// A tile's level in its colour (N18), a band along its top (cuadro 243): gear-tier and gear-tier--1 to --4, in
        /// Gear.uss and RunMap.uss.
        /// </summary>
        public static void TierEdge(VisualElement tile, int tier)
        {
            if (tier <= 0 || tier >= TierColors.Length) return;
            tile.AddToClassList("gear-tier");
            tile.AddToClassList("gear-tier--" + tier);
        }

        /// <summary>`text` in the colour of `tier`; white, as it is.</summary>
        public static string Tiered(string text, int tier) => tier > 0 && tier < TierColors.Length && !string.IsNullOrEmpty(text) ? $"<color={TierColors[tier]}>{text}</color>" : text;

        static readonly Regex MarkRx = new Regex(@"\{([+\-])([^{}]*)\}");
        static readonly Regex SignRx = new Regex(@"(?<![\p{L}\p{N}\-−+])([+−-])(\d+(?:,\d+)?(?:\s?%)?\s+de\s+(\p{L}+))");
        static readonly Regex ColourRx = new Regex(@"<color=[^>]*>.*?</color>", RegexOptions.Singleline);

        /// <summary>
        /// Lore's marks where a figure's sign would read the wrong way (N13; MENSAJE-DE-LORE-0.14.26-n13.md): «{+…}» in
        /// green, «{-…}» in red, the braces gone; in every text drawn (Text), so they are never seen as they are written.
        /// </summary>
        public static string Marks(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0) return text;
            return MarkRx.Replace(text, m => $"<color={(m.Groups[1].Value == "+" ? Good : Bad)}>{m.Groups[2].Value}</color>");
        }

        /// <summary>
        /// A help's figures by what they give (Arturo's N13, 5/12: «lo que da más en verde y lo que da menos en rojo»):
        /// «+N de algo» green, «−N de algo» red, noise the other way round; Lore's marks as Marks says; what is already in
        /// a colour, and a figure that isn't «de» something («−20 a la puntería», the smoke's, for both sides), as it is.
        /// </summary>
        public static string Signs(string text)
        {
            text = Marks(text);
            if (string.IsNullOrEmpty(text) || (text.IndexOf('+') < 0 && text.IndexOf('−') < 0 && text.IndexOf('-') < 0)) return text;
            string Paint(string part) => SignRx.Replace(part, m =>
            {
                var more = m.Groups[1].Value == "+";
                if (m.Groups[3].Value == "ruido") more = !more;
                return $"<color={(more ? Good : Bad)}>{m.Value}</color>";
            });
            var all = new System.Text.StringBuilder();
            var at = 0;
            foreach (Match c in ColourRx.Matches(text))
            {
                all.Append(Paint(text.Substring(at, c.Index - at))).Append(c.Value);
                at = c.Index + c.Length;
            }
            return all.Append(Paint(text.Substring(at))).ToString();
        }

        public static void AddClasses(VisualElement e, string classes)
        {
            if (string.IsNullOrEmpty(classes)) return;
            foreach (var c in classes.Split(' '))
                if (c.Length > 0) e.AddToClassList(c);
        }

        /// <summary>Shown (flex) or out of the layout altogether.</summary>
        public static void Show(VisualElement e, bool on)
        {
            e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>An icon (a sprite of the HUD's table) with `classes`; without a sprite, an empty box of its size.</summary>
        public static VisualElement Icon(System.Func<string, Sprite> icons, string id, string classes = null, VisualElement parent = null)
        {
            var e = El("ui-icon " + (classes ?? ""), parent);
            e.pickingMode = PickingMode.Ignore;
            var sprite = icons?.Invoke(id);
            if (sprite != null) e.style.backgroundImage = new StyleBackground(sprite);
            return e;
        }

        /// <summary>`total` pips in `row`, the first `filled` of them lit (health, actions, rounds).</summary>
        public static void Pips(VisualElement row, int filled, int total)
        {
            row.Clear();
            for (var i = 0; i < total; i++) El(i < filled ? "pip pip--on" : "pip", row);
        }

        /// <summary>A template of Resources/Hud, cloned (SquadCard, AbilityButton…).</summary>
        public static TemplateContainer Clone(string template)
        {
            var asset = Resources.Load<VisualTreeAsset>("Hud/" + template);
            if (asset == null)
            {
                Debug.LogError($"HUD: no template Hud/{template} in Resources");
                return new TemplateContainer();
            }
            return asset.Instantiate();
        }

        /// <summary>
        /// A template's elements put straight into `parent`, without the TemplateContainer that wraps a clone: so the
        /// parent's rules for its children (`.shot-panel > *`) reach them.
        /// </summary>
        public static void CloneInto(string template, VisualElement parent)
        {
            var tree = Clone(template);
            var children = new List<VisualElement>(tree.Children());
            foreach (var c in children) parent.Add(c);
        }

        /// <summary>
        /// What a view is compared by: its JSON (hud.ts drew a piece again only when this changed). A list's, item by item:
        /// JsonUtility writes «{}» for a list on its own, and the line-up's cards kept the first names (Arturo, 1/11 #1).
        /// </summary>
        public static string Key(object view)
        {
            if (view is System.Collections.IList items)
            {
                var keys = new string[items.Count];
                for (var i = 0; i < keys.Length; i++) keys[i] = Key(items[i]);
                return "[" + string.Join(",", keys) + "]";
            }
            return view == null ? "" : JsonUtility.ToJson(view);
        }

        /// <summary>A colour from «#rrggbb» (the players' colours come as such from the server).</summary>
        public static Color Hex(string hex, Color fallback)
        {
            return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out var c) ? c : fallback;
        }

        /// <summary>«a, b y c».</summary>
        public static string List(IList<string> items)
        {
            if (items.Count == 0) return "";
            if (items.Count == 1) return items[0];
            var head = new string[items.Count - 1];
            for (var i = 0; i < head.Length; i++) head[i] = items[i];
            return string.Join(", ", head) + " y " + items[items.Count - 1];
        }
    }
}
