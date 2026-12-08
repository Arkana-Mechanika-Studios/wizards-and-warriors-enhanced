using WW.Content.Saves;
using WW.Core.World;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// Level 5 (the mines) built fresh: its buildings' ore piles are grouped by their records' byte 32 (AddPropToMineGrup_), and each group's items lie on piles of
/// the group drawn by the game's random (MakeMineGrup_): every item in its slot, of its kind, on a pile of its own group, no pile holding two of one group's items.
/// </summary>
// new: replaces nothing in the original; the walk's check of the mine groups
public sealed class MineGroupTests
{
    private const int MineLevel = 5;

    /// <summary>The mines' groups place their items on their own piles; the world runs with them.</summary>
    [Fact]
    public void TheMinesGroupsPlaceTheirItemsOnTheirPiles()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav"));
        if (folder is null || !File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the mines need WW_GAME_DIR and save100-game00.sav");
            return;
        }
        var save = SaveGameReader.Parse(File.ReadAllBytes(path));
        var start = LevelLoader.Load(save with { Spoke = MineLevel, Segment = null }, new FolderGameFiles(folder));
        var groups = start.Game.FreshEntries!.SelectMany(e => e.Mines).ToList();
        Assert.Contains(groups, g => g.Items.Count > 0);
        var game = new WalkGame(start);
        var world = game.World;
        foreach (var g in groups)
        {
            Assert.InRange(g.Items.Count, 0, g.PropSlots.Count);
            var piles = g.PropSlots.Select(s => world.World.TerrainObjects[s].Position).ToList();
            var used = new HashSet<int>();
            foreach (var (slot, kind, _) in g.Items)
            {
                Assert.True(world.ItemObjects.Exists(slot), $"item slot {slot}");
                Assert.Equal(kind, world.ItemObjects.Objects.Data[slot]);
                var at = world.ItemObjects.Body(slot)!.Position;
                var pile = piles.FindIndex(p => p.X == at.X && p.Z == at.Z);
                Assert.True(pile >= 0, $"item {slot} lies on one of its group's piles");
                Assert.True(used.Add(pile), $"item {slot}: its pile holds no other item of the group");
            }
        }
        for (uint f = 1; f <= 30; f++)
        {
            game.Frame(new FrameInput(f, 45, 0, 320, 200, -1));
        }
    }
}
