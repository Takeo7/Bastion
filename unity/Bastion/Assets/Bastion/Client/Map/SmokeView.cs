using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Client.Effects;
using Bastion.Client;
using Bastion.Client.Units;
using Bastion.Engine;
using UnityEngine;
using UnityEngine.Rendering;
using Grid = Bastion.Engine.Grid;

namespace Bastion.Client.Map
{
    /// <summary>
    /// The smoke a smoke grenade leaves (GameState.Smoke; Arturo, 29/11: «las granadas de humo deberñian hacer una zona de
    /// humo que bloquee la vision»): a cloud over every tile of each zone for as long as the rules keep it, thick up to a
    /// standing figure's shoulders and thinner over them, so that it hides what is in it and behind it from the game's
    /// cameras. Till now the grenade only puffed where it landed (Fx.Puffs, gone in 3 s) and the zone could not be seen.
    /// It follows the state on screen by itself (UnitViews' view, changed event by event): a cloud comes up when its zone
    /// appears and clears when it goes; nobody has to tell it. Particle FX's smoke sprite, unlit, as Fx's puffs.
    /// </summary>
    public sealed class SmokeView : MonoBehaviour
    {
        public static SmokeView Current { get; private set; }

        /// <summary>Seconds a cloud takes to come up, and to clear.</summary>
        const float Comes = 0.9f, Clears = 2.2f;
        /// <summary>The thick part: its sprites' heights over the floor (m), how big across (m) and how see-through.</summary>
        static readonly float[] Thick = { 0.5f, 1.15f };
        const float ThickSize = 1.9f, ThickOpacity = 0.62f;
        /// <summary>The thin top, over a figure's shoulders.</summary>
        const float ThinAt = 1.75f, ThinSize = 1.8f, ThinOpacity = 0.4f;
        /// <summary>Each sprite stands this far (m) towards the camera from its tile's middle: one on that tile is behind it, not half through it.</summary>
        const float Before = 0.55f;
        /// <summary>
        /// The smoke's colour, from its foot to its top (each sprite its own shade between, so that the cloud shows its
        /// lumps: all of one grey, unlit, they summed up to a flat white card), and how dark by night (Fx.NightPuff).
        /// </summary>
        static readonly Color Low = new Color32(0x86, 0x85, 0x82, 0xff), High = new Color32(0xc4, 0xc2, 0xbc, 0xff);
        const float Night = 0.45f;

        sealed class Puff
        {
            public Transform at;
            public Renderer renderer;
            public Vector3 home;
            public float size, opacity, roll, spin, phase;
            public Color colour;
        }

        sealed class Cloud
        {
            public GameObject holder;
            public readonly List<Puff> puffs = new List<Puff>();
            public float born;
            public float? gone;
        }

        readonly Dictionary<string, Cloud> clouds = new Dictionary<string, Cloud>();
        GameState map;
        int seen = -1;
        Material material;
        Mesh quad;
        Texture sprite;
        MaterialPropertyBlock block;

        public static SmokeView Make(Transform parent, GameState s)
        {
            var view = new GameObject("Humo").AddComponent<SmokeView>();
            view.transform.SetParent(parent, false);
            view.map = s;
            Current = view;
            return view;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            if (material != null) DestroyNow(material);
        }

        static void DestroyNow(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        static string KeyOf(SmokeCloud c) => $"{c.Pos.X},{c.Pos.Y},{c.Pos.Z},{c.Radius:0.##}";

        /// <summary>
        /// The tiles a cloud covers: within its radius of where it landed and in the same space, as the rules count who is
        /// in it (Aim's «Humo»); not the walls, nor where there is no floor.
        /// </summary>
        public static IEnumerable<Pos> TilesOf(GameState s, SmokeCloud c)
        {
            int r = (int)Math.Ceiling(c.Radius);
            for (int y = c.Pos.Y - r; y <= c.Pos.Y + r; y++)
                for (int x = c.Pos.X - r; x <= c.Pos.X + r; x++)
                {
                    if (!Grid.InBounds(s, x, y)) continue;
                    var p = new Pos { X = x, Y = y, Z = c.Pos.Z };
                    if (Grid.Distance(c.Pos, p) > c.Radius) continue;
                    var kind = Grid.KindAt(s, p);
                    if (kind == null || kind == TileKinds.Wall || !Grid.SameSpace(s, c.Pos, p)) continue;
                    yield return p;
                }
        }

        void Update()
        {
            var s = UnitViews.Current?.State ?? map;
            if (s == null) return;
            var smoke = s.Smoke;
            int now = 17;
            if (smoke != null)
                foreach (var c in smoke) now = now * 31 + ((c.Pos.X * 397 ^ c.Pos.Y) * 397 ^ c.Pos.Z) * 397 + (int)(c.Radius * 100);
            if (now != seen)
            {
                seen = now;
                var wanted = new HashSet<string>();
                if (smoke != null)
                    foreach (var c in smoke)
                    {
                        string key = KeyOf(c);
                        wanted.Add(key);
                        if (clouds.TryGetValue(key, out var old) && old.gone == null) continue;
                        if (old != null) DestroyNow(old.holder);
                        clouds[key] = Raise(s, c, key);
                    }
                foreach (var pair in clouds)
                    if (!wanted.Contains(pair.Key) && pair.Value.gone == null) pair.Value.gone = Time.time;
            }
            if (clouds.Count == 0) return;
            var camera = Camera.main;
            var turn = camera != null ? camera.transform.rotation : Quaternion.identity;
            var towards = camera != null ? -camera.transform.forward : Vector3.zero;
            towards.y = 0;
            if (towards.sqrMagnitude > 1e-6f) towards.Normalize();
            float dim = Mood.IsNight ? Night : 1;
            List<string> over = null;
            foreach (var pair in clouds)
            {
                var cloud = pair.Value;
                float up = Mathf.SmoothStep(0, 1, (Time.time - cloud.born) / Comes);
                float left = cloud.gone is float t ? 1 - Mathf.Clamp01((Time.time - t) / Clears) : 1;
                if (left <= 0)
                {
                    (over ??= new List<string>()).Add(pair.Key);
                    continue;
                }
                foreach (var p in cloud.puffs)
                {
                    if (p.at == null) continue;
                    float time = Time.time;
                    // Rolling slowly on the spot, and spreading out as it clears.
                    var sway = new Vector3(Mathf.Sin(time * 0.31f + p.phase), Mathf.Sin(time * 0.23f + p.phase * 1.7f) * 0.4f, Mathf.Cos(time * 0.27f + p.phase * 0.6f)) * 0.14f;
                    p.at.position = p.home + sway + towards * Before + Vector3.up * (1 - left) * 0.5f;
                    p.at.rotation = turn * Quaternion.Euler(0, 0, p.roll + p.spin * time);
                    p.at.localScale = Vector3.one * p.size * Mathf.Lerp(0.35f, 1, up) * (1 + (1 - left) * 0.35f);
                    block.Clear();
                    if (sprite != null) block.SetTexture("_BaseMap", sprite);
                    block.SetColor("_BaseColor", new Color(p.colour.r * dim, p.colour.g * dim, p.colour.b * dim, p.opacity * up * left));
                    p.renderer.SetPropertyBlock(block);
                }
            }
            if (over != null)
                foreach (string key in over)
                {
                    DestroyNow(clouds[key].holder);
                    clouds.Remove(key);
                }
        }

        Cloud Raise(GameState s, SmokeCloud c, string key)
        {
            if (material == null)
            {
                var art = Resources.Load<FxArt>("FxArt");
                var shader = art != null && art.unlit != null ? art.unlit : Shader.Find("Bastion/FxUnlit");
                material = new Material(shader) { name = "Humo", renderQueue = 3000 };
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0);
                material.SetFloat("_Cull", (float)CullMode.Off);
                sprite = art != null ? art.smokeSprite : null;
                quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                block = new MaterialPropertyBlock();
            }
            // (In the editor's stills the clouds stand whole at once: there is no time to come up in.)
            var cloud = new Cloud { holder = new GameObject("Nube " + key), born = Application.isPlaying ? Time.time : -Comes };
            cloud.holder.transform.SetParent(transform, false);
            // Each cloud its own, but the same every time it is made (a still taken twice shows the same smoke).
            var dice = new System.Random(key.GetHashCode());
            float Rand(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            foreach (var p in TilesOf(s, c))
            {
                var foot = MapSpace.TileToWorld(s, p);
                void Add(float height, float size, float opacity)
                {
                    var o = new GameObject("humo");
                    o.transform.SetParent(cloud.holder.transform, false);
                    o.AddComponent<MeshFilter>().sharedMesh = quad;
                    var r = o.AddComponent<MeshRenderer>();
                    r.sharedMaterial = material;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    cloud.puffs.Add(new Puff
                    {
                        at = o.transform, renderer = r,
                        home = foot + new Vector3(Rand(-0.45f, 0.45f), height + Rand(-0.12f, 0.12f), Rand(-0.45f, 0.45f)),
                        colour = Color.Lerp(Low, High, Mathf.Clamp01(height / ThinAt + Rand(-0.25f, 0.25f))),
                        size = size * Rand(0.9f, 1.15f), opacity = opacity, roll = Rand(0, 360), spin = Rand(-4, 4), phase = Rand(0, 6.28f),
                    });
                }
                foreach (float h in Thick)
                    for (int k = 0; k < 2; k++) Add(h, ThickSize, ThickOpacity);
                Add(ThinAt, ThinSize, ThinOpacity);
            }
            // (On an upper floor: hidden with its storey, as a molotov's fire there.)
            Cutaway.Current?.TrackAt(cloud.holder, c.Pos);
            return cloud;
        }
    }
}
