using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// An item dropped in the world keeps its 86-byte record in its object's extension (kind 2), and the level's segment keeps the extension as the original's
/// <c>SegWrite_ObjectData_</c> and <c>SegRead_ObjectData_</c> do: saved and loaded, the item lying there still has its charges, its condition and its name.
/// </summary>
// new: tests LevelArchive's and LevelContents' object extensions (SegmentObject.Instance, WithInstance)
public sealed class DroppedInstanceTests
{
    private const string LongPlay = "lastparty-game00.sav";

    [Fact]
    public void ADroppedItemKeepsItsRecordThroughASaveAndALoad()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", LongPlay));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: DroppedInstanceTests needs the game folder and fixtures/{LongPlay}");
            return;
        }
        var files = new FolderGameFiles(folder);
        var walk = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), files));
        var world = walk.World;
        var kind = (short)Enumerable.Range(1, world.Inventory.Kinds.Count - 1).First(k => world.Inventory.Kinds[k].Model > 0);
        var item = new InventoryItem { Id = kind, Charges = 1, Condition = 5 };
        "Named"u8.CopyTo(item.Name);
        var before = world.ItemObjects.Objects.Slots.Keys.ToHashSet();
        world.Requests.DropItem(kind, world.World.CreatureObjects[0].Position, item);
        var slot = Assert.Single(world.ItemObjects.Objects.Slots.Keys, s => !before.Contains(s));
        Assert.NotNull(world.ItemObjects.Objects[slot]!.KeptInstance);

        var bytes = walk.SaveFileNow("dropped", "");
        var saved = SaveGameReader.Parse(bytes).Segment!.Objects.Single(o => o.Index == slot);
        Assert.NotNull(saved.Instance);

        var loaded = new WalkGame(LevelLoader.LoadSave(bytes, files)).World;
        var kept = loaded.ItemObjects.Objects[slot]!.KeptInstance!;
        Assert.Equal((kind, 1, (short)5), (kept.Id, kept.Charges, kept.Condition));
        Assert.True(kept.SameMake(item));
    }

    /// <summary>
    /// A level's own item picked up is not written again (the original writes only the objects still in the world), and an item dropped into a freed slot
    /// is written as the dropped item, its kind and record.
    /// </summary>
    [Fact]
    public void AnItemTakenFromTheLevelStaysGoneAndADropInItsSlotIsTheDrop()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", LongPlay));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: DroppedInstanceTests needs the game folder and fixtures/{LongPlay}");
            return;
        }
        var files = new FolderGameFiles(folder);
        var save = File.ReadAllBytes(path);
        var levelItems = SaveGameReader.Parse(save).Segment!.Objects.Where(o => !o.IsProp).ToList();
        var walk = new WalkGame(LevelLoader.LoadSave(save, files));
        var world = walk.World;
        var taken = levelItems.First(o => world.ItemObjects.Objects.Slots.ContainsKey(o.Index));
        world.ItemObjects.Remove(taken.Index);
        var bytes = walk.SaveFileNow("taken", "");
        Assert.DoesNotContain(SaveGameReader.Parse(bytes).Segment!.Objects, o => o.Index == taken.Index);
        Assert.False(new WalkGame(LevelLoader.LoadSave(bytes, files)).World.ItemObjects.Objects.Slots.ContainsKey(taken.Index));

        // an item dropped and saved is the loaded game's own; taken up, its freed slot goes to the next drop, which is written as itself
        var kinds = world.Inventory.Kinds;
        var first = (short)Enumerable.Range(1, kinds.Count - 1).First(k => kinds[k].Model > 0);
        var second = (short)Enumerable.Range(first + 1, kinds.Count - first - 1).First(k => kinds[k].Model > 0);
        var slot = world.ItemObjects.Create(first, world.World.CreatureObjects[0].Position, default, false).Slot;
        var walkAgain = new WalkGame(LevelLoader.LoadSave(walk.SaveFileNow("first", ""), files));
        walkAgain.World.ItemObjects.Remove(slot);
        Assert.Equal(slot, walkAgain.World.ItemObjects.Create(second, walkAgain.World.World.CreatureObjects[0].Position, default, false).Slot);
        var written = SaveGameReader.Parse(walkAgain.SaveFileNow("second", "")).Segment!.Objects.Single(o => o.Index == slot);
        Assert.Equal(second, written.RecordId);
    }
}
