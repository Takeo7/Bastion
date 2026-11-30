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
        static Vector4 Unsafe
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

        /// <summary>A screen's root inside the safe area: its margins, so that whatever it anchors to its edges comes in with it.</summary>
        static void KeepSafe(VisualElement root)
        {
            var u = Unsafe;
            root.style.marginLeft = u.x;
            root.style.marginTop = u.y;
            root.style.marginRight = u.z;
            root.style.marginBottom = u.w;
        }

        const string SkirtName = "zona-segura-pie";
        static readonly System.Collections.Generic.List<Color> found = new System.Collections.Generic.List<Color>();

        /// <summary>
        /// The strip under a root kept in (the home bar's): whatever fills the screen with a colour (a veil, a sheet) goes on
        /// down it, as one more layer of that colour each, in their order; the world shows where nothing fills. Every frame
        /// (a veil that fades in), down the elements that fill the root only (its width, and half its height down to its foot: not an edge's line).
        /// </summary>
        void LateUpdate()
        {
            var foot = Unsafe.w;
            if (foot <= 0) return;
            foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (doc == notice || doc.panelSettings == null) continue;
                var root = doc.rootVisualElement;
                if (root == null || !root.ClassListContains("touch")) continue;
                var skirt = root.Q<VisualElement>(SkirtName);
                if (skirt == null)
                {
                    skirt = new VisualElement { name = SkirtName, pickingMode = PickingMode.Ignore };
                    skirt.style.position = Position.Absolute;
                    skirt.style.left = skirt.style.right = 0;
                    skirt.style.top = Length.Percent(100);
                    root.Add(skirt);
                }
                skirt.style.height = foot;
                found.Clear();
                var all = root.worldBound;
                if (all.width > 0 && all.height > 0) Fills(root, all, 1, skirt);
                while (skirt.childCount < found.Count)
                {
                    var layer = new VisualElement { pickingMode = PickingMode.Ignore };
                    layer.style.position = Position.Absolute;
                    layer.style.left = layer.style.top = layer.style.right = layer.style.bottom = 0;
                    skirt.Add(layer);
                }
                for (var i = 0; i < skirt.childCount; i++)
                {
                    var layer = skirt[i];
                    var on = i < found.Count;
                    var shown = layer.style.display != DisplayStyle.None;
                    if (on != shown) layer.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                    if (on && layer.style.backgroundColor.value != found[i]) layer.style.backgroundColor = found[i];
                }
            }
        }

        static void Fills(VisualElement e, Rect all, float opacity, VisualElement skirt)
        {
            for (var i = 0; i < e.hierarchy.childCount; i++)
            {
                var c = e.hierarchy[i];
                if (c == skirt) continue;
                var style = c.resolvedStyle;
                if (style.display == DisplayStyle.None || style.visibility == Visibility.Hidden) continue;
                var b = c.worldBound;
                if (float.IsNaN(b.width) || b.xMin > all.xMin + 1 || b.xMax < all.xMax - 1 || b.height < all.height * 0.5f) continue;
                var o = opacity * style.opacity;
                if (o <= 0.004f) continue;
                var colour = style.backgroundColor;
                colour.a *= o;
                // (One that stops short of the foot is still looked into: the base's view ends over the tabs, the map's sheet in it goes on down.)
                if (colour.a > 0.004f && b.yMax >= all.yMax - 1) found.Add(colour);
                Fills(c, all, o, skirt);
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
