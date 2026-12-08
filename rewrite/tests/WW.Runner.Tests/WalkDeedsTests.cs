using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Fight;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The deeds in the walk, from the fixture save: the walk builds them, the spell rows come from the EXE, and the spider fight still runs
/// through the composed seams. It proves the wiring runs; it does not prove a match with the original's frames.
/// </summary>
public sealed class WalkDeedsTests
{
    private const int FrameMs = 33;
    private const int Spider = 62;
    private const float SpiderX = 91970f, SpiderZ = 35391f;
    private const short FullHitPoints = 9999;      // the fixture's party is a test party
    private const int SpellRows = 105;
    private const short StoneSpellId = 1;

    private static WalkStart? Load()
    {
        var game = WalkGameTests.GameFolder();
        var save = Environment.GetEnvironmentVariable("WW_SAVE_FILE") is { Length: > 0 } named ? named : string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game));
    }

    /// <summary>The walk builds the deeds, and the 105 spell rows are read from the EXE with plausible levels.</summary>
    [Fact]
    public void TheWalkBuildsTheDeedsWithTheSpellRows()
    {
        if (Load() is not { } start)
        {
            return;
        }
        Assert.Equal(SpellRows, start.Game.Spells.Count);
        Assert.All(start.Game.Spells, s => Assert.InRange(s.Level, 1, 7));
        Assert.Contains(start.Game.Spells, s => s.Id == StoneSpellId);
        Assert.Equal(SpellRows, start.Game.Spells.Select(s => s.Id).Distinct().Count());
        var game = new WalkGame(start);
        Assert.NotNull(game.World.Deeds);
        Assert.NotNull(game.World.Deeds.Collide);
    }

    /// <summary>The spider of the spider-fight test, next to member 0: 900 frames with the deeds wired run without a throw and the member is still hurt.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheSpiderFightRunsThroughTheDeeds()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + 909f, 512f]));
        for (var n = 0; n < 900; n++)
        {
            game.Frame(new FrameInput((uint)n, FrameMs, 0, 0, 0, -1));
        }
        Assert.True(game.World.Creatures[0].HitPoints < FullHitPoints, "member 0 was not hurt");
    }
}
