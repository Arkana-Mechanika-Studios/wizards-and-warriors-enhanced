using System.Reflection;
using WW.Core.Collision;
using WW.Core.Physics;
using WW.Core.RuleSets;
using WW.Core.World;

namespace WW.Core.Tests;

public sealed class TurningCarryTests
{
    // A flat deck divides open space above Y=0 from solid below it.
    private static TurningObject Deck(ObjectWorld world, Vec3 at, short above = CollisionHull.Empty)
    {
        var hull = new CollisionHull([new(new Vec3(0, 1, 0), 0)], [new(0, above, CollisionHull.Solid)], [[0, 0]], [], []);
        var box = new PlacedModel(new(-4, -1, -4), new(4, 1, 4), default, false, default, Mat3.Identity, false);
        var model = new TurningModel("deck", new BspMover(hull, [box], new(default, default, default, default)));
        var body = new WorldObject { Position = at, ModelRadius = 64, ObjectTag = ObjectRef.Prop(1).Value, PropMass = 16 };
        body.Turning = TurningObject.Make(model, body, 2);
        world.Grid.Add(body, at);
        return body.Turning;
    }

    [Fact]
    public void ARefusedShipTurnPutsBackThePassengerItAlreadyCarried()
    {
        var world = new ObjectWorld();
        var turning = new TurningObjects(world.Grid);
        var seams = DispatchProxy.Create<IWorldSeams, CarrySeams>();
        var moves = ((CarrySeams)(object)seams).TerrainMoves;
        // the blocker already cuts into the ship: the original refuses the turn; 8.19b-ships (on in both modes) would let it turn, so it is off here
        var mover = new TurningMover(world, turning, null!, seams) { GameRules = GameRules.Classic.With(RuleSwitches.CaughtShipsGoFree, false) };
        var ship = Deck(world, new(16384, 0, 16384));
        ship.Body.Heading = 1024f; // a full turn has the same geometry as zero
        var blocker = Deck(world, new(16420, 0, 16420));
        blocker.Body.Heading = 512f;
        var start = new Vec3(16376, 8, 16392);
        var passenger = new WorldObject { Position = start, ModelRadius = 16, ObjectTag = ObjectRef.Prop(3).Value, PropMass = 1 };
        world.Grid.Add(passenger, start);
        var pushed = new List<WorldObject> { blocker.Body };
        Assert.False(mover.Rotate(ship, 512, pushed, out _));
        Assert.Equal(2, moves.Count);
        var carried = moves[0];
        Assert.Equal((2, 1), ObjectGrid.CellOf(carried));
        Assert.InRange(carried.X, 16391.98f, 16392.02f);
        Assert.Equal(8f, carried.Y);
        Assert.InRange(carried.Z, 16375.98f, 16376.02f);
        Assert.Equal(start, moves[1]);
        Assert.Equal(start, passenger.Position);
        Assert.Equal(start, passenger.CollisionBase);
        Assert.Same(passenger, world.Grid.Head(1, 2));
        Assert.Null(world.Grid.Head(2, 1));
        Assert.Equal(new Vec3(16420, 0, 16420), blocker.Body.Position);
        Assert.Same(blocker.Body, world.Grid.Head(2, 2));
        Assert.Equal(new Vec3(16384, 0, 16384), ship.Body.Position);
        Assert.Equal(1024f, ship.Body.Heading);
        Assert.Null(turning.Skip);
        Assert.Empty(pushed);

        world.Grid.Remove(blocker.Body, blocker.Body.Position);
        blocker.Body.Position = new Vec3(17000, 0, 17000);
        world.Grid.Add(blocker.Body, blocker.Body.Position);
        moves.Clear();
        Assert.True(mover.Rotate(ship, 512, pushed, out var heading));
        Assert.Equal(1536f, heading);
        Assert.Equal(1024f, ship.Body.Heading); // the caller applies the returned heading
        Assert.Equal(carried, Assert.Single(moves));
        Assert.Equal(carried, passenger.Position);
        Assert.Equal(carried, passenger.CollisionBase);
        Assert.Same(passenger, world.Grid.Head(2, 1));
        Assert.Null(world.Grid.Head(1, 2));
        Assert.Equal(new Vec3(17000, 0, 17000), blocker.Body.Position);
        Assert.Same(blocker.Body, world.Grid.Head(2, 2));
        Assert.Same(ship.Body, blocker.Body.GridNext);
        Assert.Same(passenger, Assert.Single(pushed));
    }

    [Fact]
    public void ValidAreaTestsOnlyTheFirstGatheredModel()
    {
        var world = new ObjectWorld();
        var at = new Vec3(16384, 8, 16384);
        var solid = Deck(world, at with { Y = 0 }, CollisionHull.Solid);
        var open = Deck(world, at with { Y = 0 });
        var turning = new TurningObjects(world.Grid);
        Assert.Equal([open, solid], turning.Gather(at));
        Assert.True(turning.Allows(at));
        world.Grid.Remove(open.Body, open.Body.Position);
        Assert.False(turning.Allows(at));
    }

    public class CarrySeams : DispatchProxy
    {
        public List<Vec3> TerrainMoves { get; } = [];

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            switch (method?.Name)
            {
                case nameof(IWorldSeams.Clip):
                    return new ClipResult { End = (Vec3)args![1]! };
                case nameof(IWorldSeams.MoveOnTerrain):
                    TerrainMoves.Add((Vec3)args![1]!);
                    return null;
                default:
                    throw new InvalidOperationException(method?.Name);
            }
        }
    }
}
