using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// What the plasma bitmaps and bubble sets call and do not own: the C run time's second random generator (the hot spots and the bubbles draw from it),
/// and the level's tests that find how deep a bubble starts under the water's surface.
/// </summary>
// new: the boundary of spelleff.c's plasma and bubble halves; the plasma's pixels, hot spots and filter are PlasmaPixels'
public interface IEffectPoolSeams
{
    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of the per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    /// <summary>The C run time's random generator, a second one beside the game's: its next draw, 0 to 32,767.</summary>
    // orig: rand_ (rand) seam; C#: CrtRandom.Next. Drawing draws from it too, so its order needs a recording
    int CrtRandom();

    /// <summary>The line from <paramref name="from"/> up to <paramref name="to"/> through the air of an area: <paramref name="to"/> is cut where it leaves the water.</summary>
    // orig: CameraHitAir_ (collide.c) seam: collision (called with 0, 0, 0, 0)
    void AirHit(Vec3 from, ref Vec3 to);

    /// <summary>Whether a place on the open terrain is on a water tile, and its surface's height.</summary>
    // orig: Terrain_IsWaterTile_ (terrain.c) seam: the terrain
    bool WaterTile(Vec3 at, out float surface);
}
