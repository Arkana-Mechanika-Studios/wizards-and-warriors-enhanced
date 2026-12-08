using WW.Fonts;
using WW.Host.Common.Gpu;
using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>The walk drawn by the software renderer (the viewer's <see cref="SceneRenderer"/>), shown in the window or kept for a PNG. It draws the scene's own camera only.</summary>
/// <param name="window">The window shown in, or null for pictures.</param>
/// <param name="renderer">The software renderer.</param>
/// <param name="picture">Its picture.</param>
// new: no original counterpart; the plain drawing, behind the drawing interface
internal sealed class SoftwareDrawing(IHostWindow? window, SceneRenderer renderer, Framebuffer picture) : IWalkDrawing
{
    /// <inheritdoc />
    public string Name => "software renderer";

    /// <inheritdoc />
    public (int Width, int Height, byte[] Rgba) Picture => (picture.Width, picture.Height, picture.Rgba);

    /// <inheritdoc />
    public string Counts => string.Empty;

    /// <inheritdoc />
    public int World(in SceneFrame scene, WalkOverlay overlay, in ViewPoint view, string label, (int X, int Y)? cursor, bool pickInView = false)
    {
        renderer.Render(scene, picture);
        var pick = cursor is { } c ? picture.PickAt(c.X, c.Y) : ScenePick.None;
        var canvas = new FramebufferCanvas(picture);
        if (Skin is { } skin)
        {
            skin.World(overlay, canvas, 1, cursor is { } at ? (at.X, at.Y) : null);
        }
        else
        {
            OverlayPainter.Paint(overlay, canvas);
        }
        Over?.Invoke(canvas);
        window?.Show(picture);
        return pick;
    }

    /// <inheritdoc />
    public void Screen(in ScreenFrame screen, (int X, int Y)? cursor = null)
    {
        var canvas = new FramebufferCanvas(picture);
        if (Skin is { } skin)
        {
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
    public void Movie(TextureImage frame)
    {
        var canvas = new FramebufferCanvas(picture);
        MoviePainter.Paint(canvas, 1, frame, Skin?.Scaling ?? UiScaling.Sharp);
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
        var (px, py) = (x * picture.Width / (float)Math.Max(1, window.Width), y * picture.Height / (float)Math.Max(1, window.Height));
        return Skin is { Placement: not null } skin ? skin.ToScreen(new FramebufferCanvas(picture), px, py)
            : ((int)(px * UiPlacement.ScreenWidth / picture.Width), (int)(py * UiPlacement.ScreenHeight / picture.Height));
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}
