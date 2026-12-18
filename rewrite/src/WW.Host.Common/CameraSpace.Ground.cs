using System.Numerics;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Common;

// new: Pick the actual surface in the displayed cutaway. The floor grid alone
// includes border cells where a wall or an empty drop can occupy the pixel.
internal sealed partial class CameraSpace
{
    private const float RayLength = 2 * StrategicCamera.OutdoorLimit;

    // A landing and a lift can share the same footprint. Check for the
    // platform itself underfoot before pressing its button or waiting.
    public bool OnPlatform(in SceneFrame scene, ScenePassage lift, Vector3 feet)
    {
        var bsp = ScenePick.BspOf(lift.Pick);
        var model = ScenePick.ModelOf(lift.Pick);
        if ((uint)bsp >= buildings.Count || assets.Building(buildings[bsp]) is not { } building ||
            (uint)model >= building.ModelBatches.Count) return false;
        foreach (ref readonly var placement in scene.PlacementSpan)
        {
            if (placement.BspId != bsp) continue;
            var start = feet - Point(placement.Origin) + Vector3.UnitY * (80 - lift.Offset);
            var line = new Segment(start, -Vector3.UnitY * 256, edges: false);
            var nearest = 1f;
            Trace(building.ModelBatches[model], line, ref nearest);
            return nearest < 1;
        }
        return false;
    }

    public Vector3? Ground(in SceneFrame scene, ViewPoint view, (int X, int Y) pixel, (int Width, int Height) size)
    {
        if (view.Subject?.Strategy is not { } focus || focus.Room is { HasBuildingFloor: false } ||
            size.Width <= 0 || size.Height <= 0 || (uint)pixel.X >= size.Width || (uint)pixel.Y >= size.Height)
        {
            return null;
        }
        var (across, up) = view.HalfTangents((float)size.Width / size.Height);
        var x = (2 * (pixel.X + 0.5f) / size.Width - 1) * across;
        var y = (1 - 2 * (pixel.Y + 0.5f) / size.Height) * up;
        var ray = (view.Forward + view.Right * x + view.Up * y) * RayLength;
        var eye = view.Eye;
        var line = new Segment(eye, ray, edges: false);
        var nearest = 1f;
        Vector3? ground = null;
        ShadowFace? wall = null;
        foreach (var mesh in World(scene, line.Box, focus.Room is not null))
        {
            var local = mesh.Rotation is { } r ? line.InModel(mesh.Origin, r)
                : new Segment(eye - mesh.Origin, ray, edges: false);
            foreach (var batch in mesh.Batches)
            {
                if (!local.Box.Overlaps(Box(batch))) continue;
                var sections = Sections(batch);
                for (var section = 0; section < sections.Length; section++)
                {
                    if (!local.Box.Overlaps(sections[section])) continue;
                    var first = section * SectionIndices;
                    var end = Math.Min(batch.Indices.Length, first + SectionIndices);
                    for (var i = first; i < end; i += 3)
                    {
                        var face = ShadowFace.From(batch, i, mesh.Origin, mesh.Rotation);
                        var t = Segment.Hit(eye, ray, face);
                        if (t >= nearest || t * RayLength < ViewTransform.NearPlane) continue;
                        var at = eye + ray * t;
                        if (focus.Room is { } room && (room.Hides(at) || room.Foreground(eye, at, x * x + y * y) < 1)) continue;

                        // A visible wall occludes the ground behind it even though
                        // it cannot itself be a destination.
                        nearest = t;
                        var solid = (batch.Style & (MeshStyle.Masked | MeshStyle.Translucent)) == 0;
                        ground = solid && WalkSurface.SupportsWeight(face, mesh.Terrain) ? at : null;
                        wall = solid && ground is null ? face : null;
                    }
                }
            }
        }
        return wall is { } side ? WallFoot(scene, focus, eye + ray * nearest, ray, side) : ground;
    }

    // At the bottom of a vertical face, aim just in front of it. Both the
    // observer and the character must be on that side. The route planner
    // checks the ground and leaves room for the character's body.
    private Vector3? WallFoot(in SceneFrame scene, StrategicFocus focus, Vector3 hit, Vector3 ray, ShadowFace side)
    {
        var normal = Vector3.Cross(side.B - side.A, side.C - side.A);
        if (normal.Y != 0 || normal.LengthSquared() < 1) return null;
        if (Vector3.Dot(normal, ray) > 0) normal = -normal;
        normal = Vector3.Normalize(normal);
        if (Vector3.Dot(normal, focus.Eye - hit) < WalkSurface.Radius) return null;
        // Step far enough from a riser to sample the landing, not its lip.
        var point = hit + normal * (WalkSurface.TurnRadius + WalkSurface.Step);
        var start = hit + normal;
        if (TraceWorld(scene, start, point - start, camera: false, buildingsOnly: focus.Room is not null) < 1) return null;
        if (Floor(scene, point, focus.Room is not null) is not float y ||
            hit.Y - y is < 0 or > 2 * WalkSurface.Step) return null;
        point.Y = y;
        return focus.Room?.Hides(point) == true ? null : point;
    }

    // Build the local search area only when a walk needs checking. Include
    // props as obstacles, never as ground. All triangles use the current pose.
    public void ScanWalk(in SceneFrame scene, StrategicRoom? room, Vector3 feet, Vector3 goal, WalkSurface surface)
    {
        // Most clicks are close. Only scan the far part of the view when
        // needed, leaving space on either side for a short detour.
        var range = Math.Clamp(Vector3.Distance(feet, goal) + (room is null ? 3200 : 6400), 6400, WalkSurface.Limit);
        var reach = range + WalkSurface.TurnRadius;
        surface.Clear(feet, reach);
        VisitSolids(scene, feet, reach, surface.Collect, room is not null, surface.Terrain);
        if (room is null && reach + 2048 > WalkScene.DrawRange)
        {
            foreach (ref readonly var obj in scene.FarObjectSpan)
            {
                if (!obj.Visible || obj.PropClearance <= 0) continue;
                var offset = Point(obj.Position) - feet;
                var rangeWithBox = reach + obj.PropClearance;
                if (offset.LengthSquared() <= rangeWithBox * rangeWithBox)
                    surface.PropBox(offset, obj.PropClearance, obj.PropHeight);
            }
        }
        foreach (ref readonly var obj in scene.ObjectSpan)
        {
            if (obj.Kind != SceneObjectKind.Prop || !obj.Visible || (uint)obj.ModelId >= models.Count || !obj.Parent.IsNone)
                continue;
            var offset = Point(obj.Position) - feet;
            if (offset.LengthSquared() > (reach + 4000) * (reach + 4000)) continue;
            if (obj.PropClearance > 0 && room is null && obj.Interaction.Action == SceneAction.None)
            {
                surface.PropBox(offset, obj.PropClearance, obj.PropHeight);
                continue;
            }
            var batches = assets.PosedModel(models[obj.ModelId], obj.Frame, obj.TexturePhases, obj.HiddenGroups, keep: true);
            foreach (var batch in batches)
            {
                if ((batch.Style & MeshStyle.Translucent) == 0) surface.Obstacle(batch, offset, obj.Orientation);
            }
        }
    }
}
