using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// An item dropped in the world keeps its 86-byte record in its object's extension (kind 2), and the level's segment keeps the extension as the original's
/// <c>SegWrite_ObjectData_</c> and <c>SegRead_ObjectData_</c> do: saved and loaded, the item lying there still has its charges, its name and its pouch key
///.
/// </summary>
// new: tests LevelArchive's and LevelContents' object extensions (SegmentObject.Instance, WithInstance)
public sealed class DroppedInstanceTests
{
    private const string LongPlay = "lastparty-game00.sav";
    private const short PouchKind = 95;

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
        Assert.True(world.Inventory.Kinds[PouchKind].Model <= 0, "the pouch has a model now: drop the pouch itself");   // the data's pouch has none: it drops into nothing
        var kind = (short)Enumerable.Range(1, world.Inventory.Kinds.Count - 1).First(k => world.Inventory.Kinds[k].Model > 0);
        var pouch = new InventoryItem { Id = kind, Charges = 1, Condition = 5 };
        "Pouch"u8.CopyTo(pouch.Name);
        pouch.PouchKey = 7;
        var before = world.ItemObjects.Objects.Slots.Keys.ToHashSet();
        world.Requests.DropItem(kind, world.World.CreatureObjects[0].Position, pouch);
        var slot = Assert.Single(world.ItemObjects.Objects.Slots.Keys, s => !before.Contains(s));
        Assert.Equal(7u, world.ItemObjects.Objects[slot]!.KeptInstance!.PouchKey);

        var bytes = walk.SaveFileNow("dropped", "");
        var saved = SaveGameReader.Parse(bytes).Segment!.Objects.Single(o => o.Index == slot);
        Assert.Equal(7u, saved.Instance!.PouchKey);

        var loaded = new WalkGame(LevelLoader.LoadSave(bytes, files)).World;
        var kept = loaded.ItemObjects.Objects[slot]!.KeptInstance!;
        Assert.Equal((kind, 1, (short)5, 7u), (kept.Id, kept.Charges, kept.Condition, kept.PouchKey));
        Assert.True(kept.SameMake(pouch));
    }

    /// <summary>
    /// Switch 2.2.4 (Fixed): the Pouch, which has no model in the game's data, lies on the ground as the game's unused leather pack (item model 51), so a
    /// dropped pouch makes an object and is picked up again with what it holds (its key in the record, the contents in the game's extras). Classic keeps
    /// the data's model 0 (the first test: the pouch drops into nothing). A dropped pouch whose object leaves the world for good takes its contents along.
    /// </summary>
    [Fact]
    public void FixedDropsAPouchAsTheLeatherPackAndItComesBackWithWhatItHolds()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", LongPlay));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: DroppedInstanceTests needs the game folder and fixtures/{LongPlay}");
            return;
        }
        var bytes = File.ReadAllBytes(path);
        var files = new FolderGameFiles(folder);
        var start = LevelLoader.Load(SaveGameReader.Parse(bytes) with { GameRules = GameRules.Fixed }, files) with { SaveBytes = bytes };
        var walk = new WalkGame(start);
        var world = walk.World;
        Assert.Equal(51, world.Inventory.Kinds[PouchKind].Model);
        Assert.True(LevelLoader.Load(SaveGameReader.Parse(bytes), files).Game.ItemKinds[PouchKind].Model <= 0);

        // a pouch holding a potion (kind 8), dropped at the steered member's feet: an object with the pouch's record
        var pouches = walk.Folder.Extras.Pouches;
        var pouch = new InventoryItem { Id = PouchKind, Charges = 1 };
        pouches.Open(pouch).Add(new PouchItem(0, new InventoryItem { Id = 8, Charges = 1 }));
        var key = pouch.PouchKey;
        var member = world.Steered;
        var before = world.ItemObjects.Objects.Slots.Keys.ToHashSet();
        world.Requests.DropItem(PouchKind, world.Creatures[member].Position, pouch);
        var slot = Assert.Single(world.ItemObjects.Objects.Slots.Keys, s => !before.Contains(s));
        Assert.Equal(key, world.ItemObjects.Objects[slot]!.KeptInstance!.PouchKey);

        // picked up: the member's new pouch has the key and holds the potion again
        var record = world.Inventory.Members[member]!;
        world.Items.GetItem(member, slot, 0);
        Assert.False(world.ItemObjects.Exists(slot));
        var taken = Assert.Single(record.Items, i => i.Id == PouchKind && i.PouchKey == key);
        Assert.Equal(8, Assert.Single(world.Inventory.Inventory.Contents(taken)).Item.Id);

        // dropped again and gone from the world for good (the purge's removal): the save keeps no contents for it
        taken.Id = 0;
        before = world.ItemObjects.Objects.Slots.Keys.ToHashSet();
        world.Requests.DropItem(PouchKind, world.Creatures[member].Position, pouch);
        slot = Assert.Single(world.ItemObjects.Objects.Slots.Keys, s => !before.Contains(s));
        world.ItemObjects.Remove(slot);
        Assert.False(pouches.ByKey.ContainsKey(key));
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
