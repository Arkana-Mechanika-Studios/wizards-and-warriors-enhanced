using WW.Content.Terrain;
using WW.Content.Textures;
using WW.Core.Physics;

namespace WW.Runner.Assets;

/// <summary>
/// The terrain of one world segment as triangles, in chunks of <see cref="ChunkTiles"/> tiles so a host can draw only what is near the camera.
/// Tile (x, y) spans x*1024 .. (x+1)*1024 and y*1024 .. (y+1)*1024 (world x and z); the tile's height is the height of its corner (x, y).
/// Each tile is two triangles; the diagonal runs the other way for tiles with wall flags 2 or 8. A tile with wall flags also carries the forest's (or the castle's)
/// walls along its flagged sides and diagonals, as high as its corners' wall heights, and a canopy over the flagged halves at the walls' tops. Water and trees are not built.
/// The walls and the canopy are opaque as the ground is: their colour index 0 is the palettes' black, not see-through.
/// All three are seen from one side only (<see cref="MeshStyle.OneSided"/>), as the original draws them: the ground from above, a side wall from outside its
/// tile, a diagonal wall from outside its flagged half, the canopy from above; and no ground lies under a flagged half.
/// </summary>
// orig: Terrain_CalcPagePlanes_ (terrain.c) the triangle layout of a tile
// orig: RenderTile_ (tnew.c); the corners' lights, the walls and the canopy
public sealed partial class TerrainMesh
{
    /// <summary>Tiles per chunk edge.</summary>
    public const int ChunkTiles = 16;

    /// <summary>World units per tile edge.</summary>
    public const float TileSize = TerrainTiles.TileSize;

    private const int FirstTileDirectory = 801;
    private const int LastTileDirectory = 806;
    private const int DiagonalFlags = 2 | 8;
    private const int ShadeRows = 32;
    private const int CastleWallType = 2;

    // the wall flags (TerrainTile.WallFlags): the four half-tile diagonals and the four sides
    private const int NorthEastHalf = 0x01;
    private const int NorthWestHalf = 0x02;
    private const int SouthWestHalf = 0x04;
    private const int SouthEastHalf = 0x08;
    private const int AllHalves = 0x0F;
    private const int EastSide = 0x10;
    private const int NorthSide = 0x20;
    private const int WestSide = 0x40;
    private const int SouthSide = 0x80;

    // corner numbers: bit 0 = east (x + 1), bit 1 = north (y + 1)
    private const int C00 = 0;
    private const int C10 = 1;
    private const int C01 = 2;
    private const int C11 = 3;

    private readonly TerrainMap _map;
    private readonly IGameFiles _files;
    private readonly int _spoke;
    private readonly Dictionary<int, TextureImage?> _tileImages = [];
    private readonly Dictionary<string, ShadeTable> _palettes = [];
    private readonly Dictionary<int, TextureImage?> _wallImages = [];
    private readonly Dictionary<(int X, int Z), IReadOnlyList<MeshBatch>> _chunks = [];

    /// <summary>Wraps a parsed terrain map of world segment <paramref name="spoke"/>; tile and wall pictures are read from <paramref name="files"/> when first needed.</summary>
    public TerrainMesh(TerrainMap map, IGameFiles files, int spoke)
    {
        _map = map;
        _files = files;
        _spoke = spoke;
    }

    /// <summary>Tiles along x.</summary>
    public int Width => _map.Width;

    /// <summary>Tiles along z.</summary>
    public int Height => _map.Height;

    /// <summary>The mesh batches of the chunk at chunk coordinates (<paramref name="chunkX"/>, <paramref name="chunkZ"/>), built on first use: the ground by tile texture, then the walls by picture.</summary>
    public IReadOnlyList<MeshBatch> Chunk(int chunkX, int chunkZ)
    {
        if (!_chunks.TryGetValue((chunkX, chunkZ), out var batches))
        {
            batches = Build(chunkX, chunkZ);
            _chunks[(chunkX, chunkZ)] = batches;
        }
        return batches;
    }

    private List<MeshBatch> Build(int chunkX, int chunkZ)
    {
        var ground = new Dictionary<int, Triangles>();
        var walls = new Dictionary<int, Triangles>();
        for (var y = chunkZ * ChunkTiles; y < Math.Min((chunkZ + 1) * ChunkTiles, _map.Height); y++)
        {
            for (var x = chunkX * ChunkTiles; x < Math.Min((chunkX + 1) * ChunkTiles, _map.Width); x++)
            {
                var tile = _map[x, y];
                if (tile.TextureIndex == 0 || TileImage(tile.TextureIndex) is null)
                {
                    continue;                           // type 0 is not drawn (TILE.visible = type != 0); a tile without a picture draws nothing, walls neither
                }
                var corners = Corners(x, y);
                AddGround(tile, corners, Target(ground, tile.TextureIndex));
                if (tile.WallFlags != 0)
                {
                    AddWalls(x, y, tile, corners, walls);
                }
            }
        }
        var batches = ground.Where(e => e.Value.Count > 0)
            .Select(e => new MeshBatch([.. e.Value.Vertices], [.. e.Value.Indices], TileImage(e.Key)!, null, MeshStyle.OneSided)).ToList();
        batches.AddRange(walls.Where(e => WallImage(e.Key) is not null)
            .Select(e => new MeshBatch([.. e.Value.Vertices], [.. e.Value.Indices], WallImage(e.Key)!, null, MeshStyle.OneSided)));
        return batches;
    }

    // The four corners of tile (x, y): place, ground height, the walls' top and the light. The map's last row and column reuse the tile itself, as the original's
    // planes do. The lights are the tile's light bytes 0, 2, 1 and 4 for the corners 00, 10, 01 and 11, as RenderTile_ fills its polygon's corners.
    private Corner[] Corners(int x, int y)
    {
        var tile = _map[x, y];
        var east = x == _map.Width - 1 ? tile : _map[x + 1, y];
        var north = y == _map.Height - 1 ? tile : _map[x, y + 1];
        var both = x == _map.Width - 1 || y == _map.Height - 1 ? tile : _map[x + 1, y + 1];
        return
        [
            MakeCorner(x, y, tile, tile.FirstLight.Corner0),
            MakeCorner(x + 1, y, east, tile.FirstLight.Corner2),
            MakeCorner(x, y + 1, north, tile.FirstLight.Corner1),
            MakeCorner(x + 1, y + 1, both, tile.SecondLight.Corner1),
        ];
    }

    // a corner at tile corner (x, y) whose height and wall height are `owner`'s
    private static Corner MakeCorner(int x, int y, TerrainTile owner, byte light) =>
        new(x * TileSize, y * TileSize, owner.Height, owner.Height + owner.WallHeight, (Math.Min((int)light, ShadeRows - 1) + 1) / (float)ShadeRows);

    // The tile's two ground triangles, each seen from above (its corners turn so), none under a flagged half: the halves 2 and 8 of a tile whose diagonal runs
    // the other way, else 4 and 1.
    // orig: RenderTile_ (tnew.c);: a triangle is drawn when the eye is above its plane and its half's flag is clear
    private void AddGround(TerrainTile tile, Corner[] corners, Triangles target)
    {
        var rotation = TileNames.Canonical(_map.TileNames[tile.TextureIndex]).Rotation;
        var diagonal = (tile.WallFlags & DiagonalFlags) != 0;
        int[][] triangles = diagonal ? [[C01, C11, C00], [C10, C00, C11]] : [[C00, C01, C10], [C11, C10, C01]];
        int[] halves = diagonal ? [NorthWestHalf, SouthEastHalf] : [SouthWestHalf, NorthEastHalf];
        for (var t = 0; t < triangles.Length; t++)
        {
            var triangle = triangles[t];
            if ((tile.WallFlags & halves[t]) != 0)
            {
                continue;
            }
            var start = target.Count;
            foreach (var c in triangle)
            {
                var (u, v) = TextureCorner(c & 1, c >> 1, rotation);
                target.Add(corners[c].X, corners[c].Ground, corners[c].Z, u, v, corners[c].Light);
            }
            target.Indices.AddRange([start, start + 1, start + 2]);
        }
    }

    // The walls of a flagged tile, as RenderTile_ draws them: a side wall along each side flag, a diagonal wall along each half flag unless all four are set,
    // and the canopy over each flagged half at the walls' tops. Tree walls take one of four pictures by the tile's parity and the wall's direction; the castle (wall
    // type 2) has one. The tops' light is the four corners' mean. Each wall is seen from its outer side only (its corners turn so): a side wall from outside the
    // tile, a diagonal wall from outside its flagged half (a diagonal flagged from both halves has a wall for each).
    // orig: RenderTile_ (tnew.c);: each wall drawn when the eye is on the outer side of its plane (s_wall_N and kin, within
    // one unit), the diagonals' normals pointing into their half
    private static void AddWalls(int x, int y, TerrainTile tile, Corner[] corners, Dictionary<int, Triangles> walls)
    {
        var castle = (tile.WallType & 3) == CastleWallType;
        var parity = (x + y) & 1;
        var top = (corners[C00].Light + corners[C10].Light + corners[C01].Light + corners[C11].Light) / 4;
        var acrossNorthSouth = castle ? TerrainWallFiles.CastleWall : parity;
        var acrossEastWest = castle ? TerrainWallFiles.CastleWall : parity ^ 1;
        var flags = tile.WallFlags;
        if ((flags & NorthSide) != 0)
        {
            AddWall(corners[C11], corners[C01], top, Target(walls, acrossNorthSouth));
        }
        if ((flags & WestSide) != 0)
        {
            AddWall(corners[C01], corners[C00], top, Target(walls, acrossEastWest));
        }
        if ((flags & SouthSide) != 0)
        {
            AddWall(corners[C00], corners[C10], top, Target(walls, acrossNorthSouth));
        }
        if ((flags & EastSide) != 0)
        {
            AddWall(corners[C10], corners[C11], top, Target(walls, acrossEastWest));
        }
        var halves = flags & AllHalves;
        if (halves != 0 && halves != AllHalves)
        {
            var across = castle ? TerrainWallFiles.CastleWall : parity + 2;
            var along = castle ? TerrainWallFiles.CastleWall : (parity ^ 1) + 2;
            AddDiagonal(halves, NorthEastHalf, corners[C01], corners[C10], top, Target(walls, across));
            AddDiagonal(halves, SouthWestHalf, corners[C10], corners[C01], top, Target(walls, across));
            AddDiagonal(halves, NorthWestHalf, corners[C00], corners[C11], top, Target(walls, along));
            AddDiagonal(halves, SouthEastHalf, corners[C11], corners[C00], top, Target(walls, along));
        }
        AddCanopy(flags, corners, top, Target(walls, castle ? TerrainWallFiles.CastleCanopy : TerrainWallFiles.TreeCanopy));
    }

    // the diagonal wall of a flagged half, seen from outside it
    private static void AddDiagonal(int halves, int half, Corner first, Corner second, float topLight, Triangles target)
    {
        if ((halves & half) != 0)
        {
            AddWall(first, second, topLight, target);
        }
    }

    // A wall from corner `first` to corner `second`: the picture's left edge at `first`, its top row at the walls' top, its bottom row on the ground; seen from
    // the side where `first` is on the left.
    private static void AddWall(Corner first, Corner second, float topLight, Triangles target)
    {
        var start = target.Count;
        target.Add(first.X, first.Top, first.Z, 0f, 0f, topLight);
        target.Add(second.X, second.Top, second.Z, 1f, 0f, topLight);
        target.Add(second.X, second.Ground, second.Z, 1f, 1f, second.Light);
        target.Add(first.X, first.Ground, first.Z, 0f, 1f, first.Light);
        target.Indices.AddRange([start, start + 1, start + 2, start, start + 2, start + 3]);
    }

    // The canopy over the flagged halves, at the walls' tops: the first triangle for the halves 1 and 2, the second for 4 and 8; the picture laid once over the tile
    // (its top row along the north side, its left column along the west).
    private static void AddCanopy(int flags, Corner[] corners, float light, Triangles target)
    {
        var diagonal = (flags & DiagonalFlags) != 0;
        if ((flags & (NorthEastHalf | NorthWestHalf)) != 0)
        {
            AddCanopyTriangle(diagonal ? [C00, C01, C11] : [C01, C11, C10], corners, light, target);
        }
        if ((flags & (SouthWestHalf | SouthEastHalf)) != 0)
        {
            AddCanopyTriangle(diagonal ? [C11, C10, C00] : [C10, C00, C01], corners, light, target);
        }
    }

    private static void AddCanopyTriangle(int[] triangle, Corner[] corners, float light, Triangles target)
    {
        var start = target.Count;
        foreach (var c in triangle)
        {
            target.Add(corners[c].X, corners[c].Top, corners[c].Z, c & 1, 1 - (c >> 1), light);
        }
        target.Indices.AddRange([start, start + 1, start + 2]);
    }

    private static Triangles Target(Dictionary<int, Triangles> byKey, int key)
    {
        if (!byKey.TryGetValue(key, out var target))
        {
            target = new Triangles();
            byKey[key] = target;
        }
        return target;
    }

    /// <summary>
    /// The texture coordinates (u across the picture, v down it, 0..1) of tile corner (<paramref name="cx"/>, <paramref name="cz"/>) (1 = the corner
    /// at x + 1, z + 1) for a tile drawn with <paramref name="steps"/> rotation steps (<see cref="TileNames.Canonical"/>). Unrotated, the picture's first row lies
    /// along the tile's north side (z + 1) and its first column along the west (x); each step turns the picture a quarter: (u, v) becomes (1 - v, u). So the
    /// name's bytes 0..3 sit at the picture's corners bottom right, bottom left, top left, top right, the tile's corners (x+1, z), (x, z), (x, z+1), (x+1, z+1).
    /// </summary>
    // orig: RenderTile_ (tnew.c): TERRMAP +0x18 (mipflag) of the texture picks one of four corner uv sets (jump table)
    // orig: TerBSP_SetUVData_ (terbsp.c) the same four turns for building faces drawn as terrain (jump table)
    internal static (float U, float V) TextureCorner(float cx, float cz, int steps)
    {
        float u = cx, v = 1 - cz;
        for (var i = 0; i < steps; i++)
        {
            (u, v) = (1 - v, u);
        }
        return (u, v);
    }

    // The 128 x 128 picture of a tile texture number, or null if the game loads none for it.
    private TextureImage? TileImage(int textureIndex)
    {
        if (_tileImages.TryGetValue(textureIndex, out var cached))
        {
            return cached;
        }
        TextureImage? image = null;
        if (_map.IsTextureLoaded(textureIndex))
        {
            var file = TileNames.Canonical(_map.TileNames[textureIndex]).FileName;
            for (var directory = FirstTileDirectory; directory <= LastTileDirectory && image is null; directory++)
            {
                var path = $"tiles/{directory}/{file}.mip";
                if (_files.Exists(path))
                {
                    var texture = TileTextureReader.Parse(_files.Read(path));
                    image = ModPictures.OfFile(_files, path, Colour(texture.Indices.Span, TileTexture.Size, TileTexture.Size, Palette($"tiles/{directory}/pal.p16")));
                }
            }
        }
        _tileImages[textureIndex] = image;
        return image;
    }

    // The picture of wall slot `slot` (TerrainWallFiles), or null if the game folder lacks it; opaque, colour index 0 drawn as its palette's colour (black in
    // every row of forwal.p16, plmwal.p16 and caswal.p16), so the gaps between a wall's trunks are black where the original's are, not the backdrop.
    // orig: RenderTile_ (tnew.c); the walls are terrain polygons of kind 3, the canopy of kind 0 (DrawNewPoly_, Terrain_AddPoly_)
    // orig: Terrain_NewerPoly_ (tpoly2.c); a near wall (a corner word +8 above 0x39000000) through perspectScan_
    // orig: asm_PerspectiveScanline79_ (_tpoly.asm); the 128 x 512 scanline writes every texel (no colour 0 test)
    // orig: Terrain_DrawTri_ (tpoly2.c); a far wall: asm_TerrainScanline_ (opaque) for every kind but 1 (the crowns': asm_SpriteScanline_, masked)
    private TextureImage? WallImage(int slot)
    {
        if (!_wallImages.TryGetValue(slot, out var image))
        {
            var path = TerrainWallFiles.Picture(_spoke, slot);
            var palette = TerrainWallFiles.Palette(_spoke, slot);
            if (_files.Exists(path) && _files.Exists(palette))
            {
                var bitmap = IndexedBitmapReader.Parse(_files.Read(path));
                image = ModPictures.OfFile(_files, path, Colour(bitmap.Indices.Span, bitmap.Width, bitmap.Height, Palette(palette)));
            }
            _wallImages[slot] = image;
        }
        return image;
    }

    private ShadeTable Palette(string path)
    {
        if (!_palettes.TryGetValue(path, out var palette))
        {
            palette = ShadeTableReader.Parse(_files.Read(path));
            _palettes[path] = palette;
        }
        return palette;
    }

    // An 8-bit picture at full brightness (the shade table's last row); the vertices' light darkens it.
    private static TextureImage Colour(ReadOnlySpan<byte> indices, int width, int height, ShadeTable palette)
    {
        var rgba = new byte[width * height * 4];
        for (var i = 0; i < width * height; i++)
        {
            Rgb565.Write(palette.Color(ShadeRows - 1, indices[i]), 255, rgba, i * 4);
        }
        return new TextureImage(width, height, rgba);
    }

    /// <summary>A corner of a tile: its place, the ground's height, the walls' top and the light (0..1).</summary>
    // new: no original counterpart; RenderTile_ keeps the same in its polygon's corner records
    private readonly record struct Corner(float X, float Z, float Ground, float Top, float Light);

    /// <summary>Vertices and indices of one mesh batch being built.</summary>
    // new: no original counterpart; a builder's buffer
    private sealed class Triangles
    {
        public List<float> Vertices { get; } = [];

        public List<int> Indices { get; } = [];

        public int Count => Vertices.Count / MeshBatch.Stride;

        public void Add(float x, float y, float z, float u, float v, float light) => Vertices.AddRange([x, y, z, u, v, light, 0f, 0f]);
    }
}
