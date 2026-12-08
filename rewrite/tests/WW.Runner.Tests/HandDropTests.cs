using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>An object let go from a hand (the drop deed) is listed in the world's purge list as <c>ATQCheck_</c> lists it.</summary>
public sealed class HandDropTests
{
    [Fact]
    public void ADroppedHandObjectJoinsThePurgeList()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game));
        var kinds = start.Game.ItemKinds;
        var kind = Enumerable.Range(0, kinds.Count).First(k => kinds[k].Category == ItemKind.Weapon && kinds[k].Model > 0 && kinds[k].Model < 0xF0 && (kinds[k].Flags & ItemKind.Bound) == 0);
        var world = new WalkGame(start).World;
        world.ItemObjects.Attachments.Hang(0, CreatureAttachments.WeaponPlace, kind);
        Assert.NotNull(world.World.CreatureObjects[0].Parts[CreatureAttachments.WeaponPlace]);
        var before = world.Items!.World.List.Count(slot => slot >= 0);
        world.FightSeams.DropFromHand(0, CreatureAttachments.WeaponPlace);
        Assert.Null(world.World.CreatureObjects[0].Parts[CreatureAttachments.WeaponPlace]);
        Assert.Equal(before + 1, world.Items.World.List.Count(slot => slot >= 0));
    }

    /// <summary>
    /// An object that leaves the world frees its entries of the purge list (<c>DeleteTerrObject_</c>'s last loop), and the next object listed takes the first
    /// free entry: the order the playthrough's save holds its fallen arrows in.
    /// </summary>
    [Fact]
    public void AnObjectThatLeavesTheWorldFreesItsPurgeListEntry()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game));
        var kinds = start.Game.ItemKinds;
        var kind = Enumerable.Range(0, kinds.Count).First(k => kinds[k].Category == ItemKind.Weapon && kinds[k].Model > 0 && kinds[k].Model < 0xF0 && (kinds[k].Flags & ItemKind.Bound) == 0);
        var world = new WalkGame(start).World;
        var list = world.Items!.World.List;
        int Drop()
        {
            world.ItemObjects.Attachments.Hang(0, CreatureAttachments.WeaponPlace, kind);
            var listed = list.ToArray();
            world.FightSeams.DropFromHand(0, CreatureAttachments.WeaponPlace);
            return Enumerable.Range(0, list.Length).Single(i => list[i] != listed[i]);
        }
        var first = Drop();
        var second = Drop();
        var slot = list[first];
        world.ItemObjects.Remove(slot);
        Assert.DoesNotContain(slot, list);
        Assert.Equal(-1, list[first]);
        Assert.Equal(first, Drop());
        Assert.NotEqual(-1, list[second]);
    }
}
