using WW.Core;
using WW.Core.Events;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

public sealed partial class TownSeatTests
{
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    public void TheTownGateTakesOnlyThePlayersWhoClicked(bool hostOutside, bool hostClicks, bool guestClicks)
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        var host = game.Seats[0];
        var guest = game.Seats[1];
        if (hostOutside)
        {
            ThroughGate(game, host);
        }
        var member = guest.Front!.Steered;
        PlaceMember(game, member, At(game, member) with { X = 212000f });
        Step(game, Idle(0), Idle(0));
        // The entity switch runs trigger 34, which calls 63 (ENTERTOWN 0).
        var events = game.World.Events!;
        Assert.Equal(1, events.World.States[34]);
        var gate = events.Doors[6];
        var click = Held(WalkButtons.Use) with { PickedObjectId = ScenePick.BspModel(6, gate.Entities[gate.Lookup[1]].Model) };
        Step(game, hostClicks ? click : Idle(0), guestClicks ? click : Idle(0));
        Assert.Equal(hostClicks && guestClicks ? 0 : 1, events.World.Switches[5].On);
        Assert.Equal(guestClicks, guest.InTown);
        Assert.Equal(0, guest.Town!.Town);
        Assert.Equal(!hostOutside || hostClicks, host.InTown);
        if (!host.InTown)
        {
            Assert.Equal(host.Front!.Steered, Assert.Single(game.World.World.Party));
        }
    }

    internal static void PlaceMember(WalkGame game, int member, Vec3 at)
    {
        var world = game.World;
        var body = world.World.CreatureObjects[member];
        world.World.Grid.Remove(body, body.Position);
        (body.Position, world.Creatures[member].Position) = (at, at);
        body.SetCollisionBase(at);
        world.World.Grid.Add(body, at);
    }

    private void OpenCryptDoors(WalkGame game)
    {
        ThroughGate(game, game.Seats[0]);
        var origin = game.World.Events!.Doors[0].Origin;
        PlaceMember(game, game.Seats[1].Front!.Steered, new(origin.X - 48640, origin.Y + 2048, origin.Z - 47616));
        for (var i = 0; i < 10; i++)
        {
            Step(game, Idle(0), Idle(0));
        }
    }

    [Fact]
    public void AGuestOpensBothCryptDoorsInBothViews()
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        OpenCryptDoors(game);
        var events = game.World.Events!;
        var doors = events.Doors[0];
        var views = Step(game, Idle(0), Idle(0));
        Assert.Equal(1, events.World.States[4]);
        foreach (var id in new[] { 10, 11 })
        {
            var entity = doors.Entities[doors.Lookup[id]];
            var physical = doors.Models[entity.Model].Origin;
            var travel = entity.Axis switch { 0 => physical.X, 1 => physical.Y, _ => physical.Z };
            Assert.NotEqual(0, travel);
            foreach (var view in views)
            {
                var door = Assert.Single(view.Scene.ModelSpan.ToArray(), m => m.BspId == 0 && m.Model == entity.Model);
                var shift = entity.Axis switch { 0 => door.Offset.X, 1 => door.Offset.Y, _ => door.Offset.Z };
                Assert.Equal(travel * 16, shift);
            }
        }
    }

    [Fact]
    public void ALiftCarriesTheGuestWhileTheHostStaysInTown()
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        game.AskSegment(2, -1, -1, 0);
        Step(game, Idle(0), Idle(0));
        Step(game, Idle(0), Idle(0));
        var events = game.World.Events!;
        Assert.Equal(2, events.World.States.Spoke);
        var guest = game.Seats[1].Front!.Steered;
        var bsp = events.Doors[2];
        var id = bsp.Entities[bsp.Lookup[17]].Model;
        var model = bsp.Models[id];
        // The middle of the lift's path, as in CrushedByALiftTests.
        var at = new Vec3(bsp.Origin.X + (model.Mins.X + model.Maxs.X) * 8,
            bsp.Origin.Y + (model.Mins.Y + model.Maxs.Y) * 8 - 2300, bsp.Origin.Z + (model.Mins.Z + model.Maxs.Z) * 8);
        PlaceMember(game, guest, at);
        var before = events.MoveEntity(2, 17, 0f, 1, 2).Position;
        events.World.States[87] ^= 1;
        var idle = Idle(0) with { ElapsedMilliseconds = EventWorld.DesignFrameMs };
        for (var i = 0; i < 40; i++)
        {
            Step(game, idle, idle);
        }
        var views = Step(game, idle, idle);
        Assert.Equal(ScreenKind.TownHub, views[0].Screen.Kind);
        var lift = Assert.Single(views[1].Scene.ModelSpan.ToArray(), m => m.BspId == 2 && m.Model == id);
        Assert.Equal(bsp.Models[id].Origin.Y * 16, lift.Offset.Y);
        Assert.Equal(57.6f, events.MoveEntity(2, 17, 0f, 1, 2).Position - before, 0.01f);
        Assert.True(At(game, guest).Y > at.Y + 500, $"guest at {At(game, guest).Y} from {at.Y}");
    }

    [Fact]
    public void ADelayedSwitchStillWorksButCannotSendAReplacementToTown()
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        ThroughGate(game, game.Seats[0]);
        var guest = game.Seats[1];
        var oldSlot = guest.Front!.Steered;
        var events = game.World.Events!;
        var w = events.World;
        var code = new EventCode([
            EventMachine.QueuedBit | EventOp.Delay, 1, 0, 10, 0,
            EventOp.ToggleState, 1, 1, EventOp.EnterTown, 1, 2, EventOp.End, 0]);
        var test = new EventWorld(code, w.States, w.Creatures, w.Objects, w.Ids, w.Seams)
        {
            MultiPlayer = true, Controller = true, FrameMs = 10, Queue = w.Queue,
        };
        var machine = new EventMachine(test);
        var runner = new EventQueueRunner(test, machine);
        var before = w.States[34];
        machine.Run(0, oldSlot, [20, 34, 0]);
        runner.Frame();
        w.BoundAreas[19].Inside = 3;
        w.BoundAreas[19].Armed = 61;
        game.Drop(guest, "Bo");
        Assert.Equal(1, w.BoundAreas[19].Inside);
        Assert.Equal(61, w.BoundAreas[19].Armed);
        var replacement = game.World.Join(game.Start.Members[0], 3, TownGates.Place(0, 0, default));
        Assert.Equal(oldSlot, replacement!.Steered);
        // Advance the test clock separately from the map's own event code.
        runner.Frame();
        Assert.Equal(before ^ 1, w.States[34]);
        Assert.Equal(EventQueue.None, w.Queue.Head);
        Assert.Empty(events.NotDone);
        machine.Run(0, game.Seats[0].Front!.Steered, [10, 34, 0]);
        runner.Frame();
        Assert.Equal(EventOp.EnterTown, Assert.Single(events.NotDone).Opcode);
    }

    [Fact]
    public void EventTextGoesToTheSpecifiedPlayerOrEveryone()
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        ThroughGate(game, game.Seats[0]);
        var world = game.World;
        var guest = game.Seats[1];
        var messages = world.Messages!;
        var hostQueue = messages.InPlace.Queue;
        var previous = hostQueue.Count;
        world.EventDeeds!.TextMessage(guest.Player, 10, 0);
        Assert.Equal(previous, hostQueue.Count);
        world.AtFront(guest.Front!, () =>
        {
            var queue = messages.InPlace.Queue;
            Assert.Equal(10, queue.Numbers[queue.Count - 1]);
            world.EventDeeds.TextMessage(0, 15, 0);
            Assert.Equal(15, queue.Numbers[queue.Count - 1]);
        });
        Assert.Equal(15, hostQueue.Numbers[previous]);
    }

    [Fact]
    public void TheCryptDoorAndPlayerMasksSurviveAReturnToTheMap()
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        OpenCryptDoors(game);
        var events = game.World.Events!;
        var w = events.World;
        var doors = events.Doors[0];
        var model = doors.Entities[doors.Lookup[10]].Model;
        var opened = doors.Models[model].Origin;
        Assert.NotEqual(default, opened);
        // A saved player mask must survive reloading the level's original trigger tables.
        w.BoundAreas[19].Armed = 61;
        w.Triggers[20].Armed = 61;
        game.AskSegment(1, 1, 21, 1);
        Step(game, Idle(0), Idle(0));
        Step(game, Idle(0), Idle(0));
        Assert.Equal(1, game.World.Events!.World.States.Spoke);
        game.World.Events.DeedState.Segment = CryptExit;
        Step(game, Idle(0), Idle(0));
        Step(game, Idle(0), Idle(0));
        var back = game.World.Events!;
        Assert.NotSame(events, back);
        Assert.Equal(0, back.World.States.Spoke);
        Assert.Equal(61, back.World.BoundAreas[19].Armed);
        Assert.Equal(61, back.World.Triggers[20].Armed);
        Assert.NotEqual(default, back.Doors[0].Models[model].Origin);
        Assert.Equal(2, game.World.World.Party.Count);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void AnAreaHonoursItsOwnFiringLimitWithBothPlayersInside(byte limit, int count)
    {
        if (GuestOutsideFirst() is not { } game)
        {
            return;
        }
        ThroughGate(game, game.Seats[0]);
        var w = game.World.Events!.World;
        // Keep the real player and creature tables. A delay records each firing and its actor.
        var code = new EventCode([
            EventMachine.QueuedBit | EventOp.Delay, 1, 0, 10, 0, EventOp.End, 0,
            EventOp.EnableTrigger, 1, 0, EventOp.EnableBound, 1, 0, EventOp.End, 0]);
        var area = new BoundArea
        {
            Trigger = 1, Watch = BoundAreaWatch.Players, Armed = 63, OneShot = limit,
            Min = new(-1e7f, -1e7f, -1e7f), Max = new(1e7f, 1e7f, 1e7f),
        };
        var test = new EventWorld(code, w.States, w.Creatures, w.Objects, w.Ids, w.Seams)
        {
            MultiPlayer = true, Controller = true, BoundAreas = [new(), area], Triggers = [new(), new() { Armed = 1 }],
        };
        w.PlayerIds.CopyTo(test.PlayerIds, 0);
        w.PlayerSteered.CopyTo(test.PlayerSteered, 0);
        var machine = new EventMachine(test);
        var checks = new EventChecks(test, machine, new EventQueueRunner(test, machine));
        checks.Bounds();
        checks.Bounds();
        var fired = test.Queue.Events.Where(e => e.Active).Select(e => (int)e.Who);
        Assert.Equal(w.PlayerSteered.Take(count), fired);
        Assert.Equal(limit == 1 ? 0 : 60, area.Armed);
        test.Triggers[1].OneShot = 2;
        machine.Run(14, EventMachine.World, [1]);
        Assert.Equal(63, test.Triggers[1].Armed);
        Assert.Equal(limit == 1 ? 1 : 63, area.Armed);
    }
}
