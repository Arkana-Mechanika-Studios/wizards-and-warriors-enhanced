using System.Numerics;
using SDL;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;

namespace WW.Host.Sdl.Gpu;

// new: the GPU renderer's drawing of a screen's 3D pictures (a building's keeper, a member's model) into their boxes
internal sealed unsafe partial class GpuRenderer
{
    // ---- a screen's 3D pictures (a building's keeper, a member's model) in their boxes

    private readonly Dictionary<string, (ScreenModel Model, List<DrawItem> Opaque, List<DrawItem> Masked)> _screenItems = [];
    private readonly Dictionary<string, (nint Colour, nint Depth, (int Width, int Height) Size)> _screenTargets = [];

    // each asked picture's model at its frame, placed and lit as its values say, without the groups it hides, and the items hung on it at their places of
    // its frame (a helmet with its fit), into the picture's own lists
    private void CollectScreenModels()
    {
        _screenItems.Clear();
        foreach (var (name, model) in Canvas.AskedModels)
        {
            List<DrawItem> opaque = [], masked = [];
            var r = model.Orientation;
            var o = new Vector3(model.Position.X, model.Position.Y, model.Position.Z);
            ScreenParts(_poses.Pose(model.Model, model.Frame, 0, model.HiddenGroups), r, o, model.Brightness, opaque, masked);
            foreach (var hung in model.Hung)
            {
                if (_assets.AttachPoint(model.Model, hung.Place, model.Frame) is not { } place)
                {
                    continue;
                }
                var (offset, turn) = hung.Fit.Within(place);
                ScreenParts(_poses.Pose(hung.Model, 0), Multiply(turn, r), Transform(new Vector3(offset.X, offset.Y, offset.Z), r) + o, model.Brightness, opaque, masked);
            }
            _screenItems[name] = (model, opaque, masked);
        }
    }

    // a screen model's parts, turned and placed, into its lists
    private void ScreenParts(GpuPart[] parts, SceneMatrix r, Vector3 o, float brightness, List<DrawItem> opaque, List<DrawItem> masked)
    {
        foreach (var part in parts)
        {
            var size = MathF.Max(new Vector3(r.M11, r.M12, r.M13).Length(), MathF.Max(new Vector3(r.M21, r.M22, r.M23).Length(), new Vector3(r.M31, r.M32, r.M33).Length()));
            var item = new DrawItem(_arena.Mesh, part, new Vector4(r.M11, r.M21, r.M31, o.X), new Vector4(r.M12, r.M22, r.M32, o.Y), new Vector4(r.M13, r.M23, r.M33, o.Z),
                brightness, 1f, ScenePick.None, Transform(part.Centre, r) + o, part.Radius * size, false, false);
            ((part.Style & (MeshStyle.Masked | MeshStyle.Translucent)) != 0 ? masked : opaque).Add(item);
        }
    }

    // a model from its camera into its picture, over a clear background (the canvas lays it on the screen's backdrop), cut at its bottom fraction
    // new: our renderer's drawing of DrawSKAnim_ (anim.c) and PCMShowModel_ (pcmodel.c): their camera and model as data
    private (int Draws, long Triangles) DrawScreenModel(SDL_GPUCommandBuffer* commands, string name, ScreenModel model, List<DrawItem> opaque, List<DrawItem> masked)
    {
        var target = Canvas.Target(name);
        if (target == null || opaque.Count + masked.Count == 0)
        {
            return target == null ? (0, 0) : Cleared(commands, target);
        }
        var (width, height) = Canvas.SizeOf(name);
        var (colourHandle, depthHandle) = ScreenTargets(name, width, height);
        var colour = (SDL_GPUTexture*)colourHandle;
        var depth = (SDL_GPUTexture*)depthHandle;
        var aspect = width / (float)height;
        // the spread is the larger side's half tangent; our view's zoom gives the width's below 4:3 and the height's above (ViewPoint.HalfTangents)
        var zoom = aspect >= 4f / 3f ? 1.5f * aspect / model.Spread : aspect >= 1f ? 2f / model.Spread : 2f / (model.Spread * aspect);
        var view = new ViewPoint(new Vector3(model.Eye.X, model.Eye.Y, model.Eye.Z), model.View, zoom);
        var multisampled = _gpu.Samples != SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1;
        var colourTarget = new SDL_GPUColorTargetInfo
        {
            texture = multisampled ? colour : target,
            clear_color = new SDL_FColor { r = 0, g = 0, b = 0, a = 0 },
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
            store_op = multisampled ? SDL_GPUStoreOp.SDL_GPU_STOREOP_RESOLVE : SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
            resolve_texture = multisampled ? target : null,
        };
        var depthTarget = DepthTarget(depth);
        var pass = SDL3.SDL_BeginGPURenderPass(commands, &colourTarget, 1, &depthTarget);
        if (model.ClipBottom < 1f)
        {
            var cut = new SDL_Rect { x = 0, y = 0, w = width, h = (int)MathF.Round(height * model.ClipBottom) };
            SDL3.SDL_SetGPUScissor(pass, &cut);
        }
        // a screen's model is lit by its own level only: no fog, full day, no fade (the scene's air is the world's)
        var look = _atmosphere.For(default, Clock) with { FogStart = 1e30f, FogEnd = 2e30f, DayLight = 1f, PaletteFade = 0f };
        PushFrame(commands, default, look, view, aspect, world: false);
        PushPass(commands, view, view.ViewProjection(aspect), 0);
        var all = new Cull(view, aspect, float.MaxValue, -1, 1, -1, 1);
        var counts = Add(Submit(commands, pass, opaque, _gpu.Opaque, all, pick: false), Submit(commands, pass, masked, _gpu.Masked, all, pick: false));
        SDL3.SDL_EndGPURenderPass(pass);
        return counts;
    }

    // new: a picture the canvas asked for but nothing is drawn into this frame (the body or the small view without a scene, a model without parts) is
    // cleared: its texture would otherwise show the picture an earlier screen drew under the same name (marks 1, mark 1: the hub's snapshot under creation)
    private (int Draws, long Triangles) Cleared(SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target)
    {
        var colourTarget = new SDL_GPUColorTargetInfo
        {
            texture = target,
            clear_color = new SDL_FColor { r = 0, g = 0, b = 0, a = 0 },
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        SDL3.SDL_EndGPURenderPass(SDL3.SDL_BeginGPURenderPass(commands, &colourTarget, 1, null));
        return (1, 0);
    }

    // a picture's multisampled colour (none without multisampling) and depth targets, made again when its size changes
    private (nint Colour, nint Depth) ScreenTargets(string name, int width, int height)
    {
        if (_screenTargets.TryGetValue(name, out var t) && t.Size == (width, height))
        {
            return (t.Colour, t.Depth);
        }
        ReleaseScreenTarget(name);
        SDL_GPUTexture* colour = null;
        if (_gpu.Samples != SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1)
        {
            colour = _gpu.Texture(_gpu.ColorFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET, (uint)width, (uint)height, 1, _gpu.Samples);
        }
        var depth = _gpu.Texture(GpuDevice.DepthFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET, (uint)width, (uint)height, 1, _gpu.Samples);
        _screenTargets[name] = ((nint)colour, (nint)depth, (width, height));
        return ((nint)colour, (nint)depth);
    }

    private void ReleaseScreenTarget(string name)
    {
        if (!_screenTargets.Remove(name, out var t))
        {
            return;
        }
        if (t.Colour != 0)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, (SDL_GPUTexture*)t.Colour);
        }
        SDL3.SDL_ReleaseGPUTexture(_gpu.Device, (SDL_GPUTexture*)t.Depth);
    }

    // a model's name by its id, empty for an id the drawing's models do not name (AttachPoint then finds none)
    private string NameOf(int id) => (uint)id < (uint)_modelNames.Count ? _modelNames[id] : "";
}
