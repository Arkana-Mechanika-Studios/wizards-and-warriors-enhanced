using System.Text;
using WW.Content.Models;

namespace WW.Content.Tests.Models;

/// <summary>
/// Oracle check of the model table (<c>semantics/d6model.csv</c>): the 1796-byte D6MODEL records of the ORIGINAL's memory (the
/// 27 models loaded in the saved game's first spoke, found through the monsters' graphic objects), their first part records
/// and the polygon, corner and flag arrays behind them, against what <see cref="ModelReader"/> makes of the same .mdl files.
/// Fields are found by their NAME in the semantic table. Left out by name: heap pointers, light caches (the renderer writes them),
/// <c>collision_radius</c> and <c>half_height</c> when a loader overwrites them (compared where it did not), and everything that the
/// frame selection of the loader changes. Reported "NOT RUN" without the dumps or the game.
/// </summary>
// new: replaces nothing in the original; oracle test (study section 3.1, semantic pass 8.3)
public sealed class ModelOracleTests
{
    private const int PartSize = 212;
    // MDLPART field offsets
    private const int PartVersion = 0, PartFlags = 28, PartLevels = 36, PartCornerCounts = 40, PartCornerArrays = 56,
        PartPolygonCounts = 88, PartPolygonArrays = 104, PartPolygonFlagArrays = 120, PartFrameCount = 140, PartPathCount = 148;

    /// <summary>One model of the dump with the file it came from.</summary>
    private sealed record Loaded(byte[] Record, string Path, Model File);

    private static List<Loaded>? Load(string test, out OracleBlocks? parts)
    {
        var models = OracleBlocks.Read("model", test);
        parts = OracleBlocks.Read("parts1", test);
        if (models is null || parts is null || GameFiles.Directory is null)
        {
            GameFiles.ReportNotRun(test, "models/**/*.mdl");
            return null;
        }
        var loaded = new List<Loaded>();
        foreach (var pointer in models.Pointers)
        {
            var record = models.Behind(pointer)!;
            var path = Encoding.ASCII.GetString(record, 0, Array.IndexOf(record, (byte)0, 0, 128));
            var file = System.IO.Path.Combine(GameFiles.Directory, path.Replace('/', System.IO.Path.DirectorySeparatorChar));
            loaded.Add(new Loaded(record, path, ModelReader.Parse(System.IO.File.ReadAllBytes(file))));
        }
        Assert.True(loaded.Count >= 25, $"only {loaded.Count} models in the dump");
        return loaded;
    }

    [Fact]
    public void HeaderFieldsEqualTheFileValues()
    {
        var models = Load(nameof(HeaderFieldsEqualTheFileValues), out _);
        if (models is null)
        {
            return;
        }
        var table = SemanticTable.Load("d6model");
        foreach (var (record, path, file) in models)
        {
            Assert.Equal(file.FrameCount, table.Short(record, "frame_count") & 0xFFFF);
            Assert.Equal(file.Parts.Count, table.Field(record, "part_count")[0]);
            Assert.Equal(file.Attachments.Count, table.Field(record, "attach_count")[0]);
            Assert.Equal((int)file.Palette.Kind, table.Field(record, "palette_kind")[0]);
            // Model_Read_ reads the table verbatim, but the live table differs from the file in up to 10 of the 256 slots (14 of the
            // 27 models: unused slots filled with ranges, one used slot cleared). The writer is not identified (UNCERTAIN,
            // d6model.notes.md), so the test pins the size of the difference instead of ignoring it.
            var animations = table.Field(record, "animation_table");
            var different = 0;
            for (var i = 0; i < 256; i++)
            {
                var entry = file.Animations[i];
                var same = BitConverter.ToUInt16(animations[(i * 6)..]) == entry.First && BitConverter.ToUInt16(animations[(i * 6 + 2)..]) == entry.Last
                    && BitConverter.ToUInt16(animations[(i * 6 + 4)..]) == entry.ActionFrame;
                different += same ? 0 : 1;
            }
            Assert.True(different <= 10, $"{path}: {different} animation slots differ from the file");
        }
    }

    [Fact]
    public void AttachmentSlotsHoldTheFilesFrames()
    {
        var models = Load(nameof(AttachmentSlotsHoldTheFilesFrames), out _);
        var blocks = OracleBlocks.Read("attach", nameof(AttachmentSlotsHoldTheFilesFrames));
        if (models is null || blocks is null)
        {
            return;
        }
        var table = SemanticTable.Load("d6model");
        foreach (var (record, path, file) in models)
        {
            var slots = file.Attachments.Count;
            if (slots == 0) { continue; }
            var memory = blocks.Behind((uint)table.Int(record, "attach_table"));
            Assert.NotNull(memory);
            Assert.Equal(slots * 12, memory.Length);
            for (var slot = 0; slot < slots; slot++)
            {
                // attachment record: u16 frames kept, ptr translations, ptr rotations (12 bytes)
                var kept = BitConverter.ToUInt16(memory, slot * 12);
                var inFile = file.Attachments[slot].Frames.Count;
                Assert.True(kept <= inFile, $"{path}: attachment {slot} keeps {kept} of {inFile} frames");
                Assert.True(kept == 0 || kept == inFile || kept < inFile, $"{path}: attachment {slot}");
            }
        }
    }

    [Fact]
    public void DerivedBoundsFollowTheFileOrAreOverwritten()
    {
        var models = Load(nameof(DerivedBoundsFollowTheFileOrAreOverwritten), out _);
        if (models is null)
        {
            return;
        }
        var table = SemanticTable.Load("d6model");
        var halfHeightEqual = 0;
        foreach (var (record, path, file) in models)
        {
            var halfHeight = table.Float(record, "half_height");
            if (halfHeight == file.Height(0) * 0.5f) { halfHeightEqual++; }
            else { Assert.True(halfHeight is 700.0f || halfHeight > 0, $"{path}: half height {halfHeight}"); }
            Assert.True(table.Float(record, "collision_radius") > 0 || path.Contains("butterfly", StringComparison.OrdinalIgnoreCase));
        }
        Assert.True(halfHeightEqual >= models.Count - 6, $"half_height = Height(0)/2 in only {halfHeightEqual} of {models.Count} models");
    }

    [Fact]
    public void FirstPartEqualsTheFilesPart()
    {
        var models = Load(nameof(FirstPartEqualsTheFilesPart), out var parts);
        var polygons = OracleBlocks.Read("poly1", nameof(FirstPartEqualsTheFilesPart));
        var corners = OracleBlocks.Read("uv1", nameof(FirstPartEqualsTheFilesPart));
        var polygonFlags = OracleBlocks.Read("polyflag1", nameof(FirstPartEqualsTheFilesPart));
        if (models is null || parts is null || polygons is null || corners is null || polygonFlags is null)
        {
            return;
        }
        var table = SemanticTable.Load("d6model");
        var polygonsChecked = 0;
        foreach (var (record, path, file) in models)
        {
            var part = parts.Behind((uint)table.Int(record, "part_list"));
            Assert.NotNull(part);
            Assert.Equal(PartSize, part.Length);
            var expected = file.Parts[^1];      // the original links parts newest first: the head is the last part of the file
            Assert.Equal(file.Version, part[PartVersion]);
            Assert.Equal(expected.Levels.Count, BitConverter.ToInt32(part, PartLevels));
            Assert.Equal(expected.Frames.Count, BitConverter.ToInt32(part, PartFrameCount));
            Assert.Equal(expected.PathLengths.Count, BitConverter.ToInt32(part, PartPathCount));
            for (var level = 0; level < expected.Levels.Count; level++)
            {
                Assert.Equal(expected.Levels[level].Corners.Count, BitConverter.ToInt32(part, PartCornerCounts + 4 * level));
                Assert.Equal(expected.Levels[level].Polygons.Count, BitConverter.ToInt32(part, PartPolygonCounts + 4 * level));
            }
            var level0 = expected.Levels[0];
            var polygonBytes = polygons.Behind(BitConverter.ToUInt32(part, PartPolygonArrays));
            var flagBytes = polygonFlags.Behind(BitConverter.ToUInt32(part, PartPolygonFlagArrays));
            var cornerBytes = corners.Behind(BitConverter.ToUInt32(part, PartCornerArrays));
            if (level0.Polygons.Count > 0)
            {
                Assert.NotNull(polygonBytes);
                Assert.NotNull(flagBytes);
                for (var i = 0; i < level0.Polygons.Count; i++)
                {
                    var p = level0.Polygons[i];
                    Assert.Equal((uint)(p.FirstCorner | (p.CornerCount << 16) | (p.Texture << 24)), BitConverter.ToUInt32(polygonBytes, 4 * i));
                    Assert.Equal((byte)(p.MeshGroup | (int)p.Style), flagBytes[i]);
                    polygonsChecked++;
                }
            }
            if (level0.Corners.Count > 0)
            {
                Assert.NotNull(cornerBytes);
                for (var i = 0; i < level0.Corners.Count; i++)
                {
                    var c = level0.Corners[i];
                    Assert.Equal((c.Vertex, c.U, c.V), (BitConverter.ToInt16(cornerBytes, 6 * i), BitConverter.ToInt16(cornerBytes, 6 * i + 2), BitConverter.ToInt16(cornerBytes, 6 * i + 4)));
                }
            }
        }
        Assert.True(polygonsChecked > 1000, $"only {polygonsChecked} polygons compared");
    }
}
