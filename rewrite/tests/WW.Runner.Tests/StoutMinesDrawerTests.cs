using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The Stout Mines' re-entry (repro-3.md, D-S2; switch D-S2, data-protecting, both presets): from the made save r3-s2-reentry (level 3, state 3,30 = 1 as for
/// a party that left the mines another way, standing at the level-3 drawer), the writ put in the drawer (switch W10, state 24) clears state 30, so the guard
/// (NPC 14) checks the party and opens the shaft instead of saying "Some 'o yer friends are still outside..." for good. The writ he gives back is made as
/// found, as the original's (repro-2.md: flags 0x4 before, 0x0 after the drawer in the original's run), and the writ
/// put in the drawer is used up, so the party holds one writ, not two (row "writ doubles").
/// </summary>
// new: tests SwitchHits.LetBackIntoTheMines and WalkEvents.TellSlotEmptied through the walk's events (HitTheSwitch_, events.c)
public sealed class StoutMinesDrawerTests
{
    private const int DrawerSwitch = 10, DrawerState = 24, InsideState = 30, Writ = 166, PerBsp = 100000;

    [Fact]
    public void TheWritInTheLevelThreeDrawerClearsInside()
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The drawer needs WW_GAME_DIR.");
            return;
        }
        var path = Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "made-r3-s2-reentry.sav"));
        if (!File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The drawer needs made-r3-s2-reentry.sav.");
            return;
        }
        var game = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(folder)));
        var events = game.World.Events!;
        Assert.Equal(3, events.World.States.Spoke);
        Assert.Equal(1, events.World.States[InsideState]);
        var member = game.World.World.Party[0];
        var pack = game.World.Inventory.Members[member]!.Items;
        var slot = Array.FindIndex(pack, i => i.Id == Writ);
        if (slot < 0)
        {
            slot = Array.FindIndex(pack, i => i.Id == 0);
            pack[slot].Id = Writ;
        }
        var sw = events.World.Switches[DrawerSwitch];
        Assert.Equal((short)DrawerState, sw.Target);
        var key = sw.IsEntity == 1
            ? WW.Core.Events.SwitchHits.EntityKey | (uint)(sw.ObjectId / PerBsp) << 16 | (uint)(sw.ObjectId % PerBsp)
            : unchecked((uint)events.World.Ids.Tag(sw.ObjectId));
        events.HitTheSwitch(member, key, slot, 0);
        // the drawer uses the writ up (flag 0x02; ProcMsgZEROINVITEM_ in single play): it was kept, so the guard's writ made two
        Assert.DoesNotContain(game.World.World.Party.SelectMany(m => game.World.Inventory.Members[m]!.Items), i => i.Id == Writ);
        Assert.Equal(1, events.World.States[DrawerState]);
        Assert.Equal(0, events.World.States[InsideState]);
        // the guard's script (polling the drawer each second) finds the whole party at the drawer, opens the shaft and marks the party inside again (L0089),
        // giving the writ back by GIVEITEM 166 as the original does: made as found (NetMsg_GIVEITEMTOPC_ with no instance), so not identified (flags 0)
        for (uint f = 1; f < MostFrames && events.World.States[InsideState] == 0; f++)
        {
            game.Frame(new HostApi.FrameInput(f, 45, 0, 320, 200, 0));
        }
        Assert.Equal(1, events.World.States[InsideState]);
        var writ = game.World.World.Party.SelectMany(m => game.World.Inventory.Members[m]!.Items).Single(i => i.Id == Writ);
        Assert.Equal(0, writ.Flags);
    }

    private const uint MostFrames = 3000;
}
