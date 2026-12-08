using WW.Content.Terrain;

namespace WW.Content.Tests.Terrain;

/// <summary>
/// Terrain tile pictures: the name-rotation rule of the original is applied to a made-up name, then to every name of the three terrain
/// maps: each must find its canonical file among the shipped <c>tiles/80n/*.mip</c> files, which also shows the rule is the original's.
/// </summary>
// new: replaces nothing in the original; tests of TileNames and TileTextureReader
public sealed class TileTextureTests
{
    [Fact]
    public void ANameTurnsToItsSmallestRotation()
    {
        Assert.Equal(("1111", 0), TileNames.Canonical("1111"));
        Assert.Equal(("1113", 3), TileNames.Canonical("3111"));       // rotated right by three bytes: 3111 -> 1311 -> 1131 -> 1113
        Assert.Equal(("1113", 0), TileNames.Canonical("1113"));
    }

    [Fact]
    public void EveryTileTheMapsLoadHasAFileOfItsCanonicalName()
    {
        foreach (var path in GameFiles.Find("*.tmr"))
        {
            var map = TerrainMapReader.Parse(File.ReadAllBytes(path));
            for (var i = 1; i < map.TileNames.Count; i++)
            {
                if (!map.IsTextureLoaded(i))
                {
                    continue;
                }
                var file = TileNames.Canonical(map.TileNames[i]).FileName;
                var found = Enumerable.Range(801, 6).Select(d => Path.Combine(GameFiles.Directory!, "tiles", d.ToString(), file + ".mip")).FirstOrDefault(File.Exists);
                Assert.True(found is not null, $"{Path.GetFileName(path)}: tile {i} '{map.TileNames[i]}' -> {file}.mip is in no tile folder");
                Assert.Equal(TileTexture.Size * TileTexture.Size, TileTextureReader.Parse(File.ReadAllBytes(found!)).Indices.Length);
            }
        }
    }
}
