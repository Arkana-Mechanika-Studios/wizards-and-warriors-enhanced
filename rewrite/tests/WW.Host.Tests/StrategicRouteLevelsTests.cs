using System.Numerics;
using WW.Runner.Assets;
using static WW.Host.Tests.CameraTestMesh;

namespace WW.Host.Tests;

// new: Exercise route finding independently of the shape of the camera cutaway.
public sealed class StrategicRouteLevelsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AReturnFlightCrossesItsOwnUnderpassInBothDirections(bool descend)
    {
        var route = new StrategicRoute();
        var upper = new Vector3(0, 2112, -2048);
        var lower = new Vector3(-2048, 0, 0);
        var start = descend ? upper : lower;
        var goal = descend ? lower : upper;
        var room = Crossing(route, start);
        Assert.False(room.Hides(goal));
        Assert.True(route.Plan(room, default, goal));
        Assert.True(route.Turning);
        var turns = 0;
        var at = start;
        while (route.Turning && turns++ < 10)
        {
            var next = route.Next;
            var map = new WalkMap(route.Surface, room, default);
            Assert.True(map.Clear(at, next));
            at = next;
            room = Crossing(route, at);
            Assert.True(route.Check(room, default, goal));
        }
        Assert.InRange(turns, 2, 9);
        Assert.Equal(goal, route.Next);
        Assert.True(new WalkMap(route.Surface, room, default).Clear(at, goal));
    }

    [Fact]
    public void TheSameMapPositionUpstairsNeedsAConnectedFlight()
    {
        var route = new StrategicRoute();
        var upstairs = Vector3.UnitY * 2112;
        var room = Crossing(route, default);
        Assert.True(room.Hides(upstairs));
        Assert.False(route.Plan(room, default, upstairs));
        Assert.True(route.Plan(null, default, upstairs));
        Assert.True(route.Turning);
        Crossing(route, default, gap: true);
        Assert.False(route.Plan(null, default, upstairs));
    }

    private static StrategicRoom Crossing(StrategicRoute route, Vector3 feet, bool gap = false)
    {
        var floor = new StrategicFloor();
        var eye = feet + Vector3.UnitY * 1536;
        route.Surface.Clear(feet);
        void Add(MeshBatch batch)
        {
            route.Surface.Collect(batch, -feet, null);
            floor.Collect(batch, -eye, null);
        }
        void Ground(float x, float right, float z, float back, float y) =>
            Add(Quad(new(x, y, z), new(right, y, z), new(x, y, back)));

        Ground(-2816, 2944, -640, 640, 0);
        for (var i = 0; i < 6; i++)
        {
            if (i == 3 && gap) continue;
            var z = 640 + i * 384;
            Ground(1280, 2944, z, z + 384, (i + 1) * 352);
            Add(Quad(new(1280, i * 352, z), new(2944, i * 352, z), new(1280, (i + 1) * 352, z)));
        }
        Ground(-800, 2944, 2944, 4352, 2112);
        Ground(-800, 800, -2816, 2944, 2112);
        return floor.Build(eye, feet.Y, 4000);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StackedWallPanelsAreNotSteps(bool outdoors)
    {
        var route = new StrategicRoute();
        var floor = Quad(new(-800, 0, -900), new(4000, 0, -900), new(-800, 0, 900));
        if (outdoors) route.Surface.Terrain(floor, default, null);
        else route.Surface.Collect(floor, default, null);
        for (var y = 0; y < 1536; y += 256)
        {
            var panel = Quad(new(1210, y, -900), new(1210, y, 900), new(1210, y + 256, -900));
            route.Surface.Collect(panel, default, null);
        }
        Assert.False(route.Plan(null, default, new Vector3(3000, 0, 0)));
    }

    [Fact]
    public void ALateObstacleRequiresADetourOnALongRoad()
    {
        var route = new StrategicRoute();
        var goal = new Vector3(29500, 0, 0);
        var road = Quad(new(-1000, 0, -6000), new(32000, 0, -6000), new(-1000, 0, 6000));
        route.Surface.Terrain(road, default, null);
        route.Surface.PropBox(new Vector3(23100, 0, 0), 1200, 2400);
        Assert.True(route.Plan(null, default, goal));
        Assert.True(route.Turning);
        Assert.Equal(goal, route.Destination);
        Assert.False(route.Plan(null, default, goal with { X = WalkSurface.Limit + 1 }));
    }
}
