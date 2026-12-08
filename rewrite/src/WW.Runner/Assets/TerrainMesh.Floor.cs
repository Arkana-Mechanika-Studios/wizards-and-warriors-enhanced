using System.Numerics;
using WW.Content.Terrain;

namespace WW.Runner.Assets;

// new: the building faces the original draws as terrain (BspMesh.TerrainFaces), laid with the terrain's tiles
public sealed partial class TerrainMesh
{
    /// <summary>
    /// The building faces the original draws as terrain, each at its own height and laid with the tiles under it: cut along the tiles' edges and their
    /// triangles' diagonal, each piece takes its tile's picture and turn and the light of the tile's triangle it lies in, as the ground there is drawn. Where
    /// such a face lies on the ground (a town's front laid over the grass) it shows as the ground does, so the two never show through each other.
    /// </summary>
    /// <param name="faces">The faces' corners in world units.</param>
    // orig: TerBSP_DrawBSPPolyAsTerrain_, TerBSP_ClipToTile_, TerBSP_SetUVData_, TerBSP_SetLightData_ (terbsp.c)
    // C: the original cuts a face by each tile's square and takes the tile's picture and its turn (TerBSP_SetUVData_ reads the tile's texture and turn
    // C: tables); its light (TerBSP_SetLightData_) is the tile's light bytes over the triangle the point lies in; here the triangle is the ground mesh's own
    public IReadOnlyList<MeshBatch> Floor(IEnumerable<Vector3[]> faces)
    {
        var ground = new Dictionary<int, Triangles>();
        foreach (var face in faces)
        {
            var (firstX, lastX) = Span(face.Min(c => c.X), face.Max(c => c.X), _map.Width);
            var (firstZ, lastZ) = Span(face.Min(c => c.Z), face.Max(c => c.Z), _map.Height);
            for (var y = firstZ; y <= lastZ; y++)
            {
                for (var x = firstX; x <= lastX; x++)
                {
                    var tile = _map[x, y];
                    if (tile.TextureIndex == 0 || TileImage(tile.TextureIndex) is null)
                    {
                        continue;
                    }
                    var (x0, z0) = (x * TileSize, y * TileSize);
                    var piece = Cut(Cut(Cut(Cut(face, 1f, 0f, -x0), -1f, 0f, x0 + TileSize), 0f, 1f, -z0), 0f, -1f, z0 + TileSize);
                    if (piece.Count >= 3)
                    {
                        AddFloorPiece(tile, Corners(x, y), piece, Target(ground, tile.TextureIndex));
                    }
                }
            }
        }
        return [.. ground.Select(e => new MeshBatch([.. e.Value.Vertices], [.. e.Value.Indices], TileImage(e.Key)!, null, MeshStyle.None))];
    }

    // the tiles a stretch from `low` to `high` covers, held to the map
    private static (int First, int Last) Span(float low, float high, int tiles) =>
        (Math.Clamp((int)MathF.Floor(low / TileSize), 0, tiles - 1), Math.Clamp((int)MathF.Floor(high / TileSize), 0, tiles - 1));

    // a piece within one tile cut once more along the tile's diagonal: each half is drawn with its ground triangle's picture turn and light
    private void AddFloorPiece(TerrainTile tile, Corner[] corners, List<Vector3> piece, Triangles target)
    {
        var rotation = TileNames.Canonical(_map.TileNames[tile.TextureIndex]).Rotation;
        var (x0, z0) = (corners[C00].X, corners[C00].Z);
        // the two ground triangles of AddGround, each with the half-plane (in the tile's 0..1 square) it covers: a u + b v + c >= 0
        (int[] Triangle, float A, float B, float C)[] halves = (tile.WallFlags & DiagonalFlags) != 0
            ? [([C01, C11, C00], -1f, 1f, 0f), ([C10, C00, C11], 1f, -1f, 0f)]
            : [([C00, C01, C10], -1f, -1f, 1f), ([C11, C10, C01], 1f, 1f, -1f)];
        foreach (var (triangle, a, b, c) in halves)
        {
            var half = Cut(piece, a / TileSize, b / TileSize, c - (a * x0 / TileSize) - (b * z0 / TileSize));
            if (half.Count < 3)
            {
                continue;
            }
            var start = target.Count;
            foreach (var p in half)
            {
                var (u, v) = TextureCorner((p.X - x0) / TileSize, (p.Z - z0) / TileSize, rotation);
                target.Add(p.X, p.Y, p.Z, u, v, Light(corners[triangle[0]], corners[triangle[1]], corners[triangle[2]], p));
            }
            for (var k = 1; k + 1 < half.Count; k++)
            {
                target.Indices.AddRange([start, start + k, start + k + 1]);
            }
        }
    }

    // the light at a point of a ground triangle, between its three corners' lights as the ground's own triangle spreads them
    private static float Light(Corner a, Corner b, Corner c, Vector3 p)
    {
        var area = ((b.X - a.X) * (c.Z - a.Z)) - ((c.X - a.X) * (b.Z - a.Z));
        if (area == 0f)
        {
            return a.Light;
        }
        var wb = (((p.X - a.X) * (c.Z - a.Z)) - ((c.X - a.X) * (p.Z - a.Z))) / area;
        var wc = (((b.X - a.X) * (p.Z - a.Z)) - ((p.X - a.X) * (b.Z - a.Z))) / area;
        return (a.Light * (1f - wb - wc)) + (b.Light * wb) + (c.Light * wc);
    }

    // the part of a polygon where a x + b z + c >= 0 (one pass of a polygon clip), its corners in order
    private static List<Vector3> Cut(IReadOnlyList<Vector3> polygon, float a, float b, float c)
    {
        var kept = new List<Vector3>(polygon.Count + 2);
        for (var i = 0; i < polygon.Count; i++)
        {
            var (p, q) = (polygon[i], polygon[(i + 1) % polygon.Count]);
            var (dp, dq) = ((a * p.X) + (b * p.Z) + c, (a * q.X) + (b * q.Z) + c);
            if (dp >= 0f)
            {
                kept.Add(p);
            }
            if ((dp >= 0f) != (dq >= 0f))
            {
                kept.Add(Vector3.Lerp(p, q, dp / (dp - dq)));
            }
        }
        return kept;
    }
}
