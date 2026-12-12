using System.Text;

namespace WW.Localization;

/// <summary>
/// A language pack's typed words: a word a player types to an NPC in the pack's language, turned into the
/// English keyword the game's talk matches (the game compares the typed bytes with its keywords, A to Z without case, and keeps the English in every
/// rule). Each keyword the pack translates (<c>lex:N</c>, <c>gmlex:N</c>, <c>kw:S/N</c>) is typed as its translation, and as any word of its <c>typed</c>
/// attribute (<c>.typed = гарет, гарета</c>: other forms a player may type); words compare with Unicode's case folding, their accents and marks kept, the
/// keyword marks '~' and runs of spaces left out. A word two keywords both claim goes to the first (the pack's check names the pair).
/// </summary>
// new: not in the original; the talk's keywords typed in another language (the study's stage 1b)
public sealed class TypedWords
{
    /// <summary>The attribute of a keyword's message that lists other words for it, comma separated.</summary>
    public const string Attribute = "typed";

    private readonly Dictionary<string, string> _english = new(StringComparer.Ordinal);

    /// <summary>No typed words: what a player types reaches the game as it is.</summary>
    public static TypedWords None { get; } = new([], null);

    /// <summary>The words that two keywords of different English claim: the word, the English it types, and the English it does not.</summary>
    public IReadOnlyList<(string Word, string Kept, string Lost)> Clashes { get; }

    /// <summary>The typed words of <paramref name="pack"/> for the keywords of <paramref name="english"/> (key, English) it translates.</summary>
    public TypedWords(IEnumerable<(string Key, string English)> english, ILocalizer? pack)
    {
        var clashes = new List<(string, string, string)>();
        foreach (var (key, text) in pack is null ? [] : english.Where(e => IsKeyword(e.Key) && pack.IsTranslated(e.Key)))
        {
            var words = new[] { pack!.Get(key) }.Concat((pack.GetAttribute(key, Attribute) ?? "").Split(','));
            foreach (var word in words.Select(Folded).Where(w => w.Length > 0).Distinct())
            {
                if (!_english.TryGetValue(word, out var kept))
                {
                    _english[word] = text;
                }
                else if (!string.Equals(Folded(kept), Folded(text), StringComparison.Ordinal))
                {
                    clashes.Add((word, kept, text));
                }
            }
        }
        Clashes = clashes;
    }

    /// <summary>How many words the map knows.</summary>
    public int Count => _english.Count;

    /// <summary>Whether a key is a keyword's (a lexicon's or an NPC's keyword table's).</summary>
    public static bool IsKeyword(string key) => GameTextFormat.Group(key) is "lex" or "gmlex" or "kw";

    /// <summary>The English keyword a typed word stands for, or null when the pack names none (the word is then typed as it is).</summary>
    public string? English(string typed) => _english.GetValueOrDefault(Folded(typed));

    /// <summary>A word as typed words compare: Unicode's compatibility form, case folded (upper, then lower), the marks '~' and runs of spaces left out.</summary>
    public static string Folded(string word)
    {
        var folded = word.Normalize(NormalizationForm.FormKC).ToUpperInvariant().ToLowerInvariant().Replace("~", "", StringComparison.Ordinal).Trim();
        var sb = new StringBuilder(folded.Length);
        foreach (var c in folded)
        {
            if (!char.IsWhiteSpace(c) || (sb.Length > 0 && sb[^1] != ' '))
            {
                sb.Append(char.IsWhiteSpace(c) ? ' ' : c);
            }
        }
        return sb.ToString();
    }
}
