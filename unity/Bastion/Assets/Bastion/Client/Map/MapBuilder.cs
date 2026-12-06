using System;
using System.Collections.Generic;
using System.Linq;
using Bastion.Engine;
using UnityEngine;

namespace Bastion.Client.Map
{
    /// <summary>
    /// Where a tile is in the world (docs/UNITY-ARTE.md §7): east +x, north +z, 1.5 m a tile; a floor's height its
    /// elevation (GameState.elev) or its storey (Pos.Z) times a storey, 2.3 tiles (0.10.1's coords.ts groundAt).
    /// </summary>
    public static class MapSpace
    {
        public const float Tile = 1.5f;
        public const float Storey = 2.3f * Tile;

        /// <summary>The middle of tile (x, y) on storey `level`, on its slab (no elevation: a building's storeys).</summary>
        public static Vector3 World(float x, float y, int level = 0) => new Vector3(x * Tile + Tile / 2, level * Storey, -(y * Tile + Tile / 2));

        /// <summary>The height of place p's floor: on storey z its slab; on the ground the tile's elevation.</summary>
        public static float FloorAt(GameState s, Pos p)
        {
            if (p.Z > 0) return p.Z * Storey;
            if (p.X < 0 || p.Y < 0 || p.X >= s.Width || p.Y >= s.Height) return 0;
            int i = p.Y * s.Width + p.X;
            return (s.Elev != null && i < s.Elev.Count ? s.Elev[i] : 0) * Storey;
        }

        /// <summary>The middle of place p's tile where one stands on it, `height` above.</summary>
        public static Vector3 TileToWorld(GameState s, Pos p, float height = 0)
        {
            var v = World(p.X, p.Y);
            v.y = FloorAt(s, p) + height;
            return v;
        }

        /// <summary>Where a unit on place p stands (unitViews.ts standAt): its tile's middle on its floor, or on the treads of a flight of stairs.</summary>
        public static Vector3 StandAt(GameState s, Pos p) => TileToWorld(s, p, StairLift(s, p));

        /// <summary>
        /// How high over its tile's floor a unit on place p stands (unitViews.ts stairLift): on the treads of a building's
        /// flight of stairs (engine Flights), else 0. Metres.
        /// </summary>
        public static float StairLift(GameState s, Pos p)
        {
            if (s == null || p == null || p.X < 0 || p.Y < 0 || p.X >= s.Width || p.Y >= s.Height) return 0;
            var on = Flights.FlightAt(s, new Pos { X = p.X, Y = p.Y, Z = p.Z });
            return on == null ? 0 : FlightHeight(on.Step + 0.5f, on.Flight.Tiles.Count);
        }

        /// <summary>
        /// How high the feet are over the floor of a flight of `n` tiles, `a` tiles up it from the back edge of its lowest
        /// tile (unitViews.ts flightHeight): half a riser over the treads' front edges, from its foot up to its landing's
        /// floor. Its treads as BuildingSurfaces lays them: nine for a flight of one tile, six a tile for longer ones.
        /// </summary>
        public static float FlightHeight(float a, int n)
        {
            int treads = n == 1 ? 9 : 6 * n;
            return Mathf.Clamp(a / n * Storey + Storey / (2 * treads), 0, Storey);
        }

        /// <summary>
        /// The game's camera (0.10.1's camera.ts; UI's CameraRig): 45° down (Arturo, 31/10, Ana's #12: 0.10.1's 52°), 40°
        /// of view, `distance` tiles from `target`, turned `yaw` degrees from the south (0.10.1 starts at 45°: from the
        /// south-east, looking north-west).
        /// </summary>
        public static void Aim(Camera camera, Vector3 target, float distance, float yaw = 45)
        {
            float d = distance * Tile;
            float pitch = 45 * Mathf.Deg2Rad;
            float h = Mathf.Cos(pitch) * d;
            camera.fieldOfView = 40;
            camera.transform.position = target + new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad) * h, Mathf.Sin(pitch) * d, -Mathf.Cos(yaw * Mathf.Deg2Rad) * h);
            camera.transform.LookAt(target);
        }

        /// <summary>
        /// From 0.10.1's frame to Unity's: there x east, y up, z south (the map's rows), in metres here; Unity's z is north.
        /// A matrix that places something in that frame, as Unity's.
        /// </summary>
        public static Matrix4x4 FromGame(Matrix4x4 game) => Matrix4x4.Scale(new Vector3(1, 1, -1)) * game;

        /// <summary>The tile under a point of the world (its x and y; the storey is the caller's).</summary>
        public static Vector2Int WorldToTile(Vector3 v) => new Vector2Int(Mathf.FloorToInt(v.x / Tile), Mathf.FloorToInt(-v.z / Tile));

        /// <summary>
        /// The tile a ray (the cursor's) meets on storey `level`'s slab, without colliders: the plane at that floor's
        /// height. On the ground, where elevation rises (a roof walked on), the first tile along the ray whose floor it is.
        /// </summary>
        public static bool Pick(GameState s, Ray ray, int level, out Pos place)
        {
            place = null;
            if (Mathf.Abs(ray.direction.y) < 1e-5f) return false;
            if (level > 0 || s.Elev == null || s.Elev.All(e => e == 0))
            {
                float t = (level * Storey - ray.origin.y) / ray.direction.y;
                if (t < 0) return false;
                var tile = WorldToTile(ray.origin + ray.direction * t);
                if (tile.x < 0 || tile.y < 0 || tile.x >= s.Width || tile.y >= s.Height) return false;
                place = new Pos { X = tile.x, Y = tile.y, Z = level };
                return true;
            }
            // From the highest floor down: the first whose height the ray meets over a tile of that elevation.
            foreach (int e in s.Elev.Distinct().OrderByDescending(e => e))
            {
                float t = (e * Storey - ray.origin.y) / ray.direction.y;
                if (t < 0) continue;
                var tile = WorldToTile(ray.origin + ray.direction * t);
                if (tile.x < 0 || tile.y < 0 || tile.x >= s.Width || tile.y >= s.Height) continue;
                if (s.Elev[tile.y * s.Width + tile.x] != e) continue;
                place = new Pos { X = tile.x, Y = tile.y, Z = 0 };
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// What each stage of a map's build takes (ms), logged once it is whole as «[carga] …» (MapView.Build): the city's mission
    /// loaded half a second slower in 0.12.20 (Gameplay, 10/11, BASTION_MEDIR=ciudad: its longest frame from 2.9–3.1 s to
    /// 3.6 s), and the map is most of that frame. Stages nest (the ground's frame, its river): each with its parts in
    /// brackets, and «rest» for what none of them took. A stage timed with no build begun counts for nothing.
    /// </summary>
    public static class MapLoad
    {
        sealed class Stage
        {
            public string Name;
            public double Ms;
            public readonly List<Stage> Parts = new List<Stage>();
        }

        sealed class Lap : IDisposable
        {
            readonly Stage stage;
            readonly double from;
            bool done;

            public Lap(Stage stage, double from)
            {
                this.stage = stage;
                this.from = from;
            }

            public void Dispose()
            {
                if (done || stage == null) return;
                done = true;
                stage.Ms += clock.Elapsed.TotalMilliseconds - from;
                open.Remove(stage);
            }
        }

        static Stage top;
        static readonly List<Stage> open = new List<Stage>();
        static readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        static readonly Lap Nothing = new Lap(null, 0);

        /// <summary>A map's build begins: the stages timed from now on go in its line.</summary>
        public static void Begin()
        {
            top = new Stage { Name = "" };
            open.Clear();
            open.Add(top);
            clock.Restart();
        }

        /// <summary>Stage `name` (of the one open now), timed till it is disposed: `using (MapLoad.Time("…"))`.</summary>
        public static IDisposable Time(string name)
        {
            if (top == null || open.Count == 0) return Nothing;
            var stage = open[open.Count - 1].Parts.FirstOrDefault(p => p.Name == name);
            if (stage == null) open[open.Count - 1].Parts.Add(stage = new Stage { Name = name });
            open.Add(stage);
            return new Lap(stage, clock.Elapsed.TotalMilliseconds);
        }

        /// <summary>The build's line (`what`: which map), and its stages forgotten.</summary>
        public static void End(string what)
        {
            if (top == null) return;
            double total = clock.Elapsed.TotalMilliseconds;
            top.Ms = total;
            Debug.Log($"[carga] map {what}: {Ms(total)} ms: {Parts(top)}");
            top = null;
            open.Clear();
        }

        static string Ms(double ms) => ms.ToString(ms < 10 ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture);

        static string Parts(Stage stage)
        {
            double rest = stage.Ms - stage.Parts.Sum(p => p.Ms);
            var parts = stage.Parts.Select(p => p.Parts.Count > 0 ? $"{p.Name} {Ms(p.Ms)} ({Parts(p)})" : $"{p.Name} {Ms(p.Ms)}");
            return string.Join(", ", rest >= 0.5 ? parts.Append($"rest {Ms(rest)}") : parts);
        }
    }

    /// <summary>
    /// The map from the state, 0.10.1's mapView.ts: the ground (UI's GroundView), the buildings in Synty's kit pieces
    /// (WallLayout, WallsView) with their floors, roofs and stairs (BuildingSurfaces), and the decor as Synty's props as
    /// 0.10.1 picked, turned and fitted them. `prefabOf` gives a prop's model by its Synty name.
    /// </summary>
    public sealed partial class MapBuilder
    {
        GameState s;
        /// <summary>
        /// The tiles searched as they were drawn last (GameState.Searched then). The state the map was built from may be
        /// the game's own, changed in place as its events go (UI's view): by the first Update its list already had what was
        /// searched since, and the furniture searched then stayed as it was (UI's U15, 18/11).
        /// </summary>
        HashSet<int> searchedDrawn = new HashSet<int>();
        readonly Func<string, GameObject> prefabOf;
        readonly Func<string, Material> materialOf;
        readonly Transform root;
        /// <summary>Props asked for that have no model (a pack not imported, a name not found), once each.</summary>
        public readonly HashSet<string> Missing = new HashSet<string>();
        public int Placed { get; private set; }

        /// <summary>`prefabOf` gives a Synty model by its name, `materialOf` a Synty material by its (the cars' paints).</summary>
        public MapBuilder(GameState state, Transform root, Func<string, GameObject> prefabOf, Func<string, Material> materialOf = null)
        {
            s = state;
            searchedDrawn = new HashSet<int>(state.Searched ?? new List<int>());
            this.root = root;
            this.prefabOf = prefabOf;
            this.materialOf = materialOf;
        }

        /// <summary>
        /// A parked car's paint (0.10.1's CAR_PAINTS, playtest 20/10 #19: «todos los coches son rojos»): Apocalypse's own red,
        /// or its texture's alternates, two greys, a blue, an olive, a mustard. 0.10.1 repainted only the red texels with
        /// those colours; here the alternate's material whole, which is what they were taken from.
        /// </summary>
        static readonly string[] CarPaints = { null, "PolygonApocalypse_01_B", "PolygonApocalypse_01_C", "PolygonApocalypse_02_A", "PolygonApocalypse_03_A", "PolygonApocalypse_04_A" };

        /// <summary>The Synty materials the map asks `materialOf` for (the cars' paints, the containers' colours: MapArt.Atlases), for the game's catalog (MapCatalog).</summary>
        public static IEnumerable<string> MaterialsUsed => CarPaints.Concat(WholePaints.Values.SelectMany(p => p.paints)).Where(m => m != null).Concat(MapArt.Atlases.Values.Select(a => a.to));
        const string CarRed = "PolygonApocalypse_01_A";
        /// <summary>
        /// The whole cars' paints, by pack (Unity's own, Ana 28/10): the material their models come in, and its alternates
        /// (Synty's own: City's and Town's atlases, Apocalypse's vehicle sheets), one of them by the car's tile; without, all
        /// of a pack came in the same blue. Not City's and Town's lime green and orange (_03_C, _01_B) nor Apocalypse's purple
        /// (Vehicle_04): too loud for a town left behind (Gameplay 28/10).
        /// </summary>
        static readonly Dictionary<string, (string from, string[] paints)> WholePaints = new Dictionary<string, (string, string[])>
        {
            ["city"] = ("PolygonCity_01_A", new[] { null, "PolygonCity_01_C", "PolygonCity_02_A", "PolygonCity_02_B", "PolygonCity_03_A", "PolygonCity_04_A", "PolygonCity_04_B" }),
            ["town"] = ("PolygonTown_01_A", new[] { null, "PolygonTown_01_C", "PolygonTown_02_A", "PolygonTown_02_B", "PolygonTown_03_A", "PolygonTown_04_A", "PolygonTown_04_B" }),
            ["apocalypse"] = ("Vehicle_Standard_01", new[] { null, "Vehicle_01", "Vehicle_02", "Vehicle_03", "Vehicle_05", "Vehicle_06" }),
        };
        /// <summary>The patrol car's prop (MissionState.PoliceCar): City's, as the sabotage's siren car.</summary>
        const string PoliceCar = "sirenPolice";
        /// <summary>The street's wrecks (MapArt.json's carFront, 0.10.1's): the others are whole cars (Unity's own).</summary>
        static readonly HashSet<string> Wrecks = new HashSet<string> { "carWreck", "carRusted", "carSuv", "carOpen" };
        static readonly bool CarsLogged = Environment.GetEnvironmentVariable("BASTION_COCHES") == "1";

        /// <summary>
        /// A whole car left where it stands (Abandoned; cuadros 77 and 82: never a wreck's rust nor grass growing out of
        /// it): weeds by its wheels and leaves on its roof; and the filthy ones (`neglect` 2) down on a flat tyre, the wheel
        /// squashed and that corner sunk. Each its own by its tile, the same for both players.
        /// </summary>
        void Abandon(GameObject car, int ax, int ay, int neglect, string id = null)
        {
            float R(int salt) => MapArt.Hash(ax, ay, 60 + salt);
            var box = BoundsIn(car, car.transform);
            var scale = car.transform.lossyScale;
            GameObject On(string id, Vector3 local, float turn, float size)
            {
                var o = Place(car.transform.parent, id, car.transform.TransformPoint(local), turn);
                if (o == null) return null;
                o.transform.localScale *= size;
                o.transform.SetParent(car.transform, true);
                foreach (var r in o.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return o;
            }
            // (The weeds first, upright, before the car leans.)
            for (int n = 0; n < 4; n++)
                if (R(10 + n) < (neglect > 1 ? 0.85f : 0.5f))
                {
                    float sx = n % 2 == 0 ? -1 : 1, sz = n < 2 ? 0.32f : -0.3f;
                    On(R(14 + n) < 0.5f ? "tuft" : "tuftLow", new Vector3(box.center.x + sx * (box.extents.x + 0.05f / scale.x), box.min.y, box.center.z + sz * box.size.z), R(18 + n) * 360, neglect > 1 ? 1f : 0.8f);
                }
            if (R(1) < (neglect > 1 ? 0.8f : 0.4f)) On("leaves", new Vector3(box.center.x + (R(2) - 0.5f) * 0.3f * box.size.x, box.max.y - 0.02f / scale.y, box.center.z + (R(3) - 0.6f) * 0.2f * box.size.z), R(4) * 360, 0.6f);
            if (neglect < 2) return;
            // A flat tyre: its wheel squashed, the car down on that corner.
            bool left = R(6) < 0.5f, front = R(7) < 0.5f;
            string wheel = "_Wheel_" + (front ? "f" : "r") + (left ? "l" : "r");
            foreach (var part in car.GetComponentsInChildren<Transform>())
                if (part.name.EndsWith(wheel, StringComparison.OrdinalIgnoreCase))
                {
                    var up = part.InverseTransformDirection(Vector3.up);
                    int axis = Mathf.Abs(up.x) > Mathf.Abs(up.y) && Mathf.Abs(up.x) > Mathf.Abs(up.z) ? 0 : Mathf.Abs(up.y) > Mathf.Abs(up.z) ? 1 : 2;
                    var s = part.localScale;
                    s[axis] *= 0.55f;
                    part.localScale = s;
                }
            car.transform.rotation *= Quaternion.Euler(front ? 3.5f : -3.5f, 0, left ? 7f : -7f);
            car.transform.position += Vector3.down * 0.11f;
        }

        /// <summary>A car in paint `share` (0 to 1) of its own: a wreck's (CarPaints) or a whole one's by its pack (WholePaints).</summary>
        void Repaint(GameObject car, string id, float share, int neglect = 1)
        {
            string from = CarRed, paint;
            if (Wrecks.Contains(id)) paint = CarPaints[Mathf.FloorToInt(share * CarPaints.Length) % CarPaints.Length];
            else
            {
                var paints = WholePaintsOf(id);
                if (paints.Length == 0) return;
                paint = paints[Mathf.FloorToInt(share * paints.Length) % paints.Length];
                if (!PaintWhole(car, id, paint, materialOf, neglect)) Missing.Add($"{id} ({paint})");
                return;
            }
            if (paint == null || materialOf == null) return;
            var to = materialOf(paint);
            if (to == null)
            {
                Missing.Add($"{id} ({paint})");
                return;
            }
            foreach (var r in car.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++) if (mats[k] != null && mats[k].name.StartsWith(from)) mats[k] = to;
                r.sharedMaterials = mats;
            }
        }

        /// <summary>The paints whole car `id` comes in (null: its model's own), by its pack; none, not a whole car.</summary>
        public static string[] WholePaintsOf(string id) =>
            !Wrecks.Contains(id) && MapArt.Prop(id) is PropArt art && art.pack != null && WholePaints.TryGetValue(art.pack, out var whole) ? whole.paints : Array.Empty<string>();

        /// <summary>
        /// Whole cars worn (Bastion/Car, Gameplay 28/10: «parecen recién salidos del concesionario»): each paint's copy with
        /// its colour taken down and dust over it. Off, Synty's paint as it is (a lab's, to set them side by side).
        /// </summary>
        public static bool Worn = true;
        /// <summary>
        /// Whole cars left out for months (Arturo, 19/11, cuadro 76: «sanos, pero abandonados»: whole and plainly not a
        /// wreck, but not just parked): grime down their sides and more dust (Bastion/Car's _Grime), down on a flat tyre,
        /// leaves on the roof and weeds by the wheels (Thing). No dents nor broken panes: tried, they didn't read (cuadro 82,
        /// «sin golpes ni lunas»). BASTION_SIN_ABANDONO=1, as they were (a lab's «before»).
        /// </summary>
        public static bool Abandoned = Environment.GetEnvironmentVariable("BASTION_SIN_ABANDONO") != "1";
        static readonly Dictionary<(Material, int), Material> worn = new Dictionary<(Material, int), Material>();

        /// <summary>Whole car `car` (prop `id`) in paint `paint` (null: its own), worn; false if the paint isn't there.</summary>
        public static bool PaintWhole(GameObject car, string id, string paint, Func<string, Material> materialOf, int neglect = 1)
        {
            if (!(MapArt.Prop(id) is PropArt art) || art.pack == null || !WholePaints.TryGetValue(art.pack, out var whole)) return false;
            var to = paint != null && materialOf != null ? materialOf(paint) : null;
            if (paint != null && to == null) return false;
            foreach (var r in car.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                    if (mats[k] != null && mats[k].name.StartsWith(whole.from))
                    {
                        var own = to ?? mats[k];
                        mats[k] = Worn ? WornOf(own, neglect) : own;
                    }
                r.sharedMaterials = mats;
            }
            return true;
        }

        /// <summary>Paint `paint`'s worn copy (Kit/Car with its textures), made the first time.</summary>
        static Material WornOf(Material paint, int neglect = 1)
        {
            if (!Abandoned) neglect = 0;
            if (worn.TryGetValue((paint, neglect), out var m) && m != null) return m;
            m = KitMaterials.New(KitMaterials.Car, paint.name + " (gastado)");
            if (m == null) return paint;
            m.SetTexture("_BaseMap", paint.HasProperty("_Albedo_Map") ? paint.GetTexture("_Albedo_Map") : paint.mainTexture);
            var normals = paint.HasProperty("_Normal_Map") ? paint.GetTexture("_Normal_Map") : null;
            if (normals != null) m.SetTexture("_BumpMap", normals);
            m.SetFloat("_NormalAmount", normals != null && paint.HasProperty("_Normal_Amount") ? paint.GetFloat("_Normal_Amount") : 0);
            // (How long it has stood: 1 dirty, 2 filthy. Cuadro 77, «más abandonados».)
            if (neglect > 0)
            {
                m.SetFloat("_Grime", neglect > 1 ? 1f : 0.75f);
                // (No duller than the first proof's: its red and its green were at the edge of being told, Producto.)
                m.SetFloat("_Dull", 0.42f);
                m.SetFloat("_Dust", 1f);
            }
            return worn[(paint, neglect)] = m;
        }

        /// <summary>Each storey's objects (0 the ground: its floor, walls and decor; above, each slab and what is on it).</summary>
        public Transform[] Storeys { get; private set; } = Array.Empty<Transform>();
        /// <summary>The buildings' roofs, over each one's top storey.</summary>
        public Transform Roofs { get; private set; }

        Transform[] walls = Array.Empty<Transform>();
        BuildingPlan plan;
        WallsView wallsView;
        Transform[] props = Array.Empty<Transform>();
        /// <summary>The storeys' floors (with their stairs) and the decks of roofs one walks on, made again when a slab is blown through; the parapets.</summary>
        readonly List<GameObject> upper = new List<GameObject>();
        GameObject parapets;
        /// <summary>What the rooms have besides their cover (HomeFurnishing: rugs, lamps, chairs round a table…).</summary>
        readonly List<GameObject> furnished = new List<GameObject>();
        /// <summary>The wrecks whose headlights are left on by night (mapView.ts: one in four), in Unity's metres.</summary>
        readonly Dictionary<int, NightLights.Glow> headlights = new Dictionary<int, NightLights.Glow>();
        /// <summary>Each car drawn on the ground, by its anchor (its nose's tile), and its prop: for CarCopy.</summary>
        readonly Dictionary<int, (GameObject car, string id)> cars = new Dictionary<int, (GameObject, string)>();
        /// <summary>The cars drawn on the ground as they stand now, by their anchors (E-07's log of La Lata's way out).</summary>
        public IEnumerable<(int anchor, GameObject car)> Cars => cars.Where(kv => kv.Value.car != null).Select(kv => (kv.Key, kv.Value.car));
        /// <summary>The ground, its textures and marks (UI's GroundView: ground.ts).</summary>
        GroundView ground;
        /// <summary>
        /// The base's pieces, on its siege's map and on its own screen (BasePieces; null on any other map), and the map as
        /// the ground and the buildings see it: without what BasePieces draws (TerrainOf; the state itself with no base).
        /// </summary>
        PieceMap pieces;
        GameState terrain;

        /// <summary>The ground's cover kept off `tiles` (indices: GroundView.ClearCover), made again where that changed.</summary>
        public void ClearCover(IReadOnlyCollection<int> tiles) => ground?.ClearCover(tiles);
        /// <summary>The pieces as drawn, and each one's look (BasePieces.PieceKey) when they were: drawn again when one changes.</summary>
        readonly List<GameObject> pieceArt = new List<GameObject>();
        string piecesDrawn;
        /// <summary>What the base's pieces put where, as last drawn (0.10.1's tiles: the clearing's fires and seats, Settlement).</summary>
        public IReadOnlyList<PiecePlacement> PiecesPlaced => piecesPlaced;
        List<PiecePlacement> piecesPlaced = new List<PiecePlacement>();
        /// <summary>A siege's doors' and barricades' dressing as drawn (BasePieces.DrawSiege), and what it was: drawn again when it changes.</summary>
        readonly List<GameObject> siegeArt = new List<GameObject>();
        string siegeDrawn;
        /// <summary>The base's pinar past the map's edge (BaseWoods.Wood), made once a map.</summary>
        GameObject beyond;
        /// <summary>How tall and big each prop's model stands as placed (mapView.ts topOf and sizeOf), in tiles, once measured.</summary>
        readonly Dictionary<string, PropMeasure> measured = new Dictionary<string, PropMeasure>();
        int holesMade;
        readonly Dictionary<int, (Vector3 outer, Vector3 inner)> looks = new Dictionary<int, (Vector3, Vector3)>();
        /// <summary>What stands on each tile of each storey (Key), and the tiles each thing stands on: what goes when they change.</summary>
        readonly Dictionary<long, List<GameObject>> onTile = new Dictionary<long, List<GameObject>>();
        readonly Dictionary<GameObject, List<long>> tilesOf = new Dictionary<GameObject, List<long>>();

        static long Key(int k, int i) => ((long)k << 32) | (uint)i;

        /// <summary>The buildings as 0.10.1 read them off the map (buildings.ts BuildingPlan), on the state as it is now.</summary>
        public BuildingPlan Plan => plan;
        /// <summary>The walls' pieces laid, and those not in the catalog.</summary>
        public WallsView Walls => wallsView;

        public void Build()
        {
            int levels = 1 + (s.Levels?.Count ?? 0);
            Storeys = new Transform[levels];
            walls = new Transform[levels];
            props = new Transform[levels];
            for (int k = 0; k < levels; k++)
            {
                Storeys[k] = new GameObject($"Planta {k}").transform;
                Storeys[k].SetParent(root, false);
                walls[k] = new GameObject("Paredes").transform;
                walls[k].SetParent(Storeys[k], false);
                props[k] = new GameObject("Decorado").transform;
                props[k].SetParent(Storeys[k], false);
            }
            Roofs = new GameObject("Tejados").transform;
            Roofs.SetParent(root, false);
            // (Each stage timed for the load's line: MapLoad.)
            using (MapLoad.Time("plan"))
            {
                Terrain();
                plan = new BuildingPlan(terrain);
                MedicalFinish();
            }
            using (MapLoad.Time("ground"))
            {
                ground = new GroundView();
                ground.Build(terrain, plan, Storeys[0]);
            }
            using (MapLoad.Time("buildings")) BuildingParts();
            HillTops();
            using (MapLoad.Time("walls"))
            {
                wallsView = new WallsView(walls, s.Width, (parent, id) => Place(parent, id, Vector3.zero, 0), LooksOf, plan);
                wallsView.Lay(WallLayout.Of(terrain, plan));
            }
            using (MapLoad.Time("decor"))
                for (int k = 0; k < levels; k++)
                {
                    int n = TilesOf(k).Count;
                    var done = new HashSet<int>();
                    for (int i = 0; i < n; i++) Decor(k, i, done);
                }
            using (MapLoad.Time("decor")) RuinDebris();
            using (MapLoad.Time("pileups")) SeparatePileups();
            using (MapLoad.Time("base"))
            {
                DrawPieces();
                DrawSiege();
            }
            using (MapLoad.Time("dropped")) DrawDropped();
            using (MapLoad.Time("base"))
            {
                Woods(null);
                Beyond();
            }
            using (MapLoad.Time("furnish")) Furnish();
            using (MapLoad.Time("dressing"))
            {
                Dressing();
                Fitted();
                CampScenery();
            }
            using (MapLoad.Time("night")) Night();
            // A winter's map: the snow on what faces up (snow.ts).
            if (Mood.Snowy(s))
                using (MapLoad.Time("snow"))
                {
                    snow = SnowCover.Make(root, s, plan, prefabOf);
                    SnowCover.Mark(root, plan, s, GroundPlane());
                }
            // The animals about it (Fauna, Gameplay 1/11): only on the screen. Their tops set (BuildingParts), the crows can stand on the roofs.
            if (WithFauna)
                using (MapLoad.Time("fauna")) Fauna.Make(root, s, plan, prefabOf);
            // What burns all the mission long (GameState.fires, 1/11): flames, smoke and soot (its light by night is NightLights').
            // (Made with no fire too: a molotov's are lit as the battle goes, FireView.Light.)
            using (MapLoad.Time("fire")) FireView.Make(root, s);
            // A smoke grenade's zones (GameState.Smoke, 29/11): their clouds, while they last; it follows the state by itself.
            SmokeView.Make(root, s);
            // Rain or snow (GameState.weather, 1/11): what falls, the wet and the snow lying (Weather; its sky is Mood.For's).
            using (MapLoad.Time("weather")) Weather.Make(root, s, plan);
            if (JoinStill)
                using (MapLoad.Time("still")) Still();
        }

        /// <summary>Whether a map built has its still things joined (Still); a lab may weigh it without.</summary>
        public static bool JoinStill = true;

        /// <summary>
        /// The map's still things joined by material (Arturo, 1/11, the performance pass; RendimientoLab: 0.3 to 0.9 ms a
        /// frame less on the Mac, the least in the siege's clearing): StaticBatchingUtility over what never moves
        /// once made, the props of each storey («Decorado»), the outline («Marco»), what stands on the roofs, and the
        /// walls', the floors' and the ground's chunks (the cutaway reads the world's place, not the model's). Not what
        /// sways in the wind (Nature's trees: their shader moves each vertex by its place in its own model), La Lata (it
        /// drives off), the animals, the fire, the weather. What the map makes again later (a door opened, a car blown
        /// away, a wall's chunk) is made apart and isn't joined; what goes is taken out of the joined mesh as it is. In a
        /// build the meshes must be readable: MapCatalogMake makes the catalog's so, and one that isn't is left as it is.
        /// </summary>
        void Still()
        {
            var groups = new HashSet<string> { "Decorado", "Marco", "Tejados", "Paredes", "Suelo", "Plantas", "Suelos" };
            var apart = new HashSet<string> { "La Lata", "Fauna", "Fuego", "Clima" };
            var join = new List<GameObject>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || r.sharedMaterials.Any(Windy)) continue;
                if (!Application.isEditor && !filter.sharedMesh.isReadable) continue;
                bool inGroup = false, isApart = false;
                for (var t = r.transform; t != null && t != root; t = t.parent)
                {
                    if (groups.Contains(t.name)) inGroup = true;
                    if (apart.Contains(t.name)) isApart = true;
                }
                if (inGroup && !isApart) join.Add(r.gameObject);
            }
            if (join.Count == 0) return;
            // (Each one's own mesh, before the batch takes its place: what Outline draws again.)
            foreach (var gone in unjoined.Keys.Where(r => r == null).ToList()) unjoined.Remove(gone);
            foreach (var o in join) unjoined[o.GetComponent<MeshRenderer>()] = o.GetComponent<MeshFilter>().sharedMesh;
            long before = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            StaticBatchingUtility.Combine(join.ToArray(), root.gameObject);
            // (What it costs in memory: the joined meshes are copies, each map its own.)
            long grown = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() - before;
            var made = join.Select(o => o.GetComponent<MeshFilter>().sharedMesh).Distinct().ToList();
            Debug.Log($"[map] still things joined: {join.Count}, in {made.Count} meshes of {made.Sum(m => m.vertexCount) / 1000}k vertices, {grown >> 20} MB more");
        }

        /// <summary>Whether a map built has its animals (Fauna); a lab may leave them out.</summary>
        public static bool WithFauna = true;

        /// <summary>The snow on a winter's map (SnowCover), or none.</summary>
        SnowCover snow;

        /// <summary>The ground's own plane (UI's GroundView «Suelo»): it has its own snow.</summary>
        Transform GroundPlane() => Storeys.Length > 0 ? Storeys[0].GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Suelo") : null;

        /// <summary>
        /// What fell in a ruin (A2b, Arturo 18/11: «Que parezca caída»; Producto: what makes it read as fallen in): by the
        /// tile, the same ruin always the same. In each gap of its walls, and past a wall's end, a heap of debris and a
        /// plank or two lying; inside, by its walls, beams (planks, long) leant on them, one end on the floor; and in one
        /// inside corner a stretch of its roof (boards) fallen, tilted against the walls. Small and low: none hides a tile
        /// more than a piece of furniture does, and none on a tile with something on it already.
        /// </summary>
        void RuinDebris()
        {
            if (plan == null || props == null || props.Length == 0 || Environment.GetEnvironmentVariable("BASTION_SIN_RUINA") == "1") return;
            int w = s.Width, h = s.Height;
            bool Wall(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && BuildingPlan.IsWallLike(s.Tiles[y * w + x]);
            bool Clear(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && s.Tiles[y * w + x] == TileKinds.Floor
                && (s.Decor == null || y * w + x >= s.Decor.Count || Bastion.Engine.Decor.DecorOf(s.Decor[y * w + x]) == null);
            GameObject Put(string id, int tile, float gx, float gy, float y, float yaw, float pitch, float roll, Vector3 scale)
            {
                var o = Place(props[0], id, new Vector3(gx * MapSpace.Tile, y, -gy * MapSpace.Tile), 0);
                if (o == null) return null;
                o.transform.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pitch, 0, roll);
                o.transform.localScale = Vector3.Scale(o.transform.localScale, scale);
                Own(o, 0, new[] { tile });
                return o;
            }
            foreach (var b in plan.Buildings.Where(b => b.kind == BuildingKinds.Ruin))
            {
                bool roofDown = false;
                for (int y = b.y0; y <= b.y1; y++)
                    for (int x = b.x0; x <= b.x1; x++)
                    {
                        int t = y * w + x;
                        if (!Clear(x, y)) continue;
                        double R(int k) => BuildingPlan.Hash(x, y, 400 + k);
                        bool e = Wall(x + 1, y), we = Wall(x - 1, y), n = Wall(x, y - 1), so = Wall(x, y + 1);
                        int walls = (e ? 1 : 0) + (we ? 1 : 0) + (n ? 1 : 0) + (so ? 1 : 0);
                        bool edge = x == b.x0 || x == b.x1 || y == b.y0 || y == b.y1;
                        if (edge && walls > 0)
                        {
                            // A gap where the wall fell: its heap, and its boards lying out and in.
                            // (The heap small and not in every gap: Military's debris is pale concrete, a house's is boards.)
                            // (Boards alone: Military's debris heaps are pale concrete, not a wooden house's.)
                            for (int k = 0; k < 2; k++)
                                Put("bPlank", t, x + 0.5f + ((float)R(5 + k) - 0.5f) * 0.9f, y + 0.5f + ((float)R(7 + k) - 0.5f) * 0.9f, 0.05f + 0.06f * k, (float)R(9 + k) * 360, 90, (float)R(11 + k) * 20 - 10, new Vector3(1, 1.2f + (float)R(13 + k) * 0.6f, 1));
                            continue;
                        }
                        if (edge || walls == 0) continue;
                        // Inside, by a wall: in one corner the roof's stretch that came down; else, now and then, a beam leant on the wall.
                        if (!roofDown && walls >= 2)
                        {
                            roofDown = true;
                            float yaw = e && n ? 45 : e && so ? 135 : we && so ? 225 : 315;
                            // (Town's porch roof, shingled: tilted against the corner and half sunk. None in the catalog: boards.)
                            var roof = Put("ruinRoof", t, x + 0.5f, y + 0.5f, 0, yaw, 0, 0, Vector3.one);
                            if (roof != null && roof.GetComponentsInChildren<Renderer>() is { Length: > 0 } rs)
                            {
                                var box = rs[0].bounds;
                                foreach (var r in rs) box.Encapsulate(r.bounds);
                                roof.transform.localScale *= 2.7f / Mathf.Max(0.1f, Mathf.Max(box.size.x, box.size.z));
                                roof.transform.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(32, 0, 8);
                                box = rs[0].bounds;
                                foreach (var r in rs) box.Encapsulate(r.bounds);
                                // (Over its tile's middle, its low edge sunk in the ground.)
                                roof.transform.position += new Vector3((x + 0.5f) * MapSpace.Tile - box.center.x, -0.3f - box.min.y, -(y + 0.5f) * MapSpace.Tile - box.center.z);
                            }
                            else Put("boardsMany", t, x + 0.5f, y + 0.5f, 0.25f, yaw, -62, 0, new Vector3(1.5f, 1.5f, 1.5f));

                            continue;
                        }
                        // (Close to the wall and steep: none across a tile one walks at the knees' height.)
                        if (R(21) < 0.6)
                        {
                            float yaw = e ? 90 : we ? 270 : n ? 0 : 180;
                            Put("bPlank", t, x + 0.5f + (e ? 0.3f : we ? -0.3f : ((float)R(22) - 0.5f) * 0.5f), y + 0.5f + (so ? 0.3f : n ? -0.3f : ((float)R(22) - 0.5f) * 0.5f), 0.02f,
                                yaw + ((float)R(23) - 0.5f) * 30, 14 + (float)R(24) * 14, 0, new Vector3(1.3f, 2.2f + (float)R(25) * 0.8f, 1.3f));
                        }
                    }
            }
        }

        /// <summary>
        /// The hills (A2a, Arturo 18/11. Left out of the port, 0.10.1's floor slabs at a hill's height: a hill showed as a
        /// ring of rock round a hollow, and one on it stood in the air. Rock faces a tile's side crossed at every corner, «un
        /// muro en zigzag»; a mound of grass can't be, a storey's fall in half a tile; his 59: «Peñasco redondo de tierra y
        /// roca»): each a crag, one mesh for them all in three parts. Its height over a fine grid (HillGrid points a tile) is
        /// the hill's tiles' blurred over HillRound tiles either way, so that its outline is round at the tiles' corners, and
        /// shaped: from HillOut of a tile outside a straight edge a short scree of earth (CragScree high; none by a ladder's
        /// foot), then its rock nearly sheer, each point pushed in or out and up or down its own way, in facets (Nature's
        /// rock walls' material and colour), and its top flat from HillIn inside the edge, the ground's own material, whose
        /// grass hangs over the rock a little, more here and less there. And Nature's rocks: half sunk in the scree against
        /// it, and a few on its edge. What is played is the engine's, as before: its tiles, its height, its sides a wall.
        /// </summary>
        void HillTops()
        {
            var plane = GroundPlane();
            var ground = plane != null ? plane.GetComponent<MeshRenderer>()?.sharedMaterial : null;
            if (ground == null || s.Elev == null) return;
            // (BASTION_SIN_PENASCO=1, a lab's: none, to weigh a frame with and without.)
            if (Environment.GetEnvironmentVariable("BASTION_SIN_PENASCO") == "1") return;
            int w = s.Width, h = s.Height;
            bool Hill(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && plan.Raised[y * w + x] == BuildingPlan.RaisedHill && y * w + x < s.Elev.Count && s.Elev[y * w + x] > 0;
            bool Ladder(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && s.Tiles[y * w + x] == TileKinds.Ladder;
            const int G = HillGrid;
            int reach = Mathf.CeilToInt(HillRound * G);
            // (How much of the square HillRound about each point of the grid is hill: 1 well inside, 0.5 on a straight edge,
            // a quarter on a corner that sticks out. By sums over the grid's cells, each a tile's or not.)
            int cw = w * G, ch = h * G;
            var sums = new int[(cw + 1) * (ch + 1)];
            bool any = false;
            for (int cy = 0; cy < ch; cy++)
                for (int cx = 0; cx < cw; cx++)
                {
                    bool hill = Hill(cx / G, cy / G);
                    any |= hill;
                    sums[(cy + 1) * (cw + 1) + cx + 1] = (hill ? 1 : 0) + sums[cy * (cw + 1) + cx + 1] + sums[(cy + 1) * (cw + 1) + cx] - sums[cy * (cw + 1) + cx];
                }
            if (!any) return;
            float Share(int px, int py)
            {
                int x0 = Mathf.Clamp(px - reach, 0, cw), x1 = Mathf.Clamp(px + reach, 0, cw), y0 = Mathf.Clamp(py - reach, 0, ch), y1 = Mathf.Clamp(py + reach, 0, ch);
                return (sums[y1 * (cw + 1) + x1] - sums[y0 * (cw + 1) + x1] - sums[y1 * (cw + 1) + x0] + sums[y0 * (cw + 1) + x0]) / (float)(4 * reach * reach);
            }
            // (On a straight edge the share goes from 1, HillRound inside, to 0, HillRound outside.)
            float full = 0.5f + HillIn / (2 * HillRound), none = 0.5f - HillOut / (2 * HillRound);
            float top = MapSpace.Storey;
            float N(int px, int py, int salt) => (float)BuildingPlan.Hash(px, py, salt);
            // (A point of the grid: how far in from the crag's foot it is, 0 to 1 on its top.)
            float K(int px, int py) => Mathf.InverseLerp(none, full, Share(Mathf.Clamp(px, 0, cw), Mathf.Clamp(py, 0, ch)));
            float unit = MapSpace.Tile / G;
            var parts = new[] { (v: new List<Vector3>(), t: new List<int>()), (v: new List<Vector3>(), t: new List<int>()), (v: new List<Vector3>(), t: new List<int>()) };
            // (A triangle of a part, faceted: its own corners, wound so that it faces `way`. Places in the map's metres, x
            // east and z south; into the world, z north.)
            var tones = new List<int>();
            void Tri(int part, Vector3 a, Vector3 b, Vector3 c, Vector3 way, int tone = 0)
            {
                if (part == 2) tones.AddRange(new[] { tone, tone, tone });
                Vector3 W(Vector3 p) => new Vector3(p.x, p.y, -p.z);
                a = W(a); b = W(b); c = W(c);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), W(way)) < 0) (b, c) = (c, b);
                var (v, t) = parts[part];
                foreach (var p in new[] { a, b, c })
                {
                    t.Add(v.Count);
                    v.Add(p);
                }
            }
            // Its top: the grid's cells wholly on it (a tile wholly on it, one square), flat.
            void Flat(float x0, float z0, float x1, float z1)
            {
                Tri(0, new Vector3(x0, top, z0), new Vector3(x1, top, z0), new Vector3(x1, top, z1), Vector3.up);
                Tri(0, new Vector3(x0, top, z0), new Vector3(x1, top, z1), new Vector3(x0, top, z1), Vector3.up);
            }
            var whole = new HashSet<int>();
            for (int ty = 0; ty < h; ty++)
                for (int tx = 0; tx < w; tx++)
                {
                    if (!Hill(tx, ty)) continue;
                    bool flat = true;
                    for (int py = ty * G; py <= (ty + 1) * G && flat; py++)
                        for (int px = tx * G; px <= (tx + 1) * G && flat; px++) flat = K(px, py) >= 1;
                    if (!flat) continue;
                    whole.Add(ty * w + tx);
                    Flat(tx * MapSpace.Tile, ty * MapSpace.Tile, (tx + 1) * MapSpace.Tile, (ty + 1) * MapSpace.Tile);
                }
            for (int cy = 0; cy < ch; cy++)
                for (int cx = 0; cx < cw; cx++)
                    if (!whole.Contains(cy / G * w + cx / G) && K(cx, cy) >= 1 && K(cx + 1, cy) >= 1 && K(cx + 1, cy + 1) >= 1 && K(cx, cy + 1) >= 1)
                        Flat(cx * unit, cy * unit, (cx + 1) * unit, (cy + 1) * unit);
            // Its outline: where the grid's field crosses CragLine (a hill's tiles' edge, round at their corners), cell by
            // cell, joined into rings, each walked again in stretches of CragStretch.
            var ends = new Dictionary<long, Vector2>();
            var next = new Dictionary<long, List<long>>();
            long EdgeKey(int px, int py, bool across) => ((long)py * (cw + 2) + px) * 2 + (across ? 1 : 0);
            for (int cy = 0; cy < ch; cy++)
                for (int cx = 0; cx < cw; cx++)
                {
                    float k0 = K(cx, cy) - CragLine, k1 = K(cx + 1, cy) - CragLine, k2 = K(cx + 1, cy + 1) - CragLine, k3 = K(cx, cy + 1) - CragLine;
                    var found = new List<long>();
                    void Cross(float a, float b, int px, int py, bool across)
                    {
                        if ((a >= 0) == (b >= 0)) return;
                        long key = EdgeKey(px, py, across);
                        float t = a / (a - b);
                        ends[key] = new Vector2((px + (across ? t : 0)) * unit, (py + (across ? 0 : t)) * unit);
                        found.Add(key);
                    }
                    Cross(k0, k1, cx, cy, true);
                    Cross(k1, k2, cx + 1, cy, false);
                    Cross(k3, k2, cx, cy + 1, true);
                    Cross(k0, k3, cx, cy, false);
                    for (int i = 0; i + 1 < found.Count; i += 2)
                    {
                        if (!next.TryGetValue(found[i], out var la)) next[found[i]] = la = new List<long>();
                        if (!next.TryGetValue(found[i + 1], out var lb)) next[found[i + 1]] = lb = new List<long>();
                        la.Add(found[i + 1]);
                        lb.Add(found[i]);
                    }
                }
            var done = new HashSet<long>();
            int rocks = 0;
            foreach (long start in next.Keys.OrderBy(k => k).ToList())
            {
                if (done.Contains(start)) continue;
                var ring = new List<Vector2>();
                long at = start, from = -1;
                while (!done.Contains(at))
                {
                    done.Add(at);
                    ring.Add(ends[at]);
                    long to = next[at].FirstOrDefault(n => n != from && !done.Contains(n));
                    if (!next[at].Any(n => n != from && !done.Contains(n))) break;
                    from = at;
                    at = to;
                }
                if (ring.Count < 8) continue;
                float length = 0;
                for (int i = 0; i < ring.Count; i++) length += Vector2.Distance(ring[i], ring[(i + 1) % ring.Count]);
                // (Stretches of uneven lengths, half CragStretch to twice it, by the place: an even beat reads as made by a
                // machine. Producto, 18/11.)
                var marks = new List<float>();
                for (float sum = 0; sum < length;)
                {
                    marks.Add(sum);
                    var here = ring[Mathf.Min(ring.Count - 1, Mathf.FloorToInt(sum / length * ring.Count))];
                    sum += CragStretch * Mathf.Lerp(0.6f, 1.9f, (float)BuildingPlan.Hash(Mathf.RoundToInt(here.x * 4), Mathf.RoundToInt(here.y * 4), 230 + marks.Count));
                }
                if (marks.Count > 8 && length - marks[marks.Count - 1] < CragStretch * 0.5f) marks.RemoveAt(marks.Count - 1);
                int n = marks.Count;
                if (n < 6) continue;
                var line = new List<Vector2>();
                float walked = 0;
                int seg = 0;
                for (int i = 0; i < n; i++)
                {
                    float want = marks[i];
                    while (walked + Vector2.Distance(ring[seg % ring.Count], ring[(seg + 1) % ring.Count]) < want)
                    {
                        walked += Vector2.Distance(ring[seg % ring.Count], ring[(seg + 1) % ring.Count]);
                        seg++;
                    }
                    Vector2 p0 = ring[seg % ring.Count], p1 = ring[(seg + 1) % ring.Count];
                    line.Add(Vector2.Lerp(p0, p1, Mathf.Clamp01((want - walked) / Mathf.Max(1e-4f, Vector2.Distance(p0, p1)))));
                }
                // (Each point's way out: square to the line there, towards the lower of the field.)
                var outs = new List<Vector2>();
                for (int i = 0; i < n; i++)
                {
                    var along = (line[(i + 1) % n] - line[(i + n - 1) % n]).normalized;
                    var o = new Vector2(along.y, -along.x);
                    Vector2 a = line[i] + o * (unit * 2), b = line[i] - o * (unit * 2);
                    if (K(Mathf.RoundToInt(a.x / unit), Mathf.RoundToInt(a.y / unit)) > K(Mathf.RoundToInt(b.x / unit), Mathf.RoundToInt(b.y / unit))) o = -o;
                    outs.Add(o);
                }
                // Its rings, up from the ground: the scree's foot; the rock's foot on the scree (none by a ladder: the rock
                // from the ground); two up the rock, each stretch set in or out and higher or lower its own way, a ledge now
                // and then; its brow; the grass's edge, hanging over the brow here and there; and the grass in to the top.
                int ringId = Mathf.RoundToInt(line[0].x * 7 + line[0].y * 13);
                float R(int i, int salt) => (float)BuildingPlan.Hash(Mathf.RoundToInt(line[i].x * 4), Mathf.RoundToInt(line[i].y * 4), salt);
                Vector3 P(int i, float outBy, float y) => new Vector3(line[i].x + outs[i].x * outBy, y, line[i].y + outs[i].y * outBy);
                bool ByLadder(int i)
                {
                    var q = line[i] + outs[i] * (MapSpace.Tile * 0.5f);
                    return Ladder(Mathf.FloorToInt(q.x / MapSpace.Tile), Mathf.FloorToInt(q.y / MapSpace.Tile));
                }
                var rings = new Vector3[9][];
                for (int k = 0; k < 9; k++) rings[k] = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    bool ladder = ByLadder(i) || ByLadder((i + 1) % n) || ByLadder((i + n - 1) % n);
                    // (Its foot's scree, wide here and none there: a slow wave round it, by the ring.)
                    float turn = i / (float)n * Mathf.PI * 2, foot = ladder ? 0 : Mathf.Clamp01(0.5f + 0.75f * Mathf.Sin(turn * 2 + ringId) * Mathf.Sin(turn * 3 + ringId * 0.7f) + 0.25f * (R(i, 201) - 0.5f));
                    float scree = CragScree * foot * (0.7f + 0.6f * R(i, 215));
                    float ledge = R(i, 206) < 0.3f ? 0.22f : 0;
                    // (The scree's foot in the ground's own grass, then its earth: no edge between it and the grass about it.)
                    rings[7][i] = P(i, 0.14f + (0.5f + 0.14f * R(i, 207)) * foot, -0.06f);
                    rings[0][i] = P(i, 0.12f + (0.3f + 0.08f * R(i, 214)) * foot, scree * 0.3f);
                    rings[1][i] = P(i, 0.08f + 0.12f * R(i, 202) * foot, scree);
                    rings[2][i] = P(i, 0.32f * R(i, 203) + ledge, top * (0.3f + 0.15f * R(i, 204)));
                    rings[3][i] = P(i, -0.05f + 0.26f * R(i, 205) + ledge * 0.3f, top * (0.62f + 0.14f * R(i, 208)));
                    rings[4][i] = P(i, 0.02f + 0.1f * R(i, 209), top - 0.14f - 0.1f * R(i, 210));
                    // (By a ladder the rock stands back, plain: the ladder leans on it, whole in sight.)
                    if (ladder)
                    {
                        rings[1][i] = P(i, 0, 0);
                        rings[2][i] = P(i, -0.06f, top * 0.35f);
                        rings[3][i] = P(i, -0.1f, top * 0.68f);
                        rings[4][i] = P(i, -0.12f, top - 0.14f);
                    }
                    // (Its shoulder of bare rock round the top, between its brow and the grass: 15 to 50 cm wide, none at one
                    // stretch in five, level or up to 13 cm over the grass: seen from behind and above it draws the outline.
                    // Arturo's 60, Producto, 18/11. No kerb: neither its width nor its height is the same twice.)
                    float shoulder = ladder || R(i, 211) < 0.2f ? 0.04f : Mathf.Lerp(0.15f, 0.5f, R(i, 212));
                    rings[8][i] = P(i, -0.02f - shoulder * 0.3f, top + (shoulder > 0.1f ? 0.13f * R(i, 213) : 0));
                    rings[5][i] = P(i, -shoulder, top + 0.012f);
                    rings[6][i] = P(i, -shoulder - 0.7f, top + 0.012f);
                }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    var way = new Vector3(outs[i].x + outs[j].x, 1.2f, outs[i].y + outs[j].y);
                    Tri(0, rings[7][i], rings[7][j], rings[0][j], Vector3.up);
                    Tri(0, rings[7][i], rings[0][j], rings[0][i], Vector3.up);
                    // (The rock in Nature's two tones, by the face: the upper faces and one in three of the rest the paler.)
                    int Tone(int k) => k >= 4 || R(i, 240 + k) < 0.35f ? 0 : 1;
                    var order = new[] { 0, 1, 2, 3, 4, 8, 5, 6 };
                    for (int q = 0; q + 1 < order.Length; q++)
                    {
                        int k = order[q], k2 = order[q + 1];
                        int part = k == 0 ? 1 : k == 5 ? 0 : 2;
                        Tri(part, rings[k][i], rings[k][j], rings[k2][j], k >= 4 ? Vector3.up : way, Tone(k));
                        Tri(part, rings[k][i], rings[k2][j], rings[k2][i], k >= 4 ? Vector3.up : way, Tone(k + 3));
                    }
                    // Nature's rocks about it, by the stretch (the same hill, always the same): small ones loose on the
                    // scree, a larger one half sunk against the rock now and then, and four or so on its edge, over the grass.
                    if (ByLadder(i)) continue;
                    // (The loose ones together where the scree is widest, two or three places a crag; not spread about.)
                    float wide = (rings[7][i] - rings[1][i]).magnitude;
                    if (wide > 0.55f)
                    {
                        rocks += CragStone(P(i, 0.3f + 0.25f * R(i, 221), 0), 0.22f, 0.18f, 0.4f, i + ringId);
                        if (R(i, 220) < 0.6f) rocks += CragStone(P(i, 0.2f + 0.3f * R(i, 225), 0), 0.2f, 0.15f, 0.3f, i + ringId + 50);
                    }
                    else if (R(i, 220) < 0.12f) rocks += CragStone(P(i, 0.25f, 0), 0.6f, 0.6f, 1.0f, i + ringId);
                    int every = Mathf.Max(3, n / CragEdgeRocks);
                    if (i % every == Mathf.FloorToInt(R(0, 222) * every) && R(i, 223) < 0.85f) rocks += CragStone(P(i, -0.05f - 0.15f * R(i, 224), top), 0.42f, 0.55f, 1.0f, i + ringId + 500);
                }
            }
            // Nature's rock: its walls' material, and the place in its atlas most of their mesh is painted from.
            Material rock = null;
            Vector2 rockUv = new Vector2(0.5f, 0.5f), rockShade = rockUv;
            var wall = prefabOf(MapArt.ModelKey(MapArt.Prop("cliff")));
            if (wall != null && wall.GetComponentInChildren<MeshRenderer>() is MeshRenderer wr && wall.GetComponentInChildren<MeshFilter>() is MeshFilter wf)
            {
                rock = wr.sharedMaterial;
                var uvs = wf.sharedMesh != null && wf.sharedMesh.isReadable ? wf.sharedMesh.uv : null;
                if (uvs != null && uvs.Length > 0) rockUv = rockShade = Common(uvs)[0];
            }
            // (Its second tone: the commonest place another of Nature's rocks is painted from that isn't that one.)
            Vector2[] Common(Vector2[] uvs) => uvs.GroupBy(u => new Vector2(Mathf.Round(u.x * 256) / 256, Mathf.Round(u.y * 256) / 256)).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(4).ToArray();
            foreach (string id in new[] { "cliff", "cliff2", "boulder", "rock" })
            {
                var other = prefabOf(MapArt.ModelKey(MapArt.Prop(id)));
                var mesh = other != null ? other.GetComponentInChildren<MeshFilter>()?.sharedMesh : null;
                if (mesh == null || !mesh.isReadable || other.GetComponentInChildren<MeshRenderer>()?.sharedMaterial != rock) continue;
                var found = Common(mesh.uv);
                if (Environment.GetEnvironmentVariable("BASTION_COLINA_LOG") == "1") Debug.Log($"[colina] {id}'s tones in the atlas: {string.Join(" ", found.Select(u => u.ToString("F3")))}");
                if (rockShade == rockUv && found.FirstOrDefault(u => (u - rockUv).sqrMagnitude > 1e-5f) is Vector2 shade && shade != default) rockShade = shade;
            }
            var earth = KitMaterials.New(KitMaterials.Plain, "Talud");
            if (earth != null) earth.color = HillEarth;
            int total = 0;
            foreach (var (name, k, material) in new[] { ("Peñascos (cima)", 0, ground), ("Peñascos (talud)", 1, earth), ("Peñascos (roca)", 2, rock ?? earth) })
            {
                var (v, t) = parts[k];
                if (v.Count == 0 || material == null) continue;
                total += v.Count;
                var mesh = new Mesh { name = name };
                if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetTriangles(t, 0);
                if (k == 2) mesh.SetUVs(0, tones.Select(tone => tone == 0 ? rockUv : rockShade).ToList());
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var o = new GameObject(name);
                // (Under the ground's plane: its own to the contact occlusion, GroundOcclusion, which leaves the ground's out;
                // an occluder, it stood in for the ground under it and the top, reading that, came out black.)
                o.transform.SetParent(plane, false);
                o.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = o.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
                if (k != 0) continue;
                // (Without the ground's contact occlusion: that is of what stands on the ground at its foot, and the top came
                // out darker than the grass about it: it read as sunk. Producto, 18/11. And where it hangs over the rock,
                // steep, which the ground's shader leaves its paving's colour: the grass's in the shade.)
                var block = new MaterialPropertyBlock();
                block.SetVector("_GroundAOArea", new Vector4(1e7f, 1e7f, 1, 1));
                block.SetColor("_Pave", HillGrass);
                renderer.SetPropertyBlock(block);
            }
            if (Environment.GetEnvironmentVariable("BASTION_COLINA_LOG") == "1") Debug.Log($"[colina] the crags' meshes: {total} vertices; {rocks} rocks about them");
        }

        /// <summary>
        /// One of Nature's rocks by a crag at `at` (the map's metres, x east, z south; y its foot's height): `least` to `most`
        /// wide, sunk till `high` of it stands over that, turned and sized by `salt`. 1 if placed.
        /// </summary>
        int CragStone(Vector3 at, float high, float least, float most, int salt)
        {
            if (props == null || props.Length == 0) return 0;
            int tx = Mathf.Clamp(Mathf.FloorToInt(at.x / MapSpace.Tile), 0, s.Width - 1), ty = Mathf.Clamp(Mathf.FloorToInt(at.z / MapSpace.Tile), 0, s.Height - 1);
            double R(int k) => BuildingPlan.Hash(Mathf.RoundToInt(at.x * 8), Mathf.RoundToInt(at.z * 8), salt + k);
            var o = Place(props[0], R(1) < 0.6 ? "rock" : "boulder", new Vector3(at.x, at.y, -at.z), (float)R(2) * 360);
            if (o == null) return 0;
            var rs = o.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return 0;
            Bounds Box()
            {
                var box = rs[0].bounds;
                foreach (var r in rs) box.Encapsulate(r.bounds);
                return box;
            }
            float wide = Mathf.Lerp(least, most, (float)R(3)), now = Mathf.Max(Box().size.x, Box().size.z);
            if (now > 1e-3f) o.transform.localScale *= wide / now;
            o.transform.position += Vector3.up * (at.y + high * (0.6f + 0.4f * (float)R(4)) - Box().max.y);
            Own(o, 0, new[] { ty * s.Width + tx });
            return 1;
        }

        /// <summary>
        /// A hill's mesh: points a tile's side; the tiles either way its outline is rounded over; how far inside a straight
        /// edge its top is flat, and how far outside it its scree comes down to the ground (tiles).
        /// </summary>
        const int HillGrid = 8;
        const float HillRound = 0.5f, HillIn = 0.15f, HillOut = 0.47f;
        /// <summary>
        /// A crag up from its foot (0) to its top (1): its scree to CragFoot, CragScree high (m); its rock to CragBrow, its
        /// points CragRough either way (m); then its shoulder, CragShoulder under the top (m), and how far down the rock the
        /// grass hangs at most (CragHang, of that way up).
        /// </summary>
        const float CragFoot = 0.3f, CragBrow = 0.9f, CragScree = 0.4f, CragRough = 0.16f, CragShoulder = 0.12f, CragHang = 0.04f;
        /// <summary>Its outline: where the field is this (a hill's tiles' edge), walked in stretches this long (m); and how many rocks on its edge, about.</summary>
        const float CragLine = 0.76f, CragStretch = 0.75f;
        const int CragEdgeRocks = 7;
        /// <summary>The bare earth of a crag's scree, and its top's grass where it hangs over the rock (linear).</summary>
        static readonly Color HillEarth = new Color(0.3f, 0.24f, 0.18f), HillGrass = new Color(0.2f, 0.2f, 0.03f);

        /// <summary>
        /// The base's pines (mapView.ts dressed, 'basePines') on the tiles of `only` (Key; all of them if null), each on its
        /// storey and gone when its tile changes, and where one was felled its stump. None but on the base's map.
        /// </summary>
        void Woods(HashSet<long> only)
        {
            if (pieces == null) return;
            bool PieceAt(int i) => pieces.at[i] >= 0;
            foreach (var p in BaseWoods.Pines(s, PieceAt, i => pieces.yard.Has(i)).Concat(BaseWoods.Stumps(s, PieceAt)))
            {
                if (only != null && !only.Contains(Key(p.z, p.tile))) continue;
                var o = PlaceGame(props[p.z], p.id, p.matrix);
                if (o == null) continue;
                if (!p.shadows) foreach (var r in o.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Own(o, p.z, new[] { p.tile });
            }
        }

        /// <summary>
        /// The base's pinar past the edge (mapView.ts baseWood, farWood): as thick as along it, out to where the haze has it
        /// all, its tracks' ways left open; none of it casts a shadow. Out to BaseWoods.Near its pines are models of their
        /// own, as the map's; further, as 0.10.1 instanced them, they are merged into a mesh for each patch of the wood
        /// (WoodPatch tiles a side) and material, so what is out of view is still left out: a few hundred renderers for
        /// thousands of models (Gameplay, 24/10). Made once a map (nobody fells nor builds out there).
        /// </summary>
        void Beyond()
        {
            DestroyNow(beyond);
            beyond = null;
            if (pieces == null || ground?.Map == null) return;
            beyond = new GameObject("Bosque");
            beyond.transform.SetParent(root, false);
            var flip = Matrix4x4.Scale(new Vector3(1, 1, -1));
            var parts = new Dictionary<string, List<(Mesh mesh, int sub, Material material, Matrix4x4 local)>>();
            var lots = new Dictionary<(int x, int z, Material material), List<CombineInstance>>();
            int near = 0, far = 0;
            foreach (var p in BaseWoods.Wood(terrain, ground.Map, id => Measure(id).top))
            {
                if (!p.far)
                {
                    var o = PlaceGame(beyond.transform, p.id, p.matrix);
                    if (o == null) continue;
                    foreach (var r in o.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    near++;
                    continue;
                }
                if (!parts.TryGetValue(p.id, out var of)) parts[p.id] = of = PartsOf(p.id);
                var at = flip * WallsView.InMetres(p.matrix) * flip;
                var patch = (Mathf.FloorToInt(p.x / (float)WoodPatch), Mathf.FloorToInt(p.y / (float)WoodPatch));
                foreach (var (mesh, sub, material, local) in of)
                {
                    var key = (patch.Item1, patch.Item2, material);
                    if (!lots.TryGetValue(key, out var lot)) lots[key] = lot = new List<CombineInstance>();
                    lot.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = at * local });
                }
                far++;
            }
            foreach (var kv in lots)
            {
                var mesh = new Mesh { name = $"Pinar {kv.Key.x},{kv.Key.z} {kv.Key.material.name}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                var o = new GameObject(mesh.name);
                o.transform.SetParent(beyond.transform, false);
                o.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = o.AddComponent<MeshRenderer>();
                r.sharedMaterial = Windy(kv.Key.material) ? InWind(kv.Key.material, 0) : kv.Key.material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            Debug.Log($"[map] the pinar past the edge: {near} pines near, {far} far in {lots.Count} meshes");
        }

        /// <summary>The side of a patch of the far wood merged into one mesh, in tiles.</summary>
        const int WoodPatch = 8;

        /// <summary>Prop `id`'s meshes as it is placed (Place), each part's submesh with its material and where it stands in the prop.</summary>
        List<(Mesh mesh, int sub, Material material, Matrix4x4 local)> PartsOf(string id)
        {
            var list = new List<(Mesh, int, Material, Matrix4x4)>();
            var o = Place(root, id, Vector3.zero, 0);
            if (o == null) return list;
            o.transform.SetParent(null, false);
            o.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Placed--;
            foreach (var r in o.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                var materials = r.sharedMaterials;
                var local = o.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                for (int k = 0; k < mesh.subMeshCount && materials.Length > 0; k++) list.Add((mesh, k, materials[Mathf.Min(k, materials.Length - 1)], local));
            }
            DestroyNow(o);
            return list;
        }

        /// <summary>
        /// The base's pieces on the map as it is now, and the map without them (mapView.ts build: pieceMap, terrainOf), its
        /// boarded doorways shut doors (Doors).
        /// </summary>
        void Terrain()
        {
            pieces = BasePieces.MapOf(s);
            terrain = Doors(pieces != null ? BasePieces.TerrainOf(s, pieces) : s);
        }

        /// <summary>
        /// The base's pieces (mapView.ts rebuild; basePieces.ts drawPiece), each at its wear, its sandbags as a siege's
        /// barricade's; all of them drawn again when one changed (some hundred models).
        /// </summary>
        void DrawPieces()
        {
            string key = pieces == null ? "" : string.Join(";", pieces.spots.Select(spot => BasePieces.PieceKey(s, spot)));
            if (key == piecesDrawn) return;
            piecesDrawn = key;
            foreach (var o in pieceArt) DestroyNow(o);
            pieceArt.Clear();
            piecesPlaced = new List<PiecePlacement>();
            if (pieces == null) return;
            var placements = new List<PiecePlacement>();
            foreach (var spot in pieces.spots)
            {
                if (!BasePieces.Drawn.Contains(spot.piece.Piece)) continue;
                int wear = BasePieces.PieceWear(s, spot);
                if (spot.piece.Piece == PieceIds.Sandbags) BasePieces.DrawSandbags(s, pieces, spot, wear, placements);
                else BasePieces.DrawPiece(s, pieces, spot, wear, Measure, placements);
            }
            piecesPlaced = placements;
            foreach (var p in placements)
            {
                var o = PlaceGame(props[0], p.id, p.matrix);
                if (o == null) continue;
                if (!p.shadows) foreach (var r in o.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pieceArt.Add(o);
            }
            Debug.Log($"[map] the base's pieces: {string.Join(", ", placements.GroupBy(p => p.id).Select(g => $"{g.Key} ×{g.Count()}"))}");
        }

        /// <summary>
        /// A siege's doors and barricades on the hand-made map (mapView.ts build: sandbags, fallenDoor, a door's grit), as
        /// worn as they are; all drawn again when one wears a stage further or gives way (a few dozen models).
        /// </summary>
        void DrawSiege()
        {
            var placements = new List<PiecePlacement>();
            BasePieces.DrawSiege(s, pieces, plan?.Owner, placements);
            string key = string.Join(";", placements.Select(p => p.id + p.matrix.ToString("F3")));
            if (key == siegeDrawn) return;
            siegeDrawn = key;
            foreach (var o in siegeArt) DestroyNow(o);
            siegeArt.Clear();
            foreach (var p in placements)
            {
                var o = PlaceGame(props[0], p.id, p.matrix);
                if (o == null) continue;
                if (!p.shadows) foreach (var r in o.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                siegeArt.Add(o);
            }
            if (placements.Count > 0) Debug.Log($"[map] the siege's doors and barricades: {string.Join(", ", placements.GroupBy(p => p.id).Select(g => $"{g.Key} ×{g.Count()}"))}");
        }

        /// <summary>
        /// A piece alone (clearingArt.ts pieceModel, pieceGroup): its models as BasePieces draws them, whole, turned `rot`
        /// (at `level` if a building), round its footprint's middle at `parent`'s origin (metres); sandbags as their
        /// barricade's. None casts a shadow. For the one about to go down, a line of them, the partner's in hand and a
        /// proposal (Settlement.Ghost). Null if it has no model.
        /// </summary>
        public GameObject PieceAlone(string id, int rot, int level, Transform parent)
        {
            if (!Bastion.Engine.Base.Pieces.TryGetValue(id, out var def)) return null;
            int across = def.Size.Count > 0 ? def.Size[0] : 1, deep = def.Size.Count > 1 ? def.Size[1] : 1;
            int w = rot % 2 != 0 ? deep : across, h = rot % 2 != 0 ? across : deep;
            int width = w + 2, height = h + 2;
            var piece = new BasePiece { Id = "ghost", Piece = id, X = 1, Y = 1, Rot = rot, Hp = def.Hp };
            if (def.Kind == PieceKinds.Building) piece.Level = level;
            if (def.Charges != null) piece.Charges = def.Charges;
            var alone = new GameState
            {
                Width = width,
                Height = height,
                Tiles = Enumerable.Repeat(TileKinds.Floor, width * height).ToList(),
                Elev = Enumerable.Repeat(0, width * height).ToList(),
                Base = new SiegeBase { Pieces = new List<BasePiece> { piece } },
            };
            var map = BasePieces.MapOf(alone);
            if (map == null || map.spots.Count == 0) return null;
            var spot = map.spots[0];
            var placements = new List<PiecePlacement>();
            if (id == PieceIds.Sandbags) BasePieces.DrawSandbags(alone, map, spot, 0, placements);
            else BasePieces.DrawPiece(alone, map, spot, 0, Measure, placements);
            var root = new GameObject("Pieza sola " + id);
            root.transform.SetParent(parent, false);
            // Its footprint's middle (0.10.1's tiles, z south) at the origin.
            var inner = new GameObject("modelos").transform;
            inner.SetParent(root.transform, false);
            inner.localPosition = new Vector3(-(float)spot.x * MapSpace.Tile, 0, (float)spot.z * MapSpace.Tile);
            foreach (var p in placements)
            {
                var o = PlaceGame(inner, p.id, p.matrix);
                if (o == null) continue;
                foreach (var r in o.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        /// <summary>Prop `id`'s model alone under `parent`, set up as the map places it (fitted, turned to face north, on its floor); null if it has none.</summary>
        public GameObject PropAlone(string id, Transform parent)
        {
            var o = Place(parent, id, Vector3.zero, 0);
            if (o == null) return null;
            Placed--;
            o.transform.localPosition = Vector3.zero;
            o.transform.localRotation = Quaternion.identity;
            return o;
        }

        /// <summary>
        /// Prop `id`'s parts' box in its own frame as placed (0.10.1's tiles: x east, y up, z south), as clearingArt.ts propBox
        /// read it; empty if it has no model.
        /// </summary>
        public ClearingLife.PropBox BoxOf(string id)
        {
            if (boxes.TryGetValue(id, out var b)) return b;
            var o = Place(root, id, Vector3.zero, 0);
            if (o == null) return boxes[id] = ClearingLife.PropBox.Empty;
            o.transform.SetParent(null, false);
            o.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Placed--;
            bool any = o.GetComponentInChildren<Renderer>() != null;
            var u = BoundsIn(o, o.transform);
            DestroyNow(o);
            if (!any) return boxes[id] = ClearingLife.PropBox.Empty;
            float k = MapSpace.Tile;
            // (Unity's z is 0.10.1's the other way.)
            return boxes[id] = new ClearingLife.PropBox(u.min.x / k, u.min.y / k, -u.max.z / k, u.max.x / k, u.max.y / k, -u.min.z / k);
        }

        readonly Dictionary<string, ClearingLife.PropBox> boxes = new Dictionary<string, ClearingLife.PropBox>();

        /// <summary>Prop `id` measured as it is placed (mapView.ts topOf, sizeOf): its parts' highest point and their box, in tiles.</summary>
        PropMeasure Measure(string id)
        {
            if (measured.TryGetValue(id, out var m)) return m;
            var o = Place(root, id, Vector3.zero, 0);
            if (o == null) return measured[id] = PropMeasure.Unloaded;
            o.transform.SetParent(null, false);
            o.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Placed--;
            bool any = o.GetComponentInChildren<Renderer>() != null;
            var b = BoundsIn(o, o.transform);
            DestroyNow(o);
            float top = b.max.y / MapSpace.Tile;
            m = any ? new PropMeasure(top > 0 ? top : 0.3, b.size.x / MapSpace.Tile, b.size.y / MapSpace.Tile, b.size.z / MapSpace.Tile) : PropMeasure.Unloaded;
            return measured[id] = m;
        }

        /// <summary>The night's lamps (UI's street lights) and the headlights left on, for NightLights.</summary>
        void Night()
        {
            // Those whose car has gone (its tile changed) go with it.
            foreach (int anchor in headlights.Keys.ToList())
                if (s.Decor == null || anchor >= s.Decor.Count || Bastion.Engine.Decor.DecorOf(s.Decor[anchor])?.Kind != "carFront") headlights.Remove(anchor);
            var night = root.GetComponent<NightLights>() ?? root.gameObject.AddComponent<NightLights>();
            night.LampsDown = s.Biome != "city";
            night.Show(ground?.Lamps, headlights.Values.ToList());
        }

        /// <summary>
        /// What a house's, a shop's, a barn's rooms have besides their cover (homeFurnishing.ts, mapView.ts): cosmetic, on
        /// clear floor only, fading with its storey; none where the wall it stood by was blown down. Made again whole
        /// when the map changes (a few hundred models).
        /// </summary>
        void Furnish()
        {
            foreach (var o in furnished) DestroyNow(o);
            furnished.Clear();
            // (A boarded doorway a door, kept clear as the others: Doors.)
            var rooms = Doors(s);
            var all = HomeFurnishing.Homes(rooms).Concat(HomeFurnishing.Shops(rooms, plan.Buildings)).Concat(HomeFurnishing.Barns(rooms, plan.Buildings)).Concat(HomeFurnishing.OwnTiles(rooms));
            foreach (var f in all)
            {
                int i = f.y * s.Width + f.x;
                if (f.z < 0 || f.z >= Storeys.Length || (f.z > 0 && s.Levels?[f.z - 1]?.Tiles == null) || plan.Breached(i, f.z)) continue;
                // (A police station's vending machine stands on a drinks fridge's tile: the machine alone, J03.)
                if (f.id == "drinksFridge" && MarkAt(f.z, f.x, f.y, PoliceDetailKinds.VendingMachine) != null) continue;
                var o = PlaceGame(props[f.z], f.id, f.matrix);
                if (o == null) continue;
                if (!f.cast) foreach (var r in o.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                int b = i >= 0 && i < plan.Owner.Length ? plan.Owner[i] : -1;
                if (f.z > 0 && b >= 0) Cutaway.Current?.Track(o, b, f.z);
                furnished.Add(o);
            }
        }

        readonly List<GameObject> dressed = new List<GameObject>();
        long dressedKey;

        /// <summary>
        /// What the dressing is drawn from, hashed: each piece's place, its tile, what stands there and the tile it hangs on
        /// or leans against (Dressing's tests). The same, the dressing is as it was.
        /// </summary>
        long DressingKey()
        {
            long h = 17;
            var sites = (s.Medical ?? new List<MedicalSite>()).Select(m => m.Dressing).Concat((s.Homes ?? new List<HomeSite>()).Select(m => m.Dressing));
            foreach (var d in sites.Where(l => l != null).SelectMany(l => l))
            {
                int i = d.Y * s.Width + d.X;
                if (d.Z < 0 || d.Z >= Storeys.Length || i < 0 || i >= s.Width * s.Height) continue;
                var tiles = TilesOf(d.Z);
                var decor = DecorOf(d.Z);
                var normal = Bastion.Engine.Grid.Dirs4[d.Facing];
                int wi = (d.Y - normal.Y) * s.Width + d.X - normal.X;
                unchecked
                {
                    h = h * 31 + d.Z * 7919 + i;
                    h = h * 31 + (i < tiles.Count ? tiles[i]?.GetHashCode() ?? 1 : 0);
                    h = h * 31 + (i < decor.Count ? decor[i] : -1);
                    // (The wall behind, only for what hangs on it: Dressing's `wall`.)
                    if (d.Kind == "wallCross" || d.Kind == "cautionSign" || d.Kind == "safeSign" || d.Kind == "wallBlood")
                        h = h * 31 + (wi >= 0 && wi < tiles.Count ? tiles[wi]?.GetHashCode() ?? 1 : 0);
                }
            }
            return h;
        }
        /// <summary>The clinics' scenery that lies flat (mapView.ts MEDICAL_FLAT: no shadow), and what lies about at all (MEDICAL_SCATTER).</summary>
        static readonly HashSet<string> MedicalFlat = new HashSet<string> { "bloodPool", "bloodDrops", "floorGrime", "scatteredPapers" };
        static readonly HashSet<string> MedicalScatter = new HashSet<string> { "bloodPool", "bloodDrops", "floorGrime", "scatteredPapers", "medicalWaste", "overturnedChair", "fallenIV", "spilledSupplies", "rumpledLinen" };

        /// <summary>
        /// The clinics' and the houses' dressing (mapView.ts, playtest 18/10 #15: the details, the bodies, blood and mess left
        /// in them; GameState medical and homes, Dressing): each kept off where what it lies on or hangs from is gone, a
        /// bed's frame and a screen over a bed's two tiles, a body a Synty character baked lying (a prop), the rest
        /// MedicalDetails' shapes, merged by storey and building. Made again whole when the map changes.
        /// </summary>
        Material dirtMaterial;

        void Dressing()
        {
            // (Made again only when what it is drawn from changed: 11 ms in the editor at every change of the map, UI's 7/11.)
            long drawnFrom = DressingKey();
            if (drawnFrom == dressedKey && dressed.All(o => o != null)) return;
            dressedKey = drawnFrom;
            foreach (var o in dressed) DestroyNow(o);
            dressed.Clear();
            var faces = new Dictionary<(int k, int b, bool cast, bool dirt), List<(MedicalDetails.Face face, Matrix4x4 at)>>();
            float storey = MapSpace.Storey / MapSpace.Tile;
            var material = Resources.Load<Material>("FrameShape");
            // The floor's grime see-through (mapView.ts clinicalDirt: opacity 0.24, no depth written), over the tiles.
            if (dirtMaterial == null && material != null)
            {
                dirtMaterial = new Material(material) { name = "Suciedad", renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent, hideFlags = HideFlags.DontSave };
                dirtMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                dirtMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                dirtMaterial.SetFloat("_ZWrite", 0);
                dirtMaterial.SetColor("_BaseColor", new Color(1, 1, 1, 0.24f));
                dirtMaterial.SetOverrideTag("RenderType", "Transparent");
            }
            var sites = (s.Medical ?? new List<MedicalSite>()).Select(m => (m.X, m.Y, m.W, m.H, m.Dressing)).Concat((s.Homes ?? new List<HomeSite>()).Select(h => (h.X, h.Y, h.W, h.H, h.Dressing)));
            foreach (var (sx, sy, sw, sh, d) in sites.Where(l => l.Dressing != null).SelectMany(l => l.Dressing.Select(d => (l.X, l.Y, l.W, l.H, d))))
            {
                int i = d.Y * s.Width + d.X;
                if (d.Z < 0 || d.Z >= Storeys.Length || i < 0 || i >= s.Width * s.Height) continue;
                var tiles = TilesOf(d.Z);
                var decor = DecorOf(d.Z);
                string tile = i < tiles.Count ? tiles[i] : null;
                if (tile == null) continue;
                var look = i < decor.Count ? Bastion.Engine.Decor.DecorOf(decor[i]) : null;
                bool bed = d.Kind == "bareBed" || d.Kind == "coveredBed";
                bool body = d.Kind == "corpseCivilian" || d.Kind == "corpseStaff" || d.Kind == "coveredCorpse";
                bool wall = d.Kind == "wallCross" || d.Kind == "cautionSign" || d.Kind == "safeSign" || d.Kind == "wallBlood";
                bool scatter = MedicalScatter.Contains(d.Kind), flat = MedicalFlat.Contains(d.Kind);
                if (bed && (tile != "low" || look?.Kind != "hospitalBed")) continue;
                if (body && tile != "floor") continue;
                if (scatter && tile != "floor" && tile != "low" && tile != "high") continue;
                if (!scatter && !bed && !body && !wall && tile != "low" && tile != "high") continue;
                // (G19: what lies on a cart searched one by one is the cart's, drawn with it while it holds something
                // (Clinical): searching it makes its tile again, not the whole dressing, 58 ms in the hospital.)
                if (d.Kind == "medicalSupplies" && look?.Kind == "medicalCart" && PieceOf(d.Z, i) != Piece.None) continue;
                var normal = Bastion.Engine.Grid.Dirs4[d.Facing];
                int wx = d.X - normal.X, wy = d.Y - normal.Y, wi = wy * s.Width + wx;
                if (wall && (wx < 0 || wy < 0 || wx >= s.Width || wy >= s.Height || wi >= tiles.Count || tiles[wi] != "wall")) continue;
                // On a bed over two tiles, its stripped frame or its body over the whole of it, the screen along it.
                var thing = bed || d.Kind == "privacyScreen" ? Bastion.Engine.Decor.ObjectAt(decor, s.Width, i) : null;
                float yaw = (4 - d.Facing) % 4 * 90f, up = d.Z * storey + (float)d.Height;
                var turn = Quaternion.AngleAxis(yaw, Vector3.up);
                Matrix4x4 at;
                if (thing != null && thing.Tiles.Count == 2)
                {
                    float lx = (thing.Tiles[0] % s.Width + thing.Tiles[1] % s.Width) / 2f, ly = (thing.Tiles[0] / s.Width + thing.Tiles[1] / s.Width) / 2f;
                    var middle = new Vector3(lx + 0.5f, up, ly + 0.5f);
                    at = Matrix4x4.TRS(middle, turn, bed ? new Vector3(1.5f, 1.15f, 1.75f) : new Vector3(1, 1, 1.9f));
                    if (d.Kind == "coveredBed") dressed.Add(Tracked(PlaceGame(props[d.Z], "ivStand", Matrix4x4.TRS(middle, turn, Vector3.one) * Matrix4x4.Translate(new Vector3(-0.45f, 0, 0.6f))), i, d.Z));
                }
                else
                {
                    at = Matrix4x4.TRS(new Vector3(d.X + 0.5f, up, d.Y + 0.5f), turn, Vector3.one);
                    if (d.Kind == "coveredBed") dressed.Add(Tracked(PlaceGame(props[d.Z], "ivStand", at * Matrix4x4.Translate(new Vector3(-0.31f, 0, 0.22f))), i, d.Z));
                }
                if (d.Kind == "corpseCivilian" || d.Kind == "corpseStaff")
                {
                    dressed.Add(Tracked(PlaceGame(props[d.Z], d.Kind, at), i, d.Z));
                    continue;
                }
                int b = i < plan.Owner.Length ? plan.Owner[i] : -1;
                if (wall)
                {
                    // On its own, to go with its wall in the cutaway: an outer wall's the way it looks out (mapView.ts aMedicalWall).
                    bool outside = wx <= sx || wy <= sy || wx >= sx + sw - 1 || wy >= sy + sh - 1;
                    var fixture = Shapes($"Pared {d.Kind}", props[d.Z], MedicalDetails.Of(d.Kind, d.Variant ?? 0).Select(f => (f, at)), material, false);
                    if (fixture != null && b >= 0) Cutaway.Current?.TrackFixture(fixture, b, d.Z, outside ? new Vector2(-normal.X, -normal.Y) : Vector2.zero);
                    if (fixture != null) dressed.Add(fixture);
                    continue;
                }
                var key = (d.Z, b, !flat, d.Kind == "floorGrime");
                if (!faces.TryGetValue(key, out var list)) faces[key] = list = new List<(MedicalDetails.Face, Matrix4x4)>();
                foreach (var f in MedicalDetails.Of(d.Kind, d.Variant ?? 0)) list.Add((f, at));
            }
            foreach (var group in faces)
            {
                var o = Shapes($"Vestido {group.Key.b}{(group.Key.dirt ? " suciedad" : "")}", props[group.Key.k], group.Value, group.Key.dirt ? dirtMaterial : material, group.Key.cast);
                if (o == null) continue;
                if (group.Key.k > 0 && group.Key.b >= 0) Cutaway.Current?.Track(o, group.Key.b, group.Key.k);
                dressed.Add(o);
            }
        }

        /// <summary>MedicalDetails' faces, each placed by its matrix (0.10.1's frame, tiles), as one mesh under `parent`; null if none.</summary>
        static GameObject Shapes(string name, Transform parent, IEnumerable<(MedicalDetails.Face face, Matrix4x4 at)> faces, Material material, bool cast)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            foreach (var (face, at) in faces)
            {
                // In Unity's frame (metres, z north): the mirror turns the winding round (FrameView.Shapes).
                var p = face.points.Select(v => at.MultiplyPoint3x4(v)).Select(v => new Vector3(v.x * MapSpace.Tile, v.y * MapSpace.Tile, -v.z * MapSpace.Tile)).ToArray();
                if (p.Length < 3) continue;
                var n = -Vector3.Cross(p[1] - p[0], p[2] - p[0]).normalized;
                int start = vertices.Count;
                foreach (var v in p)
                {
                    vertices.Add(v);
                    normals.Add(n);
                    colours.Add(face.colour);
                }
                for (int k = 1; k + 1 < p.Length; k++)
                {
                    triangles.Add(start);
                    triangles.Add(start + k + 1);
                    triangles.Add(start + k);
                }
            }
            if (vertices.Count == 0) return null;
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            var o = new GameObject(name);
            o.transform.SetParent(parent, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = cast ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return o;
        }

        /// <summary>`o` on storey k of tile i's building fading with it in the cutaway (as Furnish's), and `o` back.</summary>
        GameObject Tracked(GameObject o, int i, int k)
        {
            int b = i >= 0 && i < plan.Owner.Length ? plan.Owner[i] : -1;
            if (o != null && k > 0 && b >= 0) Cutaway.Current?.Track(o, b, k);
            return o;
        }

        /// <summary>
        /// The map brought to `next` (the same map: a door opened, cover blown away, a floor given way; mapView.ts
        /// rebuild): only the tiles that changed are made again, with whatever stood over them too (a car over a tile
        /// that changed), and the storeys' floors if a slab was blown through. How many tiles were made again; -1 if `next` has
        /// other storeys (build it whole).
        /// </summary>
        /// <summary>BASTION_PIEZAS_LOG=1: each Update, what was searched since and what it took ([piezas] lines; G19).</summary>
        internal static readonly bool PiecesLog = Environment.GetEnvironmentVariable("BASTION_PIEZAS_LOG") == "1";

        public int Update(GameState next)
        {
            int levels = 1 + (next.Levels?.Count ?? 0);
            if (PiecesLog) Debug.Log($"[piezas] update: searched {s.Searched?.Count ?? -1} to {next.Searched?.Count ?? -1}, the same state {ReferenceEquals(s, next)}, the same list {ReferenceEquals(s.Searched, next.Searched)}, levels {levels} of {Storeys.Length}");
            if (levels != Storeys.Length || next.Width != s.Width || next.Height != s.Height) return -1;
            var changed = new HashSet<long>();
            // (Whether a wall, a window or a door changed: else the walls are as they were, and aren't laid again.)
            bool walled = false;
            for (int k = 0; k < levels; k++)
            {
                IList<string> before = TilesOf(k), after = TilesOf(next, k);
                List<int> was = DecorOf(k), now = DecorOf(next, k);
                int n = Mathf.Max(before.Count, after.Count);
                for (int i = 0; i < n; i++)
                {
                    string a = i < before.Count ? before[i] : null, b = i < after.Count ? after[i] : null;
                    int d = i < was.Count ? was[i] : -1, e = i < now.Count ? now[i] : -1;
                    if (a != b || d != e) changed.Add(Key(k, i));
                    if (a != b && (Walling.Contains(a ?? "") || Walling.Contains(b ?? ""))) walled = true;
                }
            }
            // Searched since (mapView.ts searchedSeen): the furniture opened, its contents before it, a car's boot up; a
            // room searched, its supermarket's shelves as stocked as they are now.
            int area = next.Width * next.Height;
            foreach (int place in (next.Searched ?? new List<int>()).Where(place => !searchedDrawn.Contains(place)).ToList())
            {
                searchedDrawn.Add(place);
                if (place / area < levels) changed.Add(Key(place / area, place % area));
                if (PiecesLog) Debug.Log($"[piezas] searched since: node {place} (storey {place / area}, tile {place % area % next.Width},{place % area / next.Width}), pieces {(next.Mission?.Pieces == null ? "none" : next.Mission.Pieces.Contains(place) ? "in" : "out")}, on it {(onTile.TryGetValue(Key(place / area, place % area), out var there) ? there.Count : 0)}");
            }
            if ((next.RoomsSearched?.Count ?? 0) != (s.RoomsSearched?.Count ?? 0))
                foreach (var m in next.Markets ?? new List<MarketSite>())
                    for (int y = m.Y; y < m.Y + m.H; y++)
                        for (int x = m.X; x < m.X + m.W; x++)
                            if (x >= 0 && y >= 0 && x < next.Width && y < next.Height) changed.Add(Key(0, y * next.Width + x));
            s = next;
            using (Marks[0].Auto())
            {
                Terrain();
                plan?.Follow(terrain);
            }
            // (A piece or a barricade worn a stage further changes no tile: the 'smashed' event.)
            using (Marks[1].Auto())
            {
                DrawPieces();
                DrawSiege();
                DrawDropped();
            }
            if (changed.Count == 0) return 0;
            using (Marks[2].Auto()) ground?.Rebuild(terrain, changed.Where(key => key >> 32 == 0).Select(key => (int)(uint)key).ToList());
            // The walls laid again whole; only the chunks whose pieces changed are made again.
            // (Only when a wall, a window or a door changed: 25 ms in the editor for a cover blown away, UI's 7/11.)
            if (walled)
            {
                WallLayout layout;
                using (Marks[3].Auto()) layout = WallLayout.Of(terrain, plan);
                using (Marks[4].Auto()) wallsView?.Lay(layout);
                CampDoors();
            }
            // What stood on a changed tile goes, and every tile it stood on is made again.
            var redo = new HashSet<long>(changed);
            foreach (long key in changed)
            {
                if (!onTile.TryGetValue(key, out var standing)) continue;
                foreach (var o in standing.ToList())
                {
                    redo.UnionWith(tilesOf[o]);
                    Drop(o);
                }
            }
            // A slab blown through since: the storeys' floors and decks again, with its hole; the parapets as they are.
            using (Marks[5].Auto())
            {
                int holes = Holes();
                if (holes != holesMade)
                {
                    holesMade = holes;
                    var (storeys, decks) = BuildingSurfaces.Upper(terrain, plan);
                    Upper(storeys, decks);
                }
            }
            using (Marks[6].Auto()) Parapets();
            using (Marks[9].Auto()) Furnish();
            using (Marks[10].Auto())
            {
                Dressing();
                Fitted();
                CampScenery();
            }
            using (Marks[11].Auto()) Night();
            using (Marks[7].Auto())
            {
                var done = new Dictionary<int, HashSet<int>>();
                foreach (int k in redo.Select(key => (int)(key >> 32)).Distinct()) done[k] = new HashSet<int>();
                foreach (long key in redo)
                {
                    int k = (int)(key >> 32), i = (int)(uint)key;
                    Decor(k, i, done[k]);
                }
                SeparatePileups();
                Woods(redo);
                if (PiecesLog) foreach (long key in redo) Debug.Log($"[piezas] made again: storey {key >> 32}, tile {(int)(uint)key % s.Width},{(int)(uint)key / s.Width}: {(onTile.TryGetValue(key, out var now) ? now.Count(o => o != null) : 0)} on it now");
            }
            using (Marks[8].Auto())
                if (snow != null) SnowCover.Mark(root, plan, s, GroundPlane());
            return redo.Count;
        }

        /// <summary>What a tile is when the walls draw it (WallLayout): its changing lays them again.</summary>
        static readonly HashSet<string> Walling = new HashSet<string> { TileKinds.Wall, TileKinds.Window, TileKinds.WindowBroken, TileKinds.Door, TileKinds.DoorOpen };

        /// <summary>Update's parts for the profiler (RendimientoLab.Parones; UI, 7/11: MapRebuild 47 ms).</summary>
        static readonly Unity.Profiling.ProfilerMarker[] Marks = new[] { "Terrain", "Pieces", "Ground", "Layout", "Walls", "Upper", "Parapets", "Decor", "Snow", "Furnish", "Dressing", "Night" }
            .Select(n => new Unity.Profiling.ProfilerMarker("Bastion.Art.Rebuild." + n)).ToArray();

        /// <summary>What is drawn on `tile` (its storey's props and things), as it is now.</summary>
        public IReadOnlyList<GameObject> On(Pos tile) =>
            tile != null && onTile.TryGetValue(Key(tile.Z, tile.Y * s.Width + tile.X), out var list) ? list.Where(o => o != null).ToList() : new List<GameObject>();

        /// <summary>The meshes of what Still joined, as they were before (a joined one's MeshFilter has the whole batch): for Outline.</summary>
        readonly Dictionary<Renderer, Mesh> unjoined = new Dictionary<Renderer, Mesh>();

        /// <summary>
        /// What a soldier opens, searches or pries on `tile` drawn again round itself (SearchOutline; Arturo's #3 of 7/11:
        /// «que se resalten con el símbolo de la acción, igual que los cuerpos y los coches»): a door's leaves, shut or open
        /// (WallsView.LeavesAt), or what stands on it (On: a loot box with its lid, a car, the furniture piled against a
        /// window, a doorway's boards). Each mesh again with `material` alone, a child of what it copies, so it goes with a
        /// leaf as it swings; a joined one (Still) from its own mesh as it was. None if nothing is drawn there.
        /// </summary>
        public List<GameObject> Outline(Pos tile, Material material)
        {
            var copies = new List<GameObject>();
            foreach (var r in ThingsAt(tile))
            {
                if (!(r is MeshRenderer)) continue;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = unjoined.TryGetValue(r, out var own) ? own : filter != null && !r.isPartOfStaticBatch ? filter.sharedMesh : null;
                if (mesh == null) continue;
                var copy = new GameObject(r.name + " (contorno)");
                copy.transform.SetParent(r.transform, false);
                copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                var drawn = copy.AddComponent<MeshRenderer>();
                drawn.sharedMaterials = Enumerable.Repeat(material, Mathf.Max(1, mesh.subMeshCount)).ToArray();
                drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                drawn.receiveShadows = false;
                copies.Add(copy);
            }
            return copies;
        }

        /// <summary>How high the top of what Outline would draw on `tile` stands (m, the world's), or null if nothing: where UI hangs its action's icon.</summary>
        public float? TopOf(Pos tile)
        {
            var drawn = ThingsAt(tile);
            return drawn.Count > 0 ? drawn.Max(r => r.bounds.max.y) : (float?)null;
        }

        /// <summary>What is drawn on `tile` and seen: a door's leaves on a door's tile, else what stands on it (On).</summary>
        List<Renderer> ThingsAt(Pos tile)
        {
            var found = new List<Renderer>();
            if (tile == null || s == null || tile.X < 0 || tile.Y < 0 || tile.X >= s.Width || tile.Y >= s.Height) return found;
            string kind = Bastion.Engine.Grid.KindAt(s, tile);
            if (kind == TileKinds.Door || kind == TileKinds.DoorOpen)
            {
                if (wallsView != null)
                    foreach (var leaf in wallsView.LeavesAt(tile.Z, tile.Y * s.Width + tile.X)) found.AddRange(leaf.GetComponentsInChildren<Renderer>());
            }
            else foreach (var o in On(tile)) found.AddRange(o.GetComponentsInChildren<Renderer>());
            return found.Where(r => r != null && r.enabled && r.gameObject.activeInHierarchy && !r.name.EndsWith(" (contorno)")).ToList();
        }

        /// <summary>`o` noted as standing on those tiles of storey k.</summary>
        void Own(GameObject o, int k, IEnumerable<int> tiles)
        {
            if (o == null) return;
            var keys = tiles.Select(i => Key(k, i)).ToList();
            // On a building's storey: it fades with the storey in the cutaway (floorFadePatch).
            int first = tiles.FirstOrDefault();
            if (k > 0 && plan != null && first >= 0 && first < plan.Owner.Length && plan.Owner[first] >= 0) Cutaway.Current?.Track(o, plan.Owner[first], k);
            tilesOf[o] = keys;
            foreach (long key in keys)
            {
                if (!onTile.TryGetValue(key, out var list)) onTile[key] = list = new List<GameObject>();
                list.Add(o);
            }
        }

        void Drop(GameObject o)
        {
            if (tilesOf.TryGetValue(o, out var keys))
                foreach (long key in keys)
                    if (onTile.TryGetValue(key, out var list)) list.Remove(o);
            tilesOf.Remove(o);
            DestroyNow(o);
        }

        static void DestroyNow(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        int GroundAt(int i) => s.Ground != null && i < s.Ground.Count ? s.Ground[i] : 0;

        /// <summary>Storey k's tiles (the ground's, or a level's: null where it has no slab).</summary>
        IList<string> TilesOf(int k) => TilesOf(s, k);

        static IList<string> TilesOf(GameState state, int k) => k == 0 ? (IList<string>)state.Tiles : state.Levels[k - 1].Tiles;

        List<int> DecorOf(int k) => DecorOf(s, k);

        static List<int> DecorOf(GameState state, int k) => (k == 0 ? state.Decor : state.Levels[k - 1].Decor) ?? new List<int>();

        /// <summary>A building's colours on its walls (BuildingLooks: outer and inner), once a building.</summary>
        (Vector3 outer, Vector3 inner) LooksOf(int b)
        {
            if (looks.TryGetValue(b, out var l)) return l;
            var of = BuildingLooks.Of(plan.Buildings[b]);
            return looks[b] = (new Vector3((float)of.outer.r, (float)of.outer.g, (float)of.outer.b), new Vector3((float)of.inner.r, (float)of.inner.g, (float)of.inner.b));
        }

        /// <summary>
        /// The buildings' floors, roofs, stairs and the tops of raised ground (BuildingSurfaces, buildings.ts buildStatic),
        /// what stands on the roofs (roofProps) and the parapets of flats (layParapets), in Bastion/Building's swatches:
        /// the ground floor's and raised ground's on the ground storey, each storey's floor and stairs on its own (so the
        /// storey in view hides what is above it), the roofs on Roofs, a deck one walks on on its storey.
        /// </summary>
        void BuildingParts()
        {
            var set = BuildingSurfaces.Of(terrain, plan);
            // The cutaway of these buildings, measured to their roofs (Building.top, just set).
            (root.GetComponent<Cutaway>() ?? root.gameObject.AddComponent<Cutaway>()).Reset(plan);
            var catalog = PieceCatalog.Load();
            Draw(Storeys[0], "Suelos", set.Floors, catalog?.floors, false);
            Draw(Storeys[0], "Terreno alto", set.Raised, catalog?.floors, false, weathered: true);
            Draw(Storeys[0], "Macizos", set.Solid, catalog?.floors, true);
            Draw(Roofs, "Tejados", set.Roofs, catalog?.roofs, true, fades: true, weathered: true);
            holesMade = Holes();
            Upper(set.Storeys, set.Decks);
            Parapets();
            foreach (var b in plan.Buildings)
            {
                if (b.kind == BuildingKinds.Ruin) continue;
                var parent = b.walkableRoof ? Storeys[Mathf.Clamp(b.storeys, 0, Storeys.Length - 1)] : Roofs;
                foreach (var r in BuildingSurfaces.RoofProps(b, (x, y) => BuildingSurfaces.DeckAt(plan, b, x, y)))
                    Cutaway.Current?.Track(PlaceGame(parent, r.id, Matrix4x4.Translate(new Vector3((float)r.x, (float)r.y, (float)r.z)) * Pieces.RotationY((float)r.yaw)), b.index, b.storeys);
            }
            Camping();
        }

        /// <summary>How many slabs have been blown through (BuildingPlan.Holed).</summary>
        int Holes()
        {
            int n = 0;
            for (int k = 1; k <= (s.Levels?.Count ?? 0); k++)
                for (int i = 0; i < s.Width * s.Height; i++)
                    if (plan.Holed(i, k)) n++;
            return n;
        }

        /// <summary>The storeys' floors and stairs, each on its storey (what is above the top one with it), and the decks; those there were go.</summary>
        void Upper(Surfaces storeys, Surfaces decks)
        {
            foreach (var o in upper) DestroyNow(o);
            upper.Clear();
            var catalog = PieceCatalog.Load();
            for (int k = 0; k < Storeys.Length; k++)
            {
                int level = k;
                bool Here(int l) => l == level || (level == Storeys.Length - 1 && l > level);
                upper.Add(Draw(Storeys[k], "Plantas", storeys, catalog?.floors, true, Here, true));
                upper.Add(Draw(Storeys[k], "Azoteas", decks, catalog?.roofs, true, Here, true, true));
            }
            upper.RemoveAll(o => o == null);
        }

        /// <summary>
        /// The parapets along the roof edges of flats (buildings.ts layParapets): on raised flats' low cover with nothing
        /// else on it, brick to the parapet's height and a stone coping, on every side above lower ground.
        /// </summary>
        void Parapets()
        {
            DestroyNow(parapets);
            int w = s.Width, h = s.Height;
            int Elev(int x, int y) => x < 0 || y < 0 || x >= w || y >= h || y * w + x >= s.Elev.Count ? 0 : s.Elev[y * w + x];
            var surfaces = new Surfaces();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    bool holds = plan.Raised[i] == BuildingPlan.RaisedFlats && s.Tiles[i] == TileKinds.Low
                        && (s.Decor == null || i >= s.Decor.Count || Bastion.Engine.Decor.DecorOf(s.Decor[i]) == null);
                    if (!holds) continue;
                    int e = Elev(x, y);
                    foreach (var d in Bastion.Engine.Grid.Dirs4)
                    {
                        if (Elev(x + d.X, y + d.Y) >= e) continue;
                        double ex = x + 0.5 + d.X * 0.5, ez = y + 0.5 + d.Y * 0.5, top = e * BuildingSurfaces.Storey;
                        double ax = d.X != 0 ? 0 : 0.5, az = d.X != 0 ? 0.5 : 0;
                        double ix = -d.X * BuildingSurfaces.ParapetThick, iz = -d.Y * BuildingSurfaces.ParapetThick;
                        var lo = new Vec3d(Math.Min(ex - ax, ex + ix), top, Math.Min(ez - az, ez + iz));
                        var hi = new Vec3d(Math.Max(ex + ax, ex + ix), top + BuildingSurfaces.Parapet, Math.Max(ez + az, ez + iz));
                        surfaces.Box(lo, hi, Swatch.Flat, BuildingSurfaces.Brick, -1);
                        surfaces.Box(new Vec3d(lo.x - 0.03, hi.y, lo.z - 0.03), new Vec3d(hi.x + 0.03, hi.y + 0.07, hi.z + 0.03), Swatch.Flat, BuildingSurfaces.Stone, -1);
                    }
                }
            parapets = Draw(walls[0], "Pretiles", surfaces, PieceCatalog.Load()?.floors, true);
        }

        /// <summary>
        /// Surfaces as a mesh in Unity's world (metres, z the other way, so every triangle turned round to keep its front),
        /// with what Bastion/Building's swatches read: the plane (TEXCOORD0), the patch (1), the colour (2), and with
        /// `fades` the building (+1) and storey they fade with in the cutaway (3), and whether they are `weathered` (roofs:
        /// weatherPatch); only the triangles of the storeys `keep`
        /// takes, if it is given. Null if there are none.
        /// </summary>
        static GameObject Draw(Transform parent, string name, Surfaces from, Material material, bool shadows, Func<int, bool> keep = null, bool fades = false, bool weathered = false)
        {
            if (from == null || from.Empty || material == null) return null;
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var planes = new List<Vector2>();
            var patches = new List<Vector4>();
            var colours = new List<Vector4>();
            var cuts = new List<Vector4>();
            int n = from.Vertices;
            var corners = new int[3];
            for (int t = 0; t + 2 < n; t += 3)
            {
                if (keep != null && !keep(Mathf.RoundToInt(from.Levels[t]))) continue;
                corners[0] = t;
                corners[1] = t + 2;
                corners[2] = t + 1;
                foreach (int v in corners)
                {
                    positions.Add(new Vector3(from.Position[v * 3] * MapSpace.Tile, from.Position[v * 3 + 1] * MapSpace.Tile, -from.Position[v * 3 + 2] * MapSpace.Tile));
                    normals.Add(new Vector3(from.Normal[v * 3], from.Normal[v * 3 + 1], -from.Normal[v * 3 + 2]));
                    planes.Add(new Vector2(from.Plane[v * 2], from.Plane[v * 2 + 1]));
                    patches.Add(new Vector4(from.Patch[v * 4], from.Patch[v * 4 + 1], from.Patch[v * 4 + 2], from.Patch[v * 4 + 3]));
                    colours.Add(new Vector4(from.Color[v * 3], from.Color[v * 3 + 1], from.Color[v * 3 + 2], 1));
                    cuts.Add(new Vector4(from.Roof[v], from.Levels[v], fades ? 1 : 0, weathered ? 1 : 0));
                }
            }
            if (positions.Count == 0) return null;
            var mesh = new Mesh { name = name, indexFormat = positions.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, planes);
            mesh.SetUVs(1, patches);
            mesh.SetUVs(2, colours);
            mesh.SetUVs(3, cuts);
            mesh.SetTriangles(Enumerable.Range(0, positions.Count).ToArray(), 0);
            mesh.RecalculateBounds();
            var o = new GameObject(name);
            o.transform.SetParent(parent, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return o;
        }

        /// <summary>A catalog model at 0.10.1's matrix (tiles): its placement turned into Unity's (S·m·S, metres) over the model as Place sets it up.</summary>
        GameObject PlaceGame(Transform parent, string id, Matrix4x4 game)
        {
            var o = Place(parent, id, Vector3.zero, 0);
            if (o == null) return null;
            var flip = Matrix4x4.Scale(new Vector3(1, 1, -1));
            var m = flip * WallsView.InMetres(game) * flip;
            o.transform.localPosition = m.GetPosition();
            o.transform.localRotation = m.rotation;
            o.transform.localScale = new Vector3(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude, m.GetColumn(2).magnitude);
            return o;
        }

        /// <summary>
        /// Tile i of storey k's decor (mapView.ts addProp): a cover tile's prop, picked from its set, turned, let off the
        /// grid, fitted; or the object over several tiles it is part of, once (`done`: the anchors already drawn).
        /// </summary>
        void Decor(int k, int i, HashSet<int> done)
        {
            var tiles = TilesOf(k);
            var decor = DecorOf(k);
            if (i >= tiles.Count || i >= decor.Count) return;
            // (On the ground, on the tile's own height: raised ground's, as mapView.ts has it; left out of the port, what
            // stands on a hill was drawn at its foot, inside it. A2a, 18/11.)
            float floor = k * MapSpace.Storey + (k == 0 && s.Elev != null && i < s.Elev.Count ? s.Elev[i] * MapSpace.Storey : 0);
            string tile = tiles[i];
            // A hack's terminal (mapView.ts addDecor 'console': the objective of a hack): its desk, its back to the wall beside it.
            if (tile == "console")
            {
                int cx0 = i % s.Width, cy0 = i / s.Width;
                string At(int x, int y) => x >= 0 && y >= 0 && x < s.Width && y < s.Height && y * s.Width + x < tiles.Count ? tiles[y * s.Width + x] : null;
                bool alongX = BuildingPlan.IsWallLike(At(cx0 - 1, cy0)) || BuildingPlan.IsWallLike(At(cx0 + 1, cy0));
                var desks = MapArt.Set("console");
                if (desks.Length > 0) Own(Place(props[k], desks[0], new Vector3((cx0 + 0.5f) * MapSpace.Tile, floor, -(cy0 + 0.5f) * MapSpace.Tile), alongX ? 0 : -90), k, new[] { i });
                return;
            }
            // A car blown up: its tiles floor now, its decor left (Rules' blast, Events): a burnt shell, not cover (E-12).
            if (k == 0 && tile == TileKinds.Floor && Carcass(i, tiles, decor, done)) return;
            if (tile != "low" && tile != "high") return;
            // The base's pieces are drawn whole (DrawPieces), and the Bastion's yard with it.
            if (k == 0 && pieces != null && ((pieces.at[i] >= 0 && BasePieces.Drawn.Contains(pieces.spots[pieces.at[i]].piece.Piece)) || pieces.yard.Has(i))) return;
            // A siege's barricade: its sandbags as worn as it is (DrawSiege).
            if (k == 0 && tile == "low" && s.Mission?.Siege != null && BasePieces.MadeAs(s, i % s.Width, i / s.Width) == 'b') return;
            // (A shopping plaza's own pieces, H9 G11: a cover tile with no decor, its mark says what it is: MapBuilder.Plaza.)
            if (PlazaPiece(k, i, tile == "low", floor)) return;
            var look = Bastion.Engine.Decor.DecorOf(decor[i]);
            if (look == null) return;
            // An object over several tiles: one model over all of them, from its anchor (mapView.ts drawThing).
            var thing = Bastion.Engine.Decor.ObjectAt(decor, s.Width, i);
            if (thing != null && thing.Tiles.Count > 1 && !OldBlock(thing, decor))
            {
                if (!done.Add(thing.Anchor)) return;
                // Whatever still stands on its tiles goes (made again with it).
                foreach (int j in thing.Tiles)
                    if (onTile.TryGetValue(Key(k, j), out var standing))
                        foreach (var o in standing.Where(o => o != null && o.transform.parent == props[k]).ToList()) Drop(o);
                using (MapLoad.Time("things")) Own(Thing(props[k], thing, floor), k, thing.Tiles);
                return;
            }
            if (Block(k, i, look, tiles, decor, done)) return;
            if (Fountain(k, i, look, tiles, decor, done)) return;
            // The base's pines are its own (Woods).
            if (pieces != null && tile == "high" && look.Kind == DecorKinds.Tree) return;
            if (look.Kind == "part") return;
            // A boarded doorway: its door the walls' (Doors), the planks over it.
            if (look.Kind == DecorKinds.DoorBoards)
            {
                BoardDoor(k, i, i % s.Width, i / s.Width, floor, look.Facing);
                return;
            }
            // A clinic's bed on a tile of its own that its dressing draws (stripped, or a body under its sheet): nothing more.
            if (look.Kind == "hospitalBed" && tile == "low" && BedVariant(k, i)) return;
            // A clinic's own furniture (mapView.ts medicalFurniture), the tall ones on high cover, the rest on low.
            if (MedicalDetails.IsFurniture(look.Kind) && tile == (MedicalDetails.FurnitureHigh(look.Kind) ? "high" : "low"))
            {
                Clinical(k, i, look, floor);
                return;
            }
            bool low = tile == "low";
            string set = MapArt.DecorSet(look.Kind, low, s.Biome, s.Site);
            // (A mark of a map that is one building says what this furniture is, H9: a forklift, a workbench, which 0.10.1 drew not.)
            bool marked = Marked(k, i);
            if (set == null && !marked) return;
            int x = i % s.Width, y = i / s.Width;
            float cx = x + 0.5f, cz = y + 0.5f;
            int turn = MapArt.Facing.Contains(look.Kind) ? (4 - look.Facing) % 4 : Mathf.FloorToInt(MapArt.Hash(x, y, 2) * 4);
            int wiggle = look.Kind == "tree" && low ? 1 : MapArt.Wiggle.TryGetValue(look.Kind, out int w) ? w : 0;
            float shift = wiggle == 2 ? 0.07f : wiggle == 1 ? 0.035f : 0;
            // 0.10.1's turn, counter-clockwise from above in tiles with y south; Unity's is the other way round.
            float yaw = wiggle == 2 ? MapArt.Hash(x, y, 7) * 360 : turn * 90 + (wiggle == 1 ? (MapArt.Hash(x, y, 6) - 0.5f) * 0.16f * Mathf.Rad2Deg : 0);
            // A loot box (mapView.ts lootBox): shut with its lid on, or searched open.
            if (LootBox(k, i, look.Kind, turn, floor)) return;
            // Searched furniture (mapView.ts addDecor): opened, its contents on the floor in front of it.
            // (Not what is searched piece by piece, G19: opened or emptied as its own, nothing on the floor.)
            if (SearchedAt(k, i) && !look.Kind.StartsWith("loot") && PieceOf(k, i) == Piece.None)
            {
                var front = Bastion.Engine.Grid.Dirs4[MapArt.Facing.Contains(look.Kind) ? look.Facing : Mathf.FloorToInt(MapArt.Hash(x, y, 2) * 4)];
                var middle = new Vector3((x + 0.5f) * MapSpace.Tile, floor, -(y + 0.5f) * MapSpace.Tile);
                GameObject opened = null;
                if (look.Kind == "wardrobe" && !low) opened = OpenWardrobe(Place(props[k], "wardrobeOpen", middle, -turn * 90), x + 0.5f, y + 0.5f, front);
                else if (look.Kind == "crates" && low) opened = Place(props[k], "crateOpen", middle, -turn * 90);
                Own(opened, k, new[] { i });
                Ransack(k, i, look.Kind, front, floor);
                if (opened != null) return;
            }
            if (look.Kind == "windowBarricade")
            {
                BarricadeWindow(k, i, x, y, floor, look.Facing);
                return;
            }
            if (marked && Furniture(k, i, low, floor)) return;
            if (set == null) return;
            if (Stacked(k, i, look, low, turn, floor)) return;
            if (Furnished(k, i, look, low, turn, floor)) return;
            var ids = MapArt.Set(set);
            string id = ids[Mathf.Min(ids.Length - 1, Mathf.FloorToInt(MapArt.Hash(x, y, 1) * ids.Length))];
            // J03: a street's vending machine searched, or with nothing from the start (G19's way), smashed open and bare.
            if (id == "vending" && (PieceOf(k, i) == Piece.Searched || PieceOf(k, i) == Piece.Empty)) id = "vendingOpen";
            var placed = Place(props[k], id, new Vector3(cx * MapSpace.Tile, floor, -cz * MapSpace.Tile), -yaw);
            // N19: within two tiles of La Lata's place a tree or a rock keeps to its own tile (a crown, a boulder's bulk
            // went through the bus's side from the tile beside it): narrower, a tree less so in height. Still there: it is cover.
            if (placed != null && (look.Kind == "tree" || look.Kind == "rock") && LaLata.InHole(LaLata.Hole(s), cx, cz, 2.5))
            {
                var box = BoundsIn(placed, placed.transform);
                float half = Mathf.Max(Mathf.Abs(box.min.x), Mathf.Abs(box.max.x), Mathf.Abs(box.min.z), Mathf.Abs(box.max.z));
                float narrow = half > 0.5f * MapSpace.Tile ? 0.5f * MapSpace.Tile / half : 1;
                placed.transform.localScale = new Vector3(narrow, look.Kind == "tree" ? Mathf.Sqrt(narrow) : narrow, narrow);
            }
            Own(placed, k, new[] { i });
            // A fence's rails, from its middle to each fence or gate post beside it still standing (boards in town, wire elsewhere).
            if (look.Kind == "fence" || look.Kind == "gatePost")
            {
                var rails = MapArt.Set(s.Biome == "city" ? "fenceBoards" : "fenceRails");
                for (int f = 0; f < 4; f++)
                {
                    var d = Bastion.Engine.Grid.Dirs4[f];
                    if (!FenceAt(x + d.X, y + d.Y) || rails.Length == 0) continue;
                    Own(Place(props[k], rails[0], new Vector3((x + 0.5f) * MapSpace.Tile, floor, -(y + 0.5f) * MapSpace.Tile), -((4 - f) % 4) * 90), k, new[] { i });
                }
            }
        }

        /// <summary>Whether a clinic's dressing draws the bed anchored on tile i of storey k itself (mapView.ts bedVariants: stripped, or a body under its sheet).</summary>
        bool BedVariant(int k, int i) =>
            (s.Medical ?? new List<MedicalSite>()).Any(m => m.Dressing != null && m.Dressing.Any(d => (d.Kind == "bareBed" || d.Kind == "coveredBed") && d.Z == k && d.Y * s.Width + d.X == i));

        /// <summary>
        /// A clinic's own furniture on tile i of storey k (mapView.ts dressed: medicalFurniture), turned the way it faces, a
        /// little askew as worn as its building is (medicalWear); a dark one now and then; the cart with its kit on top.
        /// </summary>
        void Clinical(int k, int i, DecorLook look, float floor)
        {
            int x = i % s.Width, y = i / s.Width;
            // G19: a cabinet of medicines empty from the start or searched, open and bare, a shelf of them bare; a cart
            // searched, without its kit.
            var piece = PieceOf(k, i);
            bool open = piece == Piece.Searched || piece == Piece.Empty;
            var faces = MedicalDetails.Furniture(look.Kind, MapArt.Hash(x, y, 73 + k) < 0.6f, open);
            int owner = plan != null && i < plan.Owner.Length ? plan.Owner[i] : -1;
            double wear = owner >= 0 && owner < plan.Buildings.Count ? plan.Buildings[owner].medicalWear ?? 0 : 0;
            float yaw = (4 - look.Facing) % 4 * (Mathf.PI / 2) + (MapArt.Hash(x, y, 19) - 0.5f) * (float)wear * 0.7f;
            var at = Matrix4x4.TRS(new Vector3(x + 0.5f, floor / MapSpace.Tile, y + 0.5f), Quaternion.AngleAxis(yaw * Mathf.Rad2Deg, Vector3.up), Vector3.one);
            var shapes = faces.Select(f => (f, at));
            // (What its dressing lays on a cart, MedicalDressing's supplies at 0.60, with it while it holds something.)
            if (look.Kind == "medicalCart" && piece == Piece.Full) shapes = shapes.Concat(MedicalDetails.Of("medicalSupplies").Select(f => (f, at * Matrix4x4.Translate(new Vector3(0, 0.60f, 0)))));
            var o = Shapes($"Mueble {look.Kind}", props[k], shapes, Resources.Load<Material>("FrameShape"), true);
            Own(o, k, new[] { i });
            if (look.Kind == "medicalCart" && !open) Own(PlaceGame(props[k], "clinicalKit", at * Matrix4x4.Translate(new Vector3(-0.08f, 0.59f, -0.03f))), k, new[] { i });
        }

        /// <summary>A fence or gate post still standing on tile (x, y) (mapView.ts fenceAt: the ground's): the fences beside it run their rails to it.</summary>
        bool FenceAt(int x, int y)
        {
            if (x < 0 || y < 0 || x >= s.Width || y >= s.Height) return false;
            int i = y * s.Width + x;
            if (i >= s.Tiles.Count || s.Tiles[i] != "low" || s.Decor == null || i >= s.Decor.Count) return false;
            string kind = Bastion.Engine.Decor.DecorOf(s.Decor[i])?.Kind;
            return kind == "fence" || kind == "gatePost";
        }

        /// <summary>A square's fountain (mapView.ts FOUNTAIN): its rim's pieces low, the statue in the middle of a big one high.</summary>
        static readonly Dictionary<string, string> FountainParts = new Dictionary<string, string> { ["fountain"] = "low", ["fountainCorner"] = "low", ["statue"] = "high" };

        /// <summary>
        /// A square's fountain (mapView.ts): the basin whole over its 3 × 3 (the statue its top) or its 2 × 2, while all of
        /// it stands, from the middle of its block; shot up, its pieces are rubble (MapArt.DecorSet). By the forest road the
        /// statue is the lumberjack's.
        /// </summary>
        bool Fountain(int k, int i, DecorLook look, IList<string> tiles, IList<int> decor, HashSet<int> done)
        {
            if (!FountainParts.ContainsKey(look.Kind) || (look.Kind == "statue" && s.Site == "roadside")) return false;
            int w = s.Width, h = s.Height;
            var block = new List<int> { i };
            var seen = new HashSet<int> { i };
            for (int n = 0; n < block.Count; n++)
            {
                int tx = block[n] % w, ty = block[n] / w;
                foreach (var d in Bastion.Engine.Grid.Dirs4)
                {
                    int nx = tx + d.X, ny = ty + d.Y, j = ny * w + nx;
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h || seen.Contains(j) || j >= decor.Count) continue;
                    var other = Bastion.Engine.Decor.DecorOf(decor[j]);
                    if (other == null || !FountainParts.ContainsKey(other.Kind)) continue;
                    seen.Add(j);
                    block.Add(j);
                }
            }
            int x0 = block.Min(t => t % w), y0 = block.Min(t => t / w);
            int bw = block.Max(t => t % w) - x0 + 1, bh = block.Max(t => t / w) - y0 + 1;
            bool whole = block.All(t => t < tiles.Count && tiles[t] == FountainParts[Bastion.Engine.Decor.DecorOf(decor[t]).Kind]);
            if (!whole || bw != bh || bw < 2) return false;
            int anchor = (y0 + bh / 2) * w + x0 + bw / 2;
            if (!done.Add(anchor)) return true;
            var basin = Place(props[k], "fountainWhole", new Vector3((x0 + bw / 2f) * MapSpace.Tile, k * MapSpace.Storey, -(y0 + bh / 2f) * MapSpace.Tile), 0);
            if (basin != null) basin.transform.localScale = Vector3.one * (bw / 3f);
            Own(basin, k, block);
            return true;
        }

        /// <summary>A supermarket's shelving as stocked as it is: the odds of each look (full, gaps, bare, empty) by stock (mapView.ts SHELF_LOOKS).</summary>
        static readonly float[][] ShelfLooks = { new[] { 0.6f, 0.4f, 0, 0 }, new[] { 0.1f, 0.3f, 0.4f, 0.2f }, new[] { 0, 0.1f, 0.45f, 0.45f } };
        static readonly string[] Gondolas = { "gondola", "gondolaGaps", "gondolaBare", "gondolaEmpty" };
        static readonly string[] WallShelves = { "wallShelf", "wallShelfGaps", "wallShelfBare", "wallShelfEmpty" };
        /// <summary>A grocer's shelves: full, picked over or stripped, these odds.</summary>
        static readonly float[] GrocerShelf = { 0.3f, 0.45f, 0.25f };
        /// <summary>The shelving stretched up from its models' height at a tile long (to 1.35 m), a row's low end to 0.75; a wall shelf this far back (tiles).</summary>
        const float ShelfTall = 1.36f, EndTall = 1.35f, WallShelfBack = 0.28f;

        /// <summary>
        /// What mapView.ts addDecor builds of more than one prop, or stood otherwise: pallets stacked, three for low cover and
        /// six for high, each a little askew; high crates a big one with a smaller one on it, askew; a house's television
        /// on its stand; a wardrobe or a cabinet low cover knocked over on its face (#15); the factory's genset, high,
        /// stood taller (1.9).
        /// </summary>
        bool Stacked(int k, int i, DecorLook look, bool low, int turn, float floor)
        {
            int x = i % s.Width, y = i / s.Width;
            float cx = x + 0.5f, cz = y + 0.5f, T = MapSpace.Tile;
            // (0.10.1's frame in tiles to Unity's: z the other way, and the turns with it.)
            Vector3 At(float ax, float ay, float az) => new Vector3(ax * T, floor + ay * T, -az * T);
            float yaw = turn * 90;
            switch (look.Kind)
            {
                case "pallets":
                    for (int n = 0, of = low ? 3 : 6; n < of; n++)
                    {
                        float R(int salt) => MapArt.Hash(x, y, 40 + n * 3 + salt) - 0.5f;
                        Own(Place(props[k], "pallet", At(cx + R(0) * 0.06f, n * 0.19f, cz + R(1) * 0.06f), -(yaw + R(2) * 0.12f * Mathf.Rad2Deg)), k, new[] { i });
                    }
                    return true;
                case "crates" when !low:
                    Own(Place(props[k], "crates", At(cx, 0, cz), -yaw), k, new[] { i });
                    Own(Place(props[k], "crate", At(cx + (MapArt.Hash(x, y, 11) - 0.5f) * 0.12f, (float)Measure("crates").top, cz + (MapArt.Hash(x, y, 12) - 0.5f) * 0.12f),
                        -(yaw + (MapArt.Hash(x, y, 13) - 0.5f) * 0.6f * Mathf.Rad2Deg)), k, new[] { i });
                    return true;
                case "tvStand" when low:
                    Own(Place(props[k], "tvStand", At(cx, 0, cz), -yaw), k, new[] { i });
                    Own(Place(props[k], "television", At(cx, (float)Measure("tvStand").top, cz), -(yaw + (MapArt.Hash(x, y, 16) - 0.5f) * 0.2f * Mathf.Rad2Deg)), k, new[] { i });
                    return true;
                case "wardrobe" when low:
                case "cabinet" when low:
                {
                    var d = Bastion.Engine.Grid.Dirs4[look.Facing];
                    var ids = MapArt.Set(look.Kind);
                    if (ids.Length == 0) return false;
                    string id = ids[Mathf.Min(ids.Length - 1, Mathf.FloorToInt(MapArt.Hash(x, y, 1) * ids.Length))];
                    var o = Place(props[k], id, At(cx + d.X * 0.35f, 0.28f, cz + d.Y * 0.35f), 0);
                    // (Euler(π/2, yaw, 0, 'YXZ') there: about y, then onto its face about x.)
                    if (o != null) o.transform.rotation = Quaternion.AngleAxis(-(yaw + (MapArt.Hash(x, y, 17) - 0.5f) * 0.3f * Mathf.Rad2Deg), Vector3.up) * Quaternion.AngleAxis(-90, Vector3.right);
                    Own(o, k, new[] { i });
                    return true;
                }
                case "machine" when !low:
                {
                    var o = Place(props[k], "machine", At(cx, 0, cz), -yaw);
                    if (o != null) o.transform.localScale = new Vector3(1, 1.9f, 1);
                    Own(o, k, new[] { i });
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Furniture as its building is (mapView.ts addDecor): a shop's counter its own; a supermarket's shelving, gondolas
        /// with goods both ways, along its walls wall shelves, a row's low end a display turned to the checkouts; a
        /// grocer's (its FOOD sign) the supermarket's gondolas; tall shelves a house's or an office's (or a bookshop's)
        /// bookcases, else shelving; a tall cabinet. Under a supermarket's shelving, what fell off it (Litter).
        /// </summary>
        bool Furnished(int k, int i, DecorLook look, bool low, int turn, float floor)
        {
            if (look.Kind != "counter" && look.Kind != "shelf" && look.Kind != "cabinet") return false;
            int x = i % s.Width, y = i / s.Width;
            float cx = x + 0.5f, cz = y + 0.5f;
            int b = plan != null && i < plan.Owner.Length ? plan.Owner[i] : -1;
            var bd = b >= 0 && b < plan.Buildings.Count ? plan.Buildings[b] : null;
            string id;
            float tall = 1;
            int quarter = turn;
            // (A supermarket's shelving: how stocked, against a wall, from its tile's middle; its litter round it.)
            int stock = -1;
            bool against = false;
            float mx = cx, mz = cz;
            if (look.Kind == "counter")
            {
                if (!low) return false;
                id = bd != null && bd.kind != BuildingKinds.House ? "shopCounter" : "counter";
            }
            else if (look.Kind == "shelf" && bd?.market != null)
            {
                var back = Bastion.Engine.Grid.Dirs4[(look.Facing + 2) % 4];
                int at = (y + back.Y) * s.Width + x + back.X;
                string behind = at >= 0 && at < s.Tiles.Count ? s.Tiles[at] : null;
                bool wall = behind == "wall" || behind == "window" || behind == "windowBroken";
                stock = MarketStock(x, y);
                against = wall;
                var odds = ShelfLooks[stock];
                float pick = MapArt.Hash(x, y, 80);
                int n = 0;
                while (n < 3 && pick >= odds[n]) pick -= odds[n++];
                id = low ? "endDisplay" : (wall ? WallShelves : Gondolas)[n];
                quarter = low ? (4 - bd.market.Value) % 4 : turn;
                tall = low ? EndTall : ShelfTall;
                float push = wall && !low ? WallShelfBack : 0;
                cx += back.X * push;
                cz += back.Y * push;
            }
            else if (look.Kind == "shelf" && !low && bd?.kind == BuildingKinds.Shop && WallLayout.ShopSign(s, bd) == "grocer")
            {
                float pick = MapArt.Hash(x, y, 80);
                int n = 0;
                while (n < 2 && pick >= GrocerShelf[n]) pick -= GrocerShelf[n++];
                id = Gondolas[n];
                tall = ShelfTall;
            }
            else if (!low)
            {
                bool books = bd != null && (bd.kind == BuildingKinds.House || bd.kind == BuildingKinds.Office || (bd.kind == BuildingKinds.Shop && ShopTradeIn(bd) == "books") || (bd.kind == BuildingKinds.Hall && bd.look < 0.3));
                id = look.Kind == "shelf" ? (books ? "bookshelf" : "shelfHigh") : "cabinet";
            }
            else return false;
            var placed = Place(props[k], id, new Vector3(cx * MapSpace.Tile, floor, -cz * MapSpace.Tile), -quarter * 90);
            if (placed != null) placed.transform.localScale = new Vector3(1, tall, 1);
            Own(placed, k, new[] { i });
            if (stock >= 0) Litter(k, i, mx, mz, floor, look.Facing, against, stock);
            return true;
        }

        /// <summary>
        /// A loot box (mapView.ts lootBox; LOOT_KINDS) on tile i of storey k, turned `turn` quarters: its box with its lid
        /// (and what sits on it) on, shut; searched, open, the lid and what was in it on the floor before it.
        /// </summary>
        bool LootBox(int k, int i, string kind, int turn, float floor)
        {
            if (kind != "lootWeapons" && kind != "lootMedical" && kind != "lootAmmo" && kind != "lootFood") return false;
            bool open = SearchedAt(k, i);
            float x = i % s.Width + 0.5f, z = i / s.Width + 0.5f, yaw = turn * Mathf.PI / 2, c = Mathf.Cos(yaw), sn = Mathf.Sin(yaw);
            float R(int salt) => MapArt.Hash((double)x, z, 70 + salt);
            // A prop at (dx, dz) from the tile's middle in the box's own frame (tiles, 0.10.1's), `dy` up, turned `more` (rad).
            GameObject Put(string id, float dx, float dz, float dy = 0, float more = 0, bool shadows = true)
            {
                float px = x + dx * c + dz * sn, pz = z - dx * sn + dz * c;
                var o = Place(props[k], id, new Vector3(px * MapSpace.Tile, floor + dy * MapSpace.Tile, -pz * MapSpace.Tile), -(yaw + more) * Mathf.Rad2Deg);
                Own(shadows ? o : Flat(o), k, new[] { i });
                return o;
            }
            var box = Put(kind, 0, 0);
            // How high the box stands as placed (tiles), for what goes on it.
            var parts = box != null ? box.GetComponentsInChildren<Renderer>() : new Renderer[0];
            float top = parts.Length > 0 ? (parts.Max(r => r.bounds.max.y) - floor) / MapSpace.Tile : 0.3f;
            switch (kind)
            {
                case "lootWeapons":
                    if (open) Put("lootWeaponsLid", 0.05f, 0.5f, 0, 0.25f + R(1) * 0.3f, false);
                    else Put("lootWeaponsLid", 0, 0, top * 0.98f);
                    break;
                case "lootMedical":
                    if (open)
                    {
                        Put("lootMedicalKit", -0.25f, 0.5f, 0, R(1) * 2);
                        Put("lootPills", 0.2f, 0.45f, 0, R(2) * 6, false);
                        Put("lootPills", 0.32f, 0.58f, 0, R(3) * 6, false);
                    }
                    else Put("lootMedicalKit", 0, 0, top, 0.2f);
                    break;
                case "lootAmmo":
                    if (open)
                    {
                        Put("lootAmmoLid", 0.1f, 0.5f, 0, 0.3f + R(1) * 0.3f, false);
                        Put("lootAmmoCanOpen", -0.3f, 0.52f, 0, R(2) * 3);
                    }
                    else
                    {
                        Put("lootAmmoLid", 0, 0, top * 0.98f);
                        Put("lootAmmoCan", 0, 0, top + 0.02f, 0.4f);
                    }
                    break;
                case "lootFood":
                    if (open)
                    {
                        Put("lootFoodTop", -0.2f, 0.52f, 0, R(1) * 2);
                        Put("lootCan", 0.18f, 0.45f, 0, R(2) * 6, false);
                        Put("lootCan2", 0.3f, 0.58f, 0, R(3) * 6, false);
                        Put("lootRice", 0.05f, 0.62f, 0, R(4) * 6, false);
                    }
                    else Put("lootFoodTop", 0.04f, -0.03f, top, 0.35f);
                    break;
            }
            return true;
        }

        /// <summary>Whether tile i of storey k was searched (GameState.Searched, by node: grid.ts nodeOf).</summary>
        bool SearchedAt(int k, int i) => s.Searched != null && s.Searched.Contains(k * s.Width * s.Height + i);

        /// <summary>
        /// What a search leaves in front of a piece of furniture (mapView.ts ransack; `front` the way it faces): drawers
        /// pulled out and dropped, papers, clothes, opened boxes.
        /// </summary>
        void Ransack(int k, int i, string kind, Vec2 front, float floor)
        {
            int x = i % s.Width, y = i / s.Width;
            float R(int salt) => MapArt.Hash(x, y, 60 + salt);
            void Drop(string id, float along, float @out, int salt, bool shadows = false)
            {
                // (On 0.10.1's plane, tiles, z south: out the way it faces, along across it.)
                float px = x + 0.5f + front.X * @out - front.Y * along, pz = y + 0.5f + front.Y * @out + front.X * along;
                var o = Place(props[k], id, new Vector3(px * MapSpace.Tile, floor + 0.003f * MapSpace.Tile, -pz * MapSpace.Tile), -R(salt) * 360);
                Own(shadows ? o : Flat(o), k, new[] { i });
            }
            switch (kind)
            {
                case "desk":
                case "cabinet":
                case "counter":
                    Drop("drawer", (R(1) - 0.5f) * 0.4f, 0.55f, 2, true);
                    Drop("papers", (R(3) - 0.5f) * 0.5f, 0.6f, 4);
                    break;
                case "wardrobe":
                case "bed":
                    Drop("laundry", (R(1) - 0.5f) * 0.4f, 0.55f, 2);
                    if (kind == "bed") Drop("papers", (R(3) - 0.5f) * 0.5f, 0.5f, 4);
                    break;
                case "shelf":
                case "rack":
                    Drop("cardboard", (R(1) - 0.5f) * 0.4f, 0.55f, 2, true);
                    Drop("papers", (R(3) - 0.5f) * 0.5f, 0.6f, 4);
                    break;
                case "crates":
                    Drop("crateLid", (R(1) - 0.5f) * 0.3f, 0.62f, 2);
                    break;
                case "boot":
                    // (A whole car's boot, behind its bumper: Thing.)
                    Drop("cardboard", (R(1) - 0.5f) * 0.4f, 1.2f, 2, true);
                    Drop("papers", (R(3) - 0.5f) * 0.6f, 1.35f, 4);
                    Drop("laundry", (R(5) - 0.5f) * 0.5f, 1.15f, 6);
                    break;
                case "table":
                    Drop("papers", (R(3) - 0.5f) * 0.5f, 0.5f, 4);
                    break;
            }
        }

        /// <summary>
        /// A wardrobe someone has searched (mapView.ts openWardrobe): its doors swung wide out to the room, past square,
        /// and its drawers pulled out, (cx, cz) its tile's middle (tiles); `wardrobe` Town's with its parts apart, back.
        /// </summary>
        static GameObject OpenWardrobe(GameObject wardrobe, float cx, float cz, Vec2 front)
        {
            if (wardrobe == null) return null;
            // Its frame in Unity's world: out the way it faces, and along it (0.10.1's piece x: the facing's (y, −x), z flipped).
            var @out = new Vector3(front.X, 0, -front.Y);
            var along = new Vector3(front.Y, 0, front.X);
            var parts = wardrobe.GetComponentsInChildren<Renderer>().ToList();
            for (int k = 0; k < parts.Count; k++)
            {
                var part = parts[k].transform;
                var box = parts[k].bounds;
                var corners = new[] { box.min, box.max, new Vector3(box.min.x, box.min.y, box.max.z), new Vector3(box.max.x, box.min.y, box.min.z) };
                float lo = corners.Min(c => Vector3.Dot(c, along)), hi = corners.Max(c => Vector3.Dot(c, along)), face = corners.Max(c => Vector3.Dot(c, @out));
                Vector3 At(float a) => along * a + @out * face + Vector3.up * box.center.y;
                // A door hinged at its outer edge, the front: from there to its other edge now 1.9 rad round, out to the room.
                void Swing(Vector3 hinge, Vector3 was, float side)
                {
                    var now = Mathf.Cos(1.9f) * side * along + Mathf.Sin(1.9f) * @out;
                    part.RotateAround(hinge, Vector3.up, Vector3.SignedAngle(was, now, Vector3.up));
                }
                if (part.name.EndsWith("Door_01")) Swing(At(lo), along, 1);
                else if (part.name.EndsWith("Door_02")) Swing(At(hi), -along, -1);
                else if (part.name.Contains("Drawer")) part.position += @out * ((0.1f + MapArt.Hash(k, Mathf.RoundToInt(cx * 7 + cz), 3) * 0.18f) * MapSpace.Tile);
            }
            return wardrobe;
        }

        /// <summary>How much falls off a supermarket's shelving by its stock (mapView.ts SHELF_LITTER).</summary>
        static readonly float[] ShelfLitter = { 0.9f, 1.3f, 1.6f };

        /// <summary>
        /// What fell off a supermarket's shelving into the aisle (mapView.ts addDecor), either side of a gondola (a wall
        /// shelf's, its front), the more the emptier: papers and wrappers, a few cans rolled about lying on their sides, and
        /// once it was searched or stripped, boxes torn down. (cx, cz) the tile's middle (tiles), its front `facing`.
        /// </summary>
        void Litter(int k, int i, float cx, float cz, float floor, int facing, bool wall, int stock)
        {
            int x = i % s.Width, y = i / s.Width;
            var front = Bastion.Engine.Grid.Dirs4[facing];
            int litter = (int)Math.Floor(ShelfLitter[stock] * MapArt.Hash(x, y, 81) * 2);
            for (int n = 0; n < litter; n++)
            {
                float R(int salt) => MapArt.Hash(x, y, 82 + n * 7 + salt);
                float side = wall || R(0) < 0.5f ? 1 : -1;
                float @out = side * (0.62f + R(1) * 0.22f), along = (R(2) - 0.5f) * 0.8f;
                // (On 0.10.1's plane, tiles, z south; up in tiles over the floor.)
                Vector3 At(float dx, float dz, float up) => new Vector3((cx + front.X * (@out + dz) - front.Y * (along + dx)) * MapSpace.Tile, floor + up * MapSpace.Tile, -(cz + front.Y * (@out + dz) + front.X * (along + dx)) * MapSpace.Tile);
                float what = R(3);
                if (what < 0.3f && stock > 0)
                {
                    var box = Place(props[k], R(4) < 0.5f ? "cardboard" : "cardboard2", At(0, 0, 0), -R(4) * 360);
                    if (box != null) box.transform.localScale = Vector3.one * 0.8f;
                    Own(box, k, new[] { i });
                }
                else if (what < 0.65f) Own(Flat(Place(props[k], "papers", At(0, 0, 0.003f), -R(4) * 360)), k, new[] { i });
                else
                    for (int c = 0; c < 2 + (int)Math.Floor(R(4) * 2); c++)
                    {
                        var can = Place(props[k], $"canFallen{(n + c) % 3 + 1}", At((R(5 + c) - 0.5f) * 0.25f, (R(6 + c) - 0.5f) * 0.18f, 0.025f), 0);
                        // On its side, rolled any way (three's Euler(π/2, θ, 0, 'YXZ'), its z the other way).
                        if (can != null) can.transform.rotation = Quaternion.Euler(-90, -R(7 + c) * 360, 0);
                        Own(Flat(can), k, new[] { i });
                    }
            }
        }

        /// <summary>`o` casting no shadow (what lies flat, as 0.10.1 adds it), and `o` back.</summary>
        static GameObject Flat(GameObject o)
        {
            if (o != null) foreach (var r in o.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return o;
        }

        /// <summary>A supermarket's stock where (x, y) is (mapView.ts marketStock): 0 stocked, 1 stocked but searched since, 2 stripped.</summary>
        int MarketStock(int x, int y)
        {
            var m = s.Markets?.FirstOrDefault(q => x >= q.X && x < q.X + q.W && y >= q.Y && y < q.Y + q.H);
            if (m == null || m.Stock != MarketStocks.Full) return 2;
            LootRoom room = null;
            for (int n = 0; n < m.W * m.H && room == null; n++) room = Looting.RoomAt(s, new Pos { X = m.X + n % m.W, Y = m.Y + n / m.W, Z = 0 });
            return room != null && s.RoomsSearched != null && s.RoomsSearched.Contains(room.Id) ? 1 : 0;
        }

        /// <summary>A shop's trade as its floor shows it (homeFurnishing.ts shopTradeIn), else by its looks.</summary>
        string ShopTradeIn(Building b)
        {
            for (int y = b.y0; y <= b.y1; y++)
                for (int x = b.x0; x <= b.x1; x++)
                {
                    int i = y * s.Width + x;
                    string kind = s.Decor != null && i < s.Decor.Count ? Bastion.Engine.Decor.DecorOf(s.Decor[i])?.Kind : null;
                    if (kind == "cafeTable") return "cafe";
                    if (kind == "readingTable") return "books";
                    if (kind == "drinksFridge") return "grocer";
                }
            return b.look < 0.3 ? "books" : b.look < 0.55 ? "cafe" : "grocer";
        }

        /// <summary>An object over several tiles, from its anchor: its model in the middle of its tiles, turned the way it faces.</summary>
        GameObject Thing(Transform parent, DecorObject thing, float floor)
        {
            int x0 = thing.Tiles.Min(t => t % s.Width), x1 = thing.Tiles.Max(t => t % s.Width);
            int y0 = thing.Tiles.Min(t => t / s.Width), y1 = thing.Tiles.Max(t => t / s.Width);
            int ax = thing.Anchor % s.Width, ay = thing.Anchor / s.Width;
            string id;
            // A car crashed or left in the road (GameState.wrecks, Arturo 1/11), or one burning (GameState.fires).
            var wreck = thing.Kind == "carFront" && floor == 0 ? s.Wrecks?.FirstOrDefault(w => w.Anchor == thing.Anchor) : null;
            bool burning = thing.Kind == "carFront" && floor == 0 && Burning.Car(s, thing.Anchor);
            // The police car of the campaign's first mission (MissionState.PoliceCar, Arturo 1/11: its two pistols to search for).
            bool police = thing.Kind == "carFront" && floor == 0 && s.Mission?.PoliceCar != null && s.Mission.PoliceCar.Contains(thing.Anchor);
            // A police station's bench and cell bunk, as their marks say (H9 §3, MapBuilder.Police.cs).
            var marked = PoliceThing(parent, thing, floor);
            if (marked != null) return marked;
            switch (thing.Kind)
            {
                case "carFront":
                    var cars = MapArt.Set("carFront");
                    id = cars[Mathf.Min(cars.Length - 1, Mathf.FloorToInt(MapArt.Hash(ax, ay, 1) * cars.Length))];
                    // One that crashed or burns is a wreck, never one of the whole cars; one burning, a rusted shell.
                    if ((wreck != null && wreck.Kind != WreckKinds.Abandoned || burning) && !Wrecks.Contains(id)) id = Crashed[Mathf.FloorToInt(MapArt.Hash(ax, ay, 14) * Crashed.Length)];
                    if (burning) id = "carRusted";
                    // G21 (Arturo, 19/11, cuadro 74: «oxidado = no se registra»), where the mission says which cars were
                    // rifled before the squad came (MissionState.Rifled): rusted, those and the wrecks, which have no boot to
                    // search; whole, every other, one of the set's whole ones. A fight begun before, as it was.
                    if (floor == 0 && s.Mission?.Rifled != null && !burning)
                    {
                        bool rusted = wreck != null || s.Mission.Rifled.Contains(thing.Anchor);
                        if (rusted && !Wrecks.Contains(id)) id = Crashed[Mathf.FloorToInt(MapArt.Hash(ax, ay, 14) * Crashed.Length)];
                        if (!rusted && Wrecks.Contains(id))
                        {
                            var whole = cars.Where(c => !Wrecks.Contains(c)).ToArray();
                            if (whole.Length > 0) id = whole[Mathf.Min(whole.Length - 1, Mathf.FloorToInt(MapArt.Hash(ax, ay, 15) * whole.Length))];
                        }
                    }
                    // Searched (its boot or its glovebox), a wreck is the one with the boot lid up; a whole one opens its own
                    // (CarBoot, below).
                    if (Wrecks.Contains(id) && thing.Tiles.Any(j => SearchedAt(Mathf.RoundToInt(floor / MapSpace.Storey), j))) id = "carOpen";
                    // City's patrol car, where it stands and as it is turned (the sabotage's siren car's model).
                    if (police) id = PoliceCar;
                    break;
                case "bed":
                    id = x1 - x0 == y1 - y0 ? "bedDouble" : "bed";
                    break;
                case "hospitalBed":
                    // A clinic's bed stripped or with a body under its sheet is its dressing's (Dressing), not Synty's.
                    if (BedVariant(Mathf.RoundToInt(floor / MapSpace.Storey), thing.Anchor)) return null;
                    id = "hospitalBed";
                    break;
                case "bench":
                    // Along its two tiles, its seat the way it faces; a broken one now and then.
                    id = MapArt.Hash(x0, y0, 31) < 0.3f ? "parkBenchBroken" : "parkBench";
                    break;
                case "sirenCar":
                    // The sabotage's siren car is its unit's (the relay, unitViews.ts sirenOf), not the map's; any other (a
                    // police station's two on its strip, H9 §3: Producto's A4 of 18/11, they stood unseen), the patrol car.
                    if (s.Mission?.Kind == MissionKinds.Sabotage || x1 - x0 > 0 && y1 - y0 > 0) return null;
                    id = PoliceCar;
                    break;
                case "shed":
                case "washingLine":
                case "vegPatch":
                    return Garden(parent, thing, x0, y0, x1 - x0 + 1, y1 - y0 + 1, ax, ay, floor);
                default:
                    id = thing.Kind;
                    break;
            }
            float cx = (x0 + x1 + 1) / 2f, cz = (y0 + y1 + 1) / 2f;
            var placed = Place(parent, id, new Vector3(cx * MapSpace.Tile, floor, -cz * MapSpace.Tile), -((4 - thing.Facing) % 4) * 90, MapArt.FootprintOf(id));
            if (placed != null && thing.Kind == "hospitalBed")
            {
                // The slim drip by its head, within its tiles (mapView.ts drawThing), going with the bed.
                var at = Matrix4x4.TRS(new Vector3(cx, floor / MapSpace.Tile, cz), Quaternion.AngleAxis((4 - thing.Facing) % 4 * 90f, Vector3.up), Vector3.one);
                var drip = PlaceGame(parent, "ivStand", at * Matrix4x4.Translate(new Vector3(0.45f, 0, 0.6f)));
                if (drip != null) drip.transform.SetParent(placed.transform, true);
            }
            if (placed != null && thing.Kind == "sirenCar")
            {
                // In its own livery, as the first mission's; its boot's lid up once searched (the tile furthest from its nose).
                int boot = thing.Tiles.OrderByDescending(j => (j % s.Width - ax) * (j % s.Width - ax) + (j / s.Width - ay) * (j / s.Width - ay)).First();
                if (floor == 0 && SearchedAt(0, boot)) CarBoot.Open(placed, id);
                PaintWhole(placed, id, null, materialOf);
            }
            if (placed != null && thing.Kind == "carFront")
            {
                if (floor == 0) ClearOfBusLane(placed, thing);
                if (floor == 0) cars[thing.Anchor] = (placed, id);
                // A whole car's boot searched (Looting.CarBoot): its lid up before it is painted (CarBoot; Arturo's #3 of 5/11),
                // and what was in it on the ground behind it (his A13 of 2/11).
                int boot = thing.Tiles.OrderByDescending(j => (j % s.Width - ax) * (j % s.Width - ax) + (j / s.Width - ay) * (j / s.Width - ay)).First();
                bool rifled = !Wrecks.Contains(id) && floor == 0 && SearchedAt(0, boot);
                if (rifled) CarBoot.Open(placed, id);
                // (BASTION_COCHES=1: each car's long side against its two tiles', to tell a model turned the wrong way.)
                if (CarsLogged)
                {
                    var box = BoundsIn(placed, parent);
                    bool tilesAlongX = x1 - x0 > y1 - y0, modelAlongX = box.size.x > box.size.z;
                    Debug.Log($"[coches] {id} (set's #{Mathf.FloorToInt(MapArt.Hash(ax, ay, 1) * MapArt.Set("carFront").Length)}) at {ax},{ay} facing {thing.Facing}: {(tilesAlongX == modelAlongX ? "along" : "ACROSS")} ({box.size.x:F2} × {box.size.z:F2} m)");
                }
                // (The patrol car in its own livery, worn: another's paint would make it any car.)
                // (How far gone each is, by its tile: two in five only dirty, the rest filthy and with something broken: Abandon.)
                int neglect = MapArt.Hash(ax, ay, 61) < 0.4f ? 1 : 2;
                if (police) PaintWhole(placed, id, null, materialOf, neglect);
                else Repaint(placed, id, MapArt.Hash(ax, ay, 13), neglect);
                if (Abandoned && !Wrecks.Contains(id) && wreck == null && floor == 0) Abandon(placed, ax, ay, neglect, id);
                if (wreck != null) Crash(parent, placed, thing, wreck, floor);
                if (rifled) Ransack(0, boot, "boot", Bastion.Engine.Grid.Dirs4[(thing.Facing + 2) % 4], floor);
                // Some wrecks still have a battery: their headlights on, by night, at the nose (not one crashed askew).
                if (wreck == null && MapArt.Hash(ax, ay, 9) < 0.25f)
                {
                    var d = Bastion.Engine.Grid.Dirs4[thing.Facing];
                    float nose = (MapArt.FootprintOf(id)?.fit ?? 2.95f) / 2 - 0.055f;
                    headlights[thing.Anchor] = new NightLights.Glow
                    {
                        at = new Vector3((cx + d.X * nose) * MapSpace.Tile, floor + 0.32f * MapSpace.Tile, -(cz + d.Y * nose) * MapSpace.Tile),
                        facing = new Vector3(d.X, 0, -d.Y), power = 1,
                    };
                }
            }
            return placed;
        }

        /// <summary>
        /// How far a car parked beside La Lata's way out is moved off it (tiles): the bus, plates and all, is 2.4 tiles across
        /// on its 2-tile lane (the engine's, as 0.10.1's La Mula, 1.52 wide), and drove through the cars beside it (the 3D
        /// review's E-07, 10/11: 0.37–0.38 m into the five beside it in HudShots.PartidaEvac).
        /// </summary>
        const float BusClear = 0.28f;

        /// <summary>
        /// A car beside La Lata's way out (the evacuation's bay, MissionState.evacBus, and on from it to the map's edge the way
        /// it heads) moved BusClear off it, across it; not one on it (the engine keeps it clear).
        /// </summary>
        void ClearOfBusLane(GameObject car, DecorObject thing)
        {
            var bay = s.Mission?.EvacBus;
            if (bay?.Tiles == null || bay.Tiles.Count == 0) return;
            if (busLane == null)
            {
                busLane = new HashSet<int>();
                var d = BusWayOut(s);
                foreach (var t in bay.Tiles)
                    for (int x = t.X, y = t.Y; x >= 0 && y >= 0 && x < s.Width && y < s.Height; x += d.X, y += d.Y) busLane.Add(y * s.Width + x);
            }
            if (busLane.Count == 0 || thing.Tiles.Any(busLane.Contains)) return;
            var head = BusWayOut(s);
            foreach (int j in thing.Tiles)
            {
                int x = j % s.Width, y = j / s.Width;
                // Across the lane only (its side, not its end).
                foreach (int side in new[] { 1, -1 })
                {
                    int nx = x + head.Y * side, ny = y - head.X * side;
                    if (nx < 0 || ny < 0 || nx >= s.Width || ny >= s.Height || !busLane.Contains(ny * s.Width + nx)) continue;
                    car.transform.position += new Vector3(x - nx, 0, -(y - ny)) * BusClear * MapSpace.Tile;
                    Debug.Log($"[map] car at {thing.Anchor % s.Width},{thing.Anchor / s.Width} moved off La Lata's way out");
                    return;
                }
            }
        }

        /// <summary>The tiles of La Lata's way out (ClearOfBusLane), worked out once a map.</summary>
        HashSet<int> busLane;

        /// <summary>
        /// The way La Lata leaves its bay by (a step in tiles): along its line, to the side the map keeps clear to its edge.
        /// Its nose's until cuadro 250 (Arturo, 6/12); since, where it comes in with the squad the engine stands it nose in
        /// (Setup.NoseIn) and its clear lane is behind it, and elsewhere and in a game saved before it is ahead as it was:
        /// the side whose tiles from its bay to the edge can all be stood on, on the ground; the shorter if both are or
        /// neither is, its nose's if they are as long.
        /// </summary>
        public static Vec2 BusWayOut(GameState s)
        {
            var bay = s.Mission?.EvacBus;
            var d = Bastion.Engine.Grid.Dirs4[(((bay?.Heading ?? 0) % 4) + 4) % 4];
            if (bay?.Tiles == null || bay.Tiles.Count == 0) return d;
            var (ahead, behind) = BusLanes(s);
            bool back = ahead.clear != behind.clear ? behind.clear : behind.room < ahead.room;
            return back ? new Vec2 { X = -d.X, Y = -d.Y } : d;
        }

        /// <summary>
        /// Whether La Lata has no way out of its bay: neither side of its line is clear to the map's edge (the engine's
        /// SetupRuns.LaneClear false both ways; cuadro 254, Arturo, 6/12: where no gap can be opened it fades where it stands).
        /// </summary>
        public static bool BusShutIn(GameState s)
        {
            var bay = s.Mission?.EvacBus;
            if (bay?.Tiles == null || bay.Tiles.Count == 0) return false;
            var (ahead, behind) = BusLanes(s);
            return !ahead.clear && !behind.clear;
        }

        /// <summary>
        /// Each side of La Lata's line from its bay to the map's edge, its nose's and behind it: whether all its tiles can
        /// be stood on, on the ground, and how many the shortest of its rows has.
        /// </summary>
        static ((bool clear, int room) ahead, (bool clear, int room) behind) BusLanes(GameState s)
        {
            var bay = s.Mission.EvacBus;
            var d = Bastion.Engine.Grid.Dirs4[((bay.Heading % 4) + 4) % 4];
            var own = new HashSet<int>(bay.Tiles.Select(t => t.Y * s.Width + t.X));
            (bool clear, int room) Side(int sign)
            {
                bool clear = true;
                int room = int.MaxValue;
                foreach (var t in bay.Tiles)
                {
                    int n = 0;
                    for (int x = t.X + d.X * sign, y = t.Y + d.Y * sign; x >= 0 && y >= 0 && x < s.Width && y < s.Height; x += d.X * sign, y += d.Y * sign)
                    {
                        int i = y * s.Width + x;
                        if (own.Contains(i)) continue;
                        n++;
                        if (!Bastion.Engine.Grid.CanStandOn(s.Tiles[i]) || (s.Storeys != null && i < s.Storeys.Count && s.Storeys[i] > 0)) clear = false;
                    }
                    room = Mathf.Min(room, n);
                }
                return (clear, room);
            }
            return (Side(1), Side(-1));
        }

        /// <summary>How flat a blown car's shell is (of its height), and how dark (its colours times this).</summary>
        const float CarcassHeight = 0.45f;
        static readonly Color CarcassSoot = new Color(0.2f, 0.18f, 0.17f, 1);
        static readonly Dictionary<Material, Material> burnt = new Dictionary<Material, Material>();

        /// <summary>
        /// What is left of a car a blast took (Arturo's choice B of the 3D review's E-12, 10/11: it was gone in a frame): on
        /// a car's tiles all floor now (the blast's rule, which stays: no cover), once, from its anchor, the rusted shell
        /// flattened to CarcassHeight, turned a few degrees, burnt dark; nothing of the search's outline. False if tile i
        /// isn't such a car's.
        /// </summary>
        bool Carcass(int i, IList<string> tiles, List<int> decor, HashSet<int> done)
        {
            var thing = Bastion.Engine.Decor.ObjectAt(decor, s.Width, i);
            if (thing == null || thing.Kind != DecorKinds.CarFront || thing.Tiles.Count < 2) return false;
            if (thing.Tiles.Any(j => j >= tiles.Count || tiles[j] != TileKinds.Floor)) return false;
            if (!done.Add(thing.Anchor)) return true;
            int x0 = thing.Tiles.Min(t => t % s.Width), x1 = thing.Tiles.Max(t => t % s.Width);
            int y0 = thing.Tiles.Min(t => t / s.Width), y1 = thing.Tiles.Max(t => t / s.Width);
            int ax = thing.Anchor % s.Width, ay = thing.Anchor / s.Width;
            float cx = (x0 + x1 + 1) / 2f, cz = (y0 + y1 + 1) / 2f;
            var shell = Place(props[0], "carRusted", new Vector3(cx * MapSpace.Tile, 0, -cz * MapSpace.Tile), -((4 - thing.Facing) % 4) * 90 + (MapArt.Hash(ax, ay, 17) - 0.5f) * 16, MapArt.FootprintOf("carRusted"));
            if (shell == null) return true;
            shell.name = "Carcasa";
            shell.transform.localScale = Vector3.Scale(shell.transform.localScale, new Vector3(1, CarcassHeight, 1));
            foreach (var r in shell.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = r.sharedMaterials.Select(Burnt).ToArray();
            Own(shell, 0, thing.Tiles);
            return true;
        }

        /// <summary>Material `m` burnt (Kit/Plain with its colour map, dark), made the first time.</summary>
        static Material Burnt(Material m)
        {
            if (m == null) return null;
            if (burnt.TryGetValue(m, out var b) && b != null) return b;
            b = KitMaterials.New(KitMaterials.Plain, m.name + " (quemado)");
            if (b == null) return m;
            b.SetTexture("_BaseMap", m.HasProperty("_Albedo_Map") ? m.GetTexture("_Albedo_Map") : m.mainTexture);
            b.SetColor("_BaseColor", CarcassSoot);
            if (b.HasProperty("_Smoothness")) b.SetFloat("_Smoothness", 0.1f);
            return burnt[m] = b;
        }

        /// <summary>The cracks over a wall round a car's hole: dark, and so much of a tile each, either side and above.</summary>
        static readonly Color Crack = new Color(0.05f, 0.04f, 0.035f, 1);
        /// <summary>The smudge of the blow and the dust over the wall round the hole: so dark, so many tiles across.</summary>
        static readonly Color Smudge = new Color(0.1f, 0.085f, 0.075f, 0.65f);
        const float SmudgeSize = 2.4f;
        static Material crackMaterial, smudgeMaterial;

        /// <summary>
        /// Cracks on a wall's outer face `face` (its middle line out by its half thickness; `nose` into the building, `side`
        /// along it) round the hole a car made: on the wall either side of it and over it, Particle FX's broken ground.
        /// </summary>
        void Cracks(Transform parent, Vector3 face, Vector3 nose, Vector3 side, int seed)
        {
            if (crackMaterial == null)
            {
                var art = Resources.Load<Effects.FxArt>("FxArt");
                crackMaterial = KitMaterials.New(KitMaterials.SeeThrough, "Grietas");
                if (crackMaterial == null || art == null || art.groundCrack == null) return;
                crackMaterial.mainTexture = art.groundCrack;
                crackMaterial.SetColor("_BaseColor", Crack);
            }
            float storey = MapSpace.Storey;
            // The blow's smudge first, under the cracks: what reads from the game's camera.
            if (smudgeMaterial == null)
            {
                smudgeMaterial = KitMaterials.New(KitMaterials.SeeThrough, "Golpe");
                if (smudgeMaterial != null)
                {
                    smudgeMaterial.mainTexture = FireView.Blot();
                    smudgeMaterial.SetColor("_BaseColor", Smudge);
                }
            }
            if (smudgeMaterial != null)
            {
                var smudge = GameObject.CreatePrimitive(PrimitiveType.Quad);
                smudge.name = "golpe";
                UnityEngine.Object.DestroyImmediate(smudge.GetComponent<Collider>());
                smudge.transform.SetParent(parent, false);
                smudge.transform.position = face + Vector3.up * 0.5f * storey - nose * 0.005f;
                smudge.transform.rotation = Quaternion.LookRotation(nose, Vector3.up);
                smudge.transform.localScale = new Vector3(SmudgeSize, SmudgeSize * 0.85f, 1) * MapSpace.Tile;
                var sr = smudge.GetComponent<MeshRenderer>();
                sr.sharedMaterial = smudgeMaterial;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var (along, up, size) in new[] { (-1.0f, 0.4f, 1.5f), (1.0f, 0.45f, 1.5f), (0.0f, 0.88f, 1.2f) })
            {
                var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quad.name = "grietas";
                UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
                quad.transform.SetParent(parent, false);
                quad.transform.position = face + side * along * 0.95f * MapSpace.Tile + Vector3.up * up * storey - nose * 0.01f;
                // (Facing out of the building, its picture turned its own way.)
                quad.transform.rotation = Quaternion.LookRotation(nose, Vector3.up) * Quaternion.Euler(0, 0, (seed * (7 + along * 3) % 360));
                quad.transform.localScale = Vector3.one * size * MapSpace.Tile;
                var r = quad.GetComponent<MeshRenderer>();
                r.sharedMaterial = crackMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>The wrecks a crashed car is drawn as (not a whole one, nor one with its boot open).</summary>
        static readonly string[] Crashed = { "carWreck", "carRusted", "carSuv" };

        /// <summary>
        /// A car as it crashed (GameState.wrecks, Arturo 1/11: «orgánico, no un parche pegado»): askew of its facing by the
        /// engine's tilt, turned about its nose where it hit (into the others of a pileup, into the wall it was driven
        /// into) or about its middle when left in the road; pushed on into what it hit; and what was strewn: a wheel off,
        /// broken glass and bits by a pileup, the wall's rubble either side of its nose in the wall.
        /// </summary>
        void Crash(Transform parent, GameObject car, DecorObject thing, Wreck wreck, float floor)
        {
            int ax = thing.Anchor % s.Width, ay = thing.Anchor / s.Width;
            var d = Bastion.Engine.Grid.Dirs4[thing.Facing];
            var nose = new Vector3(d.X, 0, -d.Y);
            var side = new Vector3(-nose.z, 0, nose.x);
            var tile = new Vector3((ax + 0.5f) * MapSpace.Tile, floor, -(ay + 0.5f) * MapSpace.Tile);
            var pivot = wreck.Kind == WreckKinds.Abandoned ? car.transform.position : tile + nose * 0.3f * MapSpace.Tile;
            car.transform.RotateAround(pivot, Vector3.up, wreck.Tilt);
            // (A pileup's into what it hit as measured, once all are drawn: SeparatePileups.)
            float push = wreck.Kind == WreckKinds.Wall ? 0.62f : 0;
            car.transform.position += nose * push * MapSpace.Tile;
            if (wreck.Kind == WreckKinds.Wall)
            {
                // Its nose up on what it smashed through, and over a little to one side: about its back wheels.
                var back = car.transform.position - nose * 0.9f * MapSpace.Tile;
                car.transform.RotateAround(back, Vector3.Cross(Vector3.up, nose), -9);
                car.transform.RotateAround(car.transform.position, nose, (MapArt.Hash(ax, ay, 315) < 0.5f ? -1 : 1) * 4);
            }
            float R(int salt) => MapArt.Hash(ax, ay, 300 + salt);
            void Bit(string id, Vector3 at, float scale)
            {
                var bit = Place(parent, id, at, R((int)(at.x * 7 + at.z * 13)) * 360, MapArt.FootprintOf(id));
                if (bit != null) bit.transform.localScale *= scale;
            }
            if (wreck.Kind == WreckKinds.Wall)
            {
                // Inside the room it burst into: a heap of the wall and its boards, rubble thrown further in.
                Bit("debrisPile", tile + (nose * 1.0f + side * (R(30) - 0.5f) * 0.6f) * MapSpace.Tile, 0.7f);
                for (int k = 0; k < 3; k++)
                {
                    float across = (k - 1) * (0.55f + 0.2f * R(31 + k));
                    float along = 0.7f + 0.8f * R(34 + k);
                    Bit(R(37 + k) < 0.5f ? "rubble1" : "rubble2", tile + (side * across + nose * along) * MapSpace.Tile, 0.35f + 0.2f * R(40 + k));
                }
                Bit("pebbles", tile + (nose * 1.4f + side * (R(43) - 0.5f)) * MapSpace.Tile, 1.1f);
                // Outside, at the foot of the wall either side of it, and the street's side of the hole.
                for (int k = 0; k < 2; k++)
                    Bit(R(44 + k) < 0.5f ? "rubble1" : "rubble2", tile + (side * (k == 0 ? -0.6f : 0.6f) - nose * (0.45f + 0.2f * R(46 + k))) * MapSpace.Tile, 0.4f + 0.2f * R(48 + k));
                Bit("pebbles", tile - nose * 0.75f * MapSpace.Tile + side * (R(16) - 0.5f) * 0.5f * MapSpace.Tile, 0.9f);
                // Boards torn off the wall, sticking out of the hole's sides and lying across its sill.
                for (int k = 0; k < 3; k++)
                {
                    var board = Place(parent, "bPlank", tile + side * ((k - 1) * 0.42f) * MapSpace.Tile - nose * 0.15f * MapSpace.Tile + Vector3.up * (0.25f + 0.9f * R(50 + k)), 0);
                    if (board == null) continue;
                    board.transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis((R(53 + k) - 0.5f) * 90, nose) * side, Vector3.up) * Quaternion.Euler((R(56 + k) - 0.5f) * 60, 0, (R(59 + k) - 0.5f) * 70);
                    board.transform.localScale *= 0.9f + 0.3f * R(62 + k);
                }
                // Cracks out from it over the wall either side and above.
                Cracks(parent, tile - nose * (float)(BuildingSurfaces.WallHalf + 0.02f) * MapSpace.Tile, nose, side, (int)(R(65) * 1000));
            }
            else if (wreck.Kind == WreckKinds.Pileup)
            {
                // A wheel come off, and glass and bits about its nose.
                if (R(20) < 0.6f) Bit("tire", tile + (side * (R(21) < 0.5f ? -0.9f : 0.9f) + nose * (R(22) - 0.3f)) * MapSpace.Tile, 0.8f);
                Bit("pebbles", tile + (side * (R(23) - 0.5f) * 0.6f + nose * 0.55f) * MapSpace.Tile, 0.8f);
            }
        }

        /// <summary>How far a pileup's nose goes into what it hit (tiles): docs/UNITY-ARTE.md, the crashes, «se mete un poco en lo que golpeó».</summary>
        const float PileupInto = 0.12f;

        /// <summary>
        /// A pileup's cars drawn into each other no further than PileupInto (the 3D review's E-10, 10/11: the cars are 2.95
        /// tiles long and some 1.3 wide on their tiles, and turned about the nose by the engine's tilt one went up to a metre
        /// into the other): each one whose nose points at another within 3 tiles, measured on their own boxes (the meshes'
        /// along its turned facing), pulled back along it till its front is that far into the other's body, never on.
        /// </summary>
        void SeparatePileups()
        {
            if (s.Wrecks == null || s.Wrecks.Count == 0) return;
            var decor = DecorOf(0);
            var crashed = new List<(int anchor, Transform car, Vector3 f, Vector3 r, Vector2 lo, Vector2 hi)>();
            foreach (var w in s.Wrecks)
            {
                if (w.Kind != WreckKinds.Pileup || !cars.TryGetValue(w.Anchor, out var drawn) || drawn.car == null) continue;
                var thing = Bastion.Engine.Decor.ObjectAt(decor, s.Width, w.Anchor);
                if (thing == null) continue;
                var d = Bastion.Engine.Grid.Dirs4[thing.Facing];
                var f = Quaternion.AngleAxis(w.Tilt, Vector3.up) * new Vector3(d.X, 0, -d.Y);
                var r = new Vector3(f.z, 0, -f.x);
                var car = drawn.car.transform;
                // Its box along f and r from its origin, of its meshes' own boxes.
                Vector2 lo = new Vector2(float.MaxValue, float.MaxValue), hi = new Vector2(float.MinValue, float.MinValue);
                foreach (var mf in car.GetComponentsInChildren<MeshFilter>())
                {
                    if (mf.sharedMesh == null) continue;
                    var mb = mf.sharedMesh.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        var q = mf.transform.TransformPoint(mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1))) - car.position;
                        var ab = new Vector2(Vector3.Dot(q, f), Vector3.Dot(q, r));
                        lo = Vector2.Min(lo, ab);
                        hi = Vector2.Max(hi, ab);
                    }
                }
                if (lo.x > hi.x) continue;
                crashed.Add((w.Anchor, car, f, r, lo, hi));
            }
            float into = PileupInto * MapSpace.Tile;
            // Twice round: a third car into the first's tail goes by the first as it ends up.
            for (int pass = 0; pass < 2; pass++)
                foreach (var a in crashed)
                    foreach (var b in crashed)
                    {
                        if (a.car == b.car) continue;
                        var mid = a.car.position + a.f * (a.lo.x + a.hi.x) / 2 + a.r * (a.lo.y + a.hi.y) / 2;
                        var other = b.car.position + b.f * (b.lo.x + b.hi.x) / 2 + b.r * (b.lo.y + b.hi.y) / 2;
                        if (Vector3.Distance(mid, other) > 3 * MapSpace.Tile || Vector3.Dot(other - mid, a.f) <= 0) continue;
                        // b's outline (its four corners on the ground) in a's frame, cut to the strip a's width sweeps
                        // ahead of its middle: its nearest point there.
                        var poly = new List<Vector2>();
                        foreach (var (u, v) in new[] { (b.lo.x, b.lo.y), (b.hi.x, b.lo.y), (b.hi.x, b.hi.y), (b.lo.x, b.hi.y) })
                        {
                            var q = b.car.position + b.f * u + b.r * v - a.car.position;
                            poly.Add(new Vector2(Vector3.Dot(q, a.f), Vector3.Dot(q, a.r)));
                        }
                        poly = Clip(poly, new Vector2(0, 1), a.lo.y);
                        poly = Clip(poly, new Vector2(0, -1), -a.hi.y);
                        poly = Clip(poly, new Vector2(1, 0), (a.lo.x + a.hi.x) / 2);
                        if (poly.Count == 0) continue;
                        float nearest = poly.Min(q => q.x);
                        float back = a.hi.x - nearest - into;
                        if (back <= 0.005f) continue;
                        a.car.position -= a.f * back;
                        Debug.Log(FormattableString.Invariant($"[map] pileup at {a.anchor % s.Width},{a.anchor / s.Width} pulled back {back:0.00} m"));
                    }
        }

        /// <summary>A convex outline cut to the side of the line where dot(p, n) ≥ c (Sutherland–Hodgman).</summary>
        static List<Vector2> Clip(List<Vector2> poly, Vector2 n, float c)
        {
            var kept = new List<Vector2>();
            for (int i = 0; i < poly.Count; i++)
            {
                var p = poly[i];
                var q = poly[(i + 1) % poly.Count];
                float dp = Vector2.Dot(p, n) - c, dq = Vector2.Dot(q, n) - c;
                if (dp >= 0) kept.Add(p);
                if ((dp >= 0) != (dq >= 0)) kept.Add(p + (q - p) * (dp / (dp - dq)));
            }
            return kept;
        }

        /// <summary>
        /// A block's back garden (mapView.ts drawThing; docs/MAPAS.md §5.4): a lean-to, a washing line or a raised bed over
        /// its tiles, its long side along theirs. The lean-to and the line scaled whole, the bed to its tiles (its height
        /// as it is), each a tenth of a tile in from their edges.
        /// </summary>
        GameObject Garden(Transform parent, DecorObject thing, int x0, int y0, int w, int h, int ax, int ay, float floor)
        {
            string id = thing.Kind == "shed" ? "bLeanTo" : thing.Kind == "washingLine" ? "bWashingLine" : "bGardenBed";
            var placed = Place(parent, id, Vector3.zero, 0);
            if (placed == null) return null;
            var size = BoundsIn(placed, placed.transform).size / MapSpace.Tile;
            bool alongX = size.x >= size.z;
            float ml = alongX ? size.x : size.z, ms = alongX ? size.z : size.x;
            float fl = (Mathf.Max(w, h) - 0.2f) / Mathf.Max(ml, 1e-4f);
            float fs = (Mathf.Min(w, h) - 0.2f) / Mathf.Max(ms, 1e-4f);
            float k = thing.Kind == "washingLine" ? fl : Mathf.Min(fl, fs);
            placed.transform.localScale = thing.Kind == "vegPatch" ? (alongX ? new Vector3(fl, 1, fs) : new Vector3(fs, 1, fl)) : Vector3.one * k;
            // 0.10.1's turn (counter-clockwise from above), the other way round here.
            float turn = (alongX == w >= h ? 0 : 90) + (MapArt.Hash(ax, ay, 3) < 0.5f ? 0 : 180);
            float cx = x0 + w / 2f, cz = y0 + h / 2f;
            placed.transform.SetPositionAndRotation(new Vector3(cx * MapSpace.Tile, floor, -cz * MapSpace.Tile), Quaternion.Euler(0, -turn, 0));
            return placed;
        }

        /// <summary>
        /// A prop on the floor at `at`, turned `yaw` degrees (Unity's), fitted as 0.10.1 (syntyProps.ts prepare); over
        /// several tiles, to its footprint (mapView.ts fitted).
        /// </summary>
        /// <summary>
        /// How much the trees sway, of what Nature's materials have (Arturo, 24/10: a soft wind, at the base and in combat;
        /// 0.10.1's stood still): their sway's amounts times this, its speeds times Calmer. Set before a map is made.
        /// </summary>
        public static float Wind = 0.5f;
        const float Calmer = 0.7f;
        static readonly string[] WindAmounts = { "_Big_Wind_Amount", "_Small_Wind_Amount" };
        static readonly string[] WindSpeeds = { "_Big_Wind_Speed", "_Small_Wind_Speed" };
        /// <summary>Each windy material (Nature's trees and vines sway by the game's clock): its copy in this wind, and its copy still.</summary>
        static readonly Dictionary<(Material, float), Material> breezes = new Dictionary<(Material, float), Material>();
        static readonly Dictionary<Material, Material> stills = new Dictionary<Material, Material>();
        /// <summary>A copy's own material (its windy original), for Still.</summary>
        static readonly Dictionary<Material, Material> sources = new Dictionary<Material, Material>();

        static bool Windy(Material m) => m != null && WindAmounts.Any(m.HasProperty);

        /// <summary>A windy material in a wind `k` times its own (0: still), made once.</summary>
        static Material InWind(Material m, float k)
        {
            if (sources.TryGetValue(m, out var own)) m = own;
            if (k == 0 ? stills.TryGetValue(m, out var made) && made != null : breezes.TryGetValue((m, k), out made) && made != null) return made;
            made = new Material(m) { name = m.name + (k == 0 ? " (quieto)" : " (brisa)") };
            foreach (string a in WindAmounts) if (made.HasProperty(a)) made.SetFloat(a, m.GetFloat(a) * k);
            foreach (string s in WindSpeeds) if (k > 0 && made.HasProperty(s)) made.SetFloat(s, m.GetFloat(s) * Calmer);
            if (k == 0) stills[m] = made;
            else breezes[(m, k)] = made;
            sources[made] = m;
            return made;
        }

        /// <summary>
        /// A model's windy materials in the map's wind (Wind). Nature's tree shader sways each vertex by its place in its
        /// own model: the far wood, merged into patches (Beyond), would sway another way, so it stands still (InWind 0);
        /// out there, in the haze, it doesn't show.
        /// </summary>
        static void Breeze(GameObject model, float k)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                bool swapped = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!Windy(materials[i])) continue;
                    materials[i] = InWind(materials[i], k);
                    swapped = true;
                }
                if (swapped) r.sharedMaterials = materials;
            }
        }

        GameObject Place(Transform parent, string id, Vector3 at, float yaw, MapArt.Footprint footprint = null)
        {
            var art = MapArt.Prop(id);
            if (art == null || string.IsNullOrEmpty(art.fbx))
            {
                Missing.Add(id);
                return null;
            }
            var prefab = prefabOf(MapArt.ModelKey(art));
            if (prefab == null)
            {
                Missing.Add($"{id} ({art.pack}/{art.fbx})");
                return null;
            }
            var holder = Prop(parent, id, art, prefab, footprint).transform;
            holder.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            Repaint(holder.gameObject, art);
            Placed++;
            return holder.gameObject;
        }

        /// <summary>A prop painted from another texture than its model's (MapArt.Atlases: a container's colour), its materials of that name swapped.</summary>
        void Repaint(GameObject prop, PropArt art)
        {
            if (art.atlas == null || !MapArt.Atlases.TryGetValue(art.atlas, out var swap) || materialOf == null) return;
            var to = materialOf(swap.to);
            if (to == null)
            {
                Missing.Add($"{art.atlas} ({swap.to})");
                return;
            }
            foreach (var r in prop.GetComponentsInChildren<Renderer>(true))
            {
                var materials = r.sharedMaterials;
                bool swapped = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null || !materials[i].name.StartsWith(swap.from)) continue;
                    materials[i] = to;
                    swapped = true;
                }
                if (swapped) r.sharedMaterials = materials;
            }
        }

        /// <summary>
        /// One of MapArt's props as the map places it (its fit, stretch, deck, height, sink, its own turn and shift), under
        /// `parent` at its origin: what stands on a tile's middle facing north (0.10.1's −z); null without its model.
        /// </summary>
        public static GameObject Prop(Transform parent, string id, Func<string, GameObject> prefabOf)
        {
            var art = MapArt.Prop(id);
            var prefab = art != null && !string.IsNullOrEmpty(art.fbx) ? prefabOf?.Invoke(MapArt.ModelKey(art)) : null;
            return prefab != null ? Prop(parent, id, art, prefab, null) : null;
        }

        static GameObject Prop(Transform parent, string id, PropArt art, GameObject prefab, MapArt.Footprint footprint)
        {
            var holder = new GameObject(id).transform;
            holder.SetParent(parent, false);
            var model = UnityEngine.Object.Instantiate(prefab, holder, false);
            Breeze(model, Wind);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = art.stand ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
            // Its box as it stands, then the longest side to `fit` tiles; centred (or on its origin) and on the floor.
            var bounds = BoundsIn(model, holder);
            var size = bounds.size;
            float fit = footprint != null && art.fit > 0 ? footprint.fit : art.fit;
            float along = fit > 0 ? fit * MapSpace.Tile / Mathf.Max(size.x, size.z, 1e-4f) : 1;
            float across = (art.stretch ? 1 : along) * (art.thick > 0 ? art.thick : 1) * (footprint?.thin ?? 1);
            var scale = size.x >= size.z ? new Vector3(along, across, across) : new Vector3(across, across, along);
            // A deck one stands on, one storey up whatever its width took (a guard tower's on its legs).
            if (art.deck > 0) scale.y = MapSpace.Storey / art.deck;
            if (art.tall > 0) scale.y = art.tall * MapSpace.Tile / Mathf.Max(size.y, 1e-4f);
            var centre = art.origin ? Vector3.zero : bounds.center;
            model.transform.localScale = Vector3.Scale(model.transform.localScale, scale);
            model.transform.localPosition = new Vector3(-centre.x * scale.x, -bounds.min.y * scale.y - art.sink * MapSpace.Tile, -centre.z * scale.z);
            // Its own turn to face north (0.10.1's quarter turns, the other way round here), then where it goes.
            var turned = new GameObject("turn").transform;
            turned.SetParent(holder, false);
            turned.localRotation = Quaternion.Euler(0, -(art.yaw - MapArt.UnityTurn(art)) * 90, 0);
            if (art.shift != null && art.shift.Length >= 2) turned.localPosition = new Vector3(art.shift[0] * MapSpace.Tile, 0, -art.shift[1] * MapSpace.Tile);
            model.transform.SetParent(turned, false);
            return holder.gameObject;
        }

        /// <summary>
        /// The car whose nose is on ground tile `anchor`, as it is drawn, again under `parent`: its model at the map's size,
        /// standing as that one does (turned, crashed askew), casting no shadow, for one material over it all (SearchOutline's
        /// line: the car itself is joined into the map's still batch). Null if no car is drawn there.
        /// </summary>
        public GameObject CarCopy(int anchor, Transform parent)
        {
            if (!cars.TryGetValue(anchor, out var car) || car.car == null) return null;
            var art = MapArt.Prop(car.id);
            var prefab = art != null && !string.IsNullOrEmpty(art.fbx) ? prefabOf?.Invoke(MapArt.ModelKey(art)) : null;
            if (prefab == null) return null;
            var copy = Prop(parent, car.id, art, prefab, MapArt.FootprintOf(car.id));
            copy.name = car.id + " (contorno)";
            copy.transform.SetPositionAndRotation(car.car.transform.position, car.car.transform.rotation);
            copy.transform.localScale = car.car.transform.lossyScale;
            // (Only its boot's lid, where it has one to open: Arturo, 19/11. A wreck, whole.)
            CarBoot.OnlyLid(copy, car.id);
            foreach (var r in copy.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return copy;
        }

        /// <summary>How high the boot's lid of the car whose nose is on ground tile `anchor` stands (m, the world's), for UI's icon over it; null if none (CarCopy's lid).</summary>
        public float? BootTop(int anchor, Transform parent)
        {
            if (bootTops.TryGetValue(anchor, out float top)) return top;
            var copy = CarCopy(anchor, parent);
            if (copy == null) return null;
            var seen = copy.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
            float? found = seen.Count > 0 ? seen.Max(r => r.bounds.max.y) : (float?)null;
            DestroyNow(copy);
            if (found is float y) bootTops[anchor] = y;
            return found;
        }

        readonly Dictionary<int, float> bootTops = new Dictionary<int, float>();

        static Bounds BoundsIn(GameObject model, Transform space)
        {
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
            var b = new Bounds(space.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            foreach (var r in renderers)
            {
                var rb = r.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var corner = rb.center + Vector3.Scale(rb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    b.Encapsulate(space.InverseTransformPoint(corner));
                }
            }
            return b;
        }
    }
}
