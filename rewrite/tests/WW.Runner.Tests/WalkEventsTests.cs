using WW.TestSupport;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Events;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The event chain in the walk, from the fixture save (spoke 0): the level's tables and the save's state loaded, a bound area opening the crypt's double door,
/// a held creature rising when the party comes near. It proves the ported chain runs in the walk; it does not prove a match with the original's frames.
/// </summary>
public sealed class WalkEventsTests
{
    private const int FrameMs = 33;
    private const int HeldAction = 13;

    // B5 of D6BOUN00: BSP 0's box that sets world state 4 when a party slot stands in it; T6 then opens BSP 0's double door 10 / 11 unless state 3 is set
    private const int CryptBsp = 0, DoorA = 10, DoorB = 11, CryptState = 4;
    private static readonly Vec3 InsideB5 = new(-48640f, 2048f, -47616f);

    private static WalkStart? Start()
    {
        var game = WalkGameTests.GameFolder();
        var save = Environment.GetEnvironmentVariable("WW_SAVE_FILE");
        save = !string.IsNullOrEmpty(save) ? save : string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game));
    }

    private static void Run(WalkGame game, int frames, ushort buttons = 0)
    {
        for (var n = 0; n < frames; n++)
        {
            game.Frame(new FrameInput((uint)n, FrameMs, buttons, 0, 0, -1));
        }
    }

    /// <summary>The start holds spoke 0's tables with the save's state over them, the 15 held creatures and every BSP's door table.</summary>
    [Fact]
    public void TheLevelsEventsAreLoaded()
    {
        if (Start() is not { Game.Events: { } events } start)
        {
            return;
        }
        Assert.Equal(89, events.Triggers.Length);
        Assert.Equal(63, events.BoundAreas.Length);
        Assert.Equal(10, events.Switches.Length);
        Assert.Equal(15, events.Holds.Count);
        Assert.Equal(start.Level.Areas.Count, events.Doors.Count);
        Assert.True(events.Doors[CryptBsp].Lookup[DoorA] >= 0 && events.Doors[CryptBsp].Lookup[DoorB] >= 0, "the crypt's double door is not in BSP 0's table");
        // trigger 45 fired before the save and stays disarmed
        Assert.Equal(0, events.Triggers[45].Armed);
        var game = new WalkGame(start);
        Run(game, 30);
        Assert.DoesNotContain(game.World.Events!.World.Queue.Events, e => e.Active);
    }

    /// <summary>The party set down in bound area 5: state 4 goes up, trigger 6 queues the double door, and the door's two models slide open frame by frame to their ends.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ABoundAreaOpensTheCryptsDoubleDoor()
    {
        if (Start() is not { } start)
        {
            return;
        }
        var origin = start.Level.Areas[CryptBsp].Offset;
        var at = new Vec3(origin.X + InsideB5.X, origin.Y + InsideB5.Y, origin.Z + InsideB5.Z);
        var game = new WalkGame(LevelLoader.Placed(start, [at.X, at.Y, at.Z, 0f]));
        var events = game.World.Events!;
        var doors = events.World.Code;
        var bsp = start.Game.Events!.Doors[CryptBsp];
        var a = bsp.Entities[bsp.Lookup[DoorA]];
        var b = bsp.Entities[bsp.Lookup[DoorB]];
        float Track(BspEntity e) => e.Axis switch { 0 => bsp.Models[e.Model].Origin.X, 1 => bsp.Models[e.Model].Origin.Y, _ => bsp.Models[e.Model].Origin.Z };
        Assert.Equal(0f, Track(a));
        Run(game, 3);
        Assert.Equal(1, events.World.States[CryptState]);
        Assert.Contains(events.World.Queue.Events, e => e.Active);
        var before = Track(a);
        Run(game, 10);
        Assert.NotEqual(before, Track(a));
        Run(game, 600);
        Assert.Equal(a.MaxMove, Track(a));
        Assert.Equal(b.MaxMove, Track(b));
        Assert.DoesNotContain(events.World.Queue.Events, e => e.Active);
        Assert.NotNull(doors);
        // the scene hands the host both door models where the collision has them, in world units (the open door is drawn open)
        var moved = game.Frame(new FrameInput(700, FrameMs, 0, 0, 0, -1)).Scene.ModelSpan.ToArray();
        foreach (var e in new[] { a, b })
        {
            var m = Assert.Single(moved, x => x.BspId == CryptBsp && x.Model == e.Model);
            var shift = e.Axis switch { 0 => m.Offset.X, 1 => m.Offset.Y, _ => m.Offset.Z };
            Assert.Equal(e.MaxMove * 16f, shift);
        }
    }

    /// <summary>
    /// GOTOBSP: bound area 19 lies in BSP 4 and fires trigger 20, whose routine is GOTOBSP 5, 137, 120 (BSP 5 is a copy of BSP 4, 17,408 further west). A member standing
    /// in it is moved by the two origins' difference into BSP 5 (TranslateToBSP_). Its path words (nav points 137 and 120) are the function
    /// test's: the steered party clears them again in the frames after.
    /// </summary>
    [Fact]
    public void AGotoBspMovesThePartyIntoTheOtherBsp()
    {
        if (Start() is not { Game.Events: { } loaded } start)
        {
            return;
        }
        const int From = 4, Into = 5, Bound = 19;
        const float FrameMove = 64f;
        var box = loaded.BoundAreas[Bound];
        Assert.Equal(20, box.Trigger);
        var at = new Vec3(249400f, -4400f, (box.Min.Z + box.Max.Z) / 2);
        Assert.Equal(From, start.Level.Interiors.AreaAt(at));
        var shift = start.Level.Areas[Into].Offset.X - start.Level.Areas[From].Offset.X;
        var game = new WalkGame(LevelLoader.Placed(start, [at.X, at.Y, at.Z, 0f]));
        var events = game.World.Events!;
        Run(game, 4);
        var moved = events.Slots.Where(slot => start.Level.Interiors.AreaAt(game.World.Creatures[slot].Position) == Into).ToList();
        Assert.NotEmpty(moved);
        foreach (var slot in moved)
        {
            var c = game.World.Creatures[slot];
            Assert.InRange(c.Position.X, at.X + shift - 1100f, at.X + shift + 1100f);
            // the object follows its creature, moved by its animation's frame (SetMonsterGraphObject_'s root motion)
            Assert.InRange(game.World.World.CreatureObjects[slot].Position.X, c.Position.X - FrameMove, c.Position.X + FrameMove);
        }
        Assert.DoesNotContain(events.NotDone, i => i.Opcode is EventOp.GotoBsp or EventOp.GotoBspTerrain);
    }

    /// <summary>
    /// A click on a gate's switch: switch 5 is BSP 6's entity 1 and runs trigger 34. The host's pick (the BSP model under the cursor) becomes the entity's tag, the
    /// steered member's click hits the switch at once (ProcessAction_, then HitTheSwitch_): it turns on and its trigger runs.
    /// </summary>
    [Fact]
    public void AClickOnAnEntitySwitchHitsIt()
    {
        if (Start() is not { Game.Events: { } loaded } start)
        {
            return;
        }
        const int Switch = 5, Bsp = 6, Entity = 1;
        Assert.Equal((1, Bsp * 100000 + Entity, (short)-34), (loaded.Switches[Switch].IsEntity, loaded.Switches[Switch].ObjectId, loaded.Switches[Switch].Target));
        var game = new WalkGame(start);
        var doors = game.World.Events!.Doors[Bsp];
        var model = doors.Entities[doors.Lookup[Entity]].Model;
        var pick = ScenePick.BspModel(Bsp, model);
        Assert.Equal(0x80000000u | (Bsp << 16) | Entity, game.Scene.TagOf(pick));
        Run(game, 2);
        var w = game.World.Events.World;
        w.States[34] = 1;                               // trigger 34 is "if state 34 go on": set, the routine goes on past its test
        Assert.NotEqual(EventDeedState.LeaveLevelState, game.World.Events.DeedState.GameState);
        game.Frame(new FrameInput(2, FrameMs, (ushort)WalkButtons.Use, 0, 0, pick));
        Assert.Equal(1, w.Switches[Switch].On);
        // past its test the routine calls trigger 63 (CALLEVENT), ENTERTOWN 0, now the instruction: the town and the game state are asked for.
        // The town hub: the game takes the request at the end of the frame and is in the hub of town 0 (the game state is the hub's, 2)
        Assert.Equal((int)WW.Core.Screens.GameStage.TownHub, game.World.Events.DeedState.GameState);
        Assert.Equal(0, game.World.Events.DeedState.TownNumber);
        Assert.Equal(0, game.Town?.Hub.Town);
        Assert.Empty(game.World.Events.NotDone);
    }

    /// <summary>
    /// A lever: switch 1 is a prop of BSP 0 and sets world state 3. A click on the prop gives the steered member the order to hit it (PCOrdersHITSW_); the order is
    /// carried out once the member is in reach (ExecutePCOrders_), and the switch sets state 3. STAND-IN: the member is set down next to it; it does not walk there.
    /// </summary>
    [Fact]
    public void AClickOnALeverHitsItInReach()
    {
        if (Start() is not { Game.Events: { } loaded } start)
        {
            return;
        }
        const int Switch = 1, Lever = 3;
        var probe = new WalkGame(start);
        var tag = (uint)probe.World.Events!.World.Ids.Tag(loaded.Switches[Switch].ObjectId);
        var lever = probe.World.World.TerrainObjects[(int)(tag & 0xFFFF)];
        var game = new WalkGame(LevelLoader.Placed(start, [lever.Position.X + 300f, lever.Position.Y + 64f, lever.Position.Z, 0f]));
        var pick = Enumerable.Range(0, 5000).First(p => game.Scene.TagOf(p) == tag);
        var w = game.World.Events!.World;
        Assert.Equal(0, w.States[Lever]);
        Run(game, 2);
        game.Frame(new FrameInput(2, FrameMs, (ushort)WalkButtons.Use, 0, 0, pick));
        Run(game, 2);
        Assert.Equal(1, w.Switches[Switch].On);
        Assert.Equal(1, w.States[Lever]);
    }

    /// <summary>The party set down at a held creature: the hold trigger fires, the creature takes its saved action, is shown and leaves the list.</summary>
    [Fact]
    public void AHeldCreatureRisesWhenThePartyComesNear()
    {
        if (Start() is not { Game.Events: { } loaded } start)
        {
            return;
        }
        var probe = new WalkGame(start);
        var holds = probe.World.Events!.World.Holds;
        var creatures = probe.World.Creatures;
        // the first entry: CheckHoldTrigger_ looks only at every other entry while none rises, so an odd one waits for the one before it
        var held = holds.Creatures[0];
        var place = creatures[held].Position;
        var game = new WalkGame(LevelLoader.Placed(start, [place.X, place.Y + 64f, place.Z, 0f]));
        var w = game.World.Events!.World;
        var before = w.Holds.Count;
        Run(game, 4);
        Assert.True(w.Holds.Count < before, "no hold trigger fired");
        Assert.DoesNotContain(held, w.Holds.Creatures.Take(w.Holds.Count));
        Assert.NotEqual(HeldAction, game.World.Creatures[held].Action);
        Assert.Equal(1, game.World.World.CreatureObjects[held].Visible);
        Assert.Equal(15, loaded.Holds.Count);
    }
}
