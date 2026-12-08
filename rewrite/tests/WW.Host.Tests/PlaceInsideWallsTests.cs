using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// Sliver 1: the thin dark slivers Readme 2 saw standing in the air were pictures from inside a forest's walls (<c>--place</c> on a
/// tile whose halves are flagged: the walls and the canopy are drawn from outside only, so the view sees through them). The walk's <c>--place</c> now says
/// so; on open ground it says nothing.
/// </summary>
// new: no original counterpart; the host's viewing aid
public sealed class PlaceInsideWallsTests
{
    [Fact]
    public void APlaceInsideAForestsWallsIsSaid()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: APlaceInsideAForestsWallsIsSaid needs WW_GAME_DIR and the fixture save");
            Console.WriteLine("NOT RUN: APlaceInsideAForestsWallsIsSaid needs WW_GAME_DIR and the fixture save");
            return;
        }
        // --list-buildings ends the walk before anything is drawn
        string Walk(string place) => HostProcess.Output("WW.Host.Sdl.dll", true, "--walk", "--save", save, "--game", game, "--place", place, "--list-buildings");
        Assert.Contains("--place: 225000,130000 is inside walls (tile flags 0x0F)", Walk("225000,0,130000,0"), StringComparison.Ordinal);
        Assert.DoesNotContain("inside walls", Walk("218329,0,82967,0"), StringComparison.Ordinal);
    }
}
