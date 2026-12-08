using WW.Content.Bsp;

namespace WW.Content.Tests.Bsp;

/// <summary>Parses every level BSP of the game copy (including the vehicle models) and checks that all indices are in range.</summary>
public class BspLevelTests
{
    /// <summary>All .bsp files, recursively (vehicle BSPs live under models).</summary>
    internal static IReadOnlyList<string> AllBsp(string test) => GameFiles.Find("*.bsp", recursive: true, test);

    [Fact]
    public void EveryBspParsesWithConsistentIndices()
    {
        foreach (var path in AllBsp(nameof(EveryBspParsesWithConsistentIndices)))
        {
            var bsp = BspLevel.Parse(File.ReadAllBytes(path));
            var name = Path.GetFileName(path);
            Assert.Equal(28, bsp.Version);
            Assert.NotEmpty(bsp.Models);
            Assert.Contains(bsp.Entities, e => e.ClassName == "worldspawn");

            foreach (var n in bsp.Nodes)
            {
                Assert.InRange(n.PlaneIndex, 0, bsp.Planes.Count - 1);
                Assert.True(ChildOk(n.FrontChild, bsp.Nodes.Count, bsp.Leaves.Count), $"{name}: node child");
                Assert.True(ChildOk(n.BackChild, bsp.Nodes.Count, bsp.Leaves.Count), $"{name}: node child");
                Assert.True(n.FirstFace + n.FaceCount <= bsp.Faces.Count, $"{name}: node faces");
            }
            foreach (var c in bsp.ClipNodes)
            {
                Assert.InRange(c.PlaneIndex, 0, bsp.Planes.Count - 1);
                Assert.True(ClipChildOk(c.FrontChild, bsp.ClipNodes.Count) && ClipChildOk(c.BackChild, bsp.ClipNodes.Count), $"{name}: clipnode child");
            }
            foreach (var f in bsp.Faces)
            {
                Assert.InRange(f.PlaneIndex, 0, bsp.Planes.Count - 1);
                Assert.InRange(f.TexInfoIndex, 0, bsp.TexInfos.Count - 1);
                Assert.True(f.FirstSurfEdge + f.SurfEdgeCount <= bsp.SurfEdges.Count, $"{name}: face edges");
            }
            foreach (var l in bsp.Leaves)
            {
                Assert.True(l.FirstMarkSurface + l.MarkSurfaceCount <= bsp.MarkSurfaces.Count, $"{name}: leaf marksurfaces");
            }
            Assert.All(bsp.MarkSurfaces, m => Assert.True(m < bsp.Faces.Count, $"{name}: marksurface"));
            Assert.All(bsp.Edges, e => Assert.True(e.Vertex0 < bsp.Vertices.Count && e.Vertex1 < bsp.Vertices.Count, $"{name}: edge"));
            Assert.All(bsp.SurfEdges, s => Assert.True(Math.Abs((long)s) < bsp.Edges.Count, $"{name}: surfedge"));
            foreach (var m in bsp.Models)
            {
                Assert.InRange(m.HeadNodes[0], 0, bsp.Nodes.Count - 1);
                Assert.True(m.FirstFace + m.FaceCount <= bsp.Faces.Count, $"{name}: model faces");
            }
            Assert.All(bsp.Leaves, l => Assert.True(l.Contents is >= BspContents.Sky and <= BspContents.Empty, $"{name}: leaf contents {l.Contents}"));

            // Each door entity addresses an existing sub-model; light entities are typed.
            Assert.All(bsp.Doors, d => Assert.InRange(d.ModelIndex, 1, bsp.Models.Count - 1));
            Assert.Equal(bsp.Entities.Count(e => e.ClassName == "light"), bsp.Lights.Count);
        }
    }

    [Fact]
    public void LightingLumpHasOneEntryPerSurfEdgeOrIsShorter()
    {
        // The original uses full-bright lighting when the lump is smaller than the surfedge count (levels.md); record what the files do.
        foreach (var path in AllBsp(nameof(LightingLumpHasOneEntryPerSurfEdgeOrIsShorter)))
        {
            var bsp = BspLevel.Parse(File.ReadAllBytes(path));
            Assert.True(bsp.Lighting.Count <= bsp.SurfEdges.Count, $"{Path.GetFileName(path)}: lighting {bsp.Lighting.Count} > surfedges {bsp.SurfEdges.Count}");
        }
    }

    /// <summary>
    /// The slime / 0x1000 anomaly: both are present in the files. InBspWater_ answers 0 for slime
    /// (only -3 and -5 count) and Texlist_AssignFaceTex_ keeps the 0xF000 bits of the flags, so 0x1000 survives as a spare bit
    /// above the 12-bit texture index. The test pins which files have them so a change in the reader or data is visible.
    /// </summary>
    [Fact]
    public void SlimeLeavesImplyTexInfoFlag0x1000()
    {
        var slime = new List<string>();
        var flag = new List<string>();
        foreach (var path in AllBsp(nameof(SlimeLeavesImplyTexInfoFlag0x1000)))
        {
            var bsp = BspLevel.Parse(File.ReadAllBytes(path));
            if (bsp.Leaves.Any(l => l.Contents == BspContents.Slime)) slime.Add(Path.GetFileName(path));
            if (bsp.TexInfos.Any(t => (t.Flags & 0x1000) != 0)) flag.Add(Path.GetFileName(path));
        }
        Console.WriteLine($"slime leaves in {slime.Count} files, flag 0x1000 in {flag.Count} files; same set: {slime.SequenceEqual(flag)}");
        // Every level with slime also has the flag (the flag is more widespread: 51 files); the vehicle models have neither.
        Assert.Empty(slime.Except(flag));
    }

    private static bool ChildOk(short child, int nodes, int leaves) =>
        child >= 0 ? child < nodes : -(child + 1) < leaves;

    private static bool ClipChildOk(short child, int clipNodes) => child >= 0 ? child < clipNodes : child >= -6;
}
