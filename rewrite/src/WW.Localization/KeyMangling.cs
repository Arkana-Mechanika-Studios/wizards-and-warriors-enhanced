namespace WW.Localization;

/// <summary>
/// Turns the game's text keys (<c>str:2785</c>, <c>npc:1/4</c>, <c>item:12.name</c>, <c>talk:0/4</c>) into the Fluent identifiers a translator writes in a
/// <c>.ftl</c> file, made to be read by people: letters are folded to lower case, <c>$</c> is dropped, and <c>:</c>, <c>.</c>, <c>/</c>, <c>#</c> and
/// <c>+</c> become a hyphen; letters, digits, hyphen and underscore stay. So <c>str:2785</c> is <c>str-2785</c>, <c>npc:1/4</c> is <c>npc-1-4</c> and
/// <c>item:12.name</c> is <c>item-12-name</c> (Darklands Restoration's rule, so its translators read the same ids).
/// <para>
/// The mapping only goes one way: the localizer mangles the key it is asked for and looks that up, so it never needs to turn an identifier back into a
/// key. Two keys could in principle meet in one identifier; <see cref="Collisions"/> finds such pairs in a set of keys (the game's keys have none: a test
/// checks it).
/// </para>
/// </summary>
// new: from the Darklands Restoration's Darklands.Localization (the same author's, GPL-3.0; rewrite/PROVENANCE.md), fitted to this game
public static class KeyMangling
{
    /// <summary>The Fluent identifier for <paramref name="key"/>.</summary>
    /// <exception cref="ArgumentException">The key is empty, does not start with an ASCII letter, or holds a character
    /// other than ASCII letters, digits and <c>: . / # + $ - _</c>.</exception>
    public static string ToFluentId(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length == 0 || !char.IsAsciiLetter(key[0]))
        {
            throw new ArgumentException("A key must start with an ASCII letter.", nameof(key));
        }

        return string.Create(key.Length - Count(key, '$'), key, static (span, k) =>
        {
            var at = 0;
            foreach (var c in k)
            {
                switch (c)
                {
                    case '$':
                        break;
                    case ':' or '.' or '/' or '#' or '+':
                        span[at++] = '-';
                        break;
                    case '-' or '_':
                    case >= '0' and <= '9':
                    case >= 'a' and <= 'z':
                        span[at++] = c;
                        break;
                    case >= 'A' and <= 'Z':
                        span[at++] = (char)(c + ('a' - 'A'));
                        break;
                    default:
                        throw new ArgumentException("Character '" + c + "' is not allowed in a key ('" + k + "').", nameof(key));
                }
            }
        });
    }

    /// <summary>The groups of keys in <paramref name="keys"/> that share one Fluent identifier (empty when none do).</summary>
    public static IReadOnlyList<IReadOnlyList<string>> Collisions(IEnumerable<string> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var byId = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var key in keys.Distinct(StringComparer.Ordinal))
        {
            var id = ToFluentId(key);
            if (!byId.TryGetValue(id, out var list))
            {
                byId[id] = list = [];
            }

            list.Add(key);
        }

        return byId.Values.Where(l => l.Count > 1).Select(l => (IReadOnlyList<string>)l).ToList();
    }

    private static int Count(string s, char c)
    {
        var n = 0;
        foreach (var x in s)
        {
            if (x == c)
            {
                n++;
            }
        }

        return n;
    }
}
