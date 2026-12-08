using WW.TestSupport;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// What moves the first-person view besides the steering: the options' move arrows show the tilt slider, whose
/// thumb dragged sets the steered member's pitch while the world runs on (<c>ScrollCamUD_</c>); the centre-view key levels the view (<c>Cmd_CenterView_</c>).
/// </summary>
public sealed class ViewTiltTests
{
    private const short SliderX = 530;
    private const int LevelThumbTop = 321 + 18;

    [Fact]
    public void TheDraggedSliderTiltsTheViewWhileTheWorldRunsOn()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        new GameSettings { Gameplay = new GameplaySettings { MoveArrows = true } }.ApplyTo(game);
        var member = game.World.Steered;
        game.World.Motion.CameraRotation[member] = game.World.Motion.CameraRotation[member] with { X = 0f };
        uint n = 0;
        var grab = (short)(LevelThumbTop + 4);
        game.Frame(Input(n++, SliderX, (short)(grab + 50), PointerButtons.None));       // the layout is registered
        Assert.Contains(game.Interface.Screen.Layout.Fields, f => f.Command == (int)WorldCommand.MoveArrow && f.Argument == MoveArrowPanel.Slider);
        game.Frame(Input(n++, SliderX, grab, PointerButtons.LeftPressed | PointerButtons.LeftHeld));
        Assert.Equal(member, game.Interface.Screen.Arrows.Tilting);
        var clock = game.World.Simulation.Clock.Pumps;
        game.Frame(Input(n++, SliderX, (short)(grab + 10), PointerButtons.LeftHeld));
        Assert.Equal(160f, game.World.Motion.CameraRotation[member].X);                  // 16 * (28 - 18)
        game.Frame(Input(n++, SliderX, (short)(grab - 100), PointerButtons.LeftHeld));
        Assert.Equal(-288f, game.World.Motion.CameraRotation[member].X);                 // held at the thumb's top
        Assert.True(game.World.Simulation.Clock.Pumps > clock, "the world's frames run in the slider's loop");
        game.Frame(Input(n++, SliderX, grab, PointerButtons.None));                      // the last pass: the button is up
        Assert.Null(game.Interface.Screen.Arrows.Tilting);
        Assert.Equal(-288f, game.World.Motion.CameraRotation[member].X);
    }

    [Fact]
    public void WithoutTheOptionNoArrowIsRegistered()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        game.Frame(Input(0, SliderX, LevelThumbTop, PointerButtons.None));
        Assert.DoesNotContain(game.Interface.Screen.Layout.Fields, f => f.Command == (int)WorldCommand.MoveArrow);
    }

    [Fact]
    public void TheCentreViewKeyLevelsTheSteeredMembersView()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var member = game.World.Steered;
        game.World.Motion.CameraRotation[member] = new Vec3(120f, 300f, 7f);
        game.Frame(new FrameInput(0, WalkScript.FrameMs, (ushort)WalkButtons.CenterView, 320, 200, -1));
        var view = game.World.Motion.CameraRotation[member];
        Assert.Equal((0f, 0f), (view.X, view.Z));
        Assert.Equal(300f, view.Y);
    }

    [Fact]
    public void CentreViewLevelsTheMemberSteeredBeforeThePortraitClick()
    {
        if (Start() is not { } start)
            return;
        var game = new WalkGame(start);
        game.Frame(Input(0, 320, 200, PointerButtons.None));
        var first = game.World.Steered;
        var next = game.World.World.Party.First(slot => slot != first);
        // A follower copies its row leader's camera during the world step. Give these two independent rows.
        var row = (byte)((game.World.Creatures[first].Group + 1) % game.World.Motion.BannerLeader.Length);
        game.World.Creatures[next].Group = row;
        game.World.Motion.BannerLeader[row] = next;
        var rotations = game.World.Motion.CameraRotation;
        rotations[first] = new Vec3(96, 300, 7);
        rotations[next] = new Vec3(160, 400, 9);
        var keys = new FrameInput(1, WalkScript.FrameMs, (ushort)WalkButtons.CenterView, 0, 0, -1);
        game.Frame(InterfaceClicks.Click(keys, ClassicInterface.Portrait(game.World.World.Party.IndexOf(next))));
        Assert.Equal(next, game.World.Steered);
        Assert.Equal(new Vec3(0, 300, 0), rotations[first]);
        Assert.Equal(new Vec3(160, 400, 9), rotations[next]);
    }

    private static FrameInput Input(uint n, short x, short y, PointerButtons pointer) =>
        new(n, WalkScript.FrameMs, (ushort)((pointer & PointerButtons.LeftPressed) != 0 ? WalkButtons.Use : WalkButtons.None), x, y, -1) { Pointer = pointer };

    private static WalkStart? Start()
    {
        var game = WalkGameTests.GameFolder();
        var path = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (game is null || !File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the view's tilt test needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(game));
    }
}
