using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The talk's hot key (the original's Enter, <c>hotkey_talk</c> in default.kbd) puts the steered member in the talk mode anywhere in the world, with or
/// without an NPC near (<c>Cmd_HK_Talk_</c>, <c>CheckHOTMODE_</c>, <c>ProcessModeOp_</c> mode 4); in the talk an empty Enter or Escape ends it and the mode
/// before it comes back (<c>InputKeyStr_</c>). The Enter that ends the talk does not open it again: the talk's loop reads its keys as typed text, not as the
/// keys' bindings (user play-test 7, mark 4: the talk could not be left with Enter).
/// </summary>
public sealed class TalkHotKeyTests
{
    private const byte Enter = 0x0D, Escape = 0x1B;

    [Fact]
    public void EnterOpensTheTalkAndAnEmptyEnterEndsItForGood()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        uint n = 0;
        game.Frame(Idle(n++));
        var before = Mode(game);
        Assert.NotEqual(WorldInterface.TalkMode, before);

        // Enter in the world: the host gives the hot key and the typed Enter in one frame, as the SDL host does
        game.Frame(EnterKey(n++));
        Assert.Equal(WorldInterface.TalkMode, Mode(game));
        game.Frame(Idle(n++));
        Assert.True(Talking(game));

        // Enter again, nothing typed or picked: the talk ends and stays ended
        game.Frame(EnterKey(n++));
        Assert.False(Talking(game));
        for (var i = 0; i < 5; i++)
        {
            game.Frame(Idle(n++));
            Assert.False(Talking(game));
            Assert.Equal(before, Mode(game));
        }

        // and opens again with the next Enter
        game.Frame(EnterKey(n++));
        game.Frame(Idle(n++));
        Assert.True(Talking(game));
    }

    [Fact]
    public void AWordSaidKeepsTheTalkOpenAndEscapeEndsIt()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        uint n = 0;
        game.Frame(Idle(n++));
        var before = Mode(game);
        game.Frame(EnterKey(n++));
        game.Frame(Idle(n++));
        Assert.True(Talking(game));

        // a word typed and said with Enter (SendTalk_): the talk goes on, as the original's loop goes on after SendTalk_, with nobody near to answer
        game.Frame(Idle(n++) with { Typed = TypedKeys.Of("goodbye") });
        game.Frame(EnterKey(n++));
        Assert.True(Talking(game));
        Assert.Empty(game.World.Lexicon.Typed);

        // Escape ends it
        game.Frame(Idle(n++) with { Typed = TypedKeys.Of(((char)Escape).ToString()) });
        Assert.False(Talking(game));
        game.Frame(Idle(n++));
        Assert.False(Talking(game));
        Assert.Equal(before, Mode(game));
    }

    [Fact]
    public void TheCentreViewKeyLevelsTheViewInTheTalk()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        uint n = 0;
        game.Frame(EnterKey(n++));
        game.Frame(Idle(n++));
        Assert.True(Talking(game));
        var steered = game.World.Steered;
        var rotations = game.World.Motion.CameraRotation;
        rotations[steered] = new WW.Core.Vec3(96, 300, 7);
        game.Frame(new FrameInput(n++, WalkScript.FrameMs, (ushort)WalkButtons.CenterView, 0, 0, -1));
        Assert.True(Talking(game));
        Assert.Equal(new WW.Core.Vec3(0, 300, 0), rotations[steered]);
    }

    private static FrameInput Idle(uint frame) => new(frame, WalkScript.FrameMs, 0, 0, 0, -1);

    private static FrameInput EnterKey(uint frame) => Idle(frame) with { HotKey = WalkHotKey.Talk, Typed = TypedKeys.Of(((char)Enter).ToString()) };

    private static int Mode(WalkGame game) => game.World.Controls.Modes[game.Interface.Screen.Steered];

    // the talk is under way: its request open and the member in the talk mode (the input line's blinking cursor shows by that mode)
    private static bool Talking(WalkGame game) => game.Interface.Screen.Talk is { Open: true } && Mode(game) == WorldInterface.TalkMode;

    private static WalkStart? Start()
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (game is null || !File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the talk hot key's walk test needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(game));
    }
}
