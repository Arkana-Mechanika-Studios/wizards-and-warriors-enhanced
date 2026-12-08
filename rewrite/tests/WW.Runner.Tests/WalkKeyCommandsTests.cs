using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Replay;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The walk's key commands beyond walking reach their effects in a walk from the fixture save: the pause key's warning card (Cmd_Pause_, commandstr[2]),
/// the dialog window's key (Cmd_WizardEyeToggle_), the view distance's held keys (Process_RepeatingKeys_: a tile a frame, 8 to 16, the sky set up afresh)
/// and the y-axis key's press and release (Cmd_ToggleY_); the options book shows the distance and the axis the keys left (GraphicsOptions_Query_), and a
/// book that did not move its slider keeps the keys' distance (GraphicsOptions_Update_). The recorded sessions' input gives the original's keys the same commands.
/// </summary>
public sealed class WalkKeyCommandsTests
{
    private const uint FrameMs = 33;
    private const int PausedText = 2902;

    [Fact]
    public void ThePauseKeyShowsTheWarningCardUntilItsButtonIsPressed()
    {
        if (Game() is not { } game)
        {
            return;
        }
        uint n = 0;
        game.Frame(Idle(n++));
        game.Frame(Idle(n++) with { Commands = WalkCommands.Pause });
        var card = Assert.IsType<ButtonRequest>(game.Question);
        Assert.Equal(game.Start.Texts!.Strings.Text(PausedText), card.Text);
        Assert.False(string.IsNullOrWhiteSpace(card.Text));
        var clock = game.World.Simulation.Clock.Seconds;
        var eye = game.Frame(Idle(n++)).Scene.Camera.Position;
        for (var i = 0; i < 30; i++)
        {
            Assert.Equal(eye, game.Frame(Idle(n++) with { PressedButtons = (ushort)WalkButtons.Forward }).Scene.Camera.Position);   // the world stands still
        }
        Assert.Same(card, game.Question);
        Assert.True(game.World.Simulation.Clock.Seconds >= clock);
        var button = card.Layout.Elements.First(e => e.Kind == Core.Screens.ScreenElementKind.Button).Area;
        game.Frame(Idle(n++) with { MouseX = (short)(button.Left + 2), MouseY = (short)(button.Top + 2), Pointer = PointerButtons.LeftPressed | PointerButtons.LeftHeld });
        for (var i = 0; i < 30 && game.Question is not null; i++)
        {
            game.Frame(Idle(n++));
        }
        Assert.Null(game.Question);
    }

    [Fact]
    public void TheDialogWindowKeyOpensTheTenLinesAndClosesThemAgain()
    {
        if (Game() is not { } game)
        {
            return;
        }
        uint n = 0;
        game.Frame(Idle(n++));
        Assert.Equal(0, game.Interface.Screen.DialogSize);
        game.Frame(Idle(n++) with { Commands = WalkCommands.DialogWindow });
        Assert.Equal(1, game.Interface.Screen.DialogSize);
        for (var i = 0; i < 5; i++)
        {
            game.Frame(Idle(n++));
        }
        Assert.Equal(1, game.Interface.Screen.DialogSize);                   // it stands until the key again
        Assert.True(game.World.Mouse.TallDialog);
        game.Frame(Idle(n++) with { Commands = WalkCommands.DialogWindow });
        Assert.Equal(0, game.Interface.Screen.DialogSize);
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void TheViewDistanceKeysMoveTheDistanceATileAFrameAndTheBookShowsIt()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var settings = GameplaySettings.WithOriginalViewDistance(new GameSettings());     // the original's Medium, 12 tiles
        settings.ApplyTo(game);
        uint n = 0;
        game.Frame(Idle(n++));
        Assert.Equal(12, game.World.Sky.ViewDistance);
        var yon = game.World.Sky.YonDistance;
        game.Frame(Idle(n++) with { Commands = WalkCommands.ViewDistanceOut });
        Assert.Equal(13, game.World.Sky.ViewDistance);
        Assert.True(game.World.Simulation.ResetSkyFlag);
        game.Frame(Idle(n++));
        Assert.False(game.World.Simulation.ResetSkyFlag);
        Assert.NotEqual(yon, game.World.Sky.YonDistance);                   // the sky set up afresh with the new distance
        // the book shows the slider of 13 tiles, 62; closed with it unmoved, the keys' 13 stays (its slider alone would give 12)
        var shown = settings.AsPlayed(game);
        Assert.Equal(62, shown.Gameplay.ViewDistance);
        shown.ApplyTo(game);
        Assert.Equal(13, game.World.Sky.ViewDistance);
        for (var i = 0; i < 6; i++)
        {
            game.Frame(Idle(n++) with { Commands = WalkCommands.ViewDistanceOut });
        }
        Assert.Equal(16, game.World.Sky.ViewDistance);
        for (var i = 0; i < 10; i++)
        {
            game.Frame(Idle(n++) with { Commands = WalkCommands.ViewDistanceIn });
        }
        Assert.Equal(8, game.World.Sky.ViewDistance);
        Assert.Equal(0, settings.AsPlayed(game).Gameplay.ViewDistance);
        // the book's slider moved: its distance
        (settings with { Gameplay = settings.Gameplay with { ViewDistance = 100 } }).ApplyTo(game);
        Assert.Equal(16, game.World.Sky.ViewDistance);
    }

    [Fact]
    public void TheYAxisKeysPressAndReleaseEachSwitchTheAxisAndTheKeypadWorksBehindTheCard()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var settings = GameplaySettings.WithOriginalViewDistance(new GameSettings());     // the original's Medium, 12 tiles
        settings.ApplyTo(game);
        uint n = 0;
        game.Frame(Idle(n++));
        Assert.Equal(0, game.World.Mouse.UpDownAxis);
        game.Frame(Idle(n++) with { Commands = WalkCommands.YAxisHeld });
        Assert.Equal(1, game.World.Mouse.UpDownAxis);
        game.Frame(Idle(n++) with { Commands = WalkCommands.YAxisHeld });
        Assert.Equal(1, game.World.Mouse.UpDownAxis);                       // held: no second switch
        Assert.True(settings.AsPlayed(game).Mouse.UpDownWalks);
        game.Frame(Idle(n++));
        Assert.Equal(0, game.World.Mouse.UpDownAxis);                       // the release switches back
        // behind the pause card (YNReqSpoke_ reads the keys too) the view distance's keys still act
        game.Frame(Idle(n++) with { Commands = WalkCommands.Pause });
        Assert.NotNull(game.Question);
        game.Frame(Idle(n++) with { Commands = WalkCommands.ViewDistanceIn });
        Assert.Equal(11, game.World.Sky.ViewDistance);
    }

    [Fact]
    public void TheRecordedSessionsKeysGiveTheOriginalsCommands()
    {
        var input = new SessionInput([new(0, RecordedCommandKind.Down, 0x50, 0, 1), new(0, RecordedCommandKind.Down, 0x09, 0, 2),
            new(0, RecordedCommandKind.Down, 0x6B, 0, 3), new(10, RecordedCommandKind.Up, 0x09, 0, 4), new(10, RecordedCommandKind.Down, 0x57, 0, 5),
            new(10, RecordedCommandKind.Down, 0x52, 0, 6)]);
        Assert.Equal(WalkCommands.Pause | WalkCommands.YAxisHeld | WalkCommands.ViewDistanceOut, input.For(0, FrameMs, 0).Commands);
        Assert.Equal(WalkCommands.YAxisHeld | WalkCommands.ViewDistanceOut, input.For(1, FrameMs, 2).Commands);    // held, the press once
        Assert.Equal(WalkCommands.DialogWindow | WalkCommands.ViewDistanceOut, input.For(2, FrameMs, 20).Commands);
        Assert.Contains("key 0x52", input.Dropped.Keys);                    // r (viewres): no command in the product
    }

    [Fact]
    public void ASavedMapsTextWindowKeyIsTheDialogWindows()
    {
        var map = KeySettings.Defaults.Where(k => k.Key != "DialogWindow").ToDictionary(k => k.Key, k => k.Value);
        map["TextWindow"] = ["F11"];
        var keys = new GameSettings { Keys = new KeySettings { Map = map } }.Validated(out var problems).Keys;
        Assert.Equal(["F11"], keys.KeysOf("DialogWindow"));
        Assert.False(keys.Map.ContainsKey("TextWindow"));
        Assert.DoesNotContain(problems, p => p.Contains("TextWindow", StringComparison.Ordinal));
        // both names saved: the new one is read
        map["DialogWindow"] = ["W"];
        Assert.Equal(["W"], new GameSettings { Keys = new KeySettings { Map = map } }.Validated(out _).Keys.KeysOf("DialogWindow"));
    }

    private static FrameInput Idle(uint frame) => new(frame, FrameMs, 0, 0, 0, -1);

    private static WalkGame? Game()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : TestSettings.SaveFile(folder);
        if (folder is null || path is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the key commands' walk test needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(folder)));
    }
}
