using System;
using Bastion.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.App
{
    /// <summary>
    /// The screens at finger size (docs/IOS.md, phase 2): where the game is played with the finger (GameInput.Touch), a
    /// design pixel is an iOS point (the screen's own scale), so 44 of them are Apple's 44-point target on a Duo or an iPad
    /// alike. Room then: the Duo open 951 × 669 (closed, 678 × 466: too small), an iPad mini 1133 × 744, an 11" 1194 × 834
    /// (the desktop's HUD is laid out on 1440 × 900). And each screen's root gets the class `touch`, for the styles that
    /// only the finger has (bigger keys, the touch-only buttons, no keys' names). The desktop keeps its panel as it is.
    /// </summary>
    sealed class TouchProfile : MonoBehaviour
    {
        /// <summary>A design pixel's size on the glass, dots an inch: an iPhone's point.</summary>
        public const float Dpi = 161;

        /// <summary>How often the screens are looked over for one without the class (screens come with the scenes and the flow).</summary>
        const float Look = 0.5f;

        /// <summary>
        /// The screen's short side, in design pixels, under which it is too small to play (Gameplay, 7/11: a Duo closed is
        /// 466 of them, open 669, an iPad mini 744): a notice over everything to open it.
        /// </summary>
        public const float TooSmall = 600;

        static PanelSettings touchPanel;
        /// <summary>
        /// The touch copy of each panel a screen came with: the app has one (the project's); a lab capture puts copies of
        /// its own on the screens, drawing into its texture (Shots.PanelsInto), and the touch copy of one keeps that.
        /// </summary>
        static readonly System.Collections.Generic.Dictionary<PanelSettings, PanelSettings> touchOf = new System.Collections.Generic.Dictionary<PanelSettings, PanelSettings>();
        float lookedAt = -10;
        UIDocument notice;
        /// <summary>The screens' room in design pixels, as a screen's panel has laid it out (the lab's captures too, whose Screen says otherwise).</summary>
        Vector2 room;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Make()
        {
            if (!GameInput.Touch) return;
            var o = new GameObject("Perfil táctil");
            DontDestroyOnLoad(o);
            o.hideFlags = HideFlags.HideInHierarchy;
            o.AddComponent<TouchProfile>();
        }

        /// <summary>
        /// Screen pixels in a design pixel: on a phone or a tablet an iOS point, the screen's own scale (GameInput.PixelsPerPoint:
        /// Screen.dpi said 326 on the simulator's Duo, @3x, and the closed one measured as big as the open one); on the desktop
        /// the screen's dots an inch over Dpi. BASTION_TACTIL_ESCALA sets it (the lab, on a screen with no dots an inch said:
        /// 1 lays the HUD out as a Duo has it, on a capture of 951 × 669).
        /// </summary>
        public static float PixelsPerDesign
        {
            get
            {
                var said = Environment.GetEnvironmentVariable("BASTION_TACTIL_ESCALA");
                if (!string.IsNullOrEmpty(said) && float.TryParse(said, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 0) return s;
                if (Application.isMobilePlatform) return GameInput.PixelsPerPoint;
                return Screen.dpi > 0 ? Screen.dpi / Dpi : 1;
            }
        }

        void Update()
        {
            if (Time.unscaledTime - lookedAt < Look) return;
            lookedAt = Time.unscaledTime;
            foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (doc.panelSettings == null || doc == notice) continue;
                // A copy of the screen's panel, at a constant size (the asset itself untouched: in the editor a change to it stays).
                var had = doc.panelSettings;
                if (!touchOf.ContainsValue(had))
                {
                    if (!touchOf.TryGetValue(had, out var copy) || copy == null)
                    {
                        copy = Instantiate(had);
                        copy.name = had.name + " (táctil)";
                        copy.scaleMode = PanelScaleMode.ConstantPixelSize;
                        copy.scale = PixelsPerDesign;
                        touchOf[had] = copy;
                        var w = had.targetTexture != null ? had.targetTexture.width : Screen.width;
                        var h = had.targetTexture != null ? had.targetTexture.height : Screen.height;
                        Debug.Log($"[táctil] {w} × {h} px, {Screen.dpi:0} ppp: un píxel del HUD son {copy.scale:0.##} de la pantalla; caben {w / copy.scale:0} × {h / copy.scale:0}; zona segura {Screen.safeArea} de {Screen.width} × {Screen.height}");
                    }
                    touchPanel = copy;
                    doc.panelSettings = copy;
                }
                var root = doc.rootVisualElement;
                if (root != null && !root.ClassListContains("touch")) root.AddToClassList("touch");
                if (root != null) KeepSafe(root);
                var laid = root?.panel?.visualTree?.layout.size ?? Vector2.zero;
                if (laid.x > 0 && laid.y > 0 && !float.IsNaN(laid.x)) room = laid;
            }
            Notice();
        }

        /// <summary>
        /// The screen's safe area kept clear, in design pixels as left, top, right, bottom (the open Duo: 34 points at its foot,
        /// the home bar, measured by Red on the simulator on 30/11). BASTION_TACTIL_SEGURA says them in the lab ("0,0,0,34").
        /// </summary>
        static Vector4 Safe
        {
            get
            {
                var said = Environment.GetEnvironmentVariable("BASTION_TACTIL_SEGURA");
                if (!string.IsNullOrEmpty(said))
                {
                    var parts = said.Split(',');
                    var v = Vector4.zero;
                    for (var i = 0; i < 4 && i < parts.Length; i++)
                        if (float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)) v[i] = Mathf.Max(0, f);
                    return v;
                }
                if (!Application.isMobilePlatform) return Vector4.zero;
                var safe = Screen.safeArea;
                var k = PixelsPerDesign;
                if (k <= 0 || safe.width <= 0 || safe.height <= 0) return Vector4.zero;
                return new Vector4(Mathf.Max(0, safe.xMin) / k, Mathf.Max(0, Screen.height - safe.yMax) / k, Mathf.Max(0, Screen.width - safe.xMax) / k, Mathf.Max(0, safe.yMin) / k);
            }
        }

        /// <summary>The open Duo's room in points.</summary>
        static readonly Vector2 DuoOpen = new Vector2(951, 669);
        /// <summary>
        /// What the open Duo's rounded corners ask for, as from the sides and from the top: its four corners are the same,
        /// 55 points of radius, a curve that takes 58.7 along each edge; 10 points down from the top it takes 23 of the side
        /// (Red, on the simulator's own mask, 30/11: .dev-snapshots/red/duo-01425/ESQUINAS.md). The top gives the least, the
        /// sides the rest, where there is more room; at the foot the home bar's 34 leave the curve 5.
        /// </summary>
        static readonly Vector2 DuoCorner = new Vector2(23, 10);

        /// <summary>
        /// How far a screen's own corners come in to stay clear of the screen's rounded ones, in design pixels as from the
        /// sides and from the top (iOS says nothing of them: the safe area is straight): the open Duo's by its room, nothing
        /// anywhere else. BASTION_TACTIL_ESQUINA says them in the lab ("23,10").
        /// </summary>
        Vector2 Corner
        {
            get
            {
                var said = Environment.GetEnvironmentVariable("BASTION_TACTIL_ESQUINA");
                if (!string.IsNullOrEmpty(said))
                {
                    var parts = said.Split(',');
                    var v = Vector2.zero;
                    for (var i = 0; i < 2 && i < parts.Length; i++)
                        if (float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)) v[i] = Mathf.Max(0, f);
                    return v;
                }
                if (!Application.isMobilePlatform) return Vector2.zero;
                return Mathf.Abs(room.x - DuoOpen.x) <= 2 && Mathf.Abs(room.y - DuoOpen.y) <= 2 ? DuoCorner : Vector2.zero;
            }
        }

        /// <summary>What the screens keep clear of, as left, top, right, bottom: the safe area and, with rounded corners, what they ask for.</summary>
        Vector4 Unsafe
        {
            get
            {
                var u = Safe;
                var c = Corner;
                u.x = Mathf.Max(u.x, c.x);
                u.z = Mathf.Max(u.z, c.x);
                u.y = Mathf.Max(u.y, c.y);
                u.w = Mathf.Max(u.w, c.y);
                return u;
            }
        }

        /// <summary>A screen's root inside the safe area: its margins, so that whatever it anchors to its edges comes in with it.</summary>
        void KeepSafe(VisualElement root)
        {
            var u = Unsafe;
            root.style.marginLeft = u.x;
            root.style.marginTop = u.y;
            root.style.marginRight = u.z;
            root.style.marginBottom = u.w;
            // (And a class, for what has to give way to the narrower room: the base's plates, the room's title.)
            root.EnableInClassList("esquinas", Corner != Vector2.zero);
        }

        const string BleedName = "zona-segura-fondos";
        bool bleeding;
        struct Bled { public Rect At; public Color Colour; }
        static readonly System.Collections.Generic.List<Bled> bled = new System.Collections.Generic.List<Bled>();

        /// <summary>The least an element measures across an edge for its colour to go on past it (not an edge's line).</summary>
        const float BleedLeast = 12;

        /// <summary>
        /// The strips around a root kept in (the home bar's, the corners'): whatever touches the root's edge with a colour (a
        /// veil, a sheet, a bar) goes on over the strip to the screen's edge, as one more layer of that colour each, in their
        /// order; the world shows where nothing does. Every frame (a veil that fades in), down the elements at the edges only.
        /// </summary>
        void LateUpdate()
        {
            var u = Unsafe;
            // (Once more with nothing to keep clear of, after there was: the pictures laid out to the edges go back in.)
            if (u == Vector4.zero && !bleeding) return;
            bleeding = u != Vector4.zero;
            foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (doc == notice || doc.panelSettings == null) continue;
                var root = doc.rootVisualElement;
                if (root == null || !root.ClassListContains("touch")) continue;
                var strips = root.Q<VisualElement>(BleedName);
                if (strips == null)
                {
                    strips = new VisualElement { name = BleedName, pickingMode = PickingMode.Ignore };
                    strips.style.position = Position.Absolute;
                    strips.style.left = strips.style.top = 0;
                    strips.style.width = strips.style.height = 0;
                    root.Add(strips);
                }
                bled.Clear();
                var all = root.worldBound;
                if (all.width > 0 && all.height > 0) Bleed(root, all, all, 1, strips, u);
                while (strips.childCount < bled.Count)
                {
                    var layer = new VisualElement { pickingMode = PickingMode.Ignore };
                    layer.style.position = Position.Absolute;
                    strips.Add(layer);
                }
                for (var i = 0; i < strips.childCount; i++)
                {
                    var layer = strips[i];
                    var on = i < bled.Count;
                    var shown = layer.style.display != DisplayStyle.None;
                    if (on != shown) layer.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                    if (!on) continue;
                    var at = bled[i].At;
                    if (layer.style.left.value.value != at.x) layer.style.left = at.x;
                    if (layer.style.top.value.value != at.y) layer.style.top = at.y;
                    if (layer.style.width.value.value != at.width) layer.style.width = at.width;
                    if (layer.style.height.value.value != at.height) layer.style.height = at.height;
                    if (layer.style.backgroundColor.value != bled[i].Colour) layer.style.backgroundColor = bled[i].Colour;
                }
            }
        }

        /// <summary>The layers for e's children: each one's part inside the lists it is in (clip), where it touches the root's edges (all), out to the screen's.</summary>
        static void Bleed(VisualElement e, Rect all, Rect clip, float opacity, VisualElement strips, Vector4 u)
        {
            for (var i = 0; i < e.hierarchy.childCount; i++)
            {
                var c = e.hierarchy[i];
                if (c == strips) continue;
                var style = c.resolvedStyle;
                if (style.display == DisplayStyle.None || style.visibility == Visibility.Hidden) continue;
                var b = c.worldBound;
                if (float.IsNaN(b.width) || float.IsNaN(b.height)) continue;
                var x0 = Mathf.Max(b.xMin, clip.xMin); var x1 = Mathf.Min(b.xMax, clip.xMax);
                var y0 = Mathf.Max(b.yMin, clip.yMin); var y1 = Mathf.Min(b.yMax, clip.yMax);
                if (x1 - x0 <= 0 || y1 - y0 <= 0) continue;
                // A picture stretched over the whole screen with nothing in it (the start's veil, its darker edges) cannot go on
                // as a colour: it is itself laid out to the screen's edges.
                if (c.hierarchy.childCount == 0 && style.position == Position.Absolute && !style.backgroundImage.IsEmpty()
                    && x0 <= all.xMin + 1 && x1 >= all.xMax - 1 && y0 <= all.yMin + 1 && y1 >= all.yMax - 1)
                {
                    if (c.style.left.value.value != -u.x) c.style.left = -u.x;
                    if (c.style.top.value.value != -u.y) c.style.top = -u.y;
                    if (c.style.right.value.value != -u.z) c.style.right = -u.z;
                    if (c.style.bottom.value.value != -u.w) c.style.bottom = -u.w;
                    continue;
                }
                var left = u.x > 0 && x0 <= all.xMin + 1; var right = u.z > 0 && x1 >= all.xMax - 1;
                var top = u.y > 0 && y0 <= all.yMin + 1; var foot = u.w > 0 && y1 >= all.yMax - 1;
                if (!left && !right && !top && !foot) continue;
                var o = opacity * style.opacity;
                // (Nor a button that touches the edge, a tab at the foot: its colour is its own shape.)
                if (o <= 0.004f || c is Button) continue;
                var colour = style.backgroundColor;
                colour.a *= o;
                if (colour.a > 0.004f)
                {
                    // (In the root's own coordinates: the strips' element sits at its corner.)
                    var wide = x1 - x0 >= BleedLeast; var tall = y1 - y0 >= BleedLeast;
                    var lx = left && wide; var rx = right && wide; var ty = top && tall; var fy = foot && tall;
                    var ax = (lx ? -u.x : x0 - all.xMin); var bx = (rx ? all.width + u.z : x1 - all.xMin);
                    if (ty) bled.Add(new Bled { At = new Rect(ax, -u.y, bx - ax, u.y), Colour = colour });
                    if (fy) bled.Add(new Bled { At = new Rect(ax, all.height, bx - ax, u.w), Colour = colour });
                    if (lx) bled.Add(new Bled { At = new Rect(-u.x, y0 - all.yMin, u.x, y1 - y0), Colour = colour });
                    if (rx) bled.Add(new Bled { At = new Rect(all.width, y0 - all.yMin, u.z, y1 - y0), Colour = colour });
                }
                // (A list cuts what scrolls out of it; anything else may hang out of its parent, as the map's sheet out of the base's view.)
                Bleed(c, all, c is ScrollView ? new Rect(x0, y0, x1 - x0, y1 - y0) : clip, o, strips, u);
            }
        }

        /// <summary>
        /// A Duo closed (its outer screen) or any screen too small: over everything, to open it (Lore's words). The game goes
        /// on underneath (for the room, as one with the game out of sight); the fingers on it are the notice's.
        /// </summary>
        void Notice()
        {
            if (touchPanel == null || room == Vector2.zero) return;
            var small = Mathf.Min(room.x, room.y) < TooSmall;
            if (notice == null)
            {
                if (!small) return;
                var o = new GameObject("Aviso del Duo cerrado");
                o.transform.SetParent(transform, false);
                notice = o.AddComponent<UIDocument>();
                notice.panelSettings = touchPanel;
                notice.sortingOrder = 10000;
                var root = notice.rootVisualElement;
                root.AddToClassList("touch");
                var veil = new VisualElement { name = "duo-cerrado" };
                veil.style.position = Position.Absolute;
                veil.style.left = veil.style.top = veil.style.right = veil.style.bottom = 0;
                veil.style.backgroundColor = new Color(0.04f, 0.05f, 0.06f, 1f);
                veil.style.alignItems = Align.Center;
                veil.style.justifyContent = Justify.Center;
                var words = new Label(Text);
                words.style.maxWidth = Length.Percent(80);
                words.style.whiteSpace = WhiteSpace.Normal;
                words.style.unityTextAlign = TextAnchor.MiddleCenter;
                words.style.fontSize = 22;
                words.style.color = new Color(0.93f, 0.91f, 0.86f);
                veil.Add(words);
                root.Add(veil);
                Debug.Log($"[táctil] pantalla pequeña: {room.x:0} × {room.y:0}: el aviso");
            }
            notice.rootVisualElement.style.display = small ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>The notice's words (Lore, .dev-snapshots/lore/TEXTOS-TACTILES.md).</summary>
        public const string Text = "Abre el teléfono para jugar: Bastion necesita la pantalla grande.";
    }
}
