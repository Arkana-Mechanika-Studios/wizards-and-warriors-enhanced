using SDL;
using WW.Fonts;
using WW.Host.Common;
using WW.Host.Common.Ui;
using WW.Host.Sdl;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// The talk in the window (user play-test 7, mark 4): Enter, the talk's hot key, puts the steered member in the talk; a second Enter with nothing typed ends it
/// and does not open it again; Escape is typed into the talk (its way out, as the original's <c>InputKeyStr_</c> reads it) and does not open the in-game menu,
/// which it opens in the world outside the talk.
/// </summary>
// new: tests of the window's keys in the talk
[Collection("console")]
public sealed unsafe class TalkEscapeTests
{
    [Fact]
    public void EnterAndEscapeLeaveTheTalkInTheWindow()
    {
        if (TestSettings.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } savePath)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The talk's window test needs WW_GAME_DIR and the fixture save.");
            return;
        }
        Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
        using var window = new SdlWindow("talk", 64, 48) { EscapeQuits = false };
        var files = new DirectoryGameFiles(folder);
        uint clock = 1000;
        var flow = new ProgramFlow(files, new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 12, 5, 10, 0, 0)), () => clock += 17, null);
        flow.StartFromSave(File.ReadAllBytes(savePath));
        var game = flow.Walk!;
        var options = new WalkWindowOptions(1000, Scripted: false, _ => default, DrawEvery: 1, Times: null, PressEvery: 0, CameraMode.Party);
        var session = new WalkSession(window, new NoDrawing(), game, options);
        Step(window, session);
        Assert.False(session.Talking);
        Assert.False(session.TakesEscape);

        // Enter: the talk begins; a second Enter, nothing typed, ends it for good
        Key(SDL_Scancode.SDL_SCANCODE_RETURN, SDL_Keycode.SDLK_RETURN);
        Step(window, session);
        Step(window, session);
        Assert.True(session.Talking);
        Assert.True(session.TakesEscape);
        Key(SDL_Scancode.SDL_SCANCODE_RETURN, SDL_Keycode.SDLK_RETURN);
        Step(window, session);
        Step(window, session);
        Step(window, session);
        Assert.False(session.Talking);

        // Escape in the talk: typed into it, the talk ends; the menu key it also is goes to the talk, not to the in-game menu (MenuHost reads TakesEscape)
        Key(SDL_Scancode.SDL_SCANCODE_RETURN, SDL_Keycode.SDLK_RETURN);
        Step(window, session);
        Step(window, session);
        Assert.True(session.Talking);
        Key(SDL_Scancode.SDL_SCANCODE_ESCAPE, SDL_Keycode.SDLK_ESCAPE);
        Assert.True(window.PollEvents());
        Assert.True(window.TakeMenuAsked());
        Assert.True(session.TakesEscape);
        session.Step();
        Step(window, session);
        Assert.False(session.Talking);
        Assert.False(session.TakesEscape);
    }

    private static void Step(SdlWindow window, WalkSession session)
    {
        Assert.True(window.PollEvents());
        Assert.True(session.Step());
    }

    private static void Key(SDL_Scancode scancode, SDL_Keycode key)
    {
        var e = new SDL_Event();
        e.key.type = SDL_EventType.SDL_EVENT_KEY_DOWN;
        (e.key.scancode, e.key.key, e.key.down) = (scancode, key, true);
        Assert.True(SDL3.SDL_PushEvent(&e));
    }

    // a drawing that draws nothing: the test reads the session's state only
    private sealed class NoDrawing : IWalkDrawing
    {
        public string Name => "nothing";
        public int PickAt((int X, int Y) cursor) => ScenePick.None;
        public SkinPainter? Skin { get; set; }
        public Action<ICanvas>? Over { get; set; }
        public IReadOnlyList<MemberPanel> Members { get; set; } = [];
        public SceneFrame Scene { get; set; }
        public PanelValues Values { get; set; } = PanelValues.Empty;
        public string Counts => "";
        public (int Width, int Height, byte[] Rgba) Picture => (0, 0, []);

        public int World(in SceneFrame scene, WalkOverlay overlay, in ViewPoint view, string label, (int X, int Y)? cursor, bool pickInView = false) =>
            ScenePick.None;

        public void Screen(in ScreenFrame screen, (int X, int Y)? cursor = null)
        {
        }

        public void Movie(TextureImage picture, MovieCaption? caption = null)
        {
        }

        public (int X, int Y) ToScreen(int x, int y, (int Width, int Height) window) => (x, y);

        public byte[]? ViewPicture(in SceneFrame scene, int width, int height) => null;

        public void Dispose()
        {
        }
    }
}
