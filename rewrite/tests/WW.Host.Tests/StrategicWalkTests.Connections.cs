using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Host.Tests;

// new: Exercise the two sides of the same gate, a separate landing
// switch and the door leading to the temple lift in real levels.
public sealed partial class StrategicWalkTests
{
    private const string Gate = "made-fix4b-g2k";
    private const short GateKey = 122;

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void StrategicPassageTheKeyHolderOpensTheGate(int seat)
    {
        if (Open(Gate, [99400, 4128, 370688, 256]) is not { } play) return;
        if (seat == 1) GiveGuestKey(play.Game);
        var (feet, presses) = Cross(play.Game, play.Assets, seat, ScenePick.BspModel(1, 7), 120);
        Assert.Equal(1, presses);
        Assert.InRange(feet.X, 103200, 103800);
        Assert.Equal(1, play.Game.World.Events!.World.States[12]);
    }

    [Theory]
    [InlineData(119024)]
    [InlineData(121072)]
    public void StrategicPassageRecessedMineLockClearsBothCorners(int z)
    {
        if (Open("orig-mk-key", [115300, 32, z, 256]) is not { } play) return;
        var (feet, presses) = Cross(play.Game, play.Assets, -1, ScenePick.BspModel(1, 56), 130);
        Assert.Equal(1, presses);
        Assert.InRange(feet.X, 118300, 119000);
    }

    private static void GiveGuestKey(WalkGame game)
    {
        var members = game.World.Inventory.Members;
        var from = members[0]!.Items;
        var to = members[1]!.Items;
        var key = Array.FindIndex(from, item => item.Id == GateKey);
        var free = Array.FindIndex(to, item => item.Id == 0);
        Assert.True(key >= 0 && free >= 0);
        (from[key], to[free]) = (to[free], from[key]);
    }

    [Fact]
    public void StrategicPassageCannotBorrowTheHostsKey()
    {
        if (Open(Gate, [99400, 4128, 370688, 256]) is not { } play) return;
        var (feet, presses) = Cross(play.Game, play.Assets, 1, ScenePick.BspModel(1, 7), 28);
        Assert.Equal(0, presses);
        Assert.Equal(99400, feet.X);
        Assert.Equal(0, play.Game.World.Events!.World.States[12]);
    }

    [Fact]
    public void StrategicPassagePlainInsideHandleNeedsNoKey()
    {
        if (Open(Gate, [104550, 4128, 370688, 768]) is not { } play) return;
        var (feet, presses) = Cross(play.Game, play.Assets, 1, ScenePick.BspModel(1, 7), 126);
        Assert.Equal(1, presses);
        Assert.InRange(feet.X, 100400, 101000);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void StrategicPassageGivingTheKeyAwayBeforeTheTurnStopsThePress(int transferFrame)
    {
        if (Open(Gate, [101010, 4128, 370132, 256]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var scene = drawing.Scene = Settle(game);
        var walk = new StrategicWalk();
        walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        var click = Click with { PickedObjectId = ScenePick.BspModel(1, 7) };
        var press = walk.Input(click, drawing, Road, Size);
        Assert.Equal(WalkCommands.StartPassage, press.Commands);
        for (uint frame = 5; frame < 20; frame++)
        {
            if (frame == transferFrame) GiveGuestKey(game);
            game.Frame((frame == 5 ? press : Idle) with { FrameNumber = frame });
        }
        Assert.Equal(0, game.World.Events!.World.States[12]);
        Assert.Contains(game.World.Inventory.Members[1]!.Items, item => item.Id == GateKey);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void StrategicPassageLandingSwitchCallsTheCarBeforeBoarding(int seat)
    {
        if (Open(Temple, [255750, 6176, 276218, 768]) is not { } play) return;
        var (feet, presses) = Cross(play.Game, play.Assets, seat, 1100, 226);
        Assert.Equal(1, presses);
        Assert.InRange(feet.X, 247800, 248500);
        Assert.InRange(feet.Y, 9247, 9250);
    }

    [Fact]
    public void StrategicPassageASecondCallWaitsWithoutReversingTheCar()
    {
        if (Open(Temple, [255750, 6176, 276218, 768]) is not { } play) return;
        var (game, assets) = play;
        using var drawing = Drawing(game, assets);
        var scene = drawing.Scene = Settle(game);
        var walk = new StrategicWalk();
        walk.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        var call = Click with { PickedObjectId = 1100 };
        var press = walk.Input(call, drawing, Road, Size);
        Assert.Equal(WalkCommands.StartPassage, press.Commands);
        for (uint frame = 5; frame < 24; frame++)
            scene = drawing.Scene = game.Frame((frame == 5 ? press : Idle) with { FrameNumber = frame }).Scene;
        var moving = scene.PassageSpan.ToArray().Single(p => p.LiftButton == 1100);
        Assert.True(moving.Running);
        Assert.Equal(ScenePick.None, moving.Control);
        var rider = new StrategicWalk();
        var view = rider.Show(scene, Strategic(scene, game, drawing), game.LastOverlay);
        Assert.Equal(WalkCommands.None, rider.Input(call, drawing, Road, Size).Commands);
        Assert.True(rider.Show(scene, view, game.LastOverlay).Destination?.Waiting);
        GC.KeepAlive(game);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void StrategicPassageRunClickContinuesThroughDoorAndUpLift(int seat)
    {
        if (Open(Temple, [273220, -14304, 307712, 256]) is not { } play) return;
        var (feet, presses) = Cross(play.Game, play.Assets, seat, ScenePick.BspModel(2, 98), 505, extend: true);
        Assert.Equal(2, presses);
        Assert.InRange(feet.X, 282100, 283000);
        Assert.InRange(feet.Y, 12400, 13300);
    }
}
