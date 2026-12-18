using System.Numerics;
using static WW.Host.Tests.CameraTestMesh;

namespace WW.Host.Tests;

// new: Keep a route through stacked stairs without displaying both storeys at the crossing.
public sealed class StrategicStairTests
{
    [Theory]
    [InlineData(320, 0)]
    [InlineData(-320, 52)]
    [InlineData(320, -72)]
    public void ShortTreadsRemainConnectedAsTheCharacterMoves(int rise, int offset)
    {
        var floor = new StrategicFloor();
        for (var i = 0; i <= 12; i++)
        {
            var x = 176 * i + offset;
            Add(floor, x - 88, x + 88, -340, 340, rise * i);
        }
        var room = floor.Build(Vector3.UnitY * 1536, 0, 512);
        for (var i = 1; i <= 12; i++)
        {
            var centre = new Vector3(176 * i + offset, rise * i, 0);
            Assert.Equal(1, room.Coverage(centre));
            Assert.False(room.Hides(centre + Vector3.UnitY * 850));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2112)]
    public void AReturnFlightCanReachTheFarSideOfItsOwnUnderpass(int start)
    {
        var floor = new StrategicFloor();
        // Walk east, climb north, then turn west and cross the starting passage.
        Add(floor, -2320, 2570, -340, 340, -start);
        for (var i = 0; i < 6; i++)
        {
            Add(floor, 1900, 2570, 340 + i * 256, 596 + i * 256, (i + 1) * 352 - start);
        }
        Add(floor, -340, 2570, 1876, 2540, 2112 - start);
        Add(floor, -340, 340, -2320, 1876, 2112 - start);
        Add(floor, -340, 340, -2320, 1876, 4288 - start);
        var room = floor.Build(Vector3.UnitY * (start + 1536), start, 576);
        Assert.Equal(1, room.Coverage(new Vector3(0, start, 0)));
        Assert.True(room.Hides(new Vector3(0, 2112 - start, 0)));
        // Even at the edge of the crossing the neighbouring flight must
        // not extend through the deck above or below the camera.
        foreach (var x in new[] { -256, 0, 256 })
            Assert.Equal(0, room.Coverage(new Vector3(x, 2112 - start, 0), true, out _));
        Assert.Equal(1, room.Coverage(new Vector3(-1800, 0, 0)));
        Assert.Equal(1, room.Coverage(new Vector3(0, 2112, -1800)));
        Assert.True(room.Hides(new Vector3(0, 4288, -1800)));
        Assert.True(room.Hides(new Vector3(0, 0, -1800)));
    }

    [Fact]
    public void AShortDividerCannotCreateAShortcutToADisconnectedFlight()
    {
        var floor = new StrategicFloor();
        Add(floor, -520, 510, -400, 400, 0);
        Add(floor, 510, 2500, -400, 400, 320);
        Add(floor, 1930, 2500, 400, 2600, 320);
        var divider = Quad(new(510, -1536, -420), new(510, 720, -420), new(510, -1536, 420));
        floor.Collect(divider, default, null);
        var room = floor.Build(Vector3.UnitY * 1536, 0, 900);
        Assert.Equal(1, room.Coverage(new Vector3(510, 500, 0)));
        Assert.True(room.Hides(new Vector3(1600, 320, 0)));
        Assert.True(room.Hides(new Vector3(2100, 320, 2300)));
    }

    [Fact]
    public void AGapBetweenParallelFlightsStaysOpen()
    {
        var floor = new StrategicFloor();
        Add(floor, -500, 2100, -440, 450, 0);
        Add(floor, -500, 2100, 630, 1370, 320);
        var room = floor.Build(Vector3.UnitY * 1536, 0, 512);
        Assert.Equal(1, room.Coverage(new Vector3(1800, 0, 410)));
        Assert.True(room.Hides(new Vector3(1800, 320, 1100)));
    }

    [Theory]
    [InlineData(72, 320, 24)]
    [InlineData(80, -384, -31)]
    [InlineData(96, 352, -26)]
    public void TreadsShorterThanOneCellStillReachTheLanding(int depth, int rise, int shift)
    {
        var floor = new StrategicFloor();
        var edge = shift - depth / 2;
        for (var i = 0; i < 10; i++)
        {
            Add(floor, edge, edge + depth, -45, 45, rise * i);
            edge += depth;
        }
        Add(floor, edge, edge + 850, -240, 240, rise * 10);
        var room = floor.Build(Vector3.UnitY * 1536, 0, 512);
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(1, room.Coverage(new Vector3(shift + i * depth, i * rise, 0)));
        }
        Assert.Equal(1, room.Coverage(new Vector3(edge + 600, rise * 10, 0)));
    }

    [Theory]
    [InlineData(100, 320)]
    [InlineData(24, 768)]
    public void AGapOrAHighLedgeCannotStandInForAMissingStep(int start, int rise)
    {
        var floor = new StrategicFloor();
        Add(floor, -500, 24, -300, 300, 0);
        Add(floor, start, 1250, -300, 300, rise);
        var room = floor.Build(Vector3.UnitY * 1536, 0, 512);
        Assert.True(room.Hides(new Vector3(800, rise, 0)));
    }

    [Fact]
    public void TheRingAndArrowCoverTheVisibleRisersButSkipTheStoreyAbove()
    {
        var stairs = new StrategicFloor();
        Add(stairs, -950, 520, -850, 850, 0);
        Add(stairs, 520, 1160, -850, 850, 480);
        Add(stairs, 1160, 2050, -850, 850, 960);
        var eye = Vector3.UnitY * 1536;
        var focus = new StrategicFocus(eye, Vector2.UnitX, 1)
        {
            Room = stairs.Build(eye, 0, 512),
            RaisedEye = new Vector3(-1800, 5400, 0),
        };
        var marker = new PartyMarker(focus, true, Vector3.Zero);
        var projection = marker.Projection();
        var map = new ShadowMap();
        map.Clear();
        marker.Paint(map, projection);
        Riser(520, 0, 1);
        Riser(1160, 480, 2);
        Riser(520, 2400, 3);
        Assert.Contains(1, map.Owner);
        Assert.Contains(2, map.Owner);
        Assert.DoesNotContain(3, map.Owner);

        void Riser(float x, float y, int id)
        {
            var a = projection.Pixel(new(x, y, -800));
            var b = projection.Pixel(new(x, y + 480, -800));
            var c = projection.Pixel(new(x, y, 800));
            map.Receive(new ShadowFace(a, b, c), id);
            map.Receive(new ShadowFace(b, c, b + c - a), id);
        }
    }

    [Fact]
    public void TheArrowCoversAStoneLipBetweenSampleCentresOnlyOnItsOwnFloor()
    {
        var stairs = new StrategicFloor();
        Add(stairs, -600, 2100, -800, 800, 0);
        var eye = Vector3.UnitY * 1536;
        var focus = new StrategicFocus(eye, Vector2.UnitX, 1) { Room = stairs.Build(eye, 0, 512) };
        var marker = new PartyMarker(focus, true, Vector3.Zero);
        var projection = marker.Projection();
        var map = new ShadowMap();
        var atlas = new ShadowAtlas();
        Assert.True(DrawLip(0));
        Assert.False(DrawLip(2200));
        Assert.False(DrawLip(-1800));

        bool DrawLip(float height)
        {
            map.Clear();
            atlas.Clear();
            marker.Paint(map, projection);
            var lip = new ShadowFace(new(82, 48, height), new(88, 48.1f, height), new(85, 48.3f, height));
            map.Receive(lip, 1);
            Assert.DoesNotContain(1, map.Owner);
            atlas.Add(map, [lip], projection, marker.Colour);
            if (atlas.Mesh() is not { } mesh) return false;
            Assert.Contains((byte)220, mesh.Texture.Rgba);
            return true;
        }
    }

    [Fact]
    public void TheArrowReachesTheNextTreadsButNotTheFloorAbove()
    {
        var floor = new StrategicFloor();
        for (var i = 0; i < 6; i++)
        {
            Add(floor, i * 384 - 192, i * 384 + 192, -480, 480, i * 320);
        }
        var eye = Vector3.UnitY * 1536;
        var focus = new StrategicFocus(eye, Vector2.UnitX, 1) { Room = floor.Build(eye, 0, 512) };
        var map = new ShadowMap();
        map.Clear();
        new PartyMarker(focus, true, Vector3.Zero).Paint(map, new ShadowProjection(Vector2.Zero, radius: 1850));
        map.Receive(new ShadowFace(new(78, 42, 1280), new(95, 42, 1280), new(78, 60, 1280)), 1);
        map.Receive(new ShadowFace(new(78, 42, 3328), new(95, 42, 3328), new(78, 60, 3328)), 2);
        Assert.Contains(1, map.Owner);
        Assert.DoesNotContain(2, map.Owner);
    }

    private static void Add(StrategicFloor floor, int left, int right, int front, int back, int height)
    {
        var y = height - 1536;
        var tread = Quad(new(left, y, front), new(right, y, front), new(left, y, back));
        floor.Collect(tread, default, null);
    }
}
