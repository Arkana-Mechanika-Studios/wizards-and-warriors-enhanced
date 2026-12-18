using System.Numerics;
using SDL;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Sdl.Gpu;

// The renderer's draw lists' items and what a pass keeps of them (moved out of GpuRenderer.cs, its size ratchet).
// new: no original counterpart
internal sealed unsafe partial class GpuRenderer
{
    private readonly List<DrawItem> _groundMarks = [];
    private readonly List<DrawItem> _selectedMarks = [];
    private int _solidEnd, _maskedEnd;

    // new: Both sprite types use the leaf filter. Only the canopy
    // opens around the party. These are the Shade.z codes in world.hlsl.
    private enum Foliage { None, Canopy = 3, Floated = 4 }

    private void Add(GpuMesh mesh, GpuPart part, SceneMatrix r, Vector3 o, float brightness, float alpha,
        int pick, bool unlit, bool pickable, float? shading = null, bool controlled = false, Foliage foliage = Foliage.None,
        List<DrawItem>? projections = null)
    {
        var centre = Transform(part.Centre, r) + o;
        var scale = MathF.Max(new Vector3(r.M11, r.M12, r.M13).Length(),
            MathF.Max(new Vector3(r.M21, r.M22, r.M23).Length(), new Vector3(r.M31, r.M32, r.M33).Length()));
        var item = new DrawItem(mesh, part, new Vector4(r.M11, r.M21, r.M31, o.X),
            new Vector4(r.M12, r.M22, r.M32, o.Y), new Vector4(r.M13, r.M23, r.M33, o.Z),
            brightness, alpha, pick, centre, part.Radius * scale, unlit, pickable);
        if (_collectingBody)
        {
            // The portrait uses the same pose, fully lit, without a world pick.
            var masked = (part.Style & (MeshStyle.Masked | MeshStyle.Translucent)) != 0;
            (masked ? _bodyMasked : _bodyOpaque).Add(item with { Brightness = 1, Alpha = 1, Pick = ScenePick.None, Pickable = false });
            return;
        }
        item = item with { Whole = mesh == _arena.Mesh, Controlled = controlled, Leaves = foliage };
        item = shading is { } s ? item with { Shading = s } : item;
        if (projections is not null) projections.Add(item);
        else if ((part.Style & MeshStyle.Translucent) != 0 || alpha < 1f)
        {
            _translucent.Add(item with { Alpha = (part.Style & MeshStyle.Translucent) != 0 && shading is null ? alpha * 0.5f : alpha });
        }
        else if ((part.Style & MeshStyle.Masked) != 0)
        {
            _masked.Add(item);
        }
        else
        {
            _opaque.Add(item);
        }
    }

    private void BeginObjects()
    {
        _groundMarks.Clear();
        _selectedMarks.Clear();
        _solidEnd = _opaque.Count;
        _maskedEnd = _masked.Count;
    }

    private (int Draws, long Triangles) SubmitSolids(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, in Cull all)
    {
        var indoor = all.View.Subject?.Strategy?.Room?.HasBuildingFloor == true;
        var solid = indoor ? _gpu.Room : _gpu.Opaque;
        var masked = indoor ? _gpu.RoomMasked : _gpu.Masked;
        var counts = (0, 0L);
        var start = 0;
        var maskedStart = 0;
        // Match SceneRenderer. The building ends where the first actor
        // begins in each list. Keep the pick pass on the original lists.
        if (_groundMarks.Count + _selectedMarks.Count > 0)
        {
            start = _solidEnd;
            maskedStart = _maskedEnd;
            counts = Submit(commands, pass, _opaque, solid, all, false, ..start);
            counts = Add(counts, Submit(commands, pass, _masked, masked, all, false, ..maskedStart));
            if (_groundMarks.Count > 0)
                counts = Add(counts, Submit(commands, pass, _groundMarks, _gpu.Translucent, all, false));
            if (_selectedMarks.Count > 0)
                counts = Add(counts, Submit(commands, pass, _selectedMarks, _gpu.Translucent, all, false));
        }
        counts = Add(counts, Submit(commands, pass, _opaque, solid, all, false, start..));
        return Add(counts, Submit(commands, pass, _masked, masked, all, false, maskedStart..));
    }

    private void AddWorldObject(in SceneObject obj, in SceneFrame scene, bool show, FollowSubject? subject)
    {
        if (subject?.Strategy?.Hides(obj) == true)
        {
            return;
        }
        var body = FollowSubject.ForDrawing(obj, scene.PartyCount, subject, out var local);
        var motion = _assets.MemberMotion(body, scene.PartyCount, _modelNames, following: local);
        // A click on the player's own body selects nothing, as in software.
        AddObject(body, local ? ScenePick.None : ScenePick.Object(body.Id), show, motion, controlled: local);
        if (subject.HasValue && CameraSpace.Shadow(scene, body, motion, Clock, subject) is { } shadow)
        {
            var indoor = subject?.Strategy?.Room?.HasBuildingFloor == true;
            var projections = local ? _selectedMarks : _groundMarks;
            AddPartyShadow(body, shadow, indoor ? projections : null);
        }
    }

    // A model at its frame, hung at its parent's point if it hangs on one (as SceneRenderer.DrawObjects places it), lit by its leaf's light; shown though hidden if asked
    // (a party member seen from the debug camera: it picks nothing then, as the game's view does not see it)
    private void AddObject(in SceneObject o, int? pickId, bool show, SceneVec3? motion = null, bool controlled = false)
    {
        var rotation = o.Orientation;
        var offset = new Vector3(o.Position.X, o.Position.Y, o.Position.Z);
        if (motion is { } move)
        {
            offset += Transform(new Vector3(move.X, move.Y, move.Z), rotation);
        }
        if (!o.Parent.IsNone && _placed.TryGetValue(o.Parent, out var parent) && _assets.AttachPoint(NameOf(parent.ModelId), o.AttachPoint, parent.Frame) is { } point)
        {
            var slot = o.Fit.Within(point);             // a helmet's fit laid in (SceneFit)
            rotation = Multiply(slot.Rotation, parent.Rotation);
            offset = Transform(new Vector3(slot.Offset.X, slot.Offset.Y, slot.Offset.Z), parent.Rotation) + parent.Offset;
        }
        _placed[o.Id] = (rotation, offset, o.ModelId, o.Frame);
        if ((!o.Visible && !show) || o.ModelId < 0 || o.ModelId >= _modelNames.Count)
        {
            return;
        }
        var pickable = o.Visible && pickId.HasValue;
        var brightness = (ModelLevel(o) + 1) / (float)ShadeRows;
        var alpha = o.Translucency > 0 ? 1f - (o.Translucency / 8f) : 1f;
        var pick = pickId ?? ScenePick.None;
        var reach = 0f;
        var tree = o.IsTree && _crownView.Subject?.Strategy is { Room: null };
        foreach (var part in _poses.Pose(_modelNames[o.ModelId], o.Frame, o.TexturePhases, o.HiddenGroups, member: motion.HasValue))
        {
            Add(_arena.Mesh, part, rotation, offset, brightness, alpha, pick, unlit: o.Kind == SceneObjectKind.Effect, pickable,
                controlled: controlled, foliage: tree && part.Facing is Facing.Camera or Facing.Upright ? Foliage.Canopy : Foliage.None);
            reach = Math.Max(reach, new Vector2(part.Centre.X, part.Centre.Z).Length() + part.Radius);
        }
        AddApart(o, rotation, offset, brightness, pick, pickable);
        if (reach > 0 && !_collectingBody)
        {
            _drawn.Add(o.Id);           // its shadow, if the scene gives it one, is drawn (AddShadows)
        }
    }

    // A drawn part: which mesh and part, where (three rows of the placing), how lit, what it picks as, and its sphere in the world.
    // new: no original counterpart
    private readonly record struct DrawItem(GpuMesh Mesh, GpuPart Part, Vector4 Row0, Vector4 Row1, Vector4 Row2, float Brightness, float Alpha, int Pick, Vector3 Centre, float Radius,
        bool Unlit, bool Pickable)
    {
        // world.hlsl's Mode.z: 0 lit, 1 unlit, 2 a shadow
        public float Shading { get; init; } = Unlit ? 1 : 0;

        // an object's part (a model, a crown, a sprite: the arena's poses), drawn whole or not at all by its place's distance from the eye; the terrain's and the
        // buildings' are cut at that distance pixel by pixel
        public bool Whole { get; init; }

        // The controlled body and gear stay intact even when the eye drops below the head on a step.
        public bool Controlled { get; init; }
        public Foliage Leaves { get; init; }
        public int ClipMode => Leaves != Foliage.None ? (int)Leaves : Controlled ? 2 : Whole ? 1 : 0;

        // where the part's object stands: the placing's move
        public Vector3 Place => new(Row0.W, Row1.W, Row2.W);
    }

    // What a pass sees: its view, the device-space window (the whole view, or one pixel), how far.
    // new: no original counterpart
    private readonly record struct Cull(ViewPoint View, float Aspect, float Farthest, float Left, float Right, float Bottom, float Top)
    {
        public bool Sees(Vector3 centre, float radius) => View.Sees(centre, radius, Aspect, Farthest, Left, Right, Bottom, Top);

        // a draw seen by the pass; one drawn whole only while its object stands within the far distance of the eye, which way the view looks changes nothing
        //
        public bool Keeps(in DrawItem item) => Sees(item.Centre, item.Radius) && (!item.Whole || Vector3.Distance(item.Place, View.Eye) <= Farthest);
    }
}
