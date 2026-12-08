using System.Numerics;
using WW.Content.Bsp;
using WW.Content.ExeTables;
using WW.Core;
using WW.Core.Collision;
using WW.Core.Physics;
using MoveFlags = WW.Core.Collision.MoveFlags;
using WW.HostApi;

namespace WW.Runner.Assets;

/// <summary>
/// Whether a straight line from the eye is stopped inside a building of the frame, for what the renderer itself decides (a model's glow, <see cref="GlowSprite"/>):
/// the line through the point hull of the building whose map rectangle holds both ends, its models (doors) where they stand closed.
/// </summary>
// orig: CameraHit_ (collide.c); its interior leg as Model_Draw_ calls it (hull 0, no slide), a hit sets bit 4
// orig: InBSPArea_ (collisio.c), World2BspTrans_ (bspfile.c), ep_Move_ (bsp_phys.c); both ends in one interior
// DIVERGENCE(not-ported): the legs for a line leaving the interior (ClipBSPBound_ to the outdoor ground) and the turning objects (GatherRotObjects_); a line
// whose ends lie in no one interior is not stopped; a door is traced closed even when the scene moves it (SceneBspModel)
public sealed class BuildingSight(IGameFiles files)
{
    private const int PointHull = 0;
    private const string Executable = "deep6.exe";
    private readonly Dictionary<string, BspArea?> _areas = new(StringComparer.OrdinalIgnoreCase);
    private ClipHullSizes? _sizes;

    /// <summary>Whether the line from <paramref name="from"/> to <paramref name="to"/> meets a wall of the frame's building that holds both ends.</summary>
    /// <param name="scene">The frame (its buildings' placements).</param>
    /// <param name="bspNames">The buildings' file names (without extension) by BSP id.</param>
    /// <param name="from">The line's start in the world (the eye).</param>
    /// <param name="to">Its end.</param>
    public bool Blocked(in SceneFrame scene, IReadOnlyList<string> bspNames, Vector3 from, Vector3 to)
    {
        foreach (var p in scene.PlacementSpan)
        {
            if (!Holds(p, from) || !Holds(p, to) || (uint)p.BspId >= (uint)bspNames.Count || Area(bspNames[p.BspId], p.Origin) is not { } area)
            {
                continue;
            }
            var start = area.ToBsp(new Vec3(from.X, from.Y, from.Z));
            var end = area.ToBsp(new Vec3(to.X, to.Y, to.Z));
            return (area.Mover.Move(start, end, PointHull).Flags & (MoveFlags.Hit | MoveFlags.StartedInSolid)) != 0;
        }
        return false;
    }

    // orig: InBSPArea_ (collisio.c); a point inside the interior's map rectangle (x, z)
    private static bool Holds(in SceneBspPlacement p, Vector3 point) => point.X >= p.MinX && point.X <= p.MaxX && point.Z >= p.MinZ && point.Z <= p.MaxZ;

    private BspArea? Area(string name, SceneVec3 origin)
    {
        if (!_areas.TryGetValue(name, out var area))
        {
            var file = name + ".bsp";
            _sizes ??= files.Exists(Executable) ? ClipHullSizesReader.Read(ExeImage.Open(files.Read(Executable))) : null;
            area = _sizes is not null && files.Exists(file) && BspLevel.Parse(files.Read(file)) is { } level
                ? new BspArea(new BspMover(level.ToCollisionHull(), level.ToPlacedModels(), _sizes), new Vec3(origin.X, origin.Y, origin.Z))
                : null;
            _areas[name] = area;
        }
        return area is null ? null : area with { Offset = new Vec3(origin.X, origin.Y, origin.Z) };
    }
}
