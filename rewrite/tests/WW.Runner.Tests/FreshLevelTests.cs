using WW.Content.Saves;
using WW.Core.Events;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>A level never visited (no segment) is built from its own files (LoadSpokeSegment_ when SegRead_Segment_ answers -1).</summary>
public sealed class FreshLevelTests
{
    // the chamber's lever (trigger 8 of level 0): segment 1, BSP 1, switch 21 with status 1, bound area 4
    private static readonly SegmentRequest IntoTheCrypt = new(1, 1, 21, 1, 4);
    private const int FirstCreature = 6;

    private static (string Folder, byte[] Save)? Fixture(string name)
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The fresh levels need WW_GAME_DIR.");
            return null;
        }
        var path = Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", name + ".sav"));
        if (!File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", $"The fresh levels need {name}.sav.");
            return null;
        }
        return (folder, File.ReadAllBytes(path));
    }

    /// <summary>
    /// Every level but the town's start (level 0) is built fresh from save100-game00's party: the world is made, its creatures entered from slot 6 on, each
    /// in use with a body, the events' tables in place, and a hundred frames run.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void EveryLevelIsBuiltFromItsOwnFiles()
    {
        if (Fixture("save100-game00") is not var (folder, bytes))
        {
            return;
        }
        var files = new FolderGameFiles(folder);
        var save = SaveGameReader.Parse(bytes);
        foreach (var spoke in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 })
        {
            var start = LevelLoader.Load(save with { Spoke = spoke, Segment = null }, files);
            Assert.NotNull(start.Game.FreshEntries);
            var game = new WalkGame(start);
            var world = game.World;
            var creatures = start.Game.FreshEntries!.Count(e => e.Creature is not null);
            Assert.True(world.Creatures.Count >= FirstCreature + creatures, $"level {spoke}: {world.Creatures.Count} slots for {creatures} creatures");
            for (var slot = FirstCreature; slot < FirstCreature + creatures; slot++)
            {
                Assert.True(world.Creatures[slot].InUse != 0 && world.World.CreatureObjects.ContainsKey(slot), $"level {spoke}, creature {slot}");
            }
            Assert.NotNull(world.Events);
            for (uint f = 1; f <= 100; f++)
            {
                game.Frame(new FrameInput(f, 45, 0, 320, 200, 0));
            }
        }
    }

    /// <summary>
    /// The chamber's lever from firstvisit-game01 (whose archive holds no segment for level 1) takes the party into the crypt built fresh: its 53 creatures
    /// in slots 6 to 58, and, on the way back, the crypt written over the segment its lists left.
    /// </summary>
    [Fact]
    public void ASegmentChangeEntersALevelNeverVisited()
    {
        if (Fixture("firstvisit-game01") is not var (folder, bytes))
        {
            return;
        }
        var game = new WalkGame(LevelLoader.LoadSave(bytes, new FolderGameFiles(folder)));
        Assert.Null(game.Folder.Segment(1));
        game.World.Events!.DeedState.Segment = IntoTheCrypt;
        game.Frame(new FrameInput(1, 45, 0, 320, 200, 0));
        var crypt = game.World;
        Assert.Equal(1, crypt.Events!.World.States.Spoke);
        Assert.Equal(FirstCreature + 53, crypt.Creatures.Count);
        Assert.All(Enumerable.Range(FirstCreature, 53), s => Assert.NotEqual(0, crypt.Creatures[s].InUse));
        crypt.Events.DeedState.Segment = new SegmentRequest(0, 0, 1, 0, 1);
        game.Frame(new FrameInput(2, 45, 0, 320, 200, 0));
        Assert.NotSame(crypt, game.World);
        var written = SegmentReader.Parse(game.Folder.Segment(1)!);
        Assert.True(written.Creatures.Count >= 53, $"{written.Creatures.Count} creatures written");
    }
}
