namespace WW.Core.Physics;

/// <summary>The level areas' lookup that the effects and missiles repeat: the interior holding a point, else the interior whose map rectangle holds it.</summary>
// orig: InBSPArea_, InBSPBounds_ (collisio.c); the pair as IceBall_Handle_ (spelleff.c) calls it
public static class LevelAreaLookup
{
    /// <summary>The interior holding a point, else the interior whose map rectangle holds it, else -1 (the open terrain).</summary>
    public static int AreaOrBoundsAt(this ILevelAreas areas, Vec3 at)
    {
        var area = areas.AreaAt(at);
        return area != -1 ? area : areas.AreaBoundsAt(at);
    }
}
