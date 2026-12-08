using WW.Fonts;
using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Recording.Marks;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>
/// What the glitch marker, the inspect box and the problem report's picture need of the picture on the screen: the walk (<see cref="WalkSession"/>), or any other
/// screen the host draws (<see cref="ScreenView"/>: the front end, the town, the load screen, the options book, a movie).
/// </summary>
// new: not in the original; the marker's view of what is shown
internal interface IMarkSurface
{
    /// <summary>What draws the picture.</summary>
    IWalkDrawing Drawing { get; }

    /// <summary>The inspect box is shown.</summary>
    bool Inspecting { get; set; }

    /// <summary>What is shown: <c>world</c>, a 2D screen's kind, or the host's own screen (<c>front end: Main</c>, <c>movie: intro</c>).</summary>
    string ScreenName { get; }

    /// <summary>The camera and the party's place (a walk), or what the recording can say about this screen.</summary>
    string CameraLine();

    /// <summary>The picture's renderer, for a mark.</summary>
    string RendererName { get; }

    /// <summary>The last picture as RGBA rows, or null where there is none.</summary>
    (int Width, int Height, byte[] Rgba)? Screenshot();

    /// <summary>The 640 x 480 screen's point under a window pixel.</summary>
    (int X, int Y) ScreenPoint((int X, int Y) windowPixel);

    /// <summary>What is under a point of the screen (<paramref name="pick"/> as <see cref="DrawAgain"/> returned it).</summary>
    PointFacts FactsAt((int X, int Y) screenPoint, int pick);

    /// <summary>Draws the picture again (the game waits) with <paramref name="over"/> on top and the cursor at a window pixel; returns the world's pick there.</summary>
    int DrawAgain((int X, int Y) cursor, Action<ICanvas>? over);

    /// <summary>What the last picture had under the cursor.</summary>
    int LastPick { get; }

    /// <summary>The layer that draws the inspect box for a window pixel.</summary>
    Action<ICanvas>? InspectOver((int X, int Y) windowPixel);
}

/// <summary>The interface element a skin painted under a point, as the inspect box and a mark's spot tell it.</summary>
// new: not in the original; the marker's description of an interface element
internal static class InterfaceFacts
{
    /// <summary>The element under a point of the 640 x 480 screen (its screen, command, kind, box, picture file and what it drew), or null where there is none.</summary>
    public static PointFacts? At(IWalkDrawing drawing, (int X, int Y) screenPoint) =>
        drawing.Skin?.ElementAt(screenPoint) is { } element ? PointFacts.Nothing with { Kind = "interface", File = element.Files, Interface = Describe(element) } : null;

    // an interface element in parts (PointFacts.Interface): what it is, where, the picture file the skin draws it with, and what that drew
    private static string Describe(DrawnElement e) =>
        $"{e.Screen} {e.Command} {e.Argument} ({e.Kind}){(e.IsGap ? " GAP: " + e.As : "")}; box {e.Left},{e.Top} to {e.Right},{e.Bottom}"
        + (e.Files.Length > 0 ? "; picture " + e.Files : "") + (e.Detail.Length > 0 ? "; drew " + e.Detail : "");

    /// <summary>The width of a text in the box's font, in screen pixels (what <see cref="Box"/> measures its lines by).</summary>
    public static Func<string, int> Measure(SkinPainter? skin) => skin?.Placement is not null ? skin.TextWidth : text => text.Length * PixelFont.Advance;

    /// <summary>
    /// A box of lines near a point: in the interface's dialog font where the skin has placed a picture, else in the stand-in font at the picture's pixel (a plain
    /// drawing has no skin: the tools still say what they have to).
    /// </summary>
    public static void Box(ICanvas canvas, SkinPainter? skin, IReadOnlyList<string> lines, (int X, int Y) at, int textWidth = 0)
    {
        if (skin?.Placement is not null)
        {
            skin.InspectBox(canvas, lines, at, textWidth);
            return;
        }
        var (x, y) = (Math.Max(2, at.X < 0 ? 4 : at.X), Math.Max(2, at.Y < 0 ? 4 : at.Y));
        canvas.Shade(x - 2, y - 2, (lines.Max(l => l.Length) * PixelFont.Advance) + 6, (lines.Count * 10) + 4, (14, 10, 6));
        for (var i = 0; i < lines.Count; i++)
        {
            canvas.Write(lines[i], x, y + (i * 10), (238, 224, 184));
        }
    }
}

/// <summary>
/// A screen of the host's own (the front end, the town, the load screen, the options book, a movie) as the marker sees it: what it shows is drawn again from the
/// frame kept, so that the game waits where it stands while the player marks.
/// </summary>
// new: not in the original; the marker on every screen
internal sealed class ScreenView(IHostWindow window, IWalkDrawing drawing, string name, string recording, bool hasInterface, Action<(int X, int Y)> redraw) : IMarkSurface
{
    /// <inheritdoc />
    public IWalkDrawing Drawing { get; } = drawing;

    /// <inheritdoc />
    public bool Inspecting { get; set; }

    /// <inheritdoc />
    public string ScreenName { get; } = name;

    /// <inheritdoc />
    public string RendererName => Drawing.Name;

    /// <inheritdoc />
    public int LastPick => ScenePick.None;

    /// <summary>Where the recording stands at this screen (said in the mark: the recording replays walks only).</summary>
    public string CameraLine() => recording;

    /// <inheritdoc />
    public (int Width, int Height, byte[] Rgba)? Screenshot() => Drawing.Presented();

    /// <inheritdoc />
    public (int X, int Y) ScreenPoint((int X, int Y) windowPixel) => Drawing.ToScreen(windowPixel.X, windowPixel.Y, window.Pixels);

    /// <inheritdoc />
    public PointFacts FactsAt((int X, int Y) screenPoint, int pick) =>
        (hasInterface ? InterfaceFacts.At(Drawing, screenPoint) : null) ?? PointFacts.Nothing with { Kind = ScreenName + (hasInterface ? " (no element here)" : " (a picture, no elements)") };

    /// <inheritdoc />
    public int DrawAgain((int X, int Y) cursor, Action<ICanvas>? over)
    {
        if (Drawing.Skin is { } skin)
        {
            skin.KeepsElements = true;
        }
        Drawing.Over = over;
        redraw(cursor);
        return ScenePick.None;
    }

    /// <inheritdoc />
    public Action<ICanvas>? InspectOver((int X, int Y) windowPixel)
    {
        if (Drawing.Skin is { } skin)
        {
            skin.KeepsElements = true;
        }
        var point = ScreenPoint(windowPixel);
        return canvas => InterfaceFacts.Box(canvas, Drawing.Skin, FactsAt(point, ScenePick.None).Lines(), point);
    }
}

/// <summary>
/// The host's menus (the settings, the in-game menu) over a paused picture, as the marker, the inspect box and the report see them: the picture under them
/// drawn again with the menus' layer over it, so that a mark made on the settings shows the settings and names their elements.
/// </summary>
/// <param name="under">The paused picture.</param>
/// <param name="menu">The menus' layer as last drawn.</param>
/// <param name="name">What is shown (<c>settings over ...</c>).</param>
// new: not in the original; the marker over our own menus (play test of the HD text, 2026-12-06: Ctrl-F11 on the settings marked the screen under them)
internal sealed class MenuOverView(IMarkSurface under, Action<ICanvas> menu, string name) : IMarkSurface
{
    /// <inheritdoc />
    public IWalkDrawing Drawing => under.Drawing;

    /// <inheritdoc />
    public bool Inspecting { get => under.Inspecting; set => under.Inspecting = value; }

    /// <inheritdoc />
    public string ScreenName { get; } = name;

    /// <inheritdoc />
    public string RendererName => under.RendererName;

    /// <inheritdoc />
    public int LastPick => under.LastPick;

    /// <inheritdoc />
    public string CameraLine() => under.CameraLine();

    /// <inheritdoc />
    public (int Width, int Height, byte[] Rgba)? Screenshot() => under.Screenshot();

    /// <inheritdoc />
    public (int X, int Y) ScreenPoint((int X, int Y) windowPixel) => under.ScreenPoint(windowPixel);

    /// <inheritdoc />
    public PointFacts FactsAt((int X, int Y) screenPoint, int pick) => InterfaceFacts.At(Drawing, screenPoint) ?? under.FactsAt(screenPoint, pick);

    /// <inheritdoc />
    public int DrawAgain((int X, int Y) cursor, Action<ICanvas>? over)
    {
        if (Drawing.Skin is { } skin)
        {
            skin.KeepsElements = true;
        }
        void Layers(ICanvas canvas)
        {
            menu(canvas);
            over?.Invoke(canvas);
        }
        if (under is WalkSession walk)
        {
            walk.DrawUnder(Layers);                       // the walk's own pick stays for its next frame
            return walk.LastPick;
        }
        return under.DrawAgain(WalkSession.OffPicture, Layers);
    }

    /// <inheritdoc />
    public Action<ICanvas>? InspectOver((int X, int Y) windowPixel)
    {
        var point = ScreenPoint(windowPixel);
        return canvas => InterfaceFacts.Box(canvas, Drawing.Skin, FactsAt(point, ScenePick.None).Lines(), point);
    }
}
