using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bastion.Client.Units
{
    /// <summary>
    /// A unique weapon's paint (0.14.27, Arturo: «armas visualmente especiales»): the parts of its model painted one colour
    /// of its pack's atlas, in another (WeaponArt.paint: "from>to", #rrggbb without the #; "from>to@a,b": only between a
    /// and b along the model, metres from its origin, barrel forward). Synty's models take each part's
    /// colour from a cell of one shared texture, so a part is the vertices whose place in it is of that colour: those are
    /// sent to a patch of the new colour, in a copy of the texture that only this weapon draws with.
    /// </summary>
    public static class WeaponPaint
    {
        const int Side = 512, Patch = 16;
        /// <summary>How far from a rule's colour a part's may be (red, green and blue, 0–255, the largest).</summary>
        const int Near = 14;

        static readonly Dictionary<Texture, Color32[]> pixels = new Dictionary<Texture, Color32[]>();
        static readonly Dictionary<string, (Material material, Dictionary<Mesh, Mesh> meshes)> made = new Dictionary<string, (Material, Dictionary<Mesh, Mesh>)>();

        /// <summary>(In the editor a mesh is read whatever its import says.)</summary>
        static bool Readable(Mesh m) => m.isReadable || Application.isEditor;

        static Texture TextureOf(Material m)
        {
            if (m == null) return null;
            foreach (string name in m.GetTexturePropertyNames())
                if (m.GetTexture(name) is Texture t && t != null) return t;
            return null;
        }

        /// <summary>A texture's colours, Side × Side (drawn into a target and read back: Synty's aren't readable).</summary>
        static Color32[] Pixels(Texture t)
        {
            if (pixels.TryGetValue(t, out var p)) return p;
            var target = RenderTexture.GetTemporary(Side, Side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            var filter = t.filterMode;
            t.filterMode = FilterMode.Point;
            Graphics.Blit(t, target);
            t.filterMode = filter;
            RenderTexture.active = target;
            var copy = new Texture2D(Side, Side, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, Side, Side), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);
            p = copy.GetPixels32();
            if (Application.isPlaying) UnityEngine.Object.Destroy(copy);
            else UnityEngine.Object.DestroyImmediate(copy);
            return pixels[t] = p;
        }

        static Color32 At(Color32[] p, Vector2 uv)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.x, 1) * Side), 0, Side - 1), y = Mathf.Clamp(Mathf.FloorToInt(Mathf.Repeat(uv.y, 1) * Side), 0, Side - 1);
            return p[y * Side + x];
        }

        static Color32 Hex(string h) => new Color32(Convert.ToByte(h.Substring(0, 2), 16), Convert.ToByte(h.Substring(2, 2), 16), Convert.ToByte(h.Substring(4, 2), 16), 255);

        static (Color32 from, Color32 to, float a, float b) Rule(string rule)
        {
            var along = rule.Split('@');
            var colours = along[0].Split('>');
            var span = along.Length > 1 ? along[1].Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : new[] { -1e9f, 1e9f };
            return (Hex(colours[0]), Hex(colours[1]), span[0], span[1]);
        }

        static int Far(Color32 a, Color32 b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));

        /// <summary>A weapon's model just made, painted as its art says (nothing without paint; a mesh that can't be read stays as it is).</summary>
        public static void Apply(Transform model, string fbx, string[] paint)
        {
            if (paint == null || paint.Length == 0) return;
            var rules = paint.Select(Rule).ToList();
            string key = fbx + "|" + string.Join(",", paint);
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<Renderer>();
                var mesh = filter.sharedMesh;
                var texture = TextureOf(renderer != null ? renderer.sharedMaterial : null);
                if (mesh == null || texture == null) continue;
                string mine = key + "|" + texture.GetInstanceID();
                if (!made.TryGetValue(mine, out var kit) || kit.material == null)
                {
                    // The copy of its texture, a patch of each new colour along its top edge... wherever no vertex of the
                    // model is (the copy is this weapon's alone): the first free cells of a grid of patches.
                    var p = (Color32[])Pixels(texture).Clone();
                    var used = new HashSet<int>();
                    foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                        if (f.sharedMesh != null && Readable(f.sharedMesh))
                            foreach (var uv in f.sharedMesh.uv) used.Add(Mathf.FloorToInt(Mathf.Repeat(uv.y, 1) * Side) / Patch * (Side / Patch) + Mathf.FloorToInt(Mathf.Repeat(uv.x, 1) * Side) / Patch);
                    int cell = 0;
                    var places = new Vector2[rules.Count];
                    for (int i = 0; i < rules.Count; i++)
                    {
                        while (used.Contains(cell)) cell++;
                        int cx = cell % (Side / Patch), cy = cell / (Side / Patch);
                        for (int y = 0; y < Patch; y++)
                            for (int x = 0; x < Patch; x++) p[(cy * Patch + y) * Side + cx * Patch + x] = rules[i].to;
                        places[i] = new Vector2((cx + 0.5f) * Patch / Side, (cy + 0.5f) * Patch / Side);
                        cell++;
                    }
                    var copy = new Texture2D(Side, Side, TextureFormat.RGBA32, false) { name = texture.name + " (único)", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                    copy.SetPixels32(p);
                    copy.Apply(false, true);
                    var material = new Material(renderer.sharedMaterial) { name = renderer.sharedMaterial.name + " (único)" };
                    foreach (string name in material.GetTexturePropertyNames())
                        if (material.GetTexture(name) == texture) material.SetTexture(name, copy);
                    // (No glow of its own: a pack's material that lights itself with its texture would light the paint.)
                    if (material.HasProperty("_EmissionColor")) material.SetColor("_EmissionColor", Color.black);
                    material.DisableKeyword("_EMISSION");
                    kit = (material, new Dictionary<Mesh, Mesh>());
                    made[mine] = kit;
                    paintedPlaces[mine] = places;
                }
                if (!kit.meshes.TryGetValue(mesh, out var painted) || painted == null)
                {
                    if (!Readable(mesh)) continue;
                    var source = Pixels(texture);
                    var uvs = mesh.uv;
                    var points = mesh.vertices;
                    var spots = paintedPlaces[mine];
                    for (int i = 0; i < uvs.Length; i++)
                    {
                        var c = At(source, uvs[i]);
                        float z = model.InverseTransformPoint(filter.transform.TransformPoint(points[i])).z;
                        for (int r = 0; r < rules.Count; r++)
                            if (Far(c, rules[r].from) <= Near && z >= rules[r].a && z <= rules[r].b)
                            {
                                uvs[i] = spots[r];
                                break;
                            }
                    }
                    painted = UnityEngine.Object.Instantiate(mesh);
                    painted.name = mesh.name + " (único)";
                    painted.uv = uvs;
                    kit.meshes[mesh] = painted;
                }
                filter.sharedMesh = painted;
                renderer.sharedMaterial = kit.material;
            }
        }

        static readonly Dictionary<string, Vector2[]> paintedPlaces = new Dictionary<string, Vector2[]>();

        /// <summary>For the labs: each colour a model is painted with, how many vertices of it and where along the model they are ([pintura]).</summary>
        public static string Describe(Transform model)
        {
            var parts = new Dictionary<string, (int n, Vector3 min, Vector3 max)>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = filter.GetComponent<Renderer>();
                var texture = TextureOf(renderer != null ? renderer.sharedMaterial : null);
                var mesh = filter.sharedMesh;
                if (mesh == null || texture == null || !Readable(mesh)) return $"{filter.name}: not readable";
                var p = Pixels(texture);
                var uvs = mesh.uv;
                var points = mesh.vertices;
                for (int i = 0; i < uvs.Length; i++)
                {
                    var c = At(p, uvs[i]);
                    string hex = $"{c.r:x2}{c.g:x2}{c.b:x2}";
                    var at = model.InverseTransformPoint(filter.transform.TransformPoint(points[i]));
                    parts[hex] = parts.TryGetValue(hex, out var old) ? (old.n + 1, Vector3.Min(old.min, at), Vector3.Max(old.max, at)) : (1, at, at);
                }
            }
            return string.Join("; ", parts.OrderByDescending(k => k.Value.n).Select(k => FormattableString.Invariant($"{k.Key} ×{k.Value.n} z {k.Value.min.z:0.00}..{k.Value.max.z:0.00} y {k.Value.min.y:0.00}..{k.Value.max.y:0.00}")));
        }
    }
}
