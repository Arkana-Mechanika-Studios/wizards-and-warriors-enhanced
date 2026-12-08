using WW.Content.Saves;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.World;
using WW.TestSupport;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>Compares live prop selection and the file payload with original saves, including populated blocks.</summary>
public sealed class SegmentPropTests
{
    private static byte[] Block(byte[] file, int header, int size)
    {
        var start = BitConverter.ToInt32(file, header * sizeof(int));
        var count = BitConverter.ToInt32(file, (header + 1) * sizeof(int));
        return file.AsSpan(start, size * count).ToArray();
    }

    [Theory]
    [InlineData("crypt-game00", 0, 27)]
    [InlineData("lastparty-game00", 8, 32)]
    [InlineData("treeend-game03", 4, 16)]
    public void LiveWorldWritesTheOriginalSwitchAndTrapBytes(string fixture, int switches, int traps)
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The segment byte comparison needs WW_GAME_DIR.");
            return;
        }
        var path = Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", fixture + ".sav"));
        if (!File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", $"The segment byte comparison needs {fixture}.sav.");
            return;
        }
        var file = File.ReadAllBytes(path);
        var save = SaveGameReader.Parse(file);
        var original = GameArchive.OfSave(file).File(GameArchive.SegmentFile(save.Spoke))!;
        var world = new WalkGame(LevelLoader.Load(save, new FolderGameFiles(folder))).World;
        var written = SegmentWriter.Write(LevelArchive.Segment(world, save.Segment!));
        Assert.Equal(switches * 12, Block(original, 0, 12).Length);
        Assert.Equal(traps * 10, Block(original, 2, 10).Length);
        Assert.Equal(Block(original, 0, 12), Block(written, 0, 12));
        Assert.Equal(Block(original, 2, 10), Block(written, 2, 10));
    }

    [Fact]
    public void ChangedPropsAreSelectedInTableOrderWithTheirOriginalIdsAndLowFrameWords()
    {
        var objects = new ObjectWorld();
        var body = objects.TerrainObjects[7] = new WorldObject { Frame = 65536 };
        body.CreatePolygonGroups(5, container: false);
        body.SetPolygonGroup(4, 1);
        var ids = new ObjectIds([0], [0, 7, 11, 7]);
        var world = new EventWorld(null!, null!, new CreatureTable(), objects, ids, null!)
        {
            Switches = [new(), new() { ObjectId = 3 }, new() { ObjectId = 2 }, new() { ObjectId = 1 }],
        };
        Trap[] traps = [new() { ObjectId = 1 }, new() { ObjectId = 2 }];
        Assert.Empty(SegmentProps.Switches(world));
        Assert.Equal(new SavedTrapProp(1, 0, 1), Assert.Single(SegmentProps.Traps(world, traps)));
        body.SetPolygonGroup(1, 7);
        body.SetPolygonGroup(3, 2);
        Assert.Empty(SegmentProps.Traps(world, traps));
        body.Frame = 65535;
        var switches = SegmentProps.Switches(world).ToArray();
        Assert.Equal(new[] { 3, 1 }, switches.Select(s => s.ObjectId));
        Assert.All(switches, s =>
        {
            Assert.Equal((short)-1, s.Frame);
            Assert.Equal((short)1, s.HidesPolygons);
            Assert.Equal(new byte[] { 0, 7, 0, 2 }, s.Hidden);
        });
        Assert.Equal(new SavedTrapProp(1, -1, 0), Assert.Single(SegmentProps.Traps(world, traps)));
    }
}
