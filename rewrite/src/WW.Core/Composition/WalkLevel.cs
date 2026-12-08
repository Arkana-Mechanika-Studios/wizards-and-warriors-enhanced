using WW.Core.Collision;
using WW.Core.Frame;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>The level's queries as the frame, the world clip and a turning object ask them, answered by the ported C# over an outdoor spoke's static data.</summary>
// new: the composition the oracle tests make from the recording (WorldMoveOracleTests.Camera.cs, LiveLevel), here from the level's files
public sealed class WalkLevel(WalkLevelData data, TurningObjects turning) : IClipLevel, IFrameLevel, ITurningLevel, ILevelAreas
{
    /// <inheritdoc />
    public bool HasInteriors => true;

    /// <inheritdoc />
    public bool HasTerrain => true;

    /// <inheritdoc />
    public TerrainTiles? Terrain => data.Tiles;

    /// <inheritdoc />
    public int AreaAt(Vec3 position) => data.Interiors.AreaAt(position);

    /// <inheritdoc />
    public int AreaBoundsAt(Vec3 position) => data.Interiors.TerrainInteriorAt(position);

    /// <summary>Whether a place is clear of the turning objects' rock (<see cref="TurningObjects.Allows"/>).</summary>
    // orig: RObj_ValidArea_ (rotobj.c); C# (TurningObjects.Allows)
    public bool TurningObjectsAllow(Vec3 at) => turning.Allows(at);

    /// <inheritdoc />
    public BspArea Area(int index) => data.Areas[index];

    /// <inheritdoc />
    public TurningPass? PassTurningObjects(WorldClip clip, Vec3 from, Vec3 start, Vec3 to, float stepUp, bool slides, byte flags, SlideRules rules) =>
        turning.Pass(clip, from, start, to, stepUp, slides, flags, rules);

    /// <inheritdoc />
    public SpecialMoveResult MoveSpecial(int area, Vec3 from, Vec3 to, int hullNumber, SlideRules rules) => Area(area).Mover.MoveSpecial(from, to, hullNumber, rules);

    /// <inheritdoc />
    public int InteriorOnly(Vec3 position) => data.Interiors.InteriorAt(position);

    /// <inheritdoc />
    public int LeafContents(int area, Vec3 point) => Area(area).ContentsAt(point);

    /// <inheritdoc />
    public bool AreaStreamed(int area) => true;

    /// <inheritdoc />
    public bool IsUnderTerrainWater(Vec3 point, int wavePhase) => data.Water.IsUnderwater(point, wavePhase, out _);

    /// <inheritdoc />
    public byte TileWater(int x, int z) => data.Water.Water[z * data.Water.Width + x];
}
