using WW.Content.Terrain;

namespace WW.Content.Tests.Terrain;

/// <summary>
/// Oracle check for a format that exists only once the player is in a level: the terrain the ORIGINAL holds in memory after
/// <c>Terrain_Load_</c> (dumped from the running port build with the saved game loaded, by a study tool:
/// the name table, the header and the 28-byte runtime tile of every square) equals what the rewrite's reader makes of the
/// file. Reported "NOT RUN" when a dump or the game copy is missing.
/// </summary>
// new: replaces nothing in the original; oracle test (study section 3.1)
public sealed class TerrainOracleTests
{
    private const int RuntimeTileSize = 28;
    private const int LightBytes = 18;

    /// <summary>The 4096-byte name table and the header of the loaded map are the file's bytes, and the header holds the dimensions.</summary>
    [Fact]
    public void NameTableAndHeaderEqualTheOriginalsMemory()
    {
        var blt = OracleDumps.Read("tomBLT", nameof(NameTableAndHeaderEqualTheOriginalsMemory));
        var head = OracleDumps.Read("tomHead", nameof(NameTableAndHeaderEqualTheOriginalsMemory));
        if (blt is null || head is null)
        {
            return;
        }
        var (map, file) = LoadMapOf(head);
        Assert.True(file.AsSpan(0, TerrainMapReader.BlockSize).SequenceEqual(head), "header differs");
        var names = file.AsSpan(TerrainMapReader.BlockSize, TerrainMapReader.BlockSize);
        Assert.True(names.SequenceEqual(blt), "name table differs");
        Assert.Equal(TerrainMapReader.NameCount, map.TileNames.Count);
    }

    /// <summary>
    /// Every runtime tile equals the reader's tile: texture, height, the unused word, the six shade rows (the original copies each
    /// to three channels), water, wall flags, wall type (the runtime may have set bit 7, the ray caster's mark) and visibility.
    /// </summary>
    [Fact]
    public void EveryTileEqualsTheOriginalsMemoryAfterTerrainLoad()
    {
        var head = OracleDumps.Read("tomHead", nameof(EveryTileEqualsTheOriginalsMemoryAfterTerrainLoad));
        var tiles = OracleDumps.Read("tiles", nameof(EveryTileEqualsTheOriginalsMemoryAfterTerrainLoad));
        if (head is null || tiles is null)
        {
            return;
        }
        var (map, _) = LoadMapOf(head);
        Assert.Equal(map.Width * map.Height * RuntimeTileSize, tiles.Length);
        for (var i = 0; i < map.Tiles.Count; i++)
        {
            var t = map.Tiles[i];
            var m = tiles.AsSpan(i * RuntimeTileSize, RuntimeTileSize);
            var where = $"tile {i % map.Width},{i / map.Width}";
            Assert.True(BitConverter.ToUInt16(m[0..2]) == t.TextureIndex, where + " texture");
            Assert.True(BitConverter.ToInt16(m[2..4]) == t.Height, where + " height");
            Assert.True(BitConverter.ToInt16(m[4..6]) == t.WallHeight, where + " wall height");
            byte[] shade = [t.FirstLight.Corner0, t.FirstLight.Corner1, t.FirstLight.Corner2, t.SecondLight.Corner0, t.SecondLight.Corner1, t.SecondLight.Corner2];
            for (var k = 0; k < shade.Length; k++)
            {
                for (var channel = 0; channel < 3; channel++)
                {
                    Assert.True(m[6 + (3 * k) + channel] == shade[k], $"{where} light {k}");
                }
            }
            Assert.True(m[6 + LightBytes] == t.WaterKind, where + " water");
            Assert.True((m[7 + LightBytes] & 0x7F) == t.WallType, where + " wall type");
            Assert.True(m[8 + LightBytes] == t.WallFlags, where + " wall flags");
            Assert.True((m[9 + LightBytes] != 0) == (t.TextureIndex != 0), where + " visible");
        }
    }

    /// <summary>The map the dump was taken from: the game copy's terrain file whose header is the dumped header.</summary>
    private static (TerrainMap Map, byte[] File) LoadMapOf(byte[] header)
    {
        foreach (var path in GameFiles.Find("SPOKE??.TMR"))
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.AsSpan(0, TerrainMapReader.BlockSize).SequenceEqual(header))
            {
                return (TerrainMapReader.Parse(bytes), bytes);
            }
        }
        throw new InvalidOperationException("no terrain file of the game copy has the dumped header");
    }
}
