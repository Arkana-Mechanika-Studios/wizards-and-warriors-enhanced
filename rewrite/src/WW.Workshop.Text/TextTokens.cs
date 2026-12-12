using System.Text.RegularExpressions;
using WW.Localization;

namespace WW.Workshop.Text;

/// <summary>What a part of a text is: words the translator types, or a chip they move but cannot break.</summary>
// new: Darklands Restoration's Darklands.Workshop.Text.TokenKind (the same author's, GPL-3.0; rewrite/PROVENANCE.md); this game has no $Names
public enum TokenKind
{
    /// <summary>Words.</summary>
    Words,

    /// <summary>A break: <c>&lt;br&gt;</c> (a new line) or <c>&lt;page&gt;</c> (the end of a page).</summary>
    Tag,

    /// <summary>A Fluent placeable (<c>{ $arg0 }</c>, <c>{" "}</c>, <c>{ -hero }</c>, a choice).</summary>
    Placeable,
}

/// <summary>A part of a text: its kind and its text as written.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Text">Its text as written.</param>
// new: Darklands Restoration's Darklands.Workshop.Text.TextToken
public readonly record struct TextToken(TokenKind Kind, string Text);

/// <summary>
/// A text's parts for the editor's chips: the breaks and the Fluent placeables as whole chips, the words between them; the parts written one after another
/// give the text back exactly.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.Text.TextTokens, for this game's codes
public static partial class TextTokens
{
    [GeneratedRegex(@"<br>|<page>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"^\{\s*\$([A-Za-z][A-Za-z0-9_-]*)\s*->")]
    private static partial Regex Choice();

    /// <summary>The parts of <paramref name="value"/> (a Fluent value as written).</summary>
    public static IReadOnlyList<TextToken> Split(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var tokens = new List<TextToken>();
        var words = new System.Text.StringBuilder();
        void Words()
        {
            if (words.Length > 0)
            {
                tokens.Add(new TextToken(TokenKind.Words, words.ToString()));
                words.Clear();
            }
        }
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] == '{' && Close(value, i) is var end and > 0)
            {
                Words();
                tokens.Add(new TextToken(TokenKind.Placeable, value[i..(end + 1)]));
                i = end;
                continue;
            }
            if (value[i] == '<' && Tag().Match(value, i) is { Success: true } m && m.Index == i)
            {
                Words();
                tokens.Add(new TextToken(TokenKind.Tag, m.Value));
                i += m.Length - 1;
                continue;
            }
            words.Append(value[i]);
        }
        Words();
        return tokens;
    }

    /// <summary>The text of <paramref name="tokens"/> (their texts one after another).</summary>
    public static string Join(IEnumerable<TextToken> tokens) => string.Concat(tokens.Select(t => t.Text));

    /// <summary>
    /// The chips of <paramref name="english"/> that <paramref name="translation"/> leaves out (each as often as missing), and the chips of the translation
    /// the English does not have (a literal <c>{" "}</c> and a pack variable <c>{ -hero }</c> are the translator's own): the editor's hint as the translator
    /// types (the program's check decides).
    /// </summary>
    public static (IReadOnlyList<string> Missing, IReadOnlyList<string> Unknown) Compare(string english, string translation)
    {
        static List<string> Chips(string value) =>
            [.. Split(value).Where(t => t.Kind != TokenKind.Words && !IsOwn(t.Text)).Select(ChipOf)];
        var left = Chips(translation ?? "");
        var missing = new List<string>();
        foreach (var chip in Chips(english ?? ""))
        {
            if (!left.Remove(chip))
            {
                missing.Add(chip);
            }
        }
        var known = Chips(english ?? "").ToHashSet(StringComparer.Ordinal);
        return (missing, [.. left.Where(c => !known.Contains(c)).Distinct(StringComparer.Ordinal)]);
    }

    /// <summary>The variables a text's chips name (<c>arg0</c>, <c>arg1</c>), as the check counts them.</summary>
    public static IReadOnlySet<string> Arguments(string value) => FtlSource.Variables(value);

    /// <summary>A chip as <see cref="Compare"/> matches it: a choice by its selector alone (its forms are the translator's words), any other normalised.</summary>
    public static string ChipOf(TextToken token)
    {
        if (token.Kind != TokenKind.Placeable)
        {
            return token.Text;
        }
        return Choice().Match(token.Text) is { Success: true } m ? $"{{ ${m.Groups[1].Value} -> … }}" : "{ " + token.Text.Trim('{', '}').Trim() + " }";
    }

    // a placeable that is the translator's own: a literal ({" "}, {"{"}) or a pack variable ({ -hero })
    private static bool IsOwn(string chip) => chip.Length > 1 && chip[1..].TrimStart() is var inner && (inner.StartsWith('"') || inner.StartsWith('-'));

    // the brace that closes the placeable opened at start (nested braces and quoted strings counted), or -1
    private static int Close(string value, int start)
    {
        var depth = 0;
        var quoted = false;
        for (var i = start; i < value.Length; i++)
        {
            var c = value[i];
            if (quoted)
            {
                if (c == '\\')
                {
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                continue;
            }
            switch (c)
            {
                case '"':
                    quoted = true;
                    break;
                case '{':
                    depth++;
                    break;
                case '}' when --depth == 0:
                    return i;
            }
        }
        return -1;
    }
}
