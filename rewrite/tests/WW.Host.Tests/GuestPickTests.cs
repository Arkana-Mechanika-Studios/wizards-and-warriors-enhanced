using WW.Host.Sdl;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Tests;

// new: a guest can move the pointer between network frames while the software picture is stretched to the window.
[Collection("console")]
public sealed class GuestPickTests
{
    [Fact]
    public void TheDisplayedPixelAndTheRepeatedPickUseTheSameScale()
    {
        Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
        using var window = new SdlWindow("picks", 128, 96);
        var picture = new Framebuffer(64, 48);
        var renderer = new SceneRenderer(new SceneAssets(new DirectoryGameFiles(Path.GetTempPath())), [], []);
        using var drawing = new SoftwareDrawing(window, renderer, picture);
        picture.Pick[12 * picture.Width + 48] = 34;
        var cursor = (X: 96, Y: 24);
        Assert.Equal((480, 120), drawing.ToScreen(cursor.X, cursor.Y, window.Pixels));
        Assert.Equal(34, drawing.PickAt(cursor));
        Assert.Equal(ScenePick.None, drawing.PickAt((-1, 24)));
    }
}
