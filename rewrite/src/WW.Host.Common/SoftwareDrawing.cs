using WW.Fonts;
using WW.Host.Common.Gpu;
using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>The walk drawn by the software renderer (the viewer's <see cref="SceneRenderer"/>), shown in the window or kept for a PNG. It supports first and third person.</summary>
/// <param name="window">The window shown in, or null for pictures.</param>
/// <param name="renderer">The software renderer.</param>
/// <param name="picture">Its picture.</param>
// new: no original counterpart; the plain drawing, behind the drawing interface
internal sealed class SoftwareDrawing(IHostWindow? window, SceneRenderer renderer, Framebuffer picture) : IWalkDrawing
{
    /// <inheritdoc />
    public string Name => "software renderer";

    /// <inheritdoc />
    public CameraSpace CameraSpace => renderer.CameraSpace;

    // Software stretches the internal picture to the window, including across aspect ratios.
    public System.Numerics.Vector3? GroundAt(ViewPoint view, (int X, int Y) pixel, (int Width, int Height) size) =>
        CameraSpace.Ground(Scene, view, PicturePixel(pixel), (picture.Width, picture.Height));

    /// <inheritdoc />
    public (int Width, int Height, byte[] Rgba) Picture => (picture.Width, picture.Height, picture.Rgba);

    /// <inheritdoc />
    public string Counts => string.Empty;

    // SDL stretches the software picture to the window. Picks and the painted pointer use picture pixels.
    private (float X, float Y) PicturePoint(int x, int y, (int Width, int Height) size) =>
        (x * picture.Width / (float)Math.Max(1, size.Width), y * picture.Height / (float)Math.Max(1, size.Height));

    private (int X, int Y) PicturePixel((int X, int Y) cursor)
    {
        if (window is null)
        {
            return cursor;
        }
        var (x, y) = PicturePoint(cursor.X, cursor.Y, window.Pixels);
        return ((int)MathF.Floor(x), (int)MathF.Floor(y));
    }

    /// <inheritdoc />
    public int PickAt((int X, int Y) cursor)
    {
        var (x, y) = PicturePixel(cursor);
        return picture.PickAt(x, y);
    }

    /// <inheritdoc />
    public int World(in SceneFrame scene, WalkOverlay overlay, in ViewPoint view, string label, (int X, int Y)? cursor, bool pickInView = false)
    {
        if (view.Subject is { } subject)
        {
            var eye = view.Eye;
            // The software projection uses horizontal zoom. Match the GPU's wider field of view on wide screens.
            var across = view.HalfTangents(picture.Width / (float)picture.Height).Across;
            var camera = new SceneCamera(new SceneVec3(eye.X, eye.Y, eye.Z), view.Axes, 2f / across);
            renderer.Render(scene with { Camera = camera }, picture, subject);
        }
        else
        {
            renderer.Render(scene, picture);
        }
        cursor = cursor is { } pixel ? PicturePixel(pixel) : null;
        var pick = cursor is { } c ? picture.PickAt(c.X, c.Y) : ScenePick.None;
        var canvas = new FramebufferCanvas(picture);
        WalkDestination.Draw(canvas, view);
        if (Skin is { } skin)
        {
            skin.World(overlay, canvas, 1, cursor is { } at ? (at.X, at.Y) : null);
        }
        else
        {
            OverlayPainter.Paint(overlay, canvas);
        }
        CameraCaption.Draw(canvas, view.Subject, label, Skin);
        Over?.Invoke(canvas);
        window?.Show(picture);
        return pick;
    }

    /// <inheritdoc />
    public void Screen(in ScreenFrame screen, (int X, int Y)? cursor = null)
    {
        cursor = cursor is { } pixel ? PicturePixel(pixel) : null;
        var canvas = new FramebufferCanvas(picture);
        if (Skin is { } skin)
        {
            // a request over the world: the world's view drawn first, the request's canvas left clear over it (v19c)
            skin.WorldUnder = Scene.ObjectCount > 0;
            if (screen.Kind == ScreenKind.Request && skin.WorldUnder)
            {
                renderer.Render(Scene, picture);
            }
            skin.Screen(screen, canvas, 1, cursor is { } at ? (at.X, at.Y) : null, Members, Values);
        }
        else
        {
            ScreenPainter.Paint(screen, canvas);
        }
        Over?.Invoke(canvas);
        window?.Show(picture);
    }

    /// <inheritdoc />
    public void Movie(TextureImage frame, MovieCaption? caption = null)
    {
        var canvas = new FramebufferCanvas(picture);
        MoviePainter.Paint(canvas, 1, frame, Skin?.Scaling ?? UiScaling.Sharp, caption);
        Over?.Invoke(canvas);
        window?.Show(picture);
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
        // the window shows the picture stretched: a window pixel is first a picture pixel
        var (px, py) = PicturePoint(x, y, window);
        return Skin is { Placement: not null } skin ? skin.ToScreen(new FramebufferCanvas(picture), px, py)
            : ((int)(px * UiPlacement.ScreenWidth / picture.Width), (int)(py * UiPlacement.ScreenHeight / picture.Height));
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
