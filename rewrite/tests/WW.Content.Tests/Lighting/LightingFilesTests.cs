using WW.Content.Bsp;
using WW.Content.Lighting;

namespace WW.Content.Tests.Lighting;

/// <summary>Parses every lighting file of the game copy and checks them against the level BSP they belong to.</summary>
public class LightingFilesTests
{
    private static string Sibling(string path, string ext) => Path.ChangeExtension(path, ext);

    /// <summary>The level BSPs in the game root (the vehicle BSPs under models have no lighting files).</summary>
    private static IReadOnlyList<string> RootBsp(string test) =>
        GameFiles.Find("*.bsp", false, test).Where(p => File.Exists(Sibling(p, ".lf"))).ToList();

    [Fact]
    public void EveryLightmapFaceTableMatchesItsBspAndTexels()
    {
        var parsed = 0;
        foreach (var bspPath in RootBsp(nameof(EveryLightmapFaceTableMatchesItsBspAndTexels)))
        {
            var faceCount = BspLevel.Parse(File.ReadAllBytes(bspPath)).Faces.Count;
            // .lf pairs with .ls (2 bytes per texel), .lfs with .lss (1 byte per texel).
            foreach (var (tableExt, texelExt, bytesPerTexel) in new[] { (".lf", ".ls", 2), (".lfs", ".lss", 1) })
            {
                var table = LightmapFaceTable.Parse(File.ReadAllBytes(Sibling(bspPath, tableExt)));
                var texels = LightmapTexels.Parse(File.ReadAllBytes(Sibling(bspPath, texelExt)));
                var name = Path.GetFileName(bspPath) + tableExt;
                Assert.True(table.Faces.Count == faceCount, $"{name}: {table.Faces.Count} records for {faceCount} faces");
                foreach (var f in table.Faces)
                {
                    Assert.True(f.Width >= 0 && f.Height >= 0 && f.TexelCount == f.Width * f.Height, $"{name}: count {f.TexelCount} vs {f.Width}x{f.Height}");
                    Assert.True(f.TexelOffset >= 0 && (long)f.TexelOffset + (long)f.TexelCount * bytesPerTexel <= texels.Data.Length, $"{name}: texels outside the blob");
                }
                parsed++;
            }
        }
        Console.WriteLine($"{parsed} lightmap table/texel pairs parsed");
    }

    [Fact]
    public void EveryLightListHasAColourPerLightAndMatchesTheEntities()
    {
        foreach (var bspPath in RootBsp(nameof(EveryLightListHasAColourPerLightAndMatchesTheEntities)))
        {
            var bsp = BspLevel.Parse(File.ReadAllBytes(bspPath));
            var lights = PointLightList.Parse(File.ReadAllBytes(Sibling(bspPath, ".lgt")));
            var colors = LightColorList.Parse(File.ReadAllBytes(Sibling(bspPath, ".rgb")));
            var name = Path.GetFileName(bspPath);
            Assert.True(lights.Lights.Count == colors.Colors.Count, $"{name}: {lights.Lights.Count} lights, {colors.Colors.Count} colours");
            // The entity lump holds at most 100 light entities (engine limit, UNCERTAIN) while .lgt has all lights.
            Assert.True(bsp.Lights.Count == Math.Min(lights.Lights.Count, 100), $"{name}: {lights.Lights.Count} .lgt lights, {bsp.Lights.Count} light entities");
            Assert.All(lights.Lights, l => Assert.True(l.Intensity >= 0 && float.IsFinite(l.Intensity), $"{name}: intensity {l.Intensity}"));
        }
    }

    [Fact]
    public void EveryLightingFileOfEachKindParses()
    {
        foreach (var ext in new[] { ".lf", ".lfs", ".ls", ".lss", ".lgt", ".rgb" })
        {
            foreach (var path in GameFiles.Find("*" + ext, false, nameof(EveryLightingFileOfEachKindParses)))
            {
                var bytes = File.ReadAllBytes(path);
                switch (ext)
                {
                    case ".lf" or ".lfs": LightmapFaceTable.Parse(bytes); break;
                    case ".ls" or ".lss": LightmapTexels.Parse(bytes); break;
                    case ".lgt": PointLightList.Parse(bytes); break;
                    default: LightColorList.Parse(bytes); break;
                }
            }
        }
    }
}
