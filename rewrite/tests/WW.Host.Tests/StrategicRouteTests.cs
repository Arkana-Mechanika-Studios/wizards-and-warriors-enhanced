using System.Numerics;
using WW.HostApi;
using static WW.Host.Tests.CameraTestMesh;

namespace WW.Host.Tests;

// new: Exercise the route planner with precise ground, obstructions and changes between pictures.
public sealed class StrategicRouteTests
{
    private static readonly Vector3 Goal = new(4096, 0, 0);

    [Fact]
    public void DetourTurnsOnlyOnSupportedGroundAndKeepsTheOriginalGoal()
    {
        var route = new StrategicRoute();
        var here = Vector3.Zero;
        Floor(route, here);
        Divider(route, here, -800, 800);
        Assert.True(route.Plan(null, default, Goal));
        Assert.True(route.Turning);
        Assert.True(Math.Abs(route.Next.Z) > 800);

        for (var turn = 0; turn < 4 && route.Turning; turn++)
        {
            here = route.Next;
            Floor(route, here);
            Divider(route, here, -800, 800);
            Assert.True(route.Check(null, default, Goal));
        }
        Assert.False(route.Turning);
        Assert.Equal(Goal, route.Next);
    }

    [Fact]
    public void AClosingDoorAllowsOneDetourThenStopsIfTheWayClosesAgain()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        Assert.True(route.Plan(null, default, Goal));
        Assert.False(route.Turning);
        Divider(route, default, -800, 800);
        Assert.True(route.Check(null, default, Goal));
        Assert.True(route.Turning);
        // A second moving panel crosses the chosen detour. The other
        // side is still available, but a single click must not retry forever.
        var z = route.Next.Z / 2;
        route.Surface.Collect(Quad(new(-7000, 0, z), new(7000, 0, z), new(-7000, 2000, z)), default, null);
        Assert.False(route.Check(null, default, Goal));
    }

    [Fact]
    public void ATreeUsesItsSquareCollisionBoxEvenAtTheCorners()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        route.Surface.PropBox(new Vector3(2050, 0, 0), 1200, 2000);
        Assert.True(route.Plan(null, default, Goal));
        Assert.True(route.Turning);
        var map = new WalkMap(route.Surface, null, default);
        Assert.Null(map.Stand(new Vector3(950, 0, 1100)));
        Assert.Null(map.Destination(new Vector3(2050, 0, 0)));
        var near = Assert.IsType<Vector3>(map.Destination(new Vector3(1000, 0, 0)));
        Assert.InRange(near.X, 440, 850);
    }

    [Fact]
    public void OverlappingTreeMarginsLeaveTheSecondEdgeAvailableOnlyOnTheFirstClick()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        route.Surface.PropBox(new Vector3(2600, 0, 1800), 1200, 2000);
        route.Surface.PropBox(new Vector3(5010, 0, 1800), 1200, 2000);
        var click = new Vector3(3550, 0, 1100);
        var map = new WalkMap(route.Surface, null, default);
        Assert.Null(map.Destination(click, allowShift: false));
        Assert.Null(map.Stand(new Vector3(3881, 0, 1100)));
        Assert.True(route.Plan(null, default, click));
        Assert.Equal(click.X, route.Destination.X);
        Assert.InRange(route.Destination.Z, 500, 600);
    }

    [Fact]
    public void AClickNearAnInsideCornerLeavesRoomForBothWalls()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        Divider(route, default, -7000, 7000);
        route.Surface.Collect(Quad(new(-7000, 0, 2100), new(7000, 0, 2100), new(-7000, 2000, 2100)), default, null);
        var click = new Vector3(1800, 0, 1750);
        Assert.True(route.Plan(null, default, click));
        Assert.InRange(Vector3.Distance(click, route.Destination), 0, WalkSurface.Radius);
        Assert.True(route.Destination.X <= 1540 && route.Destination.Z <= 1540);
    }

    [Fact]
    public void SceneryOnAnotherLevelDoesNotBlockTheFootpath()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        route.Surface.PropBox(new Vector3(2000, 1300, 0), 750, 1500);
        route.Surface.PropBox(new Vector3(2000, -1800, 0), 750, 1700);
        Assert.True(route.Plan(null, default, Goal));
        Assert.False(route.Turning);
        route.Surface.PropBox(new Vector3(2000, 300, 0), 750, 1500);
        Assert.True(route.Plan(null, default, Goal));
        Assert.True(route.Turning);
    }

    [Fact]
    public void AnAdjustmentForATreeCannotJumpThroughAWallOrAcrossMissingGround()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        var map = new WalkMap(route.Surface, null, default);
        var click = new Vector3(2070, 0, 0);
        var trunk = new Vector3(1900, 0, 0);
        route.Surface.PropBox(trunk, 1200, 2000);
        Assert.NotNull(map.Destination(click));
        Divider(route, default, -7000, 7000);
        Assert.Null(map.Destination(click));

        route.Surface.Clear(default);
        route.Surface.PropBox(trunk, 1200, 2000);
        route.Surface.Terrain(Quad(new(0, 0, -700), new(2200, 0, -700), new(0, 0, 700)), default, null);
        route.Surface.Terrain(Quad(new(2800, 0, -700), new(4200, 0, -700), new(2800, 0, 700)), default, null);
        Assert.Null(map.Destination(click));
    }

    [Fact]
    public void OnlyTheMovingMembersFeetMayLagAboveASlope()
    {
        var route = new StrategicRoute();
        var ground = Quad(new(-1000, 0, -2000), new(6000, 0, -2000), new(-1000, 0, 2000));
        route.Surface.Terrain(ground, default, null);
        Assert.True(route.Plan(null, default, Goal));
        var high = new Vector3(1000, 500, 0);
        route.Surface.Clear(high);
        route.Surface.Terrain(ground, -high, null);
        Assert.True(route.Check(null, default, Goal));
        Assert.False(route.Plan(null, default, Goal));
        route.Surface.Clear(high);
        route.Surface.Collect(ground, -high, null);
        Assert.Null(route.Surface.Floor(default, out _, descending: true));
    }

    [Fact]
    public void ThinWallAndGapNarrowerThanTheCharacterAreImpassable()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        Divider(route, default, -7200, -180);
        Divider(route, default, 180, 7200);
        Assert.False(route.Plan(null, default, Goal));
        Divider(route, default, -180, 180);
        Assert.False(route.Plan(null, default, Goal));
    }

    [Fact]
    public void NeverWalkAcrossADropOrSubstituteADifferentStorey()
    {
        var route = new StrategicRoute();
        var surface = route.Surface;
        surface.Collect(Quad(new(-1000, 0, -6000), new(1300, 0, -6000), new(-1000, 0, 6000)), default, null);
        surface.Collect(Quad(new(1900, 0, -6000), new(6000, 0, -6000), new(1900, 0, 6000)), default, null);
        Assert.False(route.Plan(null, default, Goal));
        Floor(route, default);
        Assert.False(route.Plan(null, default, Goal with { Y = 2048 }));
        Assert.False(route.Plan(null, default, Goal with { X = WalkSurface.Limit + 1 }));
        Assert.True(route.Plan(null, default, Goal));
        Floor(route, Goal with { Y = -2048 });
        Assert.False(route.Check(null, default, Goal));
    }

    [Fact]
    public void ALongGentleHillIsWalkableInBothDirections()
    {
        var route = new StrategicRoute();
        var hill = Quad(new(-1000, -180, -2000), new(13000, 2340, -2000), new(-1000, -180, 2000));
        var top = new Vector3(12000, 2160, 0);
        route.Surface.Terrain(hill, default, null);
        Assert.True(route.Plan(null, default, top));
        Assert.False(route.Turning);
        route.Surface.Clear(top);
        route.Surface.Terrain(hill, -top, null);
        Assert.True(route.Plan(null, default, default));
        Assert.False(route.Turning);
    }

    [Fact]
    public void AClickBesideAWallStopsOnItsOwnSideAndKeepsTheSameFloor()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        Divider(route, default, -7000, -250);
        Divider(route, default, -250, 7000);
        var near = new Vector3(1850, 0, 0);
        Assert.True(route.Plan(null, default, near));
        Assert.InRange(route.Destination.X, near.X - WalkSurface.Radius, 2100 - WalkSurface.Radius);
        Assert.Equal(0, route.Destination.Z);
        Assert.Equal(0, route.Destination.Y);
        Assert.False(route.Plan(null, default, new Vector3(2350, 0, 0)));
        Assert.False(route.Plan(null, default, near with { Y = 1200 }));
    }

    [Fact]
    public void TheCharacterCanStepAwayFromAWallInsideTheClearanceMargin()
    {
        var route = new StrategicRoute();
        var here = new Vector3(1700, 0, 0);
        Floor(route, here);
        Divider(route, here, -7200, 7200);
        Assert.True(route.Plan(null, default, default));
        Assert.False(route.Plan(null, default, Goal));
    }

    [Fact]
    public unsafe void DryGroundAboveAWaterTileDoesNotRequireSwimming()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        var tile = new SceneWaterTile(1, false);
        var waves = stackalloc SceneWave[2];
        var water = new SceneWater(1, 1, &tile, waves, 2);
        var goal = new Vector3(256, 0, 256);
        waves[1] = new SceneWave(-200, 30, 0, 0);
        Assert.True(route.Plan(null, water, goal));
        waves[1] = new SceneWave(200, 30, 0, 0);
        Assert.False(route.Check(null, water, goal));
    }

    [Fact]
    public void ASteepFaceCannotBridgeTwoFlatSurfaces()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        route.Surface.Collect(Quad(new(1500, 0, -7200), new(1800, 320, -7200), new(1500, 0, 7200)), default, null);
        Assert.False(route.Plan(null, default, Goal));
    }

    [Fact]
    public unsafe void WaterAndLowHeadroomCannotBeDestinations()
    {
        var route = new StrategicRoute();
        Floor(route, default);
        var wet = new SceneWaterTile(1, false);
        var water = new SceneWater(1, 1, &wet, null, 0);
        Assert.False(route.Plan(null, water, new Vector3(512, 0, 512)));
        route.Surface.Collect(Quad(new(3000, 920, -1000), new(5000, 920, -1000), new(3000, 920, 1000)), default, null);
        Assert.False(route.Plan(null, default, Goal));
    }

    private static void Floor(StrategicRoute route, Vector3 here)
    {
        route.Surface.Clear(here);
        route.Surface.Collect(Quad(new(-7200, 0, -7200), new(7200, 0, -7200), new(-7200, 0, 7200)), default, null);
    }

    private static void Divider(StrategicRoute route, Vector3 here, float start, float end) =>
        route.Surface.Collect(Quad(new(2100, 0, start), new(2100, 0, end), new(2100, 2000, start)), -here, null);
}
