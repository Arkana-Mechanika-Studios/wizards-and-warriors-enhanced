using WW.TestSupport;
using WW.Content.Saves;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The tactical pick changes only which view the host picks in: the rules read the pick the same way whatever its source. The same
/// fight, with the same clicks on the spider, played with every pick marked classic and every pick marked tactical, gives the same per-frame hashes; and the classic
/// source is the default, so a host that never sets it (the replay, the headless host) is unchanged.
/// </summary>
// new: no original counterpart; the tactical pick's promise to the rules
public sealed class PickSourceTests
{
    private const int FrameMs = 33, Frames = 240, ClickEvery = 30;
    private const float SpiderX = 91970f, SpiderZ = 35391f;
    private const uint SpiderTag = 0x20000000 | 62;

    /// <summary>A frame input's pick source is classic unless a host says otherwise.</summary>
    [Fact]
    public void TheClassicSourceIsTheDefault() => Assert.Equal(PickSource.Classic, new FrameInput(0, FrameMs, 0, 0, 0, ScenePick.None).PickSource);

    /// <summary>The fight next to the spider, clicked every second: the same hashes frame by frame with the picks marked classic or tactical.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ThePickSourceIsNoInputOfTheRules()
    {
        var folder = WalkGameTests.GameFolder();
        var save = string.IsNullOrEmpty(folder) ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(folder) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: ThePickSourceIsNoInputOfTheRules needs WW_GAME_DIR and the fixture save");
            Console.WriteLine("NOT RUN: ThePickSourceIsNoInputOfTheRules needs WW_GAME_DIR and the fixture save");
            return;
        }
        var start = LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(folder));
        var classic = Play(start, PickSource.Classic);
        var tactical = Play(start, PickSource.Tactical);
        Assert.Equal(classic, tactical);
    }

    // the frames' hashes of the fight, every pick marked with `source`
    private static List<ulong> Play(WalkStart start, PickSource source)
    {
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + 909f, 512f]));
        var spider = Enumerable.Range(0, 40000).First(p => game.Scene.TagOf(p) == SpiderTag);
        var hashes = new List<ulong>();
        for (uint n = 0; n < Frames; n++)
        {
            var click = n % ClickEvery == ClickEvery / 2 ? WalkButtons.Use : WalkButtons.None;
            var output = game.Frame(new FrameInput(n, FrameMs, (ushort)click, 0, 0, spider) { PickSource = source });
            hashes.Add(FrameHasher.Hash(output));
        }
        return hashes;
    }
}
