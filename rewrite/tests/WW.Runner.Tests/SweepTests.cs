using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Runner.Sweep;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>The sweep's own checks: what it found and what was fixed stays fixed.</summary>
// new: no original counterpart; a test of the headless sweep over the game copy
public sealed class SweepTests
{
    private static SweepContext? Context()
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The sweep needs WW_GAME_DIR.");
            return null;
        }
        var path = Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "roach-game01.sav"));
        if (!File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The sweep needs roach-game01.sav.");
            return null;
        }
        return new SweepContext(new FolderGameFiles(folder), File.ReadAllBytes(path), null, new SweepLog(_ => { }), (_, _) => false);
    }

    /// <summary>
    /// Level 2's triggers that release an object (RELEASEMONS) name a prop or an item in the editor's lists: the id gives a slot past the creature table, and the
    /// release does nothing instead of reading past it. The five triggers the sweep found fire without a throw.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ALevelTwoTriggerThatReleasesNoCreatureThrowsNothing()
    {
        if (Context() is not { } sweep)
        {
            return;
        }
        SweepScripts.Level(sweep, 2, [58, 74, 226, 229, 246]);
        Assert.DoesNotContain(sweep.Log.Rows, r => r.Outcome == "EXCEPTION");
    }

    /// <summary>
    /// A dropped item lies only when its kind has a model: PutItemInTheWorld_ makes no object for a kind whose model (+0x114) is 0 or less, so the Pouch (kind
    /// 95, no model) leaves the pack and is gone, as in the original; the creature attacks and the table's empty rows are the same. A kind with a model (kind 5) lies
    /// where it fell and a click picks it up again.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AnItemWithoutAModelDropsIntoNothingAndOneWithAModelIsPickedUpAgain()
    {
        if (Context() is not { } sweep)
        {
            return;
        }
        var arena = new SweepArena(sweep, -1);
        var world = arena.Game.World;
        var member = world.Inventory.Members[arena.Member]!;
        Assert.Equal(0, sweep.Start(0).Game.ItemKinds[Pouch].Model);
        Assert.Null(Drop(arena, member, Pouch));
        Assert.True(sweep.Start(0).Game.ItemKinds[WithModel].Model > 0);
        var lying = Drop(arena, member, WithModel)!;
        Assert.Equal(-1, Inventory.Find(member, WithModel));
        arena.Play.Use(arena.Game.Scene.MadeItemPick(lying.Slot));
        arena.Play.Frames(30);
        Assert.False(world.ItemObjects.Exists(lying.Slot));
        Assert.True(Inventory.Find(member, WithModel) >= 0);
    }

    /// <summary>
    /// A click on a lying item while the member flinches from a blow is ignored (ProcessAction_ takes a click only standing, walking or disarming), so the item
    /// stays; once the member stands again the same click picks it up. (The sweep's Heretic's Key stayed because the arena's creature, angered by the Holy
    /// Water before it, struck the member as it was clicked; the sweep now clicks again.)
    /// </summary>
    [Fact]
    public void AClickOnAnItemWhileTheMemberFlinchesIsIgnored()
    {
        if (Context() is not { } sweep)
        {
            return;
        }
        var arena = new SweepArena(sweep, -1);
        var world = arena.Game.World;
        var member = world.Inventory.Members[arena.Member]!;
        var lying = Drop(arena, member, WithModel)!;
        world.Creatures[arena.Member].Action = CreatureAction.Hurt;
        arena.Play.Use(arena.Game.Scene.MadeItemPick(lying.Slot));
        Assert.True(world.ItemObjects.Exists(lying.Slot));
        Assert.Equal(0, world.Motion.OrderType[arena.Member]);
        world.Creatures[arena.Member].Action = CreatureAction.Ready;
        arena.Play.Use(arena.Game.Scene.MadeItemPick(lying.Slot));
        arena.Play.Frames(30);
        Assert.False(world.ItemObjects.Exists(lying.Slot));
    }

    /// <summary>
    /// A flier made facing away from the party hovers and never decides (the original's rule: it asks to face its target before it fights, and a flier takes
    /// off first); made facing the party it attacks. The creature area made every kind facing away and counted fight lines only, so the bats, the Squix (special
    /// powers) and the casting spirits looked passive. Kind 300 is the cave bat, 171 a Squix, 14 a spirit that casts.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AFlierAndACasterMadeFacingThePartyAreSeenToStrike()
    {
        if (Context() is not { } sweep)
        {
            return;
        }
        foreach (var kind in new[] { 300, 171, 14 })
        {
            Assert.Null(SweepCreatures.Strikes(sweep, kind));
        }
    }

    /// <summary>A kind that does not strike says why: a scripted NPC (kind 2), an ambient critter (247), a mount or scenery (15), no attack in its record (352).</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AKindThatDoesNotStrikeGivesItsReason()
    {
        if (Context() is not { } sweep)
        {
            return;
        }
        Assert.Contains("scripted NPC", SweepCreatures.Strikes(sweep, 2));
        Assert.Contains("ambient critter", SweepCreatures.Strikes(sweep, 247));
        Assert.Contains("harmless", SweepCreatures.Strikes(sweep, 15));
        Assert.Contains("no attack in its record", SweepCreatures.Strikes(sweep, 352));
    }

    private const int Pouch = 95, WithModel = 5;

    // the item is given, dropped from the pack as a full pack drops it, and the frames run: the new object of its kind, or null
    private static Core.Composition.MadeItem? Drop(SweepArena arena, PartyMember member, int kind)
    {
        var world = arena.Game.World;
        var slot = world.Inventory.Inventory.GiveNew(member, kind);
        Assert.True(slot >= 0);
        var before = world.ItemObjects.Made.Select(m => m.Slot).ToHashSet();
        world.Inventory.DropInWorld(kind, arena.Member, false, member.Items[slot]);
        member.Items[slot] = new InventoryItem();
        arena.Play.Frames(30);
        return world.ItemObjects.Made.FirstOrDefault(m => m.Kind == kind && !before.Contains(m.Slot));
    }
}
