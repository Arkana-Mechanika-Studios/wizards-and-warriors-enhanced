using System.Text;
using WW.Content.Bsp;
using WW.Content.Navigation;
using WW.Content.Terrain;

namespace WW.Content.Tests.Terrain;

/// <summary>Parses every terrain map and every navigation file of the game copy, checks their invariants, and writes them back byte for byte.</summary>
// new: replaces nothing in the original; tests the readers for .TMR, .nvs and .l2n
public sealed class TerrainAndNavTests
{
    /// <summary>The three terrain maps (spokes 0, 3 and 11): sizes, ranges, the wall/flag rule, and a lossless round trip.</summary>
    [Fact]
    public void EveryTerrainMapParsesAndRoundTrips()
    {
        var files = GameFiles.Find("SPOKE??.TMR");
        var sizes = new List<string>();
        foreach (var path in files)
        {
            var bytes = File.ReadAllBytes(path);
            var map = TerrainMapReader.Parse(bytes);
            sizes.Add($"{map.Width}x{map.Height}");
            Assert.Equal(map.Width * map.Height, map.Tiles.Count);
            Assert.All(map.Tiles, t =>
            {
                Assert.True(t.TextureIndex < TerrainMapReader.NameCount);
                Assert.InRange((int)t.WaterKind, 0, 6);
                Assert.InRange((int)t.WallType, 0, 2);
                Assert.Equal(4096, t.WallHeight);
                Assert.Equal(t.WallFlags != 0, t.WallType != 0); // a wall flag exists exactly where a wall type does
                Assert.All(new[] { t.FirstLight.Corner0, t.FirstLight.Corner1, t.FirstLight.Corner2, t.SecondLight.Corner0, t.SecondLight.Corner1, t.SecondLight.Corner2 },
                    shade => Assert.InRange((int)shade, 0, 31));
            });
            Assert.Equal(TerrainMapReader.NameCount, map.TileNames.Count);
            // every texture a tile uses is one the game loads
            Assert.All(map.Tiles.Where(t => t.TextureIndex != 0), t => Assert.True(map.IsTextureLoaded(t.TextureIndex)));
            Assert.True(bytes.AsSpan().SequenceEqual(WriteMap(map)), path);
        }
        Assert.True(files.Count == 0 || string.Join(",", sizes) == "288x288,288x288,384x384", string.Join(",", sizes));
    }

    /// <summary>A file whose size does not match its dimensions, or whose dimensions are not whole acres, is refused.</summary>
    [Fact]
    public void MalformedTerrainFilesAreRefused()
    {
        var header = new byte[2 * TerrainMapReader.BlockSize];
        BitConverter.GetBytes(33).CopyTo(header, 0);
        BitConverter.GetBytes(32).CopyTo(header, 4);
        Assert.Throws<ContentFormatException>(() => TerrainMapReader.Parse(header)); // 33 is no acre multiple
        BitConverter.GetBytes(32).CopyTo(header, 0);
        Assert.Throws<ContentFormatException>(() => TerrainMapReader.Parse(header)); // the tile records are missing
    }

    /// <summary>All 66 navigation graphs and leaf tables: sizes, link ranges, unique ids, one entry per BSP leaf, lossless round trip.</summary>
    [Fact]
    public void EveryNavigationFilePairParsesAndRoundTrips()
    {
        var graphs = GameFiles.Find("*.nvs");
        var checkedPairs = 0;
        foreach (var graphPath in graphs)
        {
            var stem = Path.GetFileNameWithoutExtension(graphPath);
            var graphBytes = File.ReadAllBytes(graphPath);
            var graph = NavReaders.ParseGraph(graphBytes);
            Assert.True(graph.Points.Select(p => (int)p.Id).Distinct().Count() == graph.Points.Count, stem + ": ids are not unique");
            Assert.All(graph.Points, p => Assert.InRange((int)p.Id, 0, 19999));
            Assert.All(graph.Points, (p, i) => Assert.Equal(i, graph.IndexOfId(p.Id)));
            Assert.True(graphBytes.AsSpan().SequenceEqual(WriteGraph(graph)), stem);

            var leafBytes = File.ReadAllBytes(Path.ChangeExtension(graphPath, ".l2n"));
            var leaves = NavReaders.ParseLeafTable(leafBytes);
            var bsp = BspLevel.Parse(File.ReadAllBytes(Path.Combine(GameFiles.Directory!, stem + ".bsp")));
            NavReaders.Check(graph, leaves, bsp.Leaves.Count);
            Assert.True(leafBytes.AsSpan().SequenceEqual(leaves.PointOfLeaf.SelectMany(v => BitConverter.GetBytes(v)).ToArray()), stem);
            checkedPairs++;
        }
        Assert.True(graphs.Count == 0 || checkedPairs == 66, $"{checkedPairs} navigation pairs, expected 66");
    }

    /// <summary>Malformed navigation files are refused with a clear error.</summary>
    [Fact]
    public void MalformedNavigationFilesAreRefused()
    {
        Assert.Throws<ContentFormatException>(() => NavReaders.ParseGraph(new byte[12])); // signature missing
        var one = new byte[12 + 32];
        BitConverter.GetBytes(NavReaders.Signature).CopyTo(one, 0);
        BitConverter.GetBytes(1).CopyTo(one, 8);
        BitConverter.GetBytes((short)5).CopyTo(one, 12 + 16); // a link to point 5 of a 1-point graph
        Assert.Throws<ContentFormatException>(() => NavReaders.ParseGraph(one));
        Assert.Throws<ContentFormatException>(() => NavReaders.ParseLeafTable(new byte[3]));
    }

    private static byte[] WriteMap(TerrainMap map)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write(map.Width);
        w.Write(map.Height);
        w.Write(map.EditorHeader.Span);
        foreach (var name in map.TileNames)
        {
            w.Write(Encoding.Latin1.GetBytes(name));
        }
        foreach (var t in map.Tiles)
        {
            w.Write(t.TextureIndex);
            w.Write(t.Height);
            w.Write([t.FirstLight.Corner0, t.FirstLight.Corner1, t.FirstLight.Corner2, t.SecondLight.Corner0, t.SecondLight.Corner1, t.SecondLight.Corner2]);
            w.Write(t.WallHeight);
            w.Write([t.WallFlags, t.WaterKind, t.WallType, (byte)0]);
        }
        return stream.ToArray();
    }

    private static byte[] WriteGraph(NavGraph graph)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write(NavReaders.Signature);
        w.Write(graph.EditorCounter);
        w.Write(graph.Points.Count);
        foreach (var p in graph.Points)
        {
            w.Write(p.Position.X);
            w.Write(p.Position.Y);
            w.Write(p.Position.Z);
            w.Write(p.Unknown);
            foreach (var link in p.Links)
            {
                w.Write(link);
            }
            w.Write(p.Flags);
            w.Write(p.Id);
        }
        return stream.ToArray();
    }
}
