using WW.Host.Common.Ui;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Host.Common.Tests;

/// <summary>
/// A session's in-game menu shows its buttons' tooltips over the world that runs on under it (R6, D45): each frame the picture under the menu is drawn
/// first, its pointer off it, then the menu with the window's pointer; the menu's tooltip appears once the pointer has rested the delay on a button. The
/// two-copy run showed none (v19b): the picture under, drawn each frame with no pointer, started the shared hover's wait again every frame.
/// </summary>
// new: v19b (the bug the two-copy run's pictures showed)
public sealed class SessionMenuTooltipTests
{
    [Fact]
    public void TheMenusTooltipShowsOverAPictureDrawnEachFrame()
    {
        var painter = new SkinPainter(new SkinPictures(Skin.Classic, new InterfaceAssets(new NoFiles())) { Report = false }) { TooltipDelayMs = 30 };
        var canvas = new FramebufferCanvas(new Framebuffer(640, 480));
        var texts = MenuTexts.English;
        var under = new MenuFrames(new MenuScreens(new MenuLayout())).Frame(ListMenu.InSession(texts, null));
        var menu = new MenuFrames(new MenuScreens(new MenuLayout())).Frame(ListMenu.InSession(texts, "Current Players"));
        var tips = new PanelValues { Texts = ListMenu.SessionTips(texts).ToDictionary(t => t.Key + SkinHover.TagSuffix, t => t.Value) };
        for (var frame = 0; frame < 12; frame++)
        {
            painter.Screen(under, canvas, 1, null, []);                 // the picture under the menu, the pointer off it
            painter.MenuOver(menu, canvas, (320, 200), tips);           // the pointer resting on the second entry, Current Players
            Thread.Sleep(10);
        }
        Assert.Equal(ListMenu.SessionTips(texts)["Players:0"], painter.MenuTooltipShown?.Text);
    }

    private sealed class NoFiles : IGameFiles
    {
        public bool Exists(string path) => false;

        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }
}
