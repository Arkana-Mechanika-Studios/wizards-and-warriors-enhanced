using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>An event's item conversion keeps the item in its slot as the new kind, made whole with one charge (<c>ProcMsgI2ITEM_</c>).</summary>
public sealed class ItemConversionTests
{
    [Fact]
    public void AConvertedItemStaysInItsSlotAsTheNewKind()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game));
        var world = new WalkGame(start).World;
        var member = world.Inventory.Members[0]!;
        var slot = Enumerable.Range(0, 56).First(s => member.Items[s].Id != 0);
        var before = member.Items[slot].Id;
        var newKind = Enumerable.Range(1, start.Game.ItemKinds.Count - 1).First(k => k != before && start.Game.ItemKinds[k].Category == WW.Core.Fight.ItemKind.Weapon);
        var others = Enumerable.Range(0, 56).Select(s => member.Items[s].Id).ToArray();
        world.EventDeeds!.ChangeItem(0, slot, newKind);
        Assert.Equal(newKind, member.Items[slot].Id);
        Assert.Equal(1, member.Items[slot].Charges);
        // no other slot is touched, and nothing is given in a free slot
        for (var s = 0; s < 56; s++)
        {
            Assert.Equal(s == slot ? newKind : others[s], member.Items[s].Id);
        }
    }
}
