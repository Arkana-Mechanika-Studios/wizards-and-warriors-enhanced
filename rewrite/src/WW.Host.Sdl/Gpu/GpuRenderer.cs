using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;

namespace WW.Host.Sdl.Gpu;

/// <summary>
/// Our own renderer of the walk on the GPU. A frame is one command buffer:
/// <list type="number">
/// <item>the copies the frame needs (a level's meshes once, new poses and textures, the canvas's quads);</item>
/// <item>the world, multisampled, resolved into the picture: the sky, the terrain, the buildings with their lightmaps, the models and their sprites, then the water and
/// what is translucent, far to near; fogged, lit by the day and the dynamic lights;</item>
/// <item>the canvas (overlay or screen) over it;</item>
/// <item>the pick: the same surfaces seen from the scene's own camera through the one pixel under the cursor into a 1 x 1 target of codes, read back when the frame
/// ends; so what a click hits is what it hits in the party's view. A tactical view (overhead, behind and above) may pick through itself instead
/// (<see cref="PickSource.Tactical"/>, a registered difference).</item>
/// </list>
/// The renderer waits for each frame's end (the pick is needed by the next frame's input), so nothing a frame writes is still being read.
/// </summary>
// new: no original counterpart; replaces the draw half of D6ProcessSpoke_ (Terrain_Draw_, the BSP drawing, Model_Draw_) with our own drawing, not a port of it
internal sealed unsafe partial class GpuRenderer : IDisposable
{
    private const int ShadeRows = 32;
    private const int ArenaVertices = 2 * 1024 * 1024;
    private const int ArenaIndices = 6 * 1024 * 1024;

    private readonly GpuDevice _gpu;
    private readonly GpuUploads _uploads;
    private readonly GpuTextures _textures;
    private readonly GpuArena _arena;
    private readonly PoseCache _poses;
    private readonly SceneAssets _assets;
    private readonly IReadOnlyList<string> _modelNames;
    private readonly IReadOnlyList<string> _bspNames;
    private readonly Atmosphere _atmosphere;
    private readonly LightSources _lights;
    private readonly SkyPass _skyPass;
    private readonly SDL_GPUTexture* _pickColour;
    private readonly SDL_GPUTexture* _pickDepth;
    private readonly SDL_GPUTransferBuffer* _pickRead;
    private readonly TextureImage? _shadowPicture;
    private readonly List<DrawItem> _opaque = [];
    private readonly List<DrawItem> _masked = [];
    private readonly List<DrawItem> _translucent = [];
    private readonly Dictionary<SceneObjectId, (SceneMatrix Rotation, Vector3 Offset, int ModelId, int Frame)> _placed = [];
    private LevelGeometry? _level;
    private SDL_GPUTexture* _colour;
    private SDL_GPUTexture* _depth;
    private SDL_GPUTexture* _picture;
    private SDL_GPUTransferBuffer* _pictureRead;
    private (int Width, int Height) _targetSize;
    private (int Width, int Height) _pictureSize;

    /// <summary>A renderer of the walk's scenes on <paramref name="gpu"/>, its meshes from <paramref name="assets"/>.</summary>
    public GpuRenderer(GpuDevice gpu, SceneAssets assets, IReadOnlyList<string> modelNames, IReadOnlyList<string> bspNames)
    {
        _gpu = gpu;
        _assets = assets;
        _modelNames = modelNames;
        _bspNames = bspNames;
        _uploads = new GpuUploads(gpu);
        _textures = new GpuTextures(gpu, _uploads);
        _arena = new GpuArena(gpu, ArenaVertices, ArenaIndices);
        _poses = new PoseCache(_uploads, _textures, assets, _arena);
        Canvas = new GpuCanvas(gpu, _textures);
        var band = assets.SkyBand();
        _atmosphere = new Atmosphere(band);
        _lights = new LightSources(modelNames);
        _skyPass = new SkyPass(gpu, _textures, assets, band);
        _pickColour = gpu.Texture(GpuDevice.PickFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET, 1, 1);
        _pickDepth = gpu.Texture(GpuDevice.DepthFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET, 1, 1);
        var read = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD, size = 4 };
        _pickRead = SDL3.SDL_CreateGPUTransferBuffer(gpu.Device, &read);
        _shadowPicture = assets.ShadowPicture();
    }

    /// <summary>The picture's gamma: the original lifts its palettes at load (Pal16_SetRGBGamma_, a setting); 1 draws the files' colours as they are.</summary>
    public float Gamma { get; set; } = 1f;

    /// <summary>A time of day (hhmm) the air is drawn at instead of the game's clock (pictures only: <c>--clock</c>); null follows the game.</summary>
    public int? Clock { get; set; }

    /// <summary>The canvas drawn over the next frame: <see cref="GpuCanvas.Begin"/> it at the picture's size and paint before drawing.</summary>
    public GpuCanvas Canvas { get; }

    /// <summary>What the last frame drew: draw calls, triangles, bytes copied to the GPU.</summary>
    public (int Draws, long Triangles, int UploadBytes) LastCounts { get; private set; }

    /// <summary>Poses made, arena resets, texture bytes so far (for the report's memory figures).</summary>
    public (int Poses, int Resets, long TextureBytes, float ArenaFill) Totals => (_poses.Counts.Made, _poses.Counts.Resets, _textures.Bytes, _arena.Fill);

    /// <summary>The window's picture in pixels (the swapchain's size).</summary>
    public (int Width, int Height) WindowPixels()
    {
        int w, h;
        SDL3.SDL_GetWindowSizeInPixels(_gpu.Window, &w, &h);
        return (w, h);
    }

    /// <summary>
    /// Draws a frame to the window: the world from <paramref name="display"/> when <paramref name="world"/> (else the canvas alone, a screen), then the canvas.
    /// Returns the pick under <paramref name="cursor"/> (window pixels) as the scene's own camera sees it, or as <paramref name="pickThrough"/> does when given (the
    /// tactical pick), or <see cref="ScenePick.None"/>.
    /// </summary>
    // orig: D6UpdateWorldView_, D6StatusUpdateWorldView_ (d6spoke.c); our renderer's own swapchain presentation
    // orig: UpdateRefList_ (shopball.c); our renderer's own swapchain presentation
    public int DrawToWindow(in SceneFrame scene, bool world, in ViewPoint display, (int X, int Y)? cursor, ViewPoint? pickThrough = null)
    {
        var commands = SDL3.SDL_AcquireGPUCommandBuffer(_gpu.Device);
        Prepare(scene, world, display, commands);
        var target = _gpu.AcquireSwapchain(commands, out var width, out var height);
        if (target == null)
        {
            SDL3.SDL_SubmitGPUCommandBuffer(commands);
            return ScenePick.None;
        }
        var pick = Passes(scene, world, display, commands, target, (int)width, (int)height, cursor, pickThrough);
        Finish(commands, pick, picture: null);
        return pick ? ReadPick() : ScenePick.None;
    }

    /// <summary>Draws a frame into a picture of the given size (no window) and returns its RGBA rows, top row first; without <paramref name="download"/> the picture stays on the GPU (the bench) and nothing is returned.</summary>
    public byte[] DrawToPicture(in SceneFrame scene, bool world, in ViewPoint display, int width, int height, bool download = true)
    {
        if (_pictureSize != (width, height))
        {
            ReleasePicture();
            _picture = _gpu.Texture(_gpu.ColorFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER, (uint)width, (uint)height);
            var read = new SDL_GPUTransferBufferCreateInfo { usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_DOWNLOAD, size = (uint)(width * height * 4) };
            _pictureRead = SDL3.SDL_CreateGPUTransferBuffer(_gpu.Device, &read);
            _pictureSize = (width, height);
        }
        var commands = SDL3.SDL_AcquireGPUCommandBuffer(_gpu.Device);
        Prepare(scene, world, display, commands);
        Passes(scene, world, display, commands, _picture, width, height, cursor: null, pickThrough: null);
        var rgba = download ? new byte[width * height * 4] : [];
        Finish(commands, pick: false, picture: download ? rgba : null);
        return rgba;
    }

    /// <summary>
    /// Only the pick of a frame: what the scene's own camera (or <paramref name="through"/>, a tactical view) has at a pixel of a picture of the given size (no picture is
    /// drawn). For checking the GPU's pick against the software renderer's (<c>--pick-compare</c>) and the tactical pick's tests.
    /// </summary>
    public int Pick(in SceneFrame scene, int width, int height, (int X, int Y) cursor, ViewPoint? through = null)
    {
        var commands = SDL3.SDL_AcquireGPUCommandBuffer(_gpu.Device);
        Canvas.Begin(width, height);
        var view = through ?? ViewPoint.Of(scene.Camera);
        Prepare(scene, world: true, view, commands);
        DrawPick(scene, commands, width, height, cursor, view);
        Finish(commands, pick: true, picture: null);
        return ReadPick();
    }

    // the copies: the level on its first frame, the frame's draw lists (which make new poses and textures), the canvas
    private void Prepare(in SceneFrame scene, bool world, in ViewPoint display, SDL_GPUCommandBuffer* commands)
    {
        _textures.ReleaseGone();
        PrepareFloor(display.Subject?.Strategy?.Room);
        if (world || (Canvas.WantsScene && scene.ObjectCount > 0))
        {
            _textures.UpdateWater(_assets, scene.TimeMs);
            if (_level is null || _level.Spoke != scene.Spoke)
            {
                _level = new LevelGeometry(_gpu, _uploads, _textures, _assets, _bspNames, scene);
            }
            var resets = _poses.Counts.Resets;
            // Only the debug views reveal the entire party.
            var showParty = world && display.Subject is null && display.Eye != ViewPoint.Of(scene.Camera).Eye;
            _crownView = display;
            Collect(scene, showParty, display.Subject);
            CollectBody(scene);
            CollectScreenModels();
            if (_poses.Counts.Resets != resets)
            {
                Collect(scene, showParty, display.Subject);        // the arena was emptied while collecting: the poses collected before it are made again
                CollectBody(scene);
                CollectScreenModels();
            }
        }
        else
        {
            var resets = _poses.Counts.Resets;
            CollectScreenModels();
            if (_poses.Counts.Resets != resets)
            {
                CollectScreenModels();
            }
        }
        Canvas.Upload(_uploads);
        _uploads.Flush(commands);
    }

    // the world pass, the canvas pass and the pick pass; returns whether a pick was drawn
    // orig: D6ReadyCanvas_ (d6spoke.c); our renderer's own colour and depth clears
    private bool Passes(in SceneFrame scene, bool world, in ViewPoint display, SDL_GPUCommandBuffer* commands, SDL_GPUTexture* target, int width, int height, (int X, int Y)? cursor,
        ViewPoint? pickThrough)
    {
        var draws = 0;
        long triangles = 0;
        if (world)
        {
            EnsureTargets(width, height);
            var look = WorldLook(scene, display);
            var aspect = width / (float)height;
            var multisampled = _gpu.Samples != SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1;
            var colourTarget = new SDL_GPUColorTargetInfo
            {
                texture = multisampled ? _colour : target,
                clear_color = new SDL_FColor { r = look.Clear.X, g = look.Clear.Y, b = look.Clear.Z, a = 1 },
                load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
                store_op = multisampled ? SDL_GPUStoreOp.SDL_GPU_STOREOP_RESOLVE : SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
                resolve_texture = multisampled ? target : null,
            };
            var depthTarget = DepthTarget(_depth);
            var pass = SDL3.SDL_BeginGPURenderPass(commands, &colourTarget, 1, &depthTarget);
            if (look.ShowSky)
            {
                DrawSky(commands, pass, display, aspect, look, scene);
            }
            PushFrame(commands, scene, look, display, aspect);        // after the sky: its constants take the same fragment slot
            PushPass(commands, display, display.ViewProjection(aspect), scene.Atmosphere.WavePhase);
            var all = new Cull(display, aspect, Reach(look, display, aspect), -1, 1, -1, 1);
            (draws, triangles) = SubmitSolids(commands, pass, all);
            (draws, triangles) = Add((draws, triangles), DrawWater(commands, pass, scene));
            var eye = display.Eye;
            _translucent.Sort((a, b) => Vector3.DistanceSquared(b.Centre, eye).CompareTo(Vector3.DistanceSquared(a.Centre, eye)));
            (draws, triangles) = Add((draws, triangles), SubmitBlended(commands, pass, all));
            SDL3.SDL_EndGPURenderPass(pass);
        }
        foreach (var (name, items) in _screenItems)
        {
            (draws, triangles) = Add((draws, triangles), DrawScreenModel(commands, name, items.Model, items.Opaque, items.Masked));
        }
        if (Canvas.BodyTarget != null && !_screenItems.ContainsKey(GpuCanvas.BodyPicture))
        {
            (draws, triangles) = Add((draws, triangles), world || scene.ObjectCount > 0 ? DrawBody(commands, scene) : Cleared(commands, Canvas.BodyTarget));
        }
        if (Canvas.ViewTarget != null)
        {
            (draws, triangles) = Add((draws, triangles), scene.ObjectCount > 0 ? DrawView(commands, scene) : Cleared(commands, Canvas.ViewTarget));
        }
        if (!Canvas.IsEmpty || !world)
        {
            var canvasTarget = new SDL_GPUColorTargetInfo
            {
                texture = target,
                load_op = world ? SDL_GPULoadOp.SDL_GPU_LOADOP_LOAD : SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
                clear_color = new SDL_FColor { a = 1 },
                store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
            };
            var pass = SDL3.SDL_BeginGPURenderPass(commands, &canvasTarget, 1, null);
            Canvas.Draw(commands, pass);
            SDL3.SDL_EndGPURenderPass(pass);
            draws++;
        }
        var picked = world && cursor is { } c && c.X >= 0 && c.Y >= 0 && c.X < width && c.Y < height;
        if (picked)
        {
            DrawPick(scene, commands, width, height, cursor!.Value, pickThrough ?? ViewPoint.Of(scene.Camera));
        }
        LastCounts = (draws, triangles, _uploads.LastBytes);
        return picked;
    }

    private static (int, long) Add((int Draws, long Triangles) a, (int Draws, long Triangles) b) => (a.Draws + b.Draws, a.Triangles + b.Triangles);

    // The nearest pickable surface under the cursor. The 1 x 1 target stores its code plus one (0 means nothing).
    private void DrawPick(in SceneFrame scene, SDL_GPUCommandBuffer* commands, int width, int height, (int X, int Y) cursor, in ViewPoint view)
    {
        var aspect = width / (float)height;
        var colourTarget = new SDL_GPUColorTargetInfo
        {
            texture = _pickColour,
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
            store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
        };
        var depthTarget = DepthTarget(_pickDepth);
        var pass = SDL3.SDL_BeginGPURenderPass(commands, &colourTarget, 1, &depthTarget);
        PushPickRoom(commands, view);
        PushPass(commands, view, view.ViewProjection(aspect) * ViewPoint.PixelCrop(cursor.X, cursor.Y, width, height), scene.Atmosphere.WavePhase);
        var (left, right, bottom, top) = ViewPoint.PixelWindow(cursor.X, cursor.Y, width, height);
        var through = new Cull(view, aspect, float.MaxValue, left, right, bottom, top);
        Submit(commands, pass, _opaque, _gpu.Pick, through, pick: true);
        Submit(commands, pass, _masked, _gpu.Pick, through, pick: true);
        SDL3.SDL_EndGPURenderPass(pass);
        var copy = SDL3.SDL_BeginGPUCopyPass(commands);
        var source = new SDL_GPUTextureRegion { texture = _pickColour, w = 1, h = 1, d = 1 };
        var destination = new SDL_GPUTextureTransferInfo { transfer_buffer = _pickRead };
        SDL3.SDL_DownloadFromGPUTexture(copy, &source, &destination);
        SDL3.SDL_EndGPUCopyPass(copy);
    }

    // submits, waits for the GPU to finish the frame, and copies a drawn picture out
    private void Finish(SDL_GPUCommandBuffer* commands, bool pick, byte[]? picture)
    {
        if (picture is not null)
        {
            var copy = SDL3.SDL_BeginGPUCopyPass(commands);
            var source = new SDL_GPUTextureRegion { texture = _picture, w = (uint)_pictureSize.Width, h = (uint)_pictureSize.Height, d = 1 };
            var destination = new SDL_GPUTextureTransferInfo { transfer_buffer = _pictureRead };
            SDL3.SDL_DownloadFromGPUTexture(copy, &source, &destination);
            SDL3.SDL_EndGPUCopyPass(copy);
        }
        _gpu.SubmitAndWait(commands);
        if (picture is not null)
        {
            var mapped = (byte*)SDL3.SDL_MapGPUTransferBuffer(_gpu.Device, _pictureRead, false);
            new ReadOnlySpan<byte>(mapped, picture.Length).CopyTo(picture);
            SDL3.SDL_UnmapGPUTransferBuffer(_gpu.Device, _pictureRead);
            if (_gpu.ColorFormat == SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_B8G8R8A8_UNORM)
            {
                for (var i = 0; i < picture.Length; i += 4)
                {
                    (picture[i], picture[i + 2]) = (picture[i + 2], picture[i]);
                }
            }
        }
    }

    private int ReadPick()
    {
        var mapped = (uint*)SDL3.SDL_MapGPUTransferBuffer(_gpu.Device, _pickRead, false);
        var code = *mapped;
        SDL3.SDL_UnmapGPUTransferBuffer(_gpu.Device, _pickRead);
        return (int)code - 1;
    }

    private void Collect(in SceneFrame scene, bool showParty, FollowSubject? subject)
    {
        _opaque.Clear();
        _masked.Clear();
        _translucent.Clear();
        _placed.Clear();
        _drawn.Clear();
        var identity = new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1);
        if (_level?.Terrain is { } terrain)
        {
            foreach (var part in terrain.Parts)
            {
                // Outdoor ground crosses some stairwells. Keep the building floors in this same mesh.
                if (part.Group == LevelGeometry.OutdoorTiles && subject?.Strategy?.Room?.HasBuildingFloor == true) continue;
                Add(terrain, part, identity, Vector3.Zero, 1f, 1f, ScenePick.None, unlit: false, pickable: true);
            }
        }
        foreach (var placement in scene.PlacementSpan)
        {
            if (_level?.Building(placement.BspId) is not { } building)
            {
                continue;
            }
            var origin = new Vector3(placement.Origin.X, placement.Origin.Y, placement.Origin.Z);
            foreach (var part in building.Parts)
            {
                if (scene.InteriorBspId < 0 && (part.Style & MeshStyle.InteriorOnly) != 0)
                {
                    continue;
                }
                var (rotation, offset) = (identity, origin);
                foreach (var m in scene.ModelSpan)
                {
                    if (m.BspId == placement.BspId && m.Model == part.Group)
                    {
                        (rotation, offset) = (m.Rotation, origin + new Vector3(m.Offset.X, m.Offset.Y, m.Offset.Z));
                    }
                }
                Add(building, part, rotation, offset, 1f, 1f, ScenePick.BspModel(placement.BspId, part.Group), unlit: false, pickable: true);
            }
        }
        BeginObjects();
        foreach (ref readonly var o in scene.ObjectSpan)
        {
            var party = o.Kind == SceneObjectKind.Creature && o.Id.Value >= 0 && o.Id.Value < scene.PartyCount;
            var show = showParty && (party || (!o.Parent.IsNone && o.Parent.Value < scene.PartyCount));
            AddWorldObject(o, scene, show, subject);
        }
        AddShadows(scene, subject.HasValue);
        AddFarObjectsAndSprites(scene, subject?.Strategy);
    }

    // ---- the steered member's body in the left column's box

    /// <summary>The creature slot of the member whose body the canvas's body picture shows (the steered member), -1 for none.</summary>
    public int BodyObject { get; set; } = -1;

    private readonly List<DrawItem> _bodyOpaque = [], _bodyMasked = [];
    private bool _collectingBody;
    private Vector3 _bodyAt, _bodyFacing;
    private SDL_GPUTexture* _bodyColour, _bodyDepth;
    private (int Width, int Height) _bodySize;

    // the member's model and what hangs on it (its weapons), whatever the view (the first-person view hides the party), into the body's own lists
    // new: our renderer's small view of the member's live model; the original draws the model there (PCBox_ returns without drawing when gPCModel is in use)
    private void CollectBody(in SceneFrame scene)
    {
        _bodyOpaque.Clear();
        _bodyMasked.Clear();
        if (BodyObject < 0)
        {
            return;
        }
        var body = new HashSet<SceneObjectId>();
        _collectingBody = true;
        foreach (ref readonly var o in scene.ObjectSpan)
        {
            var own = o.Kind == SceneObjectKind.Creature && o.Parent.IsNone && o.Id.Value == BodyObject;
            if (!own && (o.Parent.IsNone || !body.Contains(o.Parent)))
            {
                continue;
            }
            body.Add(o.Id);
            if (own)
            {
                _bodyAt = new Vector3(o.Position.X, o.Position.Y, o.Position.Z);
                _bodyFacing = Transform(new Vector3(0, 0, 1), o.Orientation);
            }
            AddObject(o, pickId: null, show: true);
        }
        _collectingBody = false;
    }

    // the body from in front of it, framed to the picture's height, over a clear background (the canvas lays it on the column's picture)
    private (int Draws, long Triangles) DrawBody(SDL_GPUCommandBuffer* commands, in SceneFrame scene)
    {
        if (_bodyOpaque.Count + _bodyMasked.Count == 0)
        {
            return (0, 0);
        }
        var (width, height) = Canvas.BodySize;
        EnsureBodyTargets(width, height);
        var (low, high) = (float.MaxValue, float.MinValue);
        foreach (var item in _bodyOpaque.Concat(_bodyMasked))
        {
            (low, high) = (MathF.Min(low, item.Centre.Y - item.Radius), MathF.Max(high, item.Centre.Y + item.Radius));
        }
        low = MathF.Max(low, _bodyAt.Y);
        var centre = new Vector3(_bodyAt.X, (low + high) / 2, _bodyAt.Z);
        var facing = new Vector3(_bodyFacing.X, 0, _bodyFacing.Z);
        facing = facing.LengthSquared() > 0 ? Vector3.Normalize(facing) : Vector3.UnitZ;
        const float Zoom = 2f, Margin = 1.08f;
        var aspect = width / (float)height;
        var turned = new ViewPoint(Vector3.Zero, DebugCamera.Axes(MathF.Atan2(-facing.X, -facing.Z), 0), Zoom);
        var (_, up) = turned.HalfTangents(aspect);
        var distance = Math.Max(ViewPoint.Near * 2, (high - low) / 2 * Margin / up);
        var view = turned with { Eye = centre + (facing * distance) };
        var multisampled = _gpu.Samples != SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1;
        var colourTarget = new SDL_GPUColorTargetInfo
        {
            texture = multisampled ? _bodyColour : Canvas.BodyTarget,
            clear_color = new SDL_FColor { r = 0, g = 0, b = 0, a = 0 },
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
            store_op = multisampled ? SDL_GPUStoreOp.SDL_GPU_STOREOP_RESOLVE : SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
            resolve_texture = multisampled ? Canvas.BodyTarget : null,
        };
        var depthTarget = DepthTarget(_bodyDepth);
        var pass = SDL3.SDL_BeginGPURenderPass(commands, &colourTarget, 1, &depthTarget);
        var look = _atmosphere.For(scene, Clock);
        PushFrame(commands, scene, look, view, aspect);
        PushPass(commands, view, view.ViewProjection(aspect), scene.Atmosphere.WavePhase);
        var all = new Cull(view, aspect, float.MaxValue, -1, 1, -1, 1);
        var counts = Add(Submit(commands, pass, _bodyOpaque, _gpu.Opaque, all, pick: false), Submit(commands, pass, _bodyMasked, _gpu.Masked, all, pick: false));
        SDL3.SDL_EndGPURenderPass(pass);
        return counts;
    }

    // the world from the scene's camera into the canvas's view picture (the sheet's small view of the world: the original's ShowWorldView_ window)
    // new: our renderer's small view; the original copies its view into the sheet (CreateTownThumb_, DrawTownThumb_, pcstatus.c) or draws it there
    private (int Draws, long Triangles) DrawView(SDL_GPUCommandBuffer* commands, in SceneFrame scene)
    {
        var (width, height) = Canvas.ViewSize;
        EnsureViewTargets(width, height);
        var display = ViewPoint.Of(scene.Camera);
        var look = _atmosphere.For(scene, Clock);
        var aspect = width / (float)height;
        var multisampled = _gpu.Samples != SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1;
        var colourTarget = new SDL_GPUColorTargetInfo
        {
            texture = multisampled ? _viewColour : Canvas.ViewTarget,
            clear_color = new SDL_FColor { r = look.Clear.X, g = look.Clear.Y, b = look.Clear.Z, a = 1 },
            load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
            store_op = multisampled ? SDL_GPUStoreOp.SDL_GPU_STOREOP_RESOLVE : SDL_GPUStoreOp.SDL_GPU_STOREOP_STORE,
            resolve_texture = multisampled ? Canvas.ViewTarget : null,
        };
        var depthTarget = DepthTarget(_viewDepth);
        var pass = SDL3.SDL_BeginGPURenderPass(commands, &colourTarget, 1, &depthTarget);
        if (look.ShowSky)
        {
            DrawSky(commands, pass, display, aspect, look, scene);
        }
        PushFrame(commands, scene, look, display, aspect);
        PushPass(commands, display, display.ViewProjection(aspect), scene.Atmosphere.WavePhase);
        var all = new Cull(display, aspect, Reach(look, display, aspect), -1, 1, -1, 1);
        var counts = SubmitSolids(commands, pass, all);
        counts = Add(counts, DrawWater(commands, pass, scene));
        counts = Add(counts, SubmitBlended(commands, pass, all));
        SDL3.SDL_EndGPURenderPass(pass);
        return counts;
    }

    private SDL_GPUTexture* _viewColour, _viewDepth;
    private (int Width, int Height) _viewSize;

    private void EnsureViewTargets(int width, int height)
    {
        if (_viewSize == (width, height))
        {
            return;
        }
        ReleaseViewTargets();
        if (_gpu.Samples != SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1)
        {
            _viewColour = _gpu.Texture(_gpu.ColorFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET, (uint)width, (uint)height, 1, _gpu.Samples);
        }
        _viewDepth = _gpu.Texture(GpuDevice.DepthFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET, (uint)width, (uint)height, 1, _gpu.Samples);
        _viewSize = (width, height);
    }

    private void ReleaseViewTargets()
    {
        if (_viewColour != null)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, _viewColour);
            _viewColour = null;
        }
        if (_viewDepth != null)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, _viewDepth);
            _viewDepth = null;
        }
        _viewSize = (0, 0);
    }

    private void EnsureBodyTargets(int width, int height)
    {
        if (_bodySize == (width, height))
        {
            return;
        }
        ReleaseBodyTargets();
        ReleaseViewTargets();
        if (_gpu.Samples != SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1)
        {
            _bodyColour = _gpu.Texture(_gpu.ColorFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET, (uint)width, (uint)height, 1, _gpu.Samples);
        }
        _bodyDepth = _gpu.Texture(GpuDevice.DepthFormat, SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET, (uint)width, (uint)height, 1, _gpu.Samples);
        _bodySize = (width, height);
    }

    private void ReleaseBodyTargets()
    {
        if (_bodyColour != null)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, _bodyColour);
            _bodyColour = null;
        }
        if (_bodyDepth != null)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, _bodyDepth);
            _bodyDepth = null;
        }
        _bodySize = (0, 0);
    }

    private (int Draws, long Triangles) Submit(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, List<DrawItem> items, SDL_GPUGraphicsPipeline* pipeline, in Cull cull, bool pick, Range? range = null)
    {
        SDL3.SDL_BindGPUGraphicsPipeline(pass, pipeline);
        BindFloor(pass);
        nint boundMesh = 0, boundTexture = 0, boundLightmap = 0;
        var draws = 0;
        long triangles = 0;
        var coverage = (pipeline == _gpu.Masked || pipeline == _gpu.RoomMasked) && _gpu.SampleNumber > 1 ? 1f : 0f;
        var samplers = stackalloc SDL_GPUTextureSamplerBinding[2];
        foreach (ref readonly var item in CollectionsMarshal.AsSpan(items)[range ?? Range.All])
        {
            if ((pick && !item.Pickable) || !cull.Keeps(item))
            {
                continue;
            }
            var part = item.Part;
            if (boundMesh != item.Mesh.Vertices)
            {
                var vertices = new SDL_GPUBufferBinding { buffer = (SDL_GPUBuffer*)item.Mesh.Vertices };
                var indices = new SDL_GPUBufferBinding { buffer = (SDL_GPUBuffer*)item.Mesh.Indices };
                SDL3.SDL_BindGPUVertexBuffers(pass, 0, &vertices, 1);
                SDL3.SDL_BindGPUIndexBuffer(pass, &indices, SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT);
                boundMesh = item.Mesh.Vertices;
            }
            if (boundTexture != part.Texture || boundLightmap != part.Lightmap)
            {
                samplers[0] = new SDL_GPUTextureSamplerBinding { texture = (SDL_GPUTexture*)part.Texture, sampler = _gpu.Repeat };
                samplers[1] = new SDL_GPUTextureSamplerBinding { texture = (SDL_GPUTexture*)part.Lightmap, sampler = _gpu.Clamp };
                SDL3.SDL_BindGPUFragmentSamplers(pass, 1, samplers, pick ? 1u : 2u);
                (boundTexture, boundLightmap) = (part.Texture, part.Lightmap);
            }
            var placement = new PlacementUniforms(item.Row0, item.Row1, item.Row2, new Vector4(item.Brightness, (int)part.Facing, item.ClipMode, 0));
            SDL3.SDL_PushGPUVertexUniformData(commands, 1, (nint)(&placement), (uint)sizeof(PlacementUniforms));
            var surface = new SurfaceUniforms(new Vector4((part.Style & MeshStyle.Masked) != 0 ? 1 : 0, item.Alpha, item.Shading, coverage), (uint)(item.Pick + 1));
            SDL3.SDL_PushGPUFragmentUniformData(commands, 1, (nint)(&surface), (uint)sizeof(SurfaceUniforms));
            SDL3.SDL_DrawGPUIndexedPrimitives(pass, part.IndexCount, 1, part.FirstIndex, part.VertexOffset, 0);
            draws++;
            triangles += part.IndexCount / 3;
        }
        return (draws, triangles);
    }

    private static void PushPass(SDL_GPUCommandBuffer* commands, in ViewPoint view, Matrix4x4 viewProjection, int wavePhase)
    {
        var uniforms = new PassUniforms(viewProjection, new Vector4(view.Eye, wavePhase), new Vector4(view.SpriteRight, 0), new Vector4(view.SpriteUp, 0));
        SDL3.SDL_PushGPUVertexUniformData(commands, 0, (nint)(&uniforms), (uint)sizeof(PassUniforms));
    }

    private static SDL_GPUDepthStencilTargetInfo DepthTarget(SDL_GPUTexture* texture) => new()
    {
        texture = texture,
        clear_depth = 0,                                     // reverse depth: 0 is infinitely far
        load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_CLEAR,
        store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE,
        stencil_load_op = SDL_GPULoadOp.SDL_GPU_LOADOP_DONT_CARE,
        stencil_store_op = SDL_GPUStoreOp.SDL_GPU_STOREOP_DONT_CARE,
    };

    private void ReleasePicture()
    {
        if (_picture != null)
        {
            SDL3.SDL_ReleaseGPUTexture(_gpu.Device, _picture);
            SDL3.SDL_ReleaseGPUTransferBuffer(_gpu.Device, _pictureRead);
            _picture = null;
            _pictureRead = null;
        }
        _pictureSize = (0, 0);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        ReleaseBodyTargets();
        foreach (var name in _screenTargets.Keys.ToList())
        {
            ReleaseScreenTarget(name);
        }
        SDL3.SDL_WaitForGPUIdle(_gpu.Device);
        ReleaseTargets();
        ReleasePicture();
        SDL3.SDL_ReleaseGPUTexture(_gpu.Device, _pickColour);
        SDL3.SDL_ReleaseGPUTexture(_gpu.Device, _pickDepth);
        SDL3.SDL_ReleaseGPUTransferBuffer(_gpu.Device, _pickRead);
        Canvas.Dispose();
        _arena.Dispose();
        _textures.Dispose();
    }
}
