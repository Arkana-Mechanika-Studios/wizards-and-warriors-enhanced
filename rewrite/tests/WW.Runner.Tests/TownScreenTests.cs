using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using ScreenElementKind = WW.HostApi.ScreenElementKind;

namespace WW.Runner.Tests;

/// <summary>
/// The town's hub in the product's game, driven as a host drives it: the cursor and the mouse buttons of
/// <see cref="FrameInput"/> in, a <see cref="ScreenFrame"/> out. The places come from the original's layout and the town's mask movie; the gate's place is the
/// one the user clicked in the recorded session (view 63 of Valeia, cursor 504, 276). It proves the path a host uses; the match with the original's turns is
/// SessionReplayTests'. Without the game folder or the fixture save the tests report NOT RUN.
/// </summary>
public sealed class TownScreenTests
{
    private const uint TurnMs = 45;
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;

    private static WalkGame? InTown()
    {
        var folder = WalkGameTests.GameFolder();
        var save = Environment.GetEnvironmentVariable("WW_SAVE_FILE");
        save = !string.IsNullOrEmpty(save) ? save : string.IsNullOrEmpty(folder) ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the town needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        var game = new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(folder)));
        Assert.True(game.VisitTown(0), "the game folder has no town files");
        return game;
    }

    private static FrameOutput Turn(WalkGame game, uint frame, short x, short y, PointerButtons buttons = PointerButtons.None) =>
        game.Frame(new FrameInput(frame, TurnMs, 0, x, y, -1) { Pointer = buttons });

    /// <summary>The hub's frame is a screen: the view, the two arrows, six portraits and name bars, the options, the balls; the first text is the town's name.</summary>
    [Fact]
    public void TheHubIsSentAsAScreen()
    {
        if (InTown() is not { } game)
        {
            return;
        }
        var screen = Turn(game, 0, 320, 450).Screen;
        Assert.Equal(ScreenKind.TownHub, screen.Kind);
        Assert.Equal((0, 18), (screen.PictureSet, screen.Picture));
        var elements = screen.ElementSpan.ToArray();
        Assert.Equal(23, elements.Count(e => e.Command != 0));
        Assert.Equal(6, elements.Count(e => e.Kind == ScreenElementKind.Portrait));
        Assert.Single(elements, e => e.Kind == ScreenElementKind.View && (e.Left, e.Top, e.Right, e.Bottom) == (100, 0, 540, 374));
        var title = elements.First(e => e.Kind == ScreenElementKind.Text);
        Assert.Equal("The Village Of Valeia", screen.TextOf(title).ToString());
    }

    /// <summary>
    /// The right arrow held turns the view to its last frame; there the first gate lies under the cursor at the place of the user's own click, the text box names
    /// where it leads, and a click on it puts the party back in the world at the level's first entry.
    /// </summary>
    [Fact]
    public void TheRightArrowAndTheGateLeadBackToTheWorld()
    {
        if (InTown() is not { } game)
        {
            return;
        }
        uint frame = 0;
        Turn(game, frame++, 510, 351, Click);
        for (var held = 0; held < 60; held++)
        {
            Turn(game, frame++, 510, 351, PointerButtons.LeftHeld);
        }
        Turn(game, frame++, 510, 351);
        Assert.Equal(TownView.LastFrame, game.Town!.Hub.View.Frame);
        Turn(game, frame++, 504, 276);
        var pointed = Turn(game, frame++, 504, 276);
        Assert.Equal(new TownSpot(TownSpotKind.Gate, 0, 0x07DF), game.Town.Hub.View.Spot);
        Assert.Equal(["The Village Of Valeia", "The Old Road To The", "Graveyard Ruins Of Bersault"], game.Town.Hub.Lines);
        Assert.Equal("Start Adventure", game.Town.Hub.Info);
        Assert.Equal(ScreenKind.TownHub, pointed.Screen.Kind);
        Turn(game, frame++, 504, 276, Click);
        Assert.Null(game.Town);
        var world = Turn(game, frame, 504, 276);
        Assert.Equal(ScreenKind.None, world.Screen.Kind);
        // level 0's entry 0 (GetEntryPosition_): the members stand at its place
        var leader = game.World.World.CreatureObjects[game.World.World.Party[0]].Position;
        Assert.Equal((217600f, 83456f), (MathF.Round(leader.X / 64f) * 64f, MathF.Round(leader.Z / 64f) * 64f));
    }

    /// <summary>A building is a screen this game does not have: a click on the temple is noted and the game is back in the hub at once.</summary>
    [Fact]
    public void ABuildingBringsTheGameBackToTheHub()
    {
        if (InTown() is not { } game)
        {
            return;
        }
        // the cursor is moved over the view until a building is under it, as a player would look for one
        var hub = game.Town!.Hub;
        uint frame = 0;
        (short X, short Y)? found = null;
        for (short y = 20; y < 360 && found is null; y += 12)
        {
            for (short x = 120; x < 520 && found is null; x += 12)
            {
                Turn(game, frame++, x, y);
                hub = game.Town!.Hub;
                if (hub.View.Spot is { Kind: TownSpotKind.Shop, Number: 4 or 10 or 13 })
                {
                    found = (x, y);
                }
            }
        }
        Assert.True(found is not null, "no town hall, magic shop or temple in view 18 of Valeia");
        Turn(game, frame, found!.Value.X, found.Value.Y, Click);
        Assert.NotNull(game.Town);
        Assert.Equal(GameStage.TownHub, game.Town!.Hub.Stage);
        Assert.Contains(game.TownAsked, asked => asked.StartsWith("stage ", StringComparison.Ordinal));
    }
}
