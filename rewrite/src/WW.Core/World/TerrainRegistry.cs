using WW.Core.Physics;

namespace WW.Core.World;

/// <summary>The two globals the registry's lighting reads: <c>g_tlightadj</c> and <c>g_CardFlag</c>.</summary>
/// <param name="Adjust"><c>g_tlightadj</c>: added to every tile's and leaf's light (the time of day; meaning UNCERTAIN).</param>
/// <param name="CardMode"><c>g_CardFlag</c>: the 3D card renderer, whose tile lights are eight times as fine.</param>
// orig: Terrain_SetAmbient_ (terrain.c), set_ambient_light_ (bspobj.c); g_tlightadj, g_CardFlag
public readonly record struct RegistryLighting(int Adjust, bool CardMode);

/// <summary>
/// Where each object is filed for drawing: on the list of its terrain tile, or on the list of the BSP leaf of the interior it stands in. Both kinds of list
/// run through one link of the object (<see cref="WorldObject.RegistryNext"/>), first added first. Every move files its object again, and lights it from
/// its tile's corners or its leaf. The renderer walks the lists and reads the light; the move chain reads only <see cref="WorldObject.TileX"/> (on a tile
/// or not). The order and the odd cases are the original's: an object found nowhere is not taken off its list, and one already on a list stays where it is.
/// </summary>
// new: replaces TERRMAP +0x4C (objs) and BSPFILE +0x30 (objects) with the links leafnext, tile_x, tile_z, leaf, bsp of the GRAPHOBJ; tests: WorldMoveOracleTests
public sealed class TerrainRegistry
{
    private const float TileScale = 0.0009765625f;           // C: the float the original multiplies by, 1/1024
    private const float CardScale = 0.125f;                  // C: a float
    private const double CornerAverage = 0.25;               // C: a double
    private const int FullLight = 31;
    private const int LightStep = 2;
    private const byte FullLightFlag = 0x02;                 // C: +0x75 bit 1
    private const byte AtOnceFlag = 0x80;                    // C: +0x74 bit 7 (tlLow): lit at once, not by steps
    private const uint CreatureFlag = 0x20000000;            // C: +0x73 bit 5: a creature is always lit by steps

    private readonly Func<TerrainTiles?> _map;
    private readonly Func<InteriorMap?> _interiors;
    private readonly Func<int, BspArea?> _area;
    private readonly WorldObject?[] _tiles;
    private readonly Dictionary<int, WorldObject?[]> _leaves = [];

    /// <summary>
    /// A registry for a map of a size (0 by 0 in a level without tiles); the map's lights, the interiors and the BSPs (by bspListBSP number) are read as they
    /// stand at each move.
    /// </summary>
    public TerrainRegistry(int width, int height, Func<TerrainTiles?> map, Func<InteriorMap?> interiors, Func<int, BspArea?> area)
    {
        Width = width;
        Height = height;
        _map = map;
        _interiors = interiors;
        _area = area;
        _tiles = new WorldObject?[Width * Height];
    }

    /// <summary>The lighting globals as they stand at this move.</summary>
    public RegistryLighting Lighting { get; set; }

    /// <summary>Tiles across: <c>gTerrain->width</c>.</summary>
    public int Width { get; }

    /// <summary>Tiles down: <c>gTerrain->height</c>.</summary>
    public int Height { get; }

    /// <summary>The first object of a tile's list, or null.</summary>
    public WorldObject? TileHead(int x, int z) => _tiles[z * Width + x];

    /// <summary>Sets a tile's first object as the original has it; the links are the objects' own.</summary>
    // new: the test's way to take a recorded list; the game sets heads only through Move
    public void SetTileHead(int x, int z, WorldObject? head) => _tiles[z * Width + x] = head;

    /// <summary>The first object of a leaf's list in an interior, or null.</summary>
    public WorldObject? LeafHead(int interior, int leaf) => _leaves.TryGetValue(interior, out var heads) && leaf >= 0 && leaf < heads.Length ? heads[leaf] : null;

    /// <summary>Sets a leaf's first object as the original has it.</summary>
    // new: the test's way to take a recorded list
    public void SetLeafHead(int interior, int leaf, WorldObject? head) => LeafHeads(interior)[leaf] = head;

    /// <summary>
    /// Files an object at a place: on the tile under it when the place is on the map (only when the tile changed), otherwise in the leaf of the interior
    /// that holds it; off the map and in no interior, the object is put at the world's origin and hidden, and stays on whatever list it was.
    /// </summary>
    // orig: Terrain_MoveObject_ (terrain.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the tile is x and z times 1/1024, cut by __CHP: (-1024, 0) is tile 0; NaN and beyond an int give integer indefinite, off the map
    public void Move(WorldObject o, Vec3 position)
    {
        var x = X87.Chop((double)position.X * TileScale);
        var z = X87.Chop((double)TileScale * position.Z);
        if (x >= 0 && x < Width && z >= 0 && z < Height)
        {
            if (o.TileX == x && o.TileZ == z)
            {
                return;
            }
            if (o.Leaf != -1 && o.LeafInterior != -1)
            {
                RemoveFromLeaf(Area(o.LeafInterior), o);
            }
            if (o.TileX != -1 && o.TileZ != -1)
            {
                RemoveFromTile(o);
            }
            AddToTile(o, (short)x, (short)z);
            return;
        }
        // C: InBSPOnly_'s answer is compared as a short (cwde)
        var interior = (short)(_interiors()?.InteriorAt(position) ?? -1);
        if (interior == -1)
        {
            o.Position = new Vec3(0f, 0f, 0f);
            o.Visible = 0;
            return;
        }
        if (o.TileX != -1 && o.TileZ != -1)
        {
            RemoveFromTile(o);
        }
        MoveInInterior(Area(interior), o, interior, position);
    }

    /// <summary>Takes an object off the leaf's list it is filed in and off the tile's list it is filed on, as a cleared creature's object is.</summary>
    // orig: MonsterClear_ (monster.c); its bsp_remove_object_ and Tile_RemoveObject_ calls, each when both of the object's words are not -1
    public void Remove(WorldObject o)
    {
        if (o.Leaf != -1 && o.LeafInterior != -1)
        {
            RemoveFromLeaf(Area(o.LeafInterior), o);
        }
        if (o.TileX != -1 && o.TileZ != -1)
        {
            RemoveFromTile(o);
        }
    }

    /// <summary>Puts an object last on a tile's list and lights it from the tile; an object already on the list (not as its last) stays where it is.</summary>
    // orig: Tile_AddObject_ (terrain.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the link is cleared before the walk, so an object found inside the list cuts it there; the last object is not compared with it
    private void AddToTile(WorldObject o, short x, short z)
    {
        o.TileX = x;
        o.TileZ = z;
        LightFromTile(o);
        o.RegistryNext = null;
        var head = _tiles[z * Width + x];
        if (head is null)
        {
            _tiles[z * Width + x] = o;
            return;
        }
        var q = head;
        while (q.RegistryNext is not null)
        {
            if (q == o)
            {
                return;
            }
            q = q.RegistryNext;
        }
        // BUG (hang, fixed in both modes): the original does not compare the last object, so an object filed again on the tile whose list it ends (or is
        // alone on) would point at itself, and every later walk of the list would go round for ever; it stays where it is
        if (q == o)
        {
            return;
        }
        q.RegistryNext = o;
    }

    /// <summary>Takes an object off the list of the tile its fields name; not found there, it keeps its fields and its link.</summary>
    // orig: Tile_RemoveObject_ (terrain.c); as the original behaves; tests: WorldMoveOracleTests
    // C: an empty list there would be read through a null pointer: the original cannot hold an object filed on an empty tile
    private void RemoveFromTile(WorldObject o)
    {
        var slot = o.TileZ * Width + o.TileX;
        var head = _tiles[slot] ?? throw new InvalidOperationException($"Tile_RemoveObject_: tile ({o.TileX}, {o.TileZ}) is empty");
        if (head == o)
        {
            _tiles[slot] = o.RegistryNext;
            Unfile(o);
            return;
        }
        for (var p = head; p.RegistryNext is { } next; p = next)
        {
            if (next == o)
            {
                p.RegistryNext = o.RegistryNext;
                Unfile(o);
                return;
            }
        }
    }

    private static void Unfile(WorldObject o)
    {
        o.TileX = -1;
        o.TileZ = -1;
        o.RegistryNext = null;
    }

    /// <summary>Lights an object from the four corner lights of its tile: at once, fully, or towards it by at most two a move; its parts take its light.</summary>
    // orig: Terrain_SetAmbient_ (terrain.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the sum is a float (times 0.125 for the card), times the double 0.25, cut; g_tlightadj is added as an int
    private void LightFromTile(WorldObject o)
    {
        var at = 4 * (o.TileZ * Width + o.TileX);
        var lights = _map()!.CornerLights;
        var sum = lights[at] + lights[at + 1] + lights[at + 2] + lights[at + 3];
        var corners = Lighting.CardMode ? (float)(sum * (double)CardScale) : (float)sum;
        var target = X87.Chop(corners * CornerAverage) + Lighting.Adjust;
        if ((o.LightFlags & FullLightFlag) != 0)
        {
            o.Light = FullLight;
        }
        else
        {
            o.Light = Approach(o, target);
        }
        LightParts(o);
    }

    /// <summary>Finds the object's leaf in an interior, lights it from the leaf, and files it there when the leaf or the interior changed.</summary>
    // orig: bsp_move_object_ (bspobj.c); tests: WorldMoveOracleTests
    // orig: bsp_object_curleaf_r_ (bspobj.c), World2BspTrans_ (bspfile.c); the leaf as the visible tree has it: HullQueries.DrawLeafAt
    private void MoveInInterior(BspArea area, WorldObject o, short interior, Vec3 position)
    {
        var leaf = (short)Collision.HullQueries.DrawLeafAt(area.Mover.Hull, area.ToBsp(position));
        o.Light = Approach(o, Lighting.Adjust + area.LeafLights[leaf]);
        LightParts(o);
        if (leaf == o.Leaf && interior == o.LeafInterior)
        {
            return;
        }
        if (o.Leaf != -1 && o.LeafInterior != -1)
        {
            RemoveFromLeaf(Area(o.LeafInterior), o);
        }
        AddToLeaf(o, interior, leaf);
    }

    /// <summary>Takes an object off its leaf's list in an interior; whether found or not, it is then filed in no leaf.</summary>
    // orig: bsp_remove_object_ (bspobj.c); tests: WorldMoveOracleTests
    // C: a leaf number past the interior's leaves is not looked up
    private void RemoveFromLeaf(BspArea area, WorldObject o)
    {
        if (o.Leaf >= 0 && o.Leaf <= area.LeafLights.Length - 1)
        {
            var heads = LeafHeads(o.LeafInterior);
            if (heads[o.Leaf] == o)
            {
                heads[o.Leaf] = o.RegistryNext;
            }
            else
            {
                for (var p = heads[o.Leaf]; p is not null; p = p.RegistryNext)
                {
                    if (p.RegistryNext == o)
                    {
                        p.RegistryNext = o.RegistryNext;
                        break;
                    }
                }
            }
        }
        o.Leaf = -1;
        o.LeafInterior = -1;
        o.RegistryNext = null;
    }

    /// <summary>Puts an object last on a leaf's list; one already on it (not as its last) only takes the leaf's numbers.</summary>
    // orig: bsp_add_object_ (bspobj.c); tests: WorldMoveOracleTests
    private void AddToLeaf(WorldObject o, short interior, short leaf)
    {
        var heads = LeafHeads(interior);
        var p = heads[leaf];
        if (p is null)
        {
            heads[leaf] = o;
        }
        else
        {
            while (p.RegistryNext is { } next)
            {
                if (p == o)
                {
                    o.LeafInterior = interior;
                    o.Leaf = leaf;
                    return;
                }
                p = next;
            }
            p.RegistryNext = o;
        }
        o.Leaf = leaf;
        o.LeafInterior = interior;
        o.RegistryNext = null;
    }

    /// <summary>
    /// The light an object takes from a target: an object lit at once (and not a creature) takes it, cut to a byte, at most 31 and at least 0; any other
    /// moves from its light towards the target (held to 0..31) by at most two.
    /// </summary>
    // orig: Terrain_SetAmbient_ (terrain.c), set_ambient_light_ (bspobj.c); the step both make; tests: WorldMoveOracleTests
    // C: the light is a signed byte: the step adds in a byte, and both clamps compare signed
    private static sbyte Approach(WorldObject o, int target)
    {
        if ((o.ObjectFlags & AtOnceFlag) != 0 && (o.ObjectTag & CreatureFlag) == 0)
        {
            var atOnce = (sbyte)target;
            return atOnce > FullLight ? (sbyte)FullLight : atOnce < 0 ? (sbyte)0 : atOnce;
        }
        var held = target > FullLight ? FullLight : target < 0 ? 0 : target;
        var step = held - o.Light;
        step = step > LightStep ? LightStep : step < -LightStep ? -LightStep : step;
        var light = (sbyte)(o.Light + step);
        return light > FullLight ? (sbyte)FullLight : light < 0 ? (sbyte)0 : light;
    }

    /// <summary>Every part of the object takes its light.</summary>
    // orig: Terrain_SetAmbient_ (terrain.c), set_ambient_light_ (bspobj.c); their loop over the model's attach points
    private static void LightParts(WorldObject o)
    {
        foreach (var part in o.Parts)
        {
            if (part is not null)
            {
                part.Light = o.Light;
            }
        }
    }

    private BspArea Area(int interior) => _area(interior) ?? throw new InvalidOperationException($"bspListBSP[{interior}] is not loaded");

    private WorldObject?[] LeafHeads(int interior)
    {
        if (!_leaves.TryGetValue(interior, out var heads))
        {
            heads = new WorldObject?[Area(interior).LeafLights.Length];
            _leaves[interior] = heads;
        }
        return heads;
    }
}
