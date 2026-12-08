using System.Buffers.Binary;

namespace WW.Launcher.Drawing;

/// <summary>
/// The OpenType features a font's interface text uses (lining or proportional figures, small capitals), read from the font's own <c>GSUB</c> table: the
/// single substitutions (lookup type 1, also inside an extension lookup, type 7) of the named features, applied in the lookup list's order. The rasteriser
/// (stb_truetype) has no feature support; the game's text is ASCII and every feature it needs is a one-glyph-for-one-glyph swap, so this is all the shaping
/// it needs. A later host that shapes on its own (Godot's HarfBuzz) gets the same glyphs from the run.
/// </summary>
// new: no original counterpart (beside the launcher's TrueType text: the layers above it read no raw bytes); read from the OpenType specification's GSUB chapter
// (the table's layout, lookup types 1 and 7, coverage formats 1 and 2)
public static class OpenTypeSingles
{
    /// <summary>
    /// Each glyph the features <paramref name="features"/> (four-letter tags) replace, to the glyph they put in its place (a feature's lookups chained in
    /// the lookup list's order); empty when the font has no <c>GSUB</c> table or none of the features.
    /// </summary>
    public static IReadOnlyDictionary<int, int> Of(byte[] font, IReadOnlyCollection<string> features)
    {
        var result = new Dictionary<int, int>();
        if (features.Count == 0 || Table(font, "GSUB") is not { } gsub)
        {
            return result;
        }
        var data = font.AsSpan(gsub);
        var (featureList, lookupList) = (U16(data, 6), U16(data, 8));
        var lookups = new SortedSet<int>();
        var count = U16(data, featureList);
        for (var i = 0; i < count; i++)
        {
            var record = featureList + 2 + (i * 6);
            var tag = System.Text.Encoding.ASCII.GetString(data.Slice(record, 4));
            if (!features.Contains(tag))
            {
                continue;
            }
            var feature = featureList + U16(data, record + 4);
            var indices = U16(data, feature + 2);
            for (var k = 0; k < indices; k++)
            {
                lookups.Add(U16(data, feature + 4 + (k * 2)));
            }
        }
        foreach (var index in lookups)
        {
            var step = Lookup(data, lookupList + U16(data, lookupList + 2 + (index * 2)));
            // the step applies to what earlier steps made, and to the glyphs themselves
            foreach (var (from, to) in result.ToList())
            {
                if (step.TryGetValue(to, out var further))
                {
                    result[from] = further;
                }
            }
            foreach (var (from, to) in step)
            {
                result.TryAdd(from, to);
            }
        }
        return result;
    }

    // one lookup's single substitutions (type 1, or type 7 wrapping type 1); other types are not the features' and give nothing
    private static Dictionary<int, int> Lookup(ReadOnlySpan<byte> data, int lookup)
    {
        var map = new Dictionary<int, int>();
        var (type, count) = (U16(data, lookup), U16(data, lookup + 4));
        for (var s = 0; s < count; s++)
        {
            var sub = lookup + U16(data, lookup + 6 + (s * 2));
            var subType = type;
            if (type == 7)
            {
                subType = U16(data, sub + 2);
                sub += (int)BinaryPrimitives.ReadUInt32BigEndian(data[(sub + 4)..]);
            }
            if (subType != 1)
            {
                continue;
            }
            var format = U16(data, sub);
            var covered = Coverage(data, sub + U16(data, sub + 2));
            for (var c = 0; c < covered.Count; c++)
            {
                var to = format == 1 ? (covered[c] + BinaryPrimitives.ReadInt16BigEndian(data[(sub + 4)..])) & 0xFFFF : U16(data, sub + 6 + (c * 2));
                map.TryAdd(covered[c], to);
            }
        }
        return map;
    }

    // a coverage table's glyphs in coverage order (format 1: a list; format 2: ranges)
    private static List<int> Coverage(ReadOnlySpan<byte> data, int at)
    {
        var glyphs = new List<int>();
        var (format, count) = (U16(data, at), U16(data, at + 2));
        for (var i = 0; i < count; i++)
        {
            if (format == 1)
            {
                glyphs.Add(U16(data, at + 4 + (i * 2)));
                continue;
            }
            var (first, last) = (U16(data, at + 4 + (i * 6)), U16(data, at + 6 + (i * 6)));
            for (var g = first; g <= last; g++)
            {
                glyphs.Add(g);
            }
        }
        return glyphs;
    }

    // the offset of a table of the font's directory, or null
    private static int? Table(byte[] font, string tag)
    {
        var data = font.AsSpan();
        var tables = U16(data, 4);
        for (var i = 0; i < tables; i++)
        {
            var record = 12 + (i * 16);
            if (System.Text.Encoding.ASCII.GetString(data.Slice(record, 4)) == tag)
            {
                return (int)BinaryPrimitives.ReadUInt32BigEndian(data[(record + 8)..]);
            }
        }
        return null;
    }

    private static int U16(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16BigEndian(data[at..]);
}
