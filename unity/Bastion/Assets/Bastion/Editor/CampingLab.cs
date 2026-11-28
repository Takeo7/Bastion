using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Bastion.EditorTools
{
    /// <summary>
    /// The camping (runs, H9 §5; .dev-snapshots/arte/unity/runs/camping/): what Apocalypse's mobile homes are made of, to
    /// fit them to the engine's caravans (their parts, sizes, floor, door and windows), with pictures of each.
    /// </summary>
    public static class CampingLab
    {
        static readonly string[] Trailers =
        {
            "Assets/Synty/PolygonApocalypse/Prefabs/Buildings/SM_Bld_Trailer_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Buildings/SM_Bld_Trailer_02.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Buildings/SM_Bld_Trailer_Damaged_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Buildings/SM_Bld_Trailer_Damaged_02.prefab",
        };

        /// <summary>
        /// Each mobile home's parts (their boxes in the prefab's metres, vertices, materials), the pieces of its glass and of
        /// its inside (each island's box), the heights its up-facing surfaces stand at (its floor), and pictures from above
        /// (whole, inside only) and from each side into BASTION_OUT.
        ///   unity/tools/unity.sh -executeMethod Bastion.EditorTools.CampingLab.Remolques -quit
        /// </summary>
        public static void Remolques()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MapLab.Lighting(true);
            string folder = Environment.GetEnvironmentVariable("BASTION_OUT");
            if (folder != null) Directory.CreateDirectory(folder);
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200;
            foreach (string path in Trailers)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.Log($"[camping] missing {path}");
                    continue;
                }
                string name = Path.GetFileNameWithoutExtension(path);
                var made = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                made.transform.position = Vector3.zero;
                var whole = new Bounds();
                bool first = true;
                foreach (var f in made.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = f.sharedMesh;
                    if (mesh == null) continue;
                    var r = f.GetComponent<MeshRenderer>();
                    var box = r != null ? r.bounds : new Bounds();
                    if (first) whole = box;
                    else whole.Encapsulate(box);
                    first = false;
                    int tris = 0;
                    for (int k = 0; k < mesh.subMeshCount; k++) tris += (int)mesh.GetIndexCount(k) / 3;
                    Debug.Log($"[camping] {name}/{f.name}: mesh {mesh.name}, at {f.transform.localPosition:F3} turned {f.transform.localEulerAngles:F1} scaled {f.transform.localScale:F2}; box {box.min:F2}–{box.max:F2}; {mesh.vertexCount} vertices, {tris} triangles, {mesh.subMeshCount} submeshes, readable {mesh.isReadable}; materials {string.Join(", ", r != null ? r.sharedMaterials.Select(m => m != null ? m.name + " [" + m.shader.name + "]" : "null") : new string[0])}");
                    // (In the editor, out of play, a mesh is read whether it is marked readable or not.)
                    if (mesh.vertices.Length == 0) continue;
                    var islands = Islands(mesh, f.transform.localToWorldMatrix);
                    if (f.name.Contains("Glass") || f.name.Contains("Interior") || islands.Count <= 40)
                        foreach (var (b, n) in islands.OrderBy(i => i.box.center.z).ThenBy(i => i.box.center.x))
                            Debug.Log($"[camping]   {f.name} island: {b.min:F2}–{b.max:F2} ({n} triangles)");
                    // What faces up and how much of it stands at each height (10 cm steps): the floor stands out.
                    var heights = new SortedDictionary<int, float>();
                    var v = mesh.vertices;
                    var m = f.transform.localToWorldMatrix;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var ix = mesh.GetTriangles(s);
                        for (int t = 0; t < ix.Length; t += 3)
                        {
                            Vector3 a = m.MultiplyPoint3x4(v[ix[t]]), b = m.MultiplyPoint3x4(v[ix[t + 1]]), c = m.MultiplyPoint3x4(v[ix[t + 2]]);
                            var cross = Vector3.Cross(b - a, c - a);
                            if (cross.magnitude < 1e-6f || cross.normalized.y < 0.95f) continue;
                            int h = Mathf.RoundToInt((a.y + b.y + c.y) / 3 * 10);
                            heights[h] = (heights.TryGetValue(h, out float had) ? had : 0) + cross.magnitude / 2;
                        }
                    }
                    Debug.Log($"[camping]   {f.name} up-facing area by height: {string.Join(" ", heights.Where(kv => kv.Value > 0.3f).Select(kv => $"{kv.Key / 10f:0.0}m:{kv.Value:0.0}"))}");
                }
                Debug.Log($"[camping] {name}: whole box {whole.min:F2}–{whole.max:F2}, size {whole.size:F2}");
                if (folder != null)
                {
                    var middle = whole.center;
                    float half = Mathf.Max(whole.size.x, whole.size.z) / 2 + 0.5f;
                    void Shot(string view, Vector3 from, Vector3 up, float size, float aspect)
                    {
                        camera.transform.position = middle + from * 30;
                        camera.transform.rotation = Quaternion.LookRotation(-from, up);
                        camera.orthographicSize = size;
                        int h = 900, w = Mathf.RoundToInt(h * aspect);
                        Shots.Render(camera, w, h, null);
                        Shots.Render(camera, w, h, Path.Combine(folder, $"{name}-{view}.png"));
                    }
                    Shot("arriba", Vector3.up, Vector3.forward, half, whole.size.x / whole.size.z + 0.1f);
                    Shot("este", Vector3.right, Vector3.up, Mathf.Max(whole.size.y, 3) / 2 + 0.3f, (whole.size.z + 1) / (Mathf.Max(whole.size.y, 3) + 0.6f));
                    Shot("oeste", Vector3.left, Vector3.up, Mathf.Max(whole.size.y, 3) / 2 + 0.3f, (whole.size.z + 1) / (Mathf.Max(whole.size.y, 3) + 0.6f));
                    Shot("sur", Vector3.back, Vector3.up, Mathf.Max(whole.size.y, 3) / 2 + 0.3f, (whole.size.x + 1) / (Mathf.Max(whole.size.y, 3) + 0.6f));
                    // The inside alone: the shell, its glass and skirt off.
                    foreach (var t in made.GetComponentsInChildren<MeshRenderer>(true))
                        if (!t.name.Contains("Interior")) t.enabled = false;
                    Shot("dentro", Vector3.up, Vector3.forward, half, whole.size.x / whole.size.z + 0.1f);
                    Shot("dentro-este", (Vector3.right * 0.6f + Vector3.up).normalized, Vector3.up, half * 0.7f, 1.6f);
                    Shot("dentro-oeste", (Vector3.left * 0.6f + Vector3.up).normalized, Vector3.up, half * 0.7f, 1.6f);
                }
                UnityEngine.Object.DestroyImmediate(made);
            }
        }

        /// <summary>
        /// The two mobile homes the game draws cut through from above at BASTION_CORTE metres (2.4; what is higher is left
        /// out: a plan of their walls, doors and inside), whole and the shell alone, and each seen from its door's side
        /// close, into BASTION_OUT.
        ///   unity/tools/unity.sh -executeMethod Bastion.EditorTools.CampingLab.Cortes -quit
        /// </summary>
        public static void Cortes()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MapLab.Lighting(true);
            string folder = Environment.GetEnvironmentVariable("BASTION_OUT") ?? throw new ArgumentException("BASTION_OUT is missing");
            Directory.CreateDirectory(folder);
            float at = float.TryParse(Environment.GetEnvironmentVariable("BASTION_CORTE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float c) ? c : 2.4f;
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            foreach (string path in Trailers.Take(2))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                var made = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                made.transform.position = Vector3.zero;
                foreach (bool shellOnly in new[] { false, true })
                {
                    foreach (var r in made.GetComponentsInChildren<MeshRenderer>(true))
                        r.enabled = !r.name.Contains("Skirt") && (!shellOnly || !r.name.Contains("Interior"));
                    camera.orthographic = true;
                    camera.orthographicSize = 6.6f;
                    camera.nearClipPlane = 0.01f;
                    camera.farClipPlane = 20;
                    camera.transform.position = new Vector3(0, at, 0);
                    camera.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                    Shots.Render(camera, 600, 1320, null);
                    Shots.Render(camera, 600, 1320, Path.Combine(folder, $"{name}-corte{(shellOnly ? "-casco" : "")}.png"));
                }
                // Its door's side close, a man's height up, the shell and glass alone.
                foreach (var r in made.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = !r.name.Contains("Skirt") && !r.name.Contains("Interior");
                camera.orthographic = false;
                camera.fieldOfView = 60;
                camera.nearClipPlane = 0.05f;
                camera.farClipPlane = 100;
                foreach (int side in new[] { -1, 1 })
                {
                    camera.transform.position = new Vector3(side * 7.5f, 1.8f, 0);
                    camera.transform.LookAt(new Vector3(0, 1.6f, 0));
                    Shots.Render(camera, 1600, 700, null);
                    Shots.Render(camera, 1600, 700, Path.Combine(folder, $"{name}-lado{(side < 0 ? "-x" : "+x")}.png"));
                }
                UnityEngine.Object.DestroyImmediate(made);
            }
        }

        /// <summary>
        /// The camping's other models (its marks: tents, chairs, sleeping bags, toilets, washing lines, coolers, the fire):
        /// each prefab's box as it stands (metres; its front, the side its doorway or seat looks to, by eye in the pictures).
        ///   BASTION_PREFABS=path,… unity/tools/unity.sh -executeMethod Bastion.EditorTools.CampingLab.Medidas -quit
        /// </summary>
        public static void Medidas()
        {
            foreach (string item in (Environment.GetEnvironmentVariable("BASTION_PREFABS") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string path = item.Trim().StartsWith("Assets/") ? item.Trim() : $"Assets/Synty/{item.Trim()}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.Log($"[camping] missing {path}");
                    continue;
                }
                var made = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                made.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var renderers = made.GetComponentsInChildren<Renderer>();
                var box = renderers.Length > 0 ? renderers[0].bounds : new Bounds();
                foreach (var r in renderers.Skip(1)) box.Encapsulate(r.bounds);
                Debug.Log($"[camping] {Path.GetFileNameWithoutExtension(path)}: box {box.min:F2}–{box.max:F2}, size {box.size:F2}, {renderers.Length} renderers ({string.Join(", ", renderers.Select(r => r.name))})");
                UnityEngine.Object.DestroyImmediate(made);
            }
        }

        /// <summary>
        /// The tents (0.14.16, cuadro 188: searched, they are drawn open): each one's box, pictures from its four sides, from
        /// above and from the game's slant into BASTION_OUT, and its outline at its middle each way (the furthest out its
        /// mesh reaches at each height, 10 cm steps, within a fifth of its width of its middle): where its door is and how
        /// its front leans.
        ///   BASTION_OUT=… unity/tools/unity.sh -executeMethod Bastion.EditorTools.CampingLab.Tiendas -quit
        /// </summary>
        public static void Tiendas()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            MapLab.Lighting(true);
            string folder = Environment.GetEnvironmentVariable("BASTION_OUT") ?? throw new ArgumentException("BASTION_OUT is missing");
            Directory.CreateDirectory(folder);
            var camera = new GameObject("Shot camera").AddComponent<Camera>();
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.72f, 0.78f, 0.86f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 200;
            foreach (string path in Drawn.Where(p => p.Contains("Tent")))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                var made = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                made.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var renderers = made.GetComponentsInChildren<Renderer>();
                var box = renderers[0].bounds;
                foreach (var r in renderers.Skip(1)) box.Encapsulate(r.bounds);
                Debug.Log($"[tiendas] {name}: box {box.min:F2}–{box.max:F2}, size {box.size:F2}");
                foreach (var (label, way, across) in new[] { ("+z", Vector3.forward, Vector3.right), ("-z", Vector3.back, Vector3.right), ("+x", Vector3.right, Vector3.forward), ("-x", Vector3.left, Vector3.forward) })
                {
                    var far = new SortedDictionary<int, float>();
                    foreach (var f in made.GetComponentsInChildren<MeshFilter>())
                    {
                        var m = f.transform.localToWorldMatrix;
                        var v = f.sharedMesh.vertices;
                        var ix = f.sharedMesh.triangles;
                        for (int t = 0; t < ix.Length; t += 3)
                            for (int e = 0; e < 3; e++)
                            {
                                Vector3 a = m.MultiplyPoint3x4(v[ix[t + e]]), b = m.MultiplyPoint3x4(v[ix[t + (e + 1) % 3]]);
                                for (int n = 0; n <= 8; n++)
                                {
                                    var p = Vector3.Lerp(a, b, n / 8f) - box.center;
                                    if (Mathf.Abs(Vector3.Dot(p, across)) > 0.2f * Mathf.Abs(Vector3.Dot(box.size, across))) continue;
                                    int h = Mathf.RoundToInt((p.y + box.center.y) * 10);
                                    float d = Vector3.Dot(p, way);
                                    if (!far.TryGetValue(h, out float had) || d > had) far[h] = d;
                                }
                            }
                    }
                    Debug.Log($"[tiendas]   {label} from its middle, by height: {string.Join(" ", far.Select(kv => $"{kv.Key / 10f:0.0}:{kv.Value:0.00}"))}");
                }
                float tall = Mathf.Max(box.size.y, 2) + 0.6f, wide = Mathf.Max(box.size.x, box.size.z) + 1;
                void Shot(string view, Vector3 from, Vector3 up)
                {
                    camera.transform.position = box.center + from.normalized * 40;
                    camera.transform.rotation = Quaternion.LookRotation(-from.normalized, up);
                    camera.orthographicSize = Mathf.Max(tall, wide * 0.6f) / 2;
                    Shots.Render(camera, 900, 700, null);
                    Shots.Render(camera, 900, 700, Path.Combine(folder, $"{name}{view}.png"));
                }
                Shot("+z", Vector3.forward, Vector3.up);
                Shot("-z", Vector3.back, Vector3.up);
                Shot("+x", Vector3.right, Vector3.up);
                Shot("-x", Vector3.left, Vector3.up);
                Shot("-arriba", Vector3.up, Vector3.forward);
                Shot("-juego", new Vector3(0.7f, 1, 0.7f), Vector3.up);
                // Its door shut (MapBuilder.TentDoors), the model's middle where Whole puts it.
                made.transform.position = new Vector3(-box.center.x, -box.min.y, -box.center.z);
                var holder = new GameObject(name + " (cerrada)");
                made.transform.SetParent(holder.transform, true);
                box.center += made.transform.position;
                Debug.Log($"[tiendas]   door shut: {(Bastion.Client.Map.MapBuilder.ShutDoor(holder, name) != null ? "made" : "none")}");
                Shot("-cerrada+z", Vector3.forward, Vector3.up);
                Shot("-cerrada-juego", new Vector3(0.7f, 1, 0.7f), Vector3.up);
                Shot("-cerrada-juego2", new Vector3(-0.7f, 1, 0.7f), Vector3.up);
                Shot("-cerrada-atras", new Vector3(0.5f, 1, -0.8f), Vector3.up);
                UnityEngine.Object.DestroyImmediate(holder);
                UnityEngine.Object.DestroyImmediate(made);
            }
        }

        /// <summary>The prefabs the game's camping is drawn from (Map.Caravans, MapBuilder.CampScenery), in Resources/CaravanArt.asset.</summary>
        static readonly string[] Drawn =
        {
            Trailers[0], Trailers[1],
            // The camping's marks out of doors, the packs' prefabs whole (MapBuilder.CampScenery: their fronts +z, as Medidas
            // measured them; the toilets and the dead are MapArt's).
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Tent_Dome_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Tent_Long_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Sleeping_Bag_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Sleeping_Bag_Rolled_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Camp_Chair_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_WashingLine_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_FirePit_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Buildings/SM_Bld_Military_Tent_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Buildings/SM_Bld_Quarantine_Tent_01.prefab",
            "Assets/Synty/PolygonTown/Prefabs/Props/SM_Prop_Cooler_01.prefab",
            // The raiders' camp (G23.5): its fence of sandbags, its stash's crates on their pallets.
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Sandbag_Wall_02.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Pallet_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Crate_Open_03.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Barricade_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Barricade_04.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Barricade_Metal_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Barricade_Corrugated_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Barricade_Pallet_01.prefab",
            "Assets/Synty/PolygonApocalypse/Prefabs/Props/SM_Prop_Tire_Pile_01.prefab",
        };

        /// <summary>
        /// Makes Resources/CaravanArt.asset (Bastion.Client.Map.CaravanArt): the mobile homes the camping's caravans are drawn
        /// from and its marks' models, their FBX imported readable (the game reads the caravans' meshes into its own, and
        /// joins the rest as the catalog's: MapBuilder.Still). Run it again when they change:
        ///   unity/tools/unity.sh -executeMethod Bastion.EditorTools.CampingLab.MakeArt -quit
        /// </summary>
        public static void MakeArt()
        {
            const string asset = "Assets/Bastion/Client/Resources/CaravanArt.asset";
            var models = Drawn.Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToList();
            foreach (var model in models.Where(m => m != null))
                foreach (var f in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.sharedMesh == null || f.sharedMesh.isReadable) continue;
                    if (!(AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(f.sharedMesh)) is ModelImporter importer) || importer.isReadable) continue;
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                    Debug.Log($"[camping] readable: {importer.assetPath}");
                }
            var art = AssetDatabase.LoadAssetAtPath<Bastion.Client.Map.CaravanArt>(asset);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<Bastion.Client.Map.CaravanArt>();
                AssetDatabase.CreateAsset(art, asset);
            }
            var found = Enumerable.Range(0, Drawn.Length).Where(k => models[k] != null).ToList();
            art.names = found.Select(k => Path.GetFileNameWithoutExtension(Drawn[k])).ToArray();
            art.models = found.Select(k => models[k]).ToArray();
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log($"[camping] {asset}: {string.Join(", ", art.names)}" + (found.Count < Drawn.Length ? "; missing: " + string.Join(", ", Drawn.Where((d, k) => models[k] == null)) : ""));
        }

        /// <summary>A mesh's pieces that share no corner (welded by place, a millimetre), each one's box in the prefab and its triangles.</summary>
        static List<(Bounds box, int n)> Islands(Mesh mesh, Matrix4x4 m)
        {
            var v = mesh.vertices;
            var key = new int[v.Length];
            var at = new Dictionary<Vector3Int, int>();
            for (int k = 0; k < v.Length; k++)
            {
                var p = Vector3Int.RoundToInt(v[k] * 1000);
                if (!at.TryGetValue(p, out int id)) at[p] = id = at.Count;
                key[k] = id;
            }
            var parent = Enumerable.Range(0, at.Count).ToArray();
            int Find(int a)
            {
                while (parent[a] != a) a = parent[a] = parent[parent[a]];
                return a;
            }
            var tris = new List<int>();
            for (int s = 0; s < mesh.subMeshCount; s++) tris.AddRange(mesh.GetTriangles(s));
            for (int t = 0; t < tris.Count; t += 3)
            {
                int a = Find(key[tris[t]]), b = Find(key[tris[t + 1]]), c = Find(key[tris[t + 2]]);
                parent[b] = a;
                parent[Find(c)] = Find(a);
            }
            var boxes = new Dictionary<int, (Bounds box, int n)>();
            for (int t = 0; t < tris.Count; t += 3)
            {
                int root = Find(key[tris[t]]);
                for (int c = 0; c < 3; c++)
                {
                    var p = m.MultiplyPoint3x4(v[tris[t + c]]);
                    if (!boxes.TryGetValue(root, out var had)) had = (new Bounds(p, Vector3.zero), 0);
                    had.box.Encapsulate(p);
                    boxes[root] = (had.box, had.n + (c == 0 ? 1 : 0));
                }
            }
            return boxes.Values.ToList();
        }
    }
}
