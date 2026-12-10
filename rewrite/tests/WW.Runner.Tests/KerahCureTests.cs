using WW.Core.Creatures;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// Kerah's cure (row C4, "the game crashes when Kerah is given the Holy Water"): from the made save r3-c4-cure (level 12, Kerah at her plea, flags 1 = 5 and
/// 2 = 1, Holy Water in a member's pack), the water handed to her runs her script's cure (NPC 72, L0291): it sets world state 12,40, which opens the second
/// chamber's doors (trigger T61), and she leaves (LEAVE: she starts to vanish) with no fault while the walk goes on. No crash in the rewrite.
/// </summary>
// new: tests ItemDeeds.GiveItem, NpcTrade and NpcMachine.Leave through the walk (OpGiveItem_, combat.c)
public sealed class KerahCureTests
{
    private const int Kerah = 72, HolyWater = 226, CuredState = 40, Frames = 1500;

    [Fact]
    public void TheHolyWaterCuresKerahAndSheLeaves()
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The cure needs WW_GAME_DIR.");
            return;
        }
        var path = Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "made-r3-c4-cure.sav"));
        if (!File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The cure needs made-r3-c4-cure.sav.");
            return;
        }
        var game = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(folder)));
        var world = game.World;
        var events = world.Events!;
        Assert.Equal(12, events.World.States.Spoke);
        Assert.Equal(0, events.World.States[CuredState]);
        var kerah = Enumerable.Range(0, world.Creatures.Count).Single(i => world.Creatures[i] is { InUse: not 0, Mind.Number: Kerah });
        var (member, slot) = world.World.Party.SelectMany(m => world.Inventory.Members[m]!.Items.Select((it, s) => (m, s, it.Id)))
            .Where(t => t.Id == HolyWater).Select(t => (t.m, t.s)).First();
        var giver = world.Creatures[member];
        giver.CurrentItem = slot;
        giver.Action = CreatureAction.Ready;
        world.Items.Deeds.GiveItem(member, kerah, kerah);
        for (uint f = 1; f < Frames && (events.World.States[CuredState] == 0 || !Leaving(world.Creatures[kerah])); f++)
        {
            game.Frame(new HostApi.FrameInput(f, 45, 0, 320, 200, 0));
        }
        Assert.Equal(1, events.World.States[CuredState]);
        Assert.True(Leaving(world.Creatures[kerah]));
        Assert.Empty(world.Inventory.Members[member]!.Items.Where((it, s) => s == slot && it.Id == HolyWater));
    }

    // LEAVE: the NPC's run ends and its creature starts to vanish (NpcConversation's leaving)
    private static bool Leaving(WW.Core.Physics.Creature c) => (c.AiFlags & (CreatureFlags.VanishStarted | CreatureFlags.Gone)) != 0;
}
