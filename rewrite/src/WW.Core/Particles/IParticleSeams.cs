namespace WW.Core.Particles;

/// <summary>What the particles call and do not own: the level's line, and the number of pictures of an effect cache's set.</summary>
// new: the boundary of jhp_part.c's emitters
public interface IParticleSeams
{
    /// <summary>
    /// The line from <paramref name="from"/> to <paramref name="to"/> through the level: <paramref name="to"/> is cut where it meets; the flags (4: it met) and the
    /// normal of the plane it met.
    /// </summary>
    // orig: CameraHit_ (collide.c) seam (ecx 0); _g_collRecord is set around it, the normal is _g_collNorm
    int LevelHit(Vec3 from, ref Vec3 to, out Vec3 normal);

    /// <summary>The same line, stopped by water too.</summary>
    // orig: CameraHitWater_ (collide.c) seam (ecx 0); _g_collRecord is set around it
    int WaterHit(Vec3 from, ref Vec3 to, out Vec3 normal);

    /// <summary>The number of frames of an effect cache's set (its item's first int).</summary>
    // orig: FXC_GetItemData_ (efxcache.c) seam
    int FrameCount(int item);
}
