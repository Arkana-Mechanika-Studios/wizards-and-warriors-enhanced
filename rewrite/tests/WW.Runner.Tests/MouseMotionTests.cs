using WW.TestSupport;
using WW.Content.Saves;
using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// A host's relative mouse motion (<see cref="FrameInput.MouseMoveX"/>) reaches the look (ProcessMouseIO_ reads it as the platform's
/// GetMouseDelta_): with the look's button held in the view the steered member turns, by more at a higher sensitivity (ours); without a look the motion changes
/// nothing, so a host's frames hash as before. The replay keeps the recorded motion (SessionReplayTests).
/// </summary>
public sealed class MouseMotionTests
{
    private const short InViewX = 320, InViewY = 200, Sideways = 40, UpDown = 10;
    private const int Frames = 12;

    [Fact]
    public void ALookWithMotionTurnsTheSteeredMemberAndTheSensitivityScalesIt()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var still = Turned(start, null, 0);
        var moved = Turned(start, null, Sideways);
        var faster = Turned(start, new MouseSettings { Sensitivity = 2f }, Sideways);
        Assert.Equal(0f, still);
        Assert.NotEqual(0f, moved);
        Assert.True(Math.Abs(faster) > Math.Abs(moved), $"twice the sensitivity turns further: {faster} against {moved}");
    }

    /// <summary>
    /// The up-down motion tilts the view one way, the other way with the inversion (ours), further at a higher sensitivity; the settings a scripted run plays
    /// with (<see cref="GameSettings.ForScriptedRun"/>) tilt and turn as the original does (its filter too), whatever the player chose.
    /// </summary>
    [Fact]
    public void TheInversionTurnsTheTiltAndAScriptedRunKeepsTheOriginals()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var plain = Tilted(start, new MouseSettings(), UpDown);
        var inverted = Tilted(start, new MouseSettings { InvertUpDown = true }, UpDown);
        var faster = Tilted(start, new MouseSettings { Sensitivity = 2f }, UpDown);
        Assert.NotEqual(0f, plain);
        Assert.True(Math.Sign(inverted) == -Math.Sign(plain), $"the inversion tilts the other way: {inverted} against {plain}");
        Assert.True(Math.Abs(faster) > Math.Abs(plain), $"twice the sensitivity tilts further: {faster} against {plain}");
        // a scripted run: the original's sensitivity, no inversion, and the original's filter (rounded, averaged, small turns dropped)
        var player = new GameSettings { Mouse = new MouseSettings { Sensitivity = 3f, InvertUpDown = true } };
        var original = new GameSettings().ForScriptedRun().Mouse;
        Assert.Equal(Tilted(start, original, UpDown), Tilted(start, player.ForScriptedRun().Mouse, UpDown));
        Assert.Equal(Turned(start, original, Sideways), Turned(start, player.ForScriptedRun().Mouse, Sideways));
        Assert.Equal(Turned(start, null, Sideways), Turned(start, original, Sideways));       // a game without settings: the original's look
    }

    [Fact]
    public void MotionWithoutALookLeavesTheFramesAsTheyWere()
    {
        if (Start() is not { } start)
        {
            return;
        }
        Assert.Equal(Hashes(start, 0), Hashes(start, Sideways));
    }

    // the steered member's heading turned over the frames with the left button held in the view (the look's button by the original's type 0)
    private static float Turned(WalkStart start, MouseSettings? mouse, short motion)
    {
        var game = new WalkGame(start);
        if (mouse is not null)
        {
            new GameSettings { Mouse = mouse }.ApplyTo(game);
        }
        var member = game.World.Creatures[game.World.Steered];
        var before = member.Angles.Y;
        for (uint n = 0; n < Frames; n++)
        {
            game.Frame(new FrameInput(n, WalkScript.FrameMs, 0, InViewX, InViewY, -1) { Pointer = PointerButtons.LeftHeld, MouseMoveX = motion });
        }
        return member.Angles.Y - before;
    }

    // the steered member's view's pitch (its camera rotation) over the frames with the left button held in the view and the mouse moved up or down
    private static float Tilted(WalkStart start, MouseSettings mouse, short motion)
    {
        var game = new WalkGame(start);
        new GameSettings { Mouse = mouse }.ApplyTo(game);
        float Pitch() => game.World.Motion.CameraRotation[game.World.Steered].X;
        var before = Pitch();
        for (uint n = 0; n < Frames; n++)
        {
            game.Frame(new FrameInput(n, WalkScript.FrameMs, 0, InViewX, InViewY, -1) { Pointer = PointerButtons.LeftHeld, MouseMoveY = motion });
        }
        return Pitch() - before;
    }

    // the frames' hashes of an idle walk whose host reports the motion with no button held
    private static List<ulong> Hashes(WalkStart start, short motion)
    {
        var game = new WalkGame(start);
        var hashes = new List<ulong>();
        for (uint n = 0; n < Frames; n++)
        {
            hashes.Add(FrameHasher.Hash(game.Frame(new FrameInput(n, WalkScript.FrameMs, 0, InViewX, InViewY, -1) { MouseMoveX = motion, MouseMoveY = motion })));
        }
        return hashes;
    }

    private static WalkStart? Start()
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (game is null || !File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the mouse motion's walk test needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(game));
    }

}
