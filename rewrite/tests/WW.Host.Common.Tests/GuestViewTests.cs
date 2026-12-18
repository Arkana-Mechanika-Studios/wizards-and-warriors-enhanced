using WW.Fonts;
using WW.HostApi;
using WW.Net;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Common.Tests;

public sealed class GuestViewTests
{
    [Fact]
    public void MovingAndClickingBetweenPacketsUsesTheNewTargetOnTheDisplayedFrame()
    {
        var view = new NetPlay.GuestView();
        using var drawing = new TwoTargets();
        var shown = Frame(7);
        var next = Frame(8);
        var size = (1280, 960);
        view.Draw(drawing, shown, (100, 200), size);
        Assert.Equal(12, view.Input(1, 16, WalkButtons.None, (100, 200), size).PickedObjectId);

        var click = view.Input(2, 16, WalkButtons.Use, (900, 200), size);
        Assert.Same(shown, view.Frame);
        Assert.Equal((450, 100, 34), ((int)click.MouseX, (int)click.MouseY, click.PickedObjectId));
        Assert.Equal((ushort)WalkButtons.Use, click.PressedButtons);
        Assert.Equal(1, drawing.Paints);

        view.Draw(drawing, shown, (900, 200), size);
        Assert.Equal((900, 200), drawing.Cursor);
        view.Draw(drawing, shown, (900, 200), size);
        Assert.Equal(2, drawing.Paints);
        view.Draw(drawing, next, (900, 200), size);
        Assert.Same(next, view.Frame);
        Assert.Equal(3, drawing.Paints);
    }

    [Fact]
    public void ClosingTheGuestMenuRestoresThePickEvenWhenTheFrameIsUnchanged()
    {
        var view = new NetPlay.GuestView();
        using var drawing = new TwoTargets();
        var shown = Frame(7);
        view.Draw(drawing, shown, (900, 200), (1280, 960), _ => { });
        Assert.Equal(WalkSession.OffPicture, drawing.Cursor);
        var click = view.Input(2, 16, WalkButtons.Use, (900, 200), (1280, 960));
        Assert.Equal(34, click.PickedObjectId);
        view.Draw(drawing, shown, (900, 200), (1280, 960));
        Assert.Null(drawing.Over);
        Assert.Equal((900, 200), drawing.Cursor);
    }

    private static NetFrame Frame(uint number) => NetFrame.Of(new FrameOutput(number, 0, 0, default),
        new WalkOverlay([], []), PanelValues.Empty, NetFrame.Level([], [], default));

    private sealed class TwoTargets : IWalkDrawing
    {
        public int Paints { get; private set; }
        public (int X, int Y) Cursor { get; private set; }
        public int World(in SceneFrame scene, WalkOverlay overlay, in ViewPoint view, string label, (int X, int Y)? cursor, bool pickInView = false)
        {
            Paints++;
            Cursor = cursor!.Value;
            return PickAt(Cursor);
        }

        public int PickAt((int X, int Y) cursor) => cursor.X < 0 ? ScenePick.None : cursor.X < 640 ? 12 : 34;
        public (int X, int Y) ToScreen(int x, int y, (int Width, int Height) window) => (x * 640 / window.Width, y * 480 / window.Height);
        public string Name => "Two targets";
        public string Counts => "";
        public SkinPainter? Skin { get; set; }
        public Action<ICanvas>? Over { get; set; }
        public IReadOnlyList<MemberPanel> Members { get; set; } = [];
        public SceneFrame Scene { get; set; }
        public PanelValues Values { get; set; } = PanelValues.Empty;
        public (int Width, int Height, byte[] Rgba) Picture => (0, 0, []);
        public void Screen(in ScreenFrame screen, (int X, int Y)? cursor = null) => throw new NotSupportedException();
        public void Movie(TextureImage picture, MovieCaption? caption = null) => throw new NotSupportedException();
        public void Dispose() { }
    }
}
