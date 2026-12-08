using WW.Core.Encounters;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the room test (<see cref="ObjectSpace"/>): the terrain's tiles, the interiors and their walls are the walk's C#;
/// an interior is named by its area plus one (0 none), as the encounters' and summons' seams name it. The turning objects' inside test and the drawn height are labelled.
/// </summary>
// new: the composition of IObjectSpaceSeams over the walk's level
public sealed class WalkObjectSpaceSeams(WalkLevel level, Func<WorldObject, float> drawnHeight) : IObjectSpaceSeams
{
    private TerrainTiles Tiles => level.Terrain!;

    /// <inheritdoc/>
    // orig: _gTerrain (terrain.c); C# (TerrainTiles)
    public (int Width, int Depth) TerrainTiles => (Tiles.Width, Tiles.Height);

    /// <inheritdoc/>
    // orig: Terrain_XYToTile_ (terrain.c); C#: the tile's bytes +26 and +27 (TerrainTiles.WallFlags, Textured), row-major
    public (byte Closed, byte Ground) Tile(int x, int z)
    {
        var i = z * Tiles.Width + x;
        return (Tiles.WallFlags[i], i < Tiles.Textured.Length ? Tiles.Textured[i] : (byte)1);
    }

    /// <inheritdoc/>
    public ILevelAreas Areas => level;

    /// <inheritdoc/>
    public int Interior(int area) => area >= 0 ? area + 1 : 0;

    /// <inheritdoc/>
    // orig: ValidBSPPoint_ (collisio.c); C# (BspArea.IsOpenAt)
    public bool OpenInInterior(int interior, Vec3 at) => level.Area(interior - 1).IsOpenAt(at);

    /// <inheritdoc/>
    // orig: RObj_ValidArea_ (rotobj.c); C# (TurningObjects.Allows, through the level)
    public bool TurningObjectsAllow(Vec3 at) => level.TurningObjectsAllow(at);

    /// <inheritdoc/>
    public float DrawnHeight(WorldObject o) => drawnHeight(o);

    /// <summary>
    /// The drawn height in play: a creature's graphic object follows its creature every world frame (<c>SetMonsterGraphObject_</c>, the
    /// walk's <c>SyncCreatureObject</c>), so its height is the object's; any other object is taken where it was placed.
    /// </summary>
    /// <remarks>The object's place includes the animation's root motion (<c>SetMonsterGraphObject_</c>'s, FrameSteps.SyncCreatureObject). STAND-IN(-): a prop or
    /// item is taken where it stands; the original's drawn place is set only once the view has shown it.</remarks>
    public static float InPlay(WorldObject o) => o.Position.Y;
}
