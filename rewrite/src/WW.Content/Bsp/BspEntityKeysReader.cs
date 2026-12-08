using System.Globalization;
using WW.Core.Events;

namespace WW.Content.Bsp;

/// <summary>The d6 keys of a BSP's entity blocks as the loader converts them, with the C runtime's <c>atoi</c> and <c>strtod</c>: the longest number the text starts with, 0 if none.</summary>
// orig: SetRuntimeEntities_ (bspfile.c), atoi_, strtod_ (clib); tests: BspEntityKeysTests
public static class BspEntityKeysReader
{
    /// <summary>One <see cref="BspEntityKeys"/> per block of the entity text, in the file's order.</summary>
    public static IReadOnlyList<BspEntityKeys> Read(BspLevel level) =>
        [.. level.Entities.Select(e => Keys(e.Properties))];

    private static BspEntityKeys Keys(IReadOnlyDictionary<string, string> p) => new(
        p.TryGetValue("model", out var model) ? Atoi(model.Length > 0 ? model[1..] : "") : null,
        Int(p, "d6type"), Int(p, "d6axis"), Float(p, "d6maxmove"), Int(p, "d6entid"), Int(p, "d6flags"), Float(p, "d6rotx"), Float(p, "d6roty"), Float(p, "d6rotz"));

    private static int? Int(IReadOnlyDictionary<string, string> p, string key) => p.TryGetValue(key, out var v) ? Atoi(v) : null;

    private static float? Float(IReadOnlyDictionary<string, string> p, string key) => p.TryGetValue(key, out var v) ? (float)Strtod(v) : null;

    // C: optional white space and sign, then digits; anything after is ignored; overflow wraps as the runtime's does not matter for these values
    private static int Atoi(string s)
    {
        var i = 0;
        while (i < s.Length && char.IsWhiteSpace(s[i]))
        {
            i++;
        }
        var start = i;
        if (i < s.Length && s[i] is '+' or '-')
        {
            i++;
        }
        while (i < s.Length && char.IsAsciiDigit(s[i]))
        {
            i++;
        }
        return int.TryParse(s.AsSpan(start, i - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    // C: the longest prefix that is a decimal number (sign, digits, a point, an exponent)
    private static double Strtod(string s)
    {
        var t = s.TrimStart();
        for (var len = t.Length; len > 0; len--)
        {
            if (double.TryParse(t.AsSpan(0, len), NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
            {
                return v;
            }
        }
        return 0.0;
    }
}
