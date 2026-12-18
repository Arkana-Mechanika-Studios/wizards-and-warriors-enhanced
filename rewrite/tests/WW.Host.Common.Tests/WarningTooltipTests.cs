using WW.Core.Screens;
using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;

namespace WW.Host.Common.Tests;

/// <summary>
/// v19c (the play test of 2026-12-15): the wipe-out notice's right button said "No" when the pointer rested on it. The original's warning shows the OK picture
/// on both its buttons (D6WarnSpoke_: SetMsgButtFields with picture 2 twice; no string names them), so both buttons' tooltips are OK; the yes/no question's
/// stay Yes and No.
/// </summary>
// new: v19c (a tooltip is ours: the original had none)
public sealed class WarningTooltipTests
{
    [Theory]
    [InlineData(true, "OK", "OK")]
    [InlineData(false, "Yes", "No")]
    public void AWarningsButtonsAreBothOk(bool warning, string left, string right)
    {
        var request = new ButtonRequest("The Entire Party~Has Been Wiped Out!", new ClassicRequestLayout(), null, warning);
        request.Turn(new ScreenPointer(-1, -1, ScreenButtons.None), 0);
        var frame = new ScreenFrameBuffer().Frame(ScreenKind.Request, 0, 0, request.Layout.Elements);
        Assert.Equal(left, Tooltip(frame, (int)RequestCommand.Left));
        Assert.Equal(right, Tooltip(frame, (int)RequestCommand.Right));
    }

    /// <summary>
    /// v19c: the host's view was black under its wipe-out notice (the request's screen cleared the whole canvas). A request opened over the world, its world
    /// drawn under it, leaves the view's pixels as the world's drawing made them, as the original's request window saves only its own area; over a 2D screen,
    /// or with no world under it, the screen's background covers the canvas as before.
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ARequestOverTheWorldLeavesTheViewShowing(bool worldUnder, bool viewShows)
    {
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(new NoFiles())) { Report = false });
        var picture = new Framebuffer(640, 480);
        var canvas = new FramebufferCanvas(picture);
        painter.World(Runner.Walk.WalkOverlay.Empty, canvas, 1, null);
        var request = new ButtonRequest("The Entire Party~Has Been Wiped Out!", new ClassicRequestLayout(), null, true);
        request.Turn(new ScreenPointer(-1, -1, ScreenButtons.None), 0);
        var frame = new ScreenFrameBuffer().Frame(ScreenKind.Request, 0, 0, request.Layout.Elements);
        picture.Clear(200, 0, 200);                                         // the world's view as the renderer drew it
        painter.WorldUnder = worldUnder;
        painter.Screen(frame, canvas, 1, null, []);
        Assert.Equal(viewShows, painter.OverTheWorld);
        var at = ((120 * 640) + 300) * 4;                                   // in the view, above the request's window
        Assert.Equal(viewShows, picture.Rgba[at] == 200 && picture.Rgba[at + 1] == 0 && picture.Rgba[at + 2] == 200);
    }

    // the tooltip shown once the pointer has rested on the button with the command
    private static string? Tooltip(in ScreenFrame frame, int command)
    {
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(new NoFiles())) { Report = false }) { TooltipDelayMs = 30 };
        var canvas = new FramebufferCanvas(new Framebuffer(640, 480));
        var button = frame.ElementSpan.ToArray().First(e => e.Command == command && e.Kind == HostApi.ScreenElementKind.Button);
        var at = ((button.Left + button.Right) / 2f, (button.Top + button.Bottom) / 2f);
        for (var n = 0; n < 12; n++)
        {
            painter.Screen(frame, canvas, 1, at, []);
            Thread.Sleep(10);
        }
        return painter.TooltipShown?.Text;
    }

    private sealed class NoFiles : IGameFiles
    {
        public bool Exists(string path) => false;

        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }
}
