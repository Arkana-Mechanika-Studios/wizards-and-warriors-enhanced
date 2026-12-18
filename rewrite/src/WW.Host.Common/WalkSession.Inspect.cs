using WW.Host.Common.Ui;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Recording.Marks;
using WW.Runner.Walk;

namespace WW.Host.Common;

// The walk's side of the inspect box and the glitch marker: what is under a point of the last picture, the picture drawn again while the game waits, and the
// layer drawn over each picture while the box is on.
// new: no original counterpart
internal sealed partial class WalkSession : IMarkSurface
{
    private (WalkOverlay Overlay, ViewPoint View, string Label) _lastWorld;

    /// <summary>The inspect box is shown (a key, live; off at the start).</summary>
    public bool Inspecting { get; set; }

    /// <summary>The 640 x 480 screen's point under a window pixel, through the drawing's placement of the interface.</summary>
    public (int X, int Y) ScreenPoint((int X, int Y) windowPixel) => Drawing.ToScreen(windowPixel.X, windowPixel.Y, _window.Pixels);

    /// <summary>
    /// What is under a point: the interface element the skin painted there, else the world's pick (<paramref name="pick"/>, as the drawing returned it for that
    /// point) with the game's records. A 2D screen has no world pick.
    /// </summary>
    public PointFacts FactsAt((int X, int Y) screenPoint, int pick)
    {
        // an interface element covers the world behind it: its picture is what the player sees there
        if (InterfaceFacts.At(Drawing, screenPoint) is { } element)
        {
            return element;
        }
        return InScreen ? PointFacts.Nothing with { Kind = "2D screen (no element here)" } : InspectFacts.Of(_game, Drawing.Scene, pick);
    }

    /// <summary>The camera and the party's place of the last frame, in a line.</summary>
    public string CameraLine() => InspectFacts.Camera(_game, Drawing.Scene);

    // the layer drawn over each picture while the box is on: the facts under the pointer, as of the last pick (the original's gTargetId is one frame old too)
    private Action<ICanvas>? InspectLayer() => Inspecting ? InspectOver(_window.MousePixel) : null;

    /// <summary>The layer that draws the inspect box for a window pixel (null where there is no skin to draw it with).</summary>
    public Action<ICanvas>? InspectOver((int X, int Y) windowPixel)
    {
        if (Drawing.Skin is { } skin)
        {
            skin.KeepsElements = true;
        }
        var point = ScreenPoint(windowPixel);
        return canvas => InterfaceFacts.Box(canvas, Drawing.Skin, FactsAt(point, _pick).Lines(), point);
    }

    /// <summary>The box is switched on or off; the skin keeps the elements it paints only while one of the two is wanted.</summary>
    public void ToggleInspecting() => Inspecting = !Inspecting;

    /// <summary>
    /// Draws the last frame again (the game waits: no frame is played) with <paramref name="over"/> on top and the cursor at <paramref name="cursor"/> (window pixels);
    /// returns the world's pick under the cursor (<see cref="ScenePick.None"/> in a 2D screen).
    /// </summary>
    public int DrawAgain((int X, int Y) cursor, Action<ICanvas>? over)
    {
        if (Drawing.Skin is { } skin)
        {
            skin.KeepsElements = true;
        }
        Drawing.Over = over;
        if (InScreen)
        {
            Drawing.Screen(LastScreen, cursor);
            return ScenePick.None;
        }
        return _pick = Drawing.World(Drawing.Scene, _lastWorld.Overlay, _lastWorld.View, _lastWorld.Label, cursor, pickInView: _pickSource == PickSource.Tactical);
    }

    /// <summary>
    /// Draws the last frame again under a layer of the host's own (its menus over the paused walk), the pointer off the picture; the pick the next frame takes
    /// as its input is kept, so the walk goes on as if the layer had never been drawn.
    /// </summary>
    public void DrawUnder(Action<ICanvas>? over)
    {
        _walk.Reset();
        _lastWorld.View = _lastWorld.View with { Destination = null };
        var pick = _pick;
        DrawAgain(OffPicture, over);
        _pick = pick;
    }

    /// <summary>A window pixel off any picture: a picture drawn with the pointer there shows no pointer, hover or tooltip.</summary>
    public static (int X, int Y) OffPicture => (-100_000, -100_000);

    /// <summary>What the last picture had under the cursor (as <see cref="DrawAgain" /> or a step's drawing returned it).</summary>
    public int LastPick => _pick;

    /// <summary>What is shown: the world, or the 2D screen's kind.</summary>
    public string ScreenName => InScreen ? LastScreen.Kind.ToString() : "world";

    /// <summary>The picture's renderer, for a mark.</summary>
    public string RendererName => Drawing.Name;
}
