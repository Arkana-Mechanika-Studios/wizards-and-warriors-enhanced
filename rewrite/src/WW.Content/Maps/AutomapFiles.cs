using System.Buffers.Binary;
using System.Text;
using WW.Core.Automap;

namespace WW.Content.Maps;

/// <summary>
/// The files a level's map keeps in the maps folder between loads (and that a save's archive carries): <c>lm0b&lt;level&gt;.fog</c>, each part's blocks'
/// explored masks run-length coded (per block: the code's bytes as a word, then the code: 16-bit runs, the high bit the runs' value, the low 15 bits its
/// length, a 0 at the end), and <c>lm0b&lt;level&gt;.mrk</c>, each part's markers (per part: the count, then per marker x, y, colour and 256 bytes of text).
/// </summary>
// orig: jhpMap_SaveFogTempFile_, jhpMap_ReadFogTempFile_, jhpMap_Compress_, jhpMap_Decompress_ (jhpmap.c)
// orig: jhpMap_SaveMarkerTempFile_, jhpMap_ReadMarkerTempFile_ (jhpmap.c)
// tests: AutomapFilesTests
public static class AutomapFiles
{
    private const int TextBytes = 256, MarkerBytes = 12 + TextBytes;
    private const ushort RunSet = 0x8000, RunLength = 0x7FFF;

    /// <summary>The name of a level's explored masks' file in the maps folder.</summary>
    public static string FogName(int level) => $"lm0b{level}.fog";

    /// <summary>The name of a level's markers' file in the maps folder.</summary>
    public static string MarkerName(int level) => $"lm0b{level}.mrk";

    /// <summary>The explored masks' file of a map, as the map writes it when it is put away.</summary>
    // orig: jhpMap_SaveFogTempFile_ (jhpmap.c)
    public static byte[] Fog(LevelAutomap map)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        foreach (var part in map.Parts)
        {
            foreach (var mask in part.Explored)
            {
                var runs = Compress(mask);
                w.Write(runs.Length * sizeof(ushort));
                foreach (var run in runs)
                {
                    w.Write(run);
                }
            }
        }
        w.Flush();
        return stream.ToArray();
    }

    /// <summary>A map's explored masks read from its file; with no file every mask is cleared.</summary>
    /// <exception cref="ContentFormatException">The file is shorter than the map's blocks need.</exception>
    // orig: jhpMap_ReadFogTempFile_, jhpMap_ClearFogData_ (jhpmap.c)
    public static void ReadFog(LevelAutomap map, byte[]? file)
    {
        var r = file is null ? null : new ByteReader(file, "fog masks");
        foreach (var mask in map.Parts.SelectMany(p => p.Explored))
        {
            if (r is null)
            {
                Array.Clear(mask);
                continue;
            }
            var size = r.ReadInt32();
            var code = r.Take(size).ToArray();
            Decompress([.. Enumerable.Range(0, size / 2).Select(i => BinaryPrimitives.ReadUInt16LittleEndian(code.AsSpan(2 * i)))], mask);
        }
    }

    /// <summary>A mask run-length coded: each run of equal bits as a word (the high bit its value, the low 15 bits its length), then a 0.</summary>
    // orig: jhpMap_Compress_ (jhpmap.c)
    // orig: jhpMap_CompressAlloc_ (jhpmap.c); our loader's own compressed fog buffer
    public static ushort[] Compress(byte[] mask)
    {
        var runs = new List<ushort>();
        var bits = mask.Length * 8;
        var current = (mask[0] & 0x80) != 0;
        var run = 0;
        for (var i = 0; i < bits; i++)
        {
            var bit = (mask[i >> 3] & (1 << (7 - (i & 7)))) != 0;
            if (bit != current)
            {
                runs.Add((ushort)((current ? RunSet : 0) | run));
                current = bit;
                run = 0;
            }
            run++;
        }
        runs.Add((ushort)((current ? RunSet : 0) | run));
        runs.Add(0);
        return [.. runs];
    }

    /// <summary>A run-length code written over a mask, from its first bit, up to the code's 0.</summary>
    // orig: jhpMap_Decompress_ (jhpmap.c)
    public static void Decompress(IReadOnlyList<ushort> runs, byte[] mask)
    {
        var bit = 0;
        foreach (var run in runs.TakeWhile(r => r != 0))
        {
            var set = (run & RunSet) != 0;
            for (var k = 0; k < (run & RunLength); k++, bit++)
            {
                var m = (byte)(1 << (7 - (bit & 7)));
                mask[bit >> 3] = set ? (byte)(mask[bit >> 3] | m) : (byte)(mask[bit >> 3] & ~m);
            }
        }
    }

    /// <summary>The markers' file of a map, as the map writes it when it is put away.</summary>
    // orig: jhpMap_SaveMarkerTempFile_ (jhpmap.c)
    // UNCERTAIN: the original copies the text into a 256-byte stack buffer and writes the buffer whole: its bytes after the text's end are what the buffer held;
    // here a marker read from a file and not edited writes the field it was read with, any other 0s after its text
    public static byte[] Markers(LevelAutomap map)
    {
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        foreach (var part in map.Parts)
        {
            var markers = part.MarkerSlots.Where(m => m is not null).ToList();
            w.Write(markers.Count);
            foreach (var m in markers)
            {
                w.Write(m!.X);
                w.Write(m.Y);
                w.Write(m.Colour);
                w.Write(m.TextField ?? TextField(m.Text));
            }
        }
        w.Flush();
        return stream.ToArray();
    }

    // a text as the file's 256-byte field: the text, then 0s
    private static byte[] TextField(string text)
    {
        var field = new byte[TextBytes];
        Encoding.Latin1.GetBytes(text).AsSpan(0, Math.Min(text.Length, TextBytes - 1)).CopyTo(field);
        return field;
    }

    /// <summary>A map's markers read from its file (each set as the part's next free marker); nothing with no file.</summary>
    /// <exception cref="ContentFormatException">The file is shorter than its counts say.</exception>
    // orig: jhpMap_ReadMarkerTempFile_ (jhpmap.c)
    public static void ReadMarkers(LevelAutomap map, byte[]? file)
    {
        if (file is null)
        {
            return;
        }
        var r = new ByteReader(file, "markers");
        foreach (var part in map.Parts)
        {
            var count = r.ReadInt32();
            for (var k = 0; k < count; k++)
            {
                var record = r.Take(MarkerBytes);
                var text = record[12..];
                var end = text.IndexOf((byte)0);
                part.AddMarker(BinaryPrimitives.ReadInt32LittleEndian(record), BinaryPrimitives.ReadInt32LittleEndian(record[4..]),
                    BinaryPrimitives.ReadInt32LittleEndian(record[8..]), Encoding.Latin1.GetString(end < 0 ? text : text[..end]), text.ToArray());
            }
        }
    }
}
