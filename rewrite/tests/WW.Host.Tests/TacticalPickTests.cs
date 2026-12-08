using WW.TestSupport;
using System.Numerics;
using WW.Host.Sdl;
using WW.Host.Sdl.Gpu;

namespace WW.Host.Tests;

/// <summary>
/// The tactical pick (a registered difference): in the overhead and behind-and-above views a click picks what is under the cursor
/// in the view shown. On the GPU (<c>--tactical-pick</c>): from above, the pick hits a creature, an item and a door where the party's own view has something else or
/// nothing there, and their clicks act: the spider becomes the frame's target and the fight starts, the item is picked up, the town gate's switch takes the party into
/// the town. The party's view and free flight pick as the game does.
/// </summary>
// new: no original counterpart; the tactical pick's tests
public sealed class TacticalPickTests
{
    private const string NextToTheSpider = "91970,2200,36300,512";

    /// <summary>Only the overhead and behind views are tactical.</summary>
    [Fact]
    public void OnlyTheTacticalViewsPickInTheirOwnView()
    {
        var camera = new DebugCamera();
        var party = new ViewPoint(Vector3.Zero, DebugCamera.Axes(0f, 0f), 2f);
        Assert.False(camera.IsTactical);
        foreach (var (mode, tactical) in new[] { (CameraMode.Free, false), (CameraMode.Overhead, true), (CameraMode.Behind, true) })
        {
            camera.Select(mode, party);
            Assert.Equal(tactical, camera.IsTactical);
            camera.Select(mode, party);                 // the mode's own key goes back to the party's view
            Assert.False(camera.IsTactical);
        }
    }

    /// <summary>From above, the tactical pick hits the spider, a dropped item and the town gate's door, and each click acts.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void FromAboveAClickHitsACreatureAnItemAndADoor()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the tactical pick needs WW_GAME_DIR and the fixture save");
            Console.WriteLine("NOT RUN: the tactical pick needs WW_GAME_DIR and the fixture save");
            return;
        }
        string[] Check(params string[] more) => ["--walk", "--save", save, "--game", game, "--tactical-pick", "overhead", .. more];
        var gate = HostProcess.Output("WW.Host.Sdl.dll", false, Check());
        if (gate.Contains("no GPU device", StringComparison.Ordinal))
        {
            Console.WriteLine("NOT RUN: the tactical pick needs a GPU device: " + gate);
            return;
        }
        var spider = HostProcess.Output("WW.Host.Sdl.dll", false, Check("--place", NextToTheSpider));
        // the party's own view has something else there or nothing
        Assert.Matches(@"(?m)^creature: expected 0000003E .* tactical 0000003E tag 2000003E HIT; classic (?!0000003E)\w{8}", spider);
        Assert.Matches(@"(?m)^click creature 0000003E \(tag 2000003E\): the frame's target 2000003E;", spider);
        Assert.Matches(@"(?m)^item: expected (\w{8}) .* tactical \1 tag 4\w{7} HIT; classic 40060001", gate);
        Assert.Matches(@"(?m)^click item \w{8} \(tag 4\w{7}\): .* items in the scene 1 -> 0;", gate);
        Assert.Matches(@"(?m)^door: expected 40060001 .* tactical 40060001 tag 80060001 HIT", gate);
        Assert.Matches(@"(?m)^click door 40060001 \(tag 80060001\): the frame's target 80060001; .* switches on \d+ -> 1; screen TownHub;", gate);
    }
}
