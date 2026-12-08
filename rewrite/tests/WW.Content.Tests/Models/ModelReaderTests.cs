using WW.Content.Models;

namespace WW.Content.Tests.Models;

/// <summary>Parses every .mdl of the player's game copy and checks that the decoded models are consistent.</summary>
// new: test of ModelReader against the real files (no game bytes in the repo)
public sealed class ModelReaderTests
{
    /// <summary>Every model parses; counts, indices and frames are consistent, and the version / palette mix is the known one.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void EveryModelParsesConsistently()
    {
        var files = GameFiles.Find("*.mdl", recursive: true);
        if (files.Count == 0)
        {
            return; // NOT RUN without a game (reported by Find): the counts below are the retail files'
        }
        var kinds = new Dictionary<string, int>();
        var notes = new SortedSet<string>(); // known oddities of the retail data, printed and bounded below
        var partCounts = new int[4];         // models with 1, 2, 3 parts
        var withExtras = 0;                  // models whose parts have texture-extra records
        var extraSizes = new SortedSet<int>();
        var withSprites = 0;                 // models with one-corner (sprite) polygons
        foreach (var path in files)
        {
            var name = Path.GetRelativePath(GameFiles.Directory!, path);
            var model = Parse(path);
            partCounts[Math.Min(model.Parts.Count, 3)]++;
            withExtras += model.Parts.Any(p => p.TextureExtras.Count != 0) ? 1 : 0;
            extraSizes.UnionWith(model.Parts.SelectMany(p => p.TextureExtras).Select(e => e.Count));
            withSprites += model.Parts.Any(p => p.Levels.Any(l => l.Polygons.Any(q => q.IsSprite))) ? 1 : 0;
            var kind = $"v{model.Version} {model.Palette.Kind} {(model.StoredFrames is null ? "all" : "table")}";
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;

            Assert.Equal(256, model.Animations.Count);
            if (model.Attachments.Count > 28)
            {
                notes.Add($"{name}: {model.Attachments.Count} attachment slots");
            }
            foreach (var a in model.Attachments.Where(a => a.Frames.Count != 0 && a.Frames.Count != model.FrameCount))
            {
                notes.Add($"{name}: attachment with {a.Frames.Count} frames, model has {model.FrameCount}");
            }
            Assert.NotEmpty(model.Parts);
            if (model.StoredFrames is { } stored)
            {
                Assert.Equal(model.FrameCount, stored.Count);
                Assert.True(stored[0], $"{name}: frame 0 is always stored");
            }
            foreach (var part in model.Parts)
            {
                CheckPart(name, model, part, notes);
            }
            // CalcModelHeight_ of frame 0 (the collision half height is half of it) must be computable for every model
            Assert.InRange(model.Height(0), 0f, 32767f);
        }
        Console.WriteLine($"MDL: {files.Count} files parsed; " + string.Join(", ", kinds.OrderBy(k => k.Key).Select(k => $"{k.Key}: {k.Value}")));
        Console.WriteLine("MDL oddities: " + string.Join(" | ", notes));
        Console.WriteLine($"MDL parts 1/2/3: {partCounts[1]}/{partCounts[2]}/{partCounts[3]}; with texture extras: {withExtras} " +
            $"(record sizes {string.Join(",", extraSizes)}); with sprites: {withSprites}");
        // the mix the format study counted on the same files
        Assert.Equal(589, kinds.GetValueOrDefault("v9 Shaded16 all"));
        Assert.Equal(106, kinds.GetValueOrDefault("v10 Shaded16 all"));
        Assert.Equal(33, kinds.GetValueOrDefault("v9 Rgb24 table"));
        Assert.Equal(728, files.Count);
        Assert.Equal([0, 717, 10, 1], partCounts);  // SDK models.md 2.2
        Assert.Equal(44, withSprites);              // SDK models.md 2.5
        Assert.Equal(38, withExtras);               // the SDK believed the list empty everywhere
        Assert.True(notes.Count <= 99, $"more oddities than the retail data has: {notes.Count}");
    }

    /// <summary>Heights of frame 0 match the sizes the SDK measured (human male 1665, skeleton 1563, horse 1980, barrel 782).</summary>
    [Fact]
    public void HeightsMatchTheKnownSizes()
    {
        var files = GameFiles.Find("*.mdl", recursive: true);
        if (files.Count == 0)
        {
            return;
        }
        float HeightOf(string name) => Parse(files.Single(f => f.EndsWith(name, StringComparison.OrdinalIgnoreCase))).Height(0);
        Assert.Equal(1665f, HeightOf(@"pc\HM.mdl"));
        Assert.Equal(1563f, HeightOf(@"monster\skeleton.mdl"));
        Assert.Equal(1980f, HeightOf(@"monster\horse.mdl"));
        Assert.Equal(782f, HeightOf(@"prop\barrel-1.mdl"));
    }

    private static void CheckPart(string name, Model model, ModelPart part, SortedSet<string> notes)
    {
        if (part.Frames.Count != model.FrameCount)
        {
            notes.Add($"{name}: part with {part.Frames.Count} frames, model has {model.FrameCount}");
        }
        Assert.InRange(part.Frames.Count, 1, model.FrameCount);
        Assert.Equal(model.Version == 9 ? 1 : 4, part.Levels.Count);
        Assert.Equal(part.PathLengths.Sum(), part.VertexCount);
        foreach (var level in part.Levels)
        {
            Assert.All(level.Corners, c => Assert.InRange(c.Vertex, 0, part.VertexCount - 1));
            foreach (var p in level.Polygons)
            {
                Assert.InRange(p.CornerCount, 1, 32);
                Assert.True(p.FirstCorner + p.CornerCount <= level.Corners.Count, name);
                Assert.True(p.MeshGroup < Math.Max((int)part.GroupCount, 1), $"{name}: group {p.MeshGroup} of {part.GroupCount}");
                if (p.Texture >= part.Textures.Count)
                {
                    // Part_Draw_ skips such polygons; effect models get their textures from the effect instead
                    notes.Add($"{name}: polygons with texture index past the {part.Textures.Count} textures");
                }
            }
        }
        foreach (var t in part.Textures)
        {
            Assert.Equal(t.Width * t.Height, t.Pixels.Count);
        }
        foreach (var frame in part.Frames)
        {
            if (frame.Vertices is { } v)
            {
                Assert.Equal(part.VertexCount, v.Count);
            }
        }
    }

    private static Model Parse(string path) => ModelReader.Parse(File.ReadAllBytes(path));
}
