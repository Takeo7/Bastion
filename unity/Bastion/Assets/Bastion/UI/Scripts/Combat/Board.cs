using Bastion.Client.Map;
using Bastion.Engine;
using UnityEngine;

namespace Bastion.UI.Combat
{
    /// <summary>
    /// The map's places in the world, as Arte's MapSpace has them (docs/UNITY-ARTE.md §7: east +x, north +z, a tile 1.5 m,
    /// a storey 2.3 tiles), with what the marks on the map need besides: a tile's corner, and the picked place.
    /// </summary>
    public static class Board
    {
        public const float Tile = MapSpace.Tile;
        public const float Storey = MapSpace.Storey;

        /// <summary>The centre of place `p` at its floor, `above` metres over it.</summary>
        public static Vector3 TileToWorld(GameState s, Pos p, float above = 0) => MapSpace.TileToWorld(s, p, above);

        /// <summary>A way's point on place `p` (a path, a plan): its floor's, or on a flight of stairs the treads over its middle.</summary>
        public static Vector3 WayPoint(GameState s, Pos p, float above = 0) => MapSpace.TileToWorld(s, p, above + StairLift(s, p));

        /// <summary>How high over its floor one stands on place `p`: on a flight of stairs, on its treads (Arte's, as the figures stand); else 0.</summary>
        public static float StairLift(GameState s, Pos p) => MapSpace.StairLift(s, p);

        /// <summary>
        /// A step's treads (cuadro 189, Arturo 28/11: a flight's tiles are tiles to stop on), for the marks that lie on them:
        /// how high they stand at the tile's back edge and at its front one, in the world, and the way they climb (a DIRS4
        /// index). False off a flight of several tiles.
        /// </summary>
        public static bool Treads(GameState s, Pos p, out float low, out float high, out int up)
        {
            low = high = 0;
            up = 0;
            if (s == null || p == null || p.X < 0 || p.Y < 0 || p.X >= s.Width || p.Y >= s.Height) return false;
            var on = Flights.LongFlightAt(s, new Pos { X = p.X, Y = p.Y, Z = p.Z });
            if (on == null) return false;
            var floor = MapSpace.TileToWorld(s, p).y;
            var n = on.Flight.Tiles.Count;
            low = floor + MapSpace.FlightHeight(on.Step, n);
            high = floor + MapSpace.FlightHeight(on.Step + 1, n);
            up = on.Flight.Up;
            return true;
        }

        /// <summary>How high a step's treads (Treads) stand under a point of the world over tile (x, y).</summary>
        public static float TreadAt(int x, int y, float low, float high, int up, Vector3 world)
        {
            var d = Bastion.Engine.Grid.Dirs4[up];
            var along = (world.x / Tile - (x + 0.5f)) * d.X + (-world.z / Tile - (y + 0.5f)) * d.Y + 0.5f;
            return Mathf.Lerp(low, high, Mathf.Clamp01(along));
        }

        /// <summary>The north-west corner of tile (x, y) at height `h`.</summary>
        public static Vector3 Corner(int x, int y, float h) => new Vector3(Tile * x, h, -Tile * y);

        /// <summary>The tile under a world point (its level aside).</summary>
        public static Vector2Int TileOf(Vector3 world) => MapSpace.WorldToTile(world);

        /// <summary>The place a ray lands on, on storey `level` (0: the ground, with its heights); false off the map.</summary>
        public static bool RayToPlace(GameState s, Ray ray, int level, out Pos place) => MapSpace.Pick(s, ray, level, out place);

        /// <summary>
        /// The step a ray lands on (cuadro 189, Arturo 28/11: a flight's tiles are tiles to stop on), with storey `level` in
        /// view: on the treads as they stand (MapSpace.FlightHeight: a slope from the back of its lowest tile up to its
        /// landing's floor), of a flight of several tiles that climbs from that storey, or of one that comes up to it, seen
        /// down its stairwell. False, none. Asked before RayToPlace, whose plane is the storey's floor: under the treads it
        /// gives a tile behind them (up to two, with a storey 2.3 tiles high and the camera 45° down).
        /// </summary>
        public static bool RayToStep(GameState s, Ray ray, int level, out Pos step)
        {
            step = null;
            if (s == null || s.Levels == null || Mathf.Abs(ray.direction.y) < 1e-5f) return false;
            var best = float.MaxValue;
            // The flights that climb from the storey in view: those with a tile between where the ray meets the floor and
            // where it meets the floor above.
            if (MapSpace.Pick(s, ray, level, out var low) && MapSpace.Pick(s, ray, level + 1, out var high))
            {
                var seen = new System.Collections.Generic.HashSet<int>();
                for (var y = Mathf.Min(low.Y, high.Y); y <= Mathf.Max(low.Y, high.Y); y++)
                    for (var x = Mathf.Min(low.X, high.X); x <= Mathf.Max(low.X, high.X); x++)
                    {
                        var on = Flights.LongFlightAt(s, new Pos { X = x, Y = y, Z = level });
                        if (on == null || !seen.Add(on.Flight.Tiles[0].Y * s.Width + on.Flight.Tiles[0].X)) continue;
                        if (OnFlight(s, ray, on.Flight, out var t, out var at) && t < best)
                        {
                            best = t;
                            step = at;
                        }
                    }
            }
            // One that comes up to it, only through its stairwell: the hole in this storey's floor over its tiles.
            if (step == null && level > 0 && MapSpace.Pick(s, ray, level, out var hole) && Flights.LongFlightAt(s, new Pos { X = hole.X, Y = hole.Y, Z = level - 1 }) is FlightSpot under
                && OnFlight(s, ray, under.Flight, out _, out var below))
                step = below;
            return step != null;
        }

        /// <summary>Where a ray meets flight `f`'s treads: how far along the ray, and the step there; false, off it.</summary>
        static bool OnFlight(GameState s, Ray ray, Flight f, out float t, out Pos step)
        {
            t = 0;
            step = null;
            var n = f.Tiles.Count;
            var d = Bastion.Engine.Grid.Dirs4[f.Up];
            float cx = f.Tiles[0].X + 0.5f, cy = f.Tiles[0].Y + 0.5f;
            // How far up the flight a point is, in tiles from the back edge of its lowest: a0 + a1 t along the ray.
            float gx = ray.origin.x / Tile, gy = -ray.origin.z / Tile;
            var a0 = (gx - cx) * d.X + (gy - cy) * d.Y + 0.5f;
            var a1 = (ray.direction.x * d.X - ray.direction.z * d.Y) / Tile;
            // The treads' height there: its floor's, half a riser, and a storey over the flight's length.
            var floor = MapSpace.TileToWorld(s, new Pos { X = f.Tiles[0].X, Y = f.Tiles[0].Y, Z = f.Z }).y + MapSpace.FlightHeight(0, n);
            var rise = Storey / n;
            var down = ray.direction.y - a1 * rise;
            if (Mathf.Abs(down) < 1e-5f) return false;
            t = (floor + a0 * rise - ray.origin.y) / down;
            if (t <= 0) return false;
            var a = a0 + a1 * t;
            var p = ray.origin + ray.direction * t;
            var side = (p.x / Tile - cx) * -d.Y + (-p.z / Tile - cy) * d.X;
            if (a < 0 || a >= n || Mathf.Abs(side) > 0.5f) return false;
            var tile = f.Tiles[Mathf.Clamp(Mathf.FloorToInt(a), 0, n - 1)];
            step = new Pos { X = tile.X, Y = tile.Y, Z = f.Z };
            return true;
        }
    }
}
