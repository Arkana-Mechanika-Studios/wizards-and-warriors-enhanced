using WW.Core;
using WW.Core.Camera;
using WW.Core.Physics;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The shadows under the creatures, as the original's drawing lays them (<c>Shadow_Draw_</c>, <c>Shadow_TerrainDraw_</c>, <c>Shadow_TileSplitDraw_</c>): the
/// square's size from the height over the ground, flat on a floor, cut at the tiles and their diagonals on the outdoor ground; and the walk's scene giving them
/// for the bodies whose shadow byte (+0x7E, held against the recordings' dumps) has one.
/// </summary>
// new: replaces nothing in the original; tests of CreatureShadows and WalkScene.Shadows
public sealed class CreatureShadowTests
{
    private const int Spider = 62;

    [Fact]
    public void OnAFloorTheSquareGrowsWithTheHeight()
    {
        // a floor at 0 under an object 1,000 up: the floor's shadow 64 over it, 936 under the object, so 600 x (1 + 2 x 936 / 4,096) each way
        var (corners, polygons) = Lay(new CreatureShadows(_ => 3, Floor(0f), null), 0, new Vec3(5000f, 1000f, 7000f));
        Assert.Equal([4], polygons);
        var half = (float)(600.0 * (float)(936.0 * 0.000244140625 * 2.0 + 1.0));
        Assert.Equal(new SceneVec3((float)(5000.0 - half), 64f, (float)(7000.0 + half)), corners[0].Position);
        Assert.Equal(new SceneVec3((float)(5000.0 + half), 64f, (float)(7000.0 - half)), corners[2].Position);
        Assert.Equal((0f, 0f), (corners[0].U, corners[0].V));
        Assert.Equal((1f, 1f), (corners[2].U, corners[2].V));
    }

    [Fact]
    public void NoShadowWithoutATextureOrAGround()
    {
        Assert.Empty(Lay(new CreatureShadows(_ => 3, Floor(0f), null), WorldObject.NoShadow, new Vec3(0f, 100f, 0f)).Polygons);
        Assert.Empty(Lay(new CreatureShadows(_ => 3, (Vec3 _, ref Vec3 _) => 0, null), 0, new Vec3(0f, 100f, 0f)).Polygons);
    }

    [Fact]
    public void OnTheGroundItIsCutAtTheTilesAndTheirDiagonals()
    {
        // flat ground at 0, an object standing on it at (1,500, 1,500): no height, so 600 each way, x and z from 900 to 2,100 over three columns and rows of
        // tiles; each piece is cut by its tile's diagonal where the diagonal crosses it
        var (corners, polygons) = Lay(new CreatureShadows(_ => -1, Floor(0f), FlatTiles(4, 4)), 0, new Vec3(1500f, 0f, 1500f));
        Assert.True(polygons.Count > 9, $"{polygons.Count} parts");
        Assert.All(corners, c => Assert.Equal(80f, c.Position.Y));
        Assert.All(corners, c => Assert.InRange(c.Position.X, 900f, 2100f));
        Assert.All(corners, c => Assert.InRange(c.U, -1e-5f, 1f + 1e-5f));
        // the parts cover the square once (their areas add up to 1,200 x 1,200), none crosses a tile's edge or its tile's diagonal
        var area = 0.0;
        var at = 0;
        foreach (var n in polygons)
        {
            var part = corners.GetRange(at, n);
            area += Math.Abs(Area(part));
            var (tileX, tileZ) = ((int)part.Average(c => c.Position.X) >> 10, (int)part.Average(c => c.Position.Z) >> 10);
            Assert.All(part, c => Assert.InRange(c.Position.X, tileX * 1024f, (tileX + 1) * 1024f));
            Assert.All(part, c => Assert.InRange(c.Position.Z, tileZ * 1024f, (tileZ + 1) * 1024f));
            at += n;
        }
        Assert.Equal(1200.0 * 1200.0, area, 1.0);
    }

    [Fact]
    public void TheWalksCreaturesWithAShadowHaveOneUnderThem()
    {
        if (Start("armed-game01") is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var scene = game.Scene.Build(0);
        var objects = scene.ObjectSpan.ToArray();
        var corners = scene.ShadowVertexSpan.ToArray();
        var shadows = scene.ShadowSpan.ToArray();
        // the Giant Tree Spider (creature 62, its save's shadow 0) and the members (no template: texture 0): parts around it, each corner 80 over the ground
        foreach (var slot in new[] { 0, Spider })
        {
            var body = game.World.World.CreatureObjects[slot];
            Assert.Equal(0, body.ShadowTexture);
            var id = objects.First(o => o.Kind == SceneObjectKind.Creature && o.Parent.IsNone && At(o, body)).Id;
            var parts = shadows.Where(s => s.Owner == id).ToArray();
            Assert.NotEmpty(parts);
            var place = body.Creature!.Position;
            foreach (var part in parts)
            {
                for (var k = part.FirstVertex; k < part.FirstVertex + part.VertexCount; k++)
                {
                    var c = corners[k].Position;
                    Assert.InRange(c.X, place.X - 1800f, place.X + 1800f);
                    Assert.InRange(c.Z, place.Z - 1800f, place.Z + 1800f);
                    var ground = new Vec3(c.X, 0f, c.Z);
                    game.World.Terrain!.AdjustBase(ref ground, force: true);
                    Assert.Equal(ground.Y + 80f, c.Y, 0.01f);
                }
            }
        }
        // no shadow under a body whose save cleared it (-1)
        foreach (var s in shadows)
        {
            var owner = objects.First(o => o.Id == s.Owner);
            Assert.Contains(game.World.World.CreatureObjects.Values, b => At(owner, b) && b.ShadowTexture != WorldObject.NoShadow);
        }
        Assert.Contains(game.World.World.CreatureObjects, p => p.Key >= 6 && p.Value.ShadowTexture == WorldObject.NoShadow);
    }

    private static bool At(SceneObject o, WorldObject body) =>
        o.Position == new SceneVec3(body.Position.X, body.Position.Y, body.Position.Z) || (body.Creature is { } c && o.Position == new SceneVec3(c.Position.X, c.Position.Y, c.Position.Z));

    // a line down that meets a floor at a height
    private static CreatureShadows.LineDown Floor(float height) => (Vec3 from, ref Vec3 to) =>
    {
        to = to with { Y = height };
        return StraightLine.Blocked;
    };

    private static (List<SceneShadowVertex> Corners, List<int> Polygons) Lay(CreatureShadows shadows, byte texture, Vec3 at)
    {
        var corners = new List<SceneShadowVertex>();
        var polygons = new List<int>();
        shadows.Add(texture, at, corners, polygons);
        return (corners, polygons);
    }

    // a map of flat tiles at height 0 (both planes y = 0), the diagonals alternating
    private static TerrainTiles FlatTiles(int width, int height)
    {
        var planes = new float[width * height * 10];
        for (var t = 0; t < width * height; t++)
        {
            planes[(t * 10) + 1] = 1f;
            planes[(t * 10) + 6] = 1f;
        }
        var flags = Enumerable.Range(0, width * height).Select(t => (byte)(t % 2 == 0 ? 0x02 : 0)).ToArray();
        return new TerrainTiles(width, height, flags, new short[width * height], planes);
    }

    // the signed area of a polygon in x and z
    private static double Area(List<SceneShadowVertex> polygon)
    {
        var sum = 0.0;
        for (var i = 0; i < polygon.Count; i++)
        {
            var (a, b) = (polygon[i].Position, polygon[(i + 1) % polygon.Count].Position);
            sum += ((double)a.X * b.Z) - ((double)b.X * a.Z);
        }
        return sum / 2;
    }

    private static WalkStart? Start(string fixture)
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the shadows need a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return null;
        }
        var save = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", fixture + ".sav"));
        return LevelLoader.LoadSave(File.ReadAllBytes(save), new FolderGameFiles(game));
    }
}
