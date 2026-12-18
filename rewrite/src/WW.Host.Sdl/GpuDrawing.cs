using WW.Host.Sdl.Gpu;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Sdl;

/// <summary>The walk drawn by our GPU renderer, to the window or into pictures.</summary>
// new: no original counterpart
internal sealed class GpuDrawing : IWalkDrawing
{
    private readonly GpuDevice _gpu;
    private readonly GpuRenderer _renderer;
    private readonly (int Width, int Height) _pictureSize;
    private readonly bool _toWindow;
    private readonly bool _ownsDevice;
    private (SceneFrame Scene, ViewPoint View)? _shownWorld;        // the last world frame drawn to the window; null after a screen or a movie

    /// <summary>
    /// Draws through <paramref name="gpu"/>: to its window if it has one, else into pictures of the given size; <paramref name="gamma"/> is the picture's gamma.
    /// <paramref name="ownsDevice"/>: disposing it disposes the device (the menus' host keeps one device for the main menu and each game in turn).
    /// </summary>
    public unsafe GpuDrawing(GpuDevice gpu, SceneAssets assets, IReadOnlyList<string> modelNames, IReadOnlyList<string> bspNames, int width, int height, float gamma = 1f,
        int? clock = null, bool ownsDevice = true)
    {
        _gpu = gpu;
        _ownsDevice = ownsDevice;
        _renderer = new GpuRenderer(gpu, assets, modelNames, bspNames) { Gamma = gamma, Clock = clock };
        _toWindow = gpu.Window != null;
        _pictureSize = (width, height);
        Name = $"GPU ({gpu.Driver}, {gpu.SampleNumber}x MSAA, presents {gpu.PresentMode})";
    }

    /// <inheritdoc />
    public string Name { get; }

    /// <inheritdoc />
    public bool DrawsDebugViews => true;

    /// <inheritdoc />
    public CameraSpace CameraSpace => _renderer.CameraSpace;

    private ViewPoint? _pickView;

    /// <inheritdoc />
    public void SetGamma(float gamma) => Gamma = gamma;

    /// <inheritdoc />
    public void DiscardPictures() => KeepPictures = false;

    /// <summary>The picture's gamma (the settings change it live).</summary>
    public float Gamma
    {
        get => _renderer.Gamma;
        set => _renderer.Gamma = value;
    }

    /// <summary>The view distance in tiles a recorded scene was played with (its fog and far plane; 12 unless told).</summary>
    public int RecordedViewDistance
    {
        get => _renderer.RecordedViewDistance;
        set => _renderer.RecordedViewDistance = value;
    }

    /// <summary>Whether a picture drawn without a window is copied back (false for the bench: the GPU's work only).</summary>
    public bool KeepPictures { get; set; } = true;

    /// <inheritdoc />
    public (int Width, int Height, byte[] Rgba) Picture { get; private set; } = (0, 0, []);

    /// <inheritdoc />
    public string Counts
    {
        get
        {
            var (draws, triangles, bytes) = _renderer.LastCounts;
            var (poses, resets, textureBytes, fill) = _renderer.Totals;
            return $"gpu: last frame {draws} draws, {triangles:N0} triangles, {bytes:N0} bytes copied; {poses} poses ({resets} arena resets, arena {fill:P0} full), {textureBytes / 1048576.0:F1} MB of textures";
        }
    }

    /// <inheritdoc />
    public bool WaitsForRefresh => _toWindow && _gpu.WaitsForRefresh;

    /// <inheritdoc />
    public (int Uploaded, double PresentMs, double GpuMs, long TextureBytes) Costs =>
        (_renderer.LastCounts.UploadBytes, _gpu.LastWaits.Present, _gpu.LastWaits.Gpu, _renderer.Totals.TextureBytes);

    /// <inheritdoc />
    public int World(in SceneFrame scene, WalkOverlay overlay, in ViewPoint view, string label, (int X, int Y)? cursor, bool pickInView = false)
    {
        var (width, height) = Size();
        var canvas = _renderer.Canvas;
        canvas.Begin(width, height);
        WalkDestination.Draw(canvas, view);
        _renderer.BodyObject = Skin is null ? -1 : overlay.Members.FirstOrDefault(m => m.Steered)?.Slot ?? -1;      // the left box's body
        if (Skin is { } skin)
        {
            skin.World(overlay, canvas, canvas.Scale, cursor is { } at ? (at.X / (float)canvas.Scale, at.Y / (float)canvas.Scale) : null);
        }
        else
        {
            OverlayPainter.Paint(overlay, canvas);
        }
        CameraCaption.Draw(canvas, view.Subject, label, Skin);
        Over?.Invoke(canvas);
        _pickView = pickInView ? view : null;
        if (_toWindow)
        {
            _shownWorld = (scene, view);
            return _renderer.DrawToWindow(scene, world: true, view, cursor, _pickView);
        }
        Picture = (width, height, _renderer.DrawToPicture(scene, world: true, view, width, height, KeepPictures));
        return ScenePick.None;
    }

    /// <inheritdoc />
    public int PickAt((int X, int Y) cursor)
    {
        var (width, height) = Size();
        return width > 0 && height > 0 ? _renderer.Pick(Scene, width, height, cursor, _pickView) : ScenePick.None;
    }

    /// <inheritdoc />
    /// <remarks>The canvas is begun empty at the picture's size; the next frame begins it again at its own.</remarks>
    // new: our renderer's view for the save's picture, where the original copies its canvas's world view (SegWrite_WriteWorldViewPicture_, segwrite.c)
    public byte[]? ViewPicture(in SceneFrame scene, int width, int height)
    {
        _renderer.Canvas.Begin(width, height);
        return _renderer.DrawToPicture(scene, world: true, ViewPoint.Of(scene.Camera), width, height);
    }

    /// <inheritdoc />
    public void Screen(in ScreenFrame screen, (int X, int Y)? cursor = null)
    {
        var (width, height) = Size();
        var canvas = _renderer.Canvas;
        canvas.Begin(width, height);
        _renderer.BodyObject = Skin is null ? -1 : Members.FirstOrDefault(m => m.Steered)?.Slot ?? -1;      // the left box's body under the screen
        var overTheWorld = false;
        if (Skin is { } skin)
        {
            skin.WorldUnder = Scene.ObjectCount > 0;               // a request over the world: the world's view under it (v19c)
            skin.Screen(screen, canvas, canvas.Scale, cursor is { } at ? (at.X / (float)canvas.Scale, at.Y / (float)canvas.Scale) : null, Members, Values);
            overTheWorld = skin.OverTheWorld;
        }
        else
        {
            ScreenPainter.Paint(screen, canvas);
        }
        Over?.Invoke(canvas);
        if (overTheWorld)
        {
            ShowOverTheWorld(width, height);
            return;
        }
        ShowCanvas(width, height);
    }

    // the canvas over the world's view of the scene (a request over the world), to the window or into the picture
    private void ShowOverTheWorld(int width, int height)
    {
        var view = ViewPoint.Of(Scene.Camera);
        if (_toWindow)
        {
            _shownWorld = (Scene, view);
            _renderer.DrawToWindow(Scene, world: true, view, cursor: null);
            return;
        }
        Picture = (width, height, _renderer.DrawToPicture(Scene, world: true, view, width, height, KeepPictures));
    }

    /// <inheritdoc />
    /// <remarks>
    /// Drawn to the window, the canvas of the last picture is still there: it is drawn again into a picture of the window's size, over the world's view of the
    /// last world frame when that was the last picture (the world with its interface, as the player saw it), else alone (a screen, a movie).
    /// </remarks>
    public (int Width, int Height, byte[] Rgba)? Presented()
    {
        if (!_toWindow)
        {
            return Picture.Width > 0 ? Picture : null;
        }
        var (width, height) = Size();
        if (width <= 0 || height <= 0)
        {
            return null;
        }
        return _shownWorld is { } shown ? (width, height, _renderer.DrawToPicture(shown.Scene, world: true, shown.View, width, height))
            : (width, height, _renderer.DrawToPicture(Scene, world: false, default, width, height));
    }

    /// <inheritdoc />
    public void Movie(TextureImage picture, MovieCaption? caption = null)
    {
        var (width, height) = Size();
        _renderer.Canvas.Begin(width, height);
        MoviePainter.Paint(_renderer.Canvas, _renderer.Canvas.Scale, picture, Skin?.Scaling ?? UiScaling.Sharp, caption);
        Over?.Invoke(_renderer.Canvas);
        ShowCanvas(width, height);
    }

    // the canvas alone (no world), to the window or into the picture
    private void ShowCanvas(int width, int height)
    {
        if (_toWindow)
        {
            _shownWorld = null;
            _renderer.DrawToWindow(Scene, world: false, default, cursor: null);
            return;
        }
        Picture = (width, height, _renderer.DrawToPicture(Scene, world: false, default, width, height));
    }

    /// <inheritdoc />
    public SkinPainter? Skin { get; set; }

    /// <inheritdoc />
    public Action<ICanvas>? Over { get; set; }

    /// <inheritdoc />
    public IReadOnlyList<MemberPanel> Members { get; set; } = [];

    /// <inheritdoc />
    public PanelValues Values { get; set; } = PanelValues.Empty;

    /// <inheritdoc />
    public SceneFrame Scene { get; set; }

    /// <inheritdoc />
    public (int X, int Y) ToScreen(int x, int y, (int Width, int Height) window)
    {
        var scale = _renderer.Canvas.Scale;
        return Skin is { Placement: not null } skin ? skin.ToScreen(_renderer.Canvas, x / (float)scale, y / (float)scale)
            : (x * UiPlacement.ScreenWidth / Math.Max(1, window.Width), y * UiPlacement.ScreenHeight / Math.Max(1, window.Height));
    }

    private (int Width, int Height) Size() => _toWindow ? _renderer.WindowPixels() : _pictureSize;

    /// <inheritdoc />
    public void Dispose()
    {
        _renderer.Dispose();
        if (_ownsDevice)
        {
            _gpu.Dispose();
        }
    }
}
