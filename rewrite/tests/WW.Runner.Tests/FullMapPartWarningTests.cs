using WW.Core.Automap;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// Original register 6.4: a full map part (128 markers) in the walk's map book gives the original's warning card
/// (D6WarnSpoke_ with journalstr[13]), not a sound; the book alone was tested with a stand-in action, this is the walk's wiring.
/// </summary>
public sealed class FullMapPartWarningTests
{
    private static readonly ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;

    private static void ClickAt(MapBook book, int x, int y)
    {
        book.Turn(new ScreenPointer(x, y, Click), 45);
        book.Turn(new ScreenPointer(x, y, ScreenButtons.None), 45);
    }

    [Fact]
    public void AFullPartInTheWalkGivesTheWarningCard()
    {
        var game = WalkGameTests.GameFolder();
        if (game is null || TestSettings.SaveFile(game) is not { } save100)
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture saves");
            return;
        }
        var walk = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(save100)!, "lastparty-game00.sav")), new FolderGameFiles(game)));
        walk.Frame(new FrameInput(1, 45, 0, 320, 200, 0));
        walk.OpenSheet(0, SheetBook.Map);
        var book = Assert.IsType<MapBook>(walk.Sheet!.Sheet.Current);
        var part = Assert.IsType<AutomapPart>(book.Part);
        for (var i = part.MarkerSlots.Count(m => m is not null); i < AutomapPart.Markers; i++)
        {
            Assert.True(part.AddMarker(i % part.Width, i / part.Width, 0, "") >= 0);
        }
        Assert.Null(walk.Question);
        // the red marker's button, then a place on the map: the part is full
        ClickAt(book, 378, 255);
        ClickAt(book, 230, 250);
        Assert.NotNull(walk.Question);
        Assert.False(string.IsNullOrEmpty(walk.Question!.Text));
    }
}
