using WW.Core;
using WW.Core.Camera;
using WW.Core.Physics;
using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>
/// The shadow under a drawn object, as the original lays it: a square of the shadow picture around the ground straight below the object, larger the higher the
/// object stands over it; flat on an interior's floor, or cut along the outdoor tiles and their diagonals and laid on the ground's triangles.
/// </summary>
// orig: Shadow_Draw_, Shadow_TerrainDraw_, Shadow_TileSplitDraw_ (mshadow.c); as the original behaves
// C: the polygons' drawing (clipDrawPoly_ with shadowVal 4, or the card's translucency 0x8004) is the host's; u and v are given 0 to 1, not in texels
internal sealed class CreatureShadows(Func<Vec3, int> areaAt, CreatureShadows.LineDown line, TerrainTiles? terrain)
{
    /// <summary>A straight line down to the ground: its flags (<see cref="StraightLine.Blocked"/> where it met something); <paramref name="to"/> where it stopped.</summary>
    // new: the line's seam: CameraHit_ as the caller holds it
    public delegate int LineDown(Vec3 from, ref Vec3 to);

    // g_shadowmap's 127 entries; a byte outside 0 to 126 (0xFF: none) draws nothing
    private const int Textures = 127;
    // Model_Draw_ calls Shadow_Draw_(1200.0, 1200.0); Shadow_Draw_ halves both
    private const float HalfSize = 600f;
    // the line from 1,024 above the object to 16,384 below it; the floor's shadow 64 over the ground it met
    private const float Above = 1024f, Below = -16384f, OverFloor = 64f;
    // the height over the ground grows the square: 1 + 2 x height / 4,096, the height at most 4,096
    private const double MostHeight = 4096.0, PerHeight = 0.000244140625, Growth = 2.0;
    // Shadow_TileSplitDraw_: a corner nearer the diagonal than 0.01 lies on it; each corner 80 over the ground
    private const double OnDiagonal = 0.01;
    private const float OverGround = 80f;
    // _s_splitnorm: the diagonals' normals, the first for a tile whose wall byte has 2 or 8 (the other way), the second for the rest
    private const float Diagonal = 0.70710677f;
    private const byte DiagonalOtherWay = 0x02 | 0x08;
    private const int TileSize = TerrainTiles.TileSize, TileShift = TerrainTiles.TileShift;

    /// <summary>
    /// Adds the shadow of an object whose shadow byte is <paramref name="texture"/>, standing at <paramref name="at"/>: its polygons' corners to
    /// <paramref name="corners"/> and each polygon's corner count to <paramref name="polygons"/>. Nothing for no shadow or no ground below within 16,384.
    /// </summary>
    // orig: Shadow_Draw_ (mshadow.c); as the original behaves
    // C: the place is the creature's (gMonster +0x10) for an object tagged as a creature's, the object's own (+8) for the rest: the caller's
    // C: only shadow00.bmp is named (Init_ShadowTexture_); another number's Set_ShadowTexture_ would stop the game on the empty name, and no template has one
    // C: the plane test against _s_pnorm (0, 1, 0), which nothing writes, always passes
    public void Add(byte texture, Vec3 at, List<SceneShadowVertex> corners, List<int> polygons)
    {
        if ((sbyte)texture < 0 || texture >= Textures)
        {
            return;
        }
        var area = areaAt(at);
        var from = at with { Y = (float)((double)at.Y + Above) };
        var to = at with { Y = (float)((double)at.Y + Below) };
        if ((line(from, ref to) & StraightLine.Blocked) == 0)
        {
            return;
        }
        var ground = (float)((double)to.Y + OverFloor);
        var height = (float)((double)(float)((double)from.Y - Above) - ground);
        if (X87.Above(0.0, height))
        {
            height = 0f;
        }
        if (X87.Above(height, MostHeight))
        {
            height = (float)MostHeight;
        }
        var grow = (float)(height * PerHeight * Growth + 1.0);
        var half = (float)(HalfSize * grow);
        float left = (float)((double)to.X - half), right = (float)((double)to.X + half);
        float near = (float)((double)to.Z - half), far = (float)((double)to.Z + half);
        if (area == -1 && terrain is not null)
        {
            OnTheGround(terrain, left, right, near, far, corners, polygons);
            return;
        }
        // an interior's floor: one square, its first corner at the far left
        corners.Add(Corner(left, ground, far, 0f, 0f));
        corners.Add(Corner(right, ground, far, 1f, 0f));
        corners.Add(Corner(right, ground, near, 1f, 1f));
        corners.Add(Corner(left, ground, near, 0f, 1f));
        polygons.Add(4);
    }

    // the square cut at every tile's edge (whole units, 1,024 apart), each piece with its share of the picture, split along its tile's diagonal
    // orig: Shadow_TerrainDraw_ (mshadow.c); as the original behaves: the edges chopped (__CHP), the rows from the near edge, the columns from the left
    private static void OnTheGround(TerrainTiles tiles, float left, float right, float near, float far, List<SceneShadowVertex> corners, List<int> polygons)
    {
        int x0 = X87.Chop(left), x1 = X87.Chop(right), z0 = X87.Chop(near), z1 = X87.Chop(far);
        var perX = (float)(1.0 / (x1 - x0));
        var perZ = (float)(1.0 / (z0 - z1));
        var vAt = 1f;
        for (var z = z0; z < z1;)
        {
            var zNext = Math.Min(((z + TileSize) >> TileShift) << TileShift, z1);
            var vNext = (float)((zNext - z) * (double)perZ + vAt);
            var uAt = 0f;
            for (var x = x0; x < x1;)
            {
                var xNext = Math.Min(((x + TileSize) >> TileShift) << TileShift, x1);
                var uNext = (float)((xNext - x) * (double)perX + uAt);
                Split(tiles, [Corner(x, 0f, zNext, uAt, vNext), Corner(xNext, 0f, zNext, uNext, vNext), Corner(xNext, 0f, z, uNext, vAt), Corner(x, 0f, z, uAt, vAt)],
                    corners, polygons);
                (x, uAt) = (xNext, uNext);
            }
            (z, vAt) = (zNext, vNext);
        }
    }

    // a piece split by its tile's diagonal (from the near left corner to the far right for a tile turned the other way, from the far left to the near right for
    // the rest), when it has corners on both sides; each part's corners stood on the ground and lifted 80
    // orig: Shadow_TileSplitDraw_ (mshadow.c); as the original behaves: the tile of the near left corner (Terrain_XYToTile_), its byte +0x1A
    // C: the original's line runs through the piece's own far corner (the right one, or the left), which is the tile's diagonal only for a whole tile: a
    // narrower piece's parts then leave the ground's triangles and sink under a slope's fold. The original's software drawing paints them over the ground
    // whole; ours tests depth, so its line is the tile's own diagonal, and every part lies on one triangle of the ground
    private static void Split(TerrainTiles tiles, SceneShadowVertex[] piece, List<SceneShadowVertex> corners, List<int> polygons)
    {
        int tx = X87.Chop(piece[3].Position.X) >> TileShift, tz = X87.Chop(piece[3].Position.Z) >> TileShift;
        var otherWay = tx >= 0 && tz >= 0 && tx < tiles.Width && tz < tiles.Height && (tiles.WallFlags[tz * tiles.Width + tx] & DiagonalOtherWay) != 0;
        var normalX = otherWay ? Diagonal : -Diagonal;
        var (throughX, throughZ) = ((otherWay ? tx + 1 : tx) << TileShift, (tz + 1) << TileShift);
        var plane = (float)((double)throughX * normalX - (double)throughZ * Diagonal);
        Span<float> side = stackalloc float[4];
        Span<int> kind = stackalloc int[4];
        int above = 0, below = 0;
        for (var i = 0; i < 4; i++)
        {
            side[i] = (float)((double)piece[i].Position.X * normalX - (double)piece[i].Position.Z * Diagonal - plane);
            kind[i] = side[i] > OnDiagonal ? 0 : side[i] < -OnDiagonal ? 1 : 2;
            above += kind[i] == 0 ? 1 : 0;
            below += kind[i] == 1 ? 1 : 0;
        }
        if (above == 0 || below == 0)
        {
            Lay(tiles, piece, corners, polygons);
            return;
        }
        var first = new List<SceneShadowVertex>(6);
        var second = new List<SceneShadowVertex>(6);
        for (var i = 0; i < 4; i++)
        {
            var j = (i + 1) % 4;
            if (kind[i] != 1)
            {
                first.Add(piece[i]);
            }
            if (kind[i] != 0)
            {
                second.Add(piece[i]);
            }
            if (kind[i] != 2 && kind[j] != 2 && kind[j] != kind[i])
            {
                var cut = Between(piece[i], piece[j], side[i] / (side[i] - side[j]));
                first.Add(cut);
                second.Add(cut);
            }
        }
        Lay(tiles, [.. first], corners, polygons);
        Lay(tiles, [.. second], corners, polygons);
    }

    // a polygon's corners each stood on the ground (Terrain_AdjustBase_ with force; off the map it keeps 0) and lifted 80
    private static void Lay(TerrainTiles tiles, SceneShadowVertex[] polygon, List<SceneShadowVertex> corners, List<int> polygons)
    {
        foreach (var c in polygon)
        {
            var at = new Vec3(c.Position.X, c.Position.Y, c.Position.Z);
            tiles.AdjustBase(ref at, force: true);
            corners.Add(c with { Position = new SceneVec3(at.X, (float)((double)at.Y + OverGround), at.Z) });
        }
        polygons.Add(polygon.Length);
    }

    // the point a part of the way from one corner to the next, every float moved alike
    private static SceneShadowVertex Between(SceneShadowVertex a, SceneShadowVertex b, float t) => Corner(
        (float)((b.Position.X - a.Position.X) * (double)t + a.Position.X), (float)((b.Position.Y - a.Position.Y) * (double)t + a.Position.Y),
        (float)((b.Position.Z - a.Position.Z) * (double)t + a.Position.Z), (float)((b.U - a.U) * (double)t + a.U), (float)((b.V - a.V) * (double)t + a.V));

    private static SceneShadowVertex Corner(float x, float y, float z, float u, float v) => new(new SceneVec3(x, y, z), u, v);
}
