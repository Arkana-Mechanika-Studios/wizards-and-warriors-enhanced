using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>A creature whose thrown weapon left its hand grows it back when its action ends: the thrown kind (+0xFC) cleared, the weapon's object in the empty hand.</summary>
// new: test of WalkFightSeams.RegrowItem (RegrowAttachItem_ as CheckModeAnim_ calls it) over the items' AttachmentRegrowth
public sealed class RegrowItemTests
{
    [Fact]
    public void AThrownWeaponGrowsBackInTheEmptyHand()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var world = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game))).World;
        var kinds = world.Inventory.Kinds;
        // a weapon kind the rule takes back (a weapon with the flag the rule asks), not a thrusting one: it goes in the weapon place
        var kind = Enumerable.Range(1, kinds.Count - 1).First(k => kinds[k].Category == ItemKind.Weapon && (kinds[k].Flags & ItemKind.Enchanted) != 0
            && (kinds[k].Flags & ItemKind.Thrusts) == 0);
        // the level's first creature (not a member) whose body has a weapon place, and that place empty
        var mon = Enumerable.Range(CreatureTable.PartySlots, CreatureTable.Slots - CreatureTable.PartySlots).First(m =>
            world.World.CreatureObjects.GetValueOrDefault(m) is { } body && body.Parts.Length > CreatureAttachments.WeaponPlace && body.Parts[CreatureAttachments.WeaponPlace] is null);
        world.Creatures[mon].ThrownWord = kind;
        world.FightSeams.RegrowItem(mon);
        Assert.Equal(0, world.Creatures[mon].ThrownWord);
        Assert.False(world.ItemObjects.Attachments.Empty(mon, CreatureAttachments.WeaponPlace));
    }
}
