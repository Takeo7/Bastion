using UnityEngine;

namespace Bastion.Client.Map
{
    /// <summary>
    /// One kit piece where a building's wall has it (0.10.1's buildings.ts buildWalls `put`): which piece, the matrix that
    /// places its frame (Pieces.Parts' fit) in 0.10.1's world, in tiles (x east, y up, z south), and how much it is
    /// thickened (applied before it, as `thicken`; a door's leaf swings between the two). And what else the drawing
    /// needs to know of it: the building, the storey whose walls it is, the way its outer face looks, how it is drawn.
    /// </summary>
    public sealed class WallPiece
    {
        public string id;
        /// <summary>buildWalls' `m`: where the piece goes (its turn, `along` and `tall` in its scale), in tiles.</summary>
        public Matrix4x4 matrix;
        /// <summary>buildWalls' thicken: `thick` across (THICK, or the kit's), along too if `square` (a corner post).</summary>
        public float thick = 1.75f;
        public bool square;
        /// <summary>The building it belongs to (BuildingPlan.buildings), −1 none.</summary>
        public int building;
        /// <summary>The storey whose walls are being laid (0 the ground): what it goes with in MapView's storeys.</summary>
        public int level;
        /// <summary>The tile it was laid for (a door leaf's key; what a change of it redoes).</summary>
        public int tile;
        /// <summary>Its storey's floor (tiles).</summary>
        public float floor;
        /// <summary>The way its outer face looks (x, z of DIRS4 in 0.10.1's frame).</summary>
        public Vector2 outward;
        /// <summary>A wall between rooms (both its faces inside).</summary>
        public bool between;
        /// <summary>A façade's upper storey, which goes with the roof in the cutaway.</summary>
        public bool roof;
        /// <summary>In the building's colours (the first of a list of pieces).</summary>
        public bool tint;
        /// <summary>A door leaf swung open; hinged on the other jamb.</summary>
        public bool open;
        /// <summary>A door the dead broke (cuadro 190; MissionState.BrokenDoors): its leaf off its hinges, on the floor past its doorway.</summary>
        public bool broken;
        /// <summary>The way a broken door's leaf fell: 1 out of its outer face, −1 the other way, 0 not known (into its building).</summary>
        public int fell;
        /// <summary>
        /// A window's stretch of wall (Arturo's note 9 of 29/11): cut down in the cutaway it is drawn thinner than the wall
        /// beside it, so where the windows are is still read (WallsView, BuildingCut.hlsl's `thin`).
        /// </summary>
        public bool window;
        public bool otherHinge;
        /// <summary>Its cap (the top of the wall) is drawn.</summary>
        public bool cap;
    }

    /// <summary>
    /// A window's pane (buildWalls `pane`): the kit's glass (WallLayout.PaneMesh) at that matrix (tiles); or, `broken`, what is
    /// left of it (WallLayout.ShardsMesh: shards in the frame and on the floor under it).
    /// </summary>
    public sealed class WallPane
    {
        public string kit;
        public Matrix4x4 matrix;
        public int building;
        public int level;
        public int tile;
        public bool roof;
        /// <summary>As its wall's: the way it looks, between rooms, its storey's floor (tiles).</summary>
        public Vector2 outward;
        public bool between;
        public float floor;
        /// <summary>
        /// A window broken (windowBroken: a unit went through it, or the map's ruins): its glass gone but for the shards. Arturo's
        /// play-test of 14/11, «Ventanas rotas … ambas se veían iguales».
        /// </summary>
        public bool broken;
        /// <summary>A broken one's shards outside too, on the ground under it (the ground floor's: an upper storey's would hang in the air).</summary>
        public bool fallOutside;
    }

    /// <summary>
    /// A thing hung on a wall or stood by it (a shed's roller shutter, a shop's sign, a motel's): a model of the map's
    /// catalog (MapArt), set up as 0.10.1's syntyProps did (MapBuilder.Place), at that matrix (tiles).
    /// </summary>
    public sealed class WallProp
    {
        public string id;
        public Matrix4x4 matrix;
        public int building;
        public int level;
        public int tile;
        /// <summary>The way it faces out (0.10.1's frame: x east, y south), a shop's sign's; zero for the rest (E-14).</summary>
        public Vector2 outward;
    }
}
