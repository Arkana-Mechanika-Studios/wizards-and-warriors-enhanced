using WW.Core.Physics;
using WW.Core.SpellAnimation;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the plasma bitmaps' and bubble sets' seams: the BSP area and bounds are the level's ported lookups, the water tile is
/// <see cref="TerrainWaterTile"/>, the C run time's generator is <see cref="WW.Core.CrtRandom"/>, the air test <see cref="Camera.SurfaceLines.AirHit"/>. The plasma's
/// pixels are kept by the bitmaps.
/// </summary>
// new: the composition of IEffectPoolSeams over the walk's level and terrain
public sealed class WalkEffectPoolSeams(WalkLevel level, WalkLevelData data) : IEffectPoolSeams
{
    /// <summary>The C run time's generator the bubbles, the light beam and the bursts share.</summary>
    public CrtRandom Crt { get; } = new();

    /// <inheritdoc/>
    // orig: rand_ (rand); C# (CrtRandom.Next). Its start value is open
    public int CrtRandom() => Crt.Next();

    /// <inheritdoc/>
    public ILevelAreas Areas => level;

    /// <summary>The line that stops at open air (<see cref="Camera.SurfaceLines"/>), set by the walk.</summary>
    public Camera.SurfaceLines? Surfaces { get; set; }

    /// <inheritdoc/>
    // orig: CameraHitAir_ (collide.c); C# (SurfaceLines.AirHit), hull 0 as BubbleSet_Create_ passes; its result unread
    public void AirHit(Vec3 from, ref Vec3 to) => Surfaces?.AirHit(from, ref to, 0);

    /// <inheritdoc/>
    // orig: Terrain_IsWaterTile_ (terrain.c); C# (TerrainWaterTile.Test)
    public bool WaterTile(Vec3 at, out float surface) => TerrainWaterTile.Test(data.Water, at, out surface);
}
