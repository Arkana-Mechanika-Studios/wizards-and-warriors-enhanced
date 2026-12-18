using WW.Runner.Assets;
using WW.Fonts;
using WW.Host.Common;
using WW.Host.Common.Ui;
using WW.Host.Sdl;
using WW.HostApi;
using WW.Runner.Flow;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// The picture a glitch mark and a problem report keep from the walk (rewrite/public/the project's design notes): what the window showed, the world with its interface
/// or the game's 2D screen over the walk (the save screen), not the world's view alone, which a GPU drawing makes for a save's picture.
/// </summary>
// new: tests of the marker's picture in the walk
[Collection("console")]
public sealed class MarkPictureTests
{
    /// <summary>
    /// A drawing that tells its pictures apart: a world frame presents red, a 2D screen blue, the world's view alone (the save's picture) green; nothing is
    /// presented before a first picture.
    /// </summary>
    private sealed class ColourDrawing : IWalkDrawing
    {
        public static readonly byte[] WorldColour = [200, 0, 0, 255], ScreenColour = [0, 0, 200, 255], ViewColour = [0, 200, 0, 255];
        private byte[] _shown = [];

        public string Name => "colours";
        public int PickAt((int X, int Y) cursor) => ScenePick.None;
        public SkinPainter? Skin { get; set; }
        public Action<ICanvas>? Over { get; set; }
        public IReadOnlyList<MemberPanel> Members { get; set; } = [];
        public SceneFrame Scene { get; set; }
        public PanelValues Values { get; set; } = PanelValues.Empty;
        public string Counts => "";
        public (int Width, int Height, byte[] Rgba) Picture => _shown.Length == 0 ? (0, 0, []) : (2, 1, [.. _shown, .. _shown]);

        public int World(in SceneFrame scene, WalkOverlay overlay, in ViewPoint view, string label, (int X, int Y)? cursor, bool pickInView = false)
        {
            _shown = WorldColour;
            return ScenePick.None;
        }

        public void Screen(in ScreenFrame screen, (int X, int Y)? cursor = null) => _shown = ScreenColour;

        public void Movie(TextureImage picture, MovieCaption? caption = null) => _shown = ScreenColour;

        public (int X, int Y) ToScreen(int x, int y, (int Width, int Height) window) => (x, y);

        public byte[]? ViewPicture(in SceneFrame scene, int width, int height) => [.. Enumerable.Range(0, width * height).SelectMany(_ => ViewColour)];

        public void Dispose()
        {
        }
    }

    /// <summary>In the world the walk's picture is the world frame shown; with the save screen open over the walk it is the save screen.</summary>
    [Fact]
    public void TheWalksPictureIsWhatTheWindowShowedTheWorldOrTheSaveScreen()
    {
        if (TestSettings.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } savePath)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The mark picture test needs WW_GAME_DIR and the fixture save.");
            return;
        }
        Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
        using var window = new SdlWindow("marks", 64, 48);
        var files = new DirectoryGameFiles(folder);
        uint clock = 1000;
        var flow = new ProgramFlow(files, new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 12, 3, 10, 0, 0)), () => clock += 17, null);
        flow.StartFromSave(File.ReadAllBytes(savePath));
        var game = flow.Walk!;
        var options = new WalkWindowOptions(1000, Scripted: true, _ => default, DrawEvery: 1, Times: null, PressEvery: 0, CameraMode.Party);
        var session = new WalkSession(window, new ColourDrawing(), game, options);
        for (var f = 0; f < 5 && !(session.Step() && !session.InScreen); f++)
        {
        }
        Assert.False(session.InScreen);
        Assert.Equal(ColourDrawing.WorldColour, session.Screenshot()!.Value.Rgba[..4]);

        game.OpenSaveLoadScreen(restore: false);
        for (var f = 0; f < 5 && !session.InScreen; f++)
        {
            session.Step();
        }
        Assert.True(session.InScreen);
        Assert.Equal("SaveLoad", session.ScreenName);
        Assert.Equal(ColourDrawing.ScreenColour, session.Screenshot()!.Value.Rgba[..4]);
    }
}
