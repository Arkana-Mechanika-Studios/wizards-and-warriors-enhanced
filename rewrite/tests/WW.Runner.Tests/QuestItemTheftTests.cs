using WW.Content.Saves;
using WW.Core.Creatures;
using WW.Core.Scripts;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// G27, fixed in both modes: a thief never takes a quest item from a member. The quest kinds are the kinds' quest flag (bit 0) and
/// what the NPCs' and guildmasters' scripts take or wait for; the game's own scripts give the Toad's Potion (253), the Ring of Saints (851) and the rest.
/// The walk on the fixture save100-game00: a creature set beside member 0, its sleight made sure, the member's pack filled with one kind.
/// </summary>
public sealed class QuestItemTheftTests
{
    private const int ToadsPotion = 253, RingOfSaints = 851, MonksWard = 853, DragonArrow = 256, CopperKey = 66, LongSword = 24, PackSlots = 56;

    private static WalkGame? Walk()
    {
        var game = WalkGameTests.GameFolder();
        if (game is null || TestSettings.SaveFile(game) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game)));
    }

    [Fact]
    public void TheScriptsAndTheFlagGiveTheQuestKinds()
    {
        if (Walk() is not { } walk)
        {
            return;
        }
        var quest = walk.World.Deeds.Theft.QuestItems!;
        Assert.All(new[] { ToadsPotion, RingOfSaints, MonksWard, DragonArrow }, k => Assert.Contains(k, quest.Taken));
        Assert.True(quest.Is(CopperKey), "the copper key (flag 1) is no quest item");
        Assert.False(quest.Is(LongSword), "a long sword is a quest item");
        Assert.Same(quest, walk.World.Npcs.Trade.QuestItems);           // the NPCs keep the same quest gifts out of their sale lists (switch X3)
    }

    // how many of member 0's pack items of kind are left after attempts by a creature beside it
    private static int LeftAfterThefts(WalkGame walk, int kind, int attempts)
    {
        var world = walk.World;
        var member = world.Inventory.Members[0]!;
        for (var s = 0; s < PackSlots; s++)
        {
            member.Items[s].Id = (short)kind;
            member.Items[s].Flags = 0;
        }
        var thief = Enumerable.Range(CreatureTable.PartySlots, CreatureTable.Slots - CreatureTable.PartySlots)
            .First(c => world.Creatures[c].InUse != 0 && world.Creatures[c].DeathState == 0 && world.World.CreatureObjects.ContainsKey(c));
        world.World.CreatureObjects[thief].SetCollisionBase(world.World.CreatureObjects[0].CollisionBase);
        for (var n = 0; n < attempts; n++)
        {
            world.Creatures[thief].Sleight = 500;
            world.Creatures[thief].Loot.AsSpan().Clear();
            world.Deeds.Theft.Steal(thief, 0);
        }
        return Enumerable.Range(0, PackSlots).Count(s => member.Items[s].Id == kind);
    }

    [Fact]
    public void AThiefNeverTakesAQuestItem_OtherItemsAreStillStolen()
    {
        if (Walk() is not { } walk)
        {
            return;
        }
        Assert.Equal(PackSlots, LeftAfterThefts(walk, ToadsPotion, 20));
        Assert.Equal(PackSlots, LeftAfterThefts(walk, RingOfSaints, 20));
        Assert.True(LeftAfterThefts(walk, LongSword, 20) < PackSlots, "a long sword was never stolen");
        // the original's test alone: the potion is taken
        walk.World.Deeds.Theft.QuestItems = null;
        Assert.True(LeftAfterThefts(walk, ToadsPotion, 20) < PackSlots, "the original's thief did not take the potion");
    }
}
