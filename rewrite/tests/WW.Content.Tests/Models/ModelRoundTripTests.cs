using WW.Content.Models;

namespace WW.Content.Tests.Models;

/// <summary>
/// Writes every parsed model back and compares with the original file. Files in the developers' normal layout must come
/// back byte for byte. Fifteen effect-like models (14 in efx/, prop/vortex.mdl) were written with a one-byte slip: the
/// first part record starts on the last byte of the part table (that byte, 0, doubles as the first header byte), and the
/// part headers' two offsets the loader ignores are stale. The model data cannot carry either; for those files the test
/// checks that the written file is exactly one byte longer, equal up to the part table, and parses to the same model.
/// </summary>
// new: round-trip test of ModelReader (proves the reader leaves no stored byte undecoded)
public sealed class ModelRoundTripTests
{
    /// <summary>All models round trip, byte for byte except the one-byte-slip layout.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void EveryModelRoundTrips()
    {
        var files = GameFiles.Find("*.mdl", recursive: true);
        if (files.Count == 0)
        {
            return; // NOT RUN without a game (reported by Find): the counts below are the retail files'
        }
        var exact = 0;
        var slipped = new List<string>();
        foreach (var path in files)
        {
            var name = Path.GetRelativePath(GameFiles.Directory!, path);
            var original = File.ReadAllBytes(path);
            var written = ModelWriter.Write(ModelReader.Parse(original));
            if (original.AsSpan().SequenceEqual(written))
            {
                exact++;
                continue;
            }
            slipped.Add(Path.GetFileName(name));
            Assert.Equal(original.Length + 1, written.Length);
            AssertDiffersOnlyInTheSlip(original, written, name);
            Assert.True(ModelWriter.Write(ModelReader.Parse(written)).AsSpan().SequenceEqual(written), name);
        }
        Console.WriteLine($"MDL round trip: {exact} of {files.Count} byte-identical; one-byte-slip layout: {slipped.Count} ({string.Join(", ", slipped)})");
        Assert.True(slipped.Count <= 15, $"{slipped.Count} files do not round trip byte for byte");
        Assert.Equal(ExpectedSlipped, slipped.Order(StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>The exception is a list, not a count: exactly these files carry the one-byte slip.</summary>
    private static readonly string[] ExpectedSlipped =
    [
        "burncoll.mdl", "burnhoop.mdl", "butflow.mdl", "c-disc.mdl", "eyeball.mdl", "fireball.mdl", "firebomb.mdl",
        "flyingfist.mdl", "nuke.mdl", "Pcylinder.mdl", "portal.mdl", "RING-R.MDL", "skullfx.mdl", "vomit.mdl", "vortex.mdl",
    ];

    /// <summary>
    /// Proves the slip explanation for one file, byte by byte. The writer puts the first part after the table, the original
    /// one byte earlier. So the original equals the written file with that byte removed, except (1) the part table and the first
    /// two words of each part header, which the loader ignores, and (2) absolute file offsets stored inside the parts (texture
    /// offsets, the extra-list offset), which in the original point one byte earlier: each such 32-bit word is exactly one less.
    /// </summary>
    private static void AssertDiffersOnlyInTheSlip(byte[] original, byte[] written, string name)
    {
        var tableAt = BitConverter.ToInt32(original, 8);
        var partCount = original[tableAt - 1];
        var tableEnd = tableAt + (4 * partCount);
        var ignored = new bool[original.Length];
        Array.Fill(ignored, true, tableAt, 4 * partCount);
        for (var k = 0; k < partCount; k++)
        {
            var partAt = BitConverter.ToInt32(original, tableAt + (4 * k));
            Array.Fill(ignored, true, partAt, 8);
        }
        Assert.Equal(tableEnd - 1, BitConverter.ToInt32(original, tableAt)); // the first part starts on the table's last byte
        static int WrittenIndex(int originalIndex, int tableEnd) => originalIndex < tableEnd - 1 ? originalIndex : originalIndex + 1;
        var explained = new bool[original.Length];
        for (var i = 0; i < original.Length; i++)
        {
            if (ignored[i] || explained[i] || original[i] == written[WrittenIndex(i, tableEnd)])
            {
                continue;
            }
            var asShiftedOffset = false;
            for (var start = Math.Max(0, i - 3); start <= i && !asShiftedOffset; start++)
            {
                asShiftedOffset = start + 4 <= original.Length
                    && BitConverter.ToUInt32(original, start) + 1 == BitConverter.ToUInt32(written, WrittenIndex(start, tableEnd));
                if (asShiftedOffset)
                {
                    Array.Fill(explained, true, start, 4);
                }
            }
            Assert.True(asShiftedOffset, $"{name}: byte {i} differs and is not a shifted offset");
        }
    }
}
