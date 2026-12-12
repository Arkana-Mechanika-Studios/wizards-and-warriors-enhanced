using System.Text;

namespace WW.Localization;

/// <summary>
/// The pseudo-language (<c>qps</c>): a deterministic transform that makes text easy to spot and stress-tests layout. Letters become accented look-alikes
/// (letters the game's fonts lack, so a pack of it is drawn in HD), the text grows by about 35 percent (a tail of middle dots), and the whole text is wrapped in
/// guillemets (<see cref="Open"/> ... <see cref="Close"/>) so that a clipped start or end is visible. Darklands Restoration wraps it in square brackets; this
/// game's texts use ']' as a message's page end (and '[' nowhere), so a bracket would add a page to every message: no game text uses the guillemets.
/// <para>
/// Left untouched: Fluent placeables (<c>{ $arg0 }</c>, nested selects, quoted strings), <c>$name</c> tokens, the template's tags (<c>&lt;br&gt;</c>,
/// <c>&lt;page&gt;</c>), every character that is not an ASCII letter (the game's marks <c>~</c>, <c>@</c>, <c>]</c> among them), and a text of one character.
/// </para>
/// </summary>
// new: from the Darklands Restoration's Darklands.Localization (the same author's, GPL-3.0; rewrite/PROVENANCE.md), fitted to this game
public static class PseudoLocale
{
    /// <summary>The locale tag of the pseudo-locale.</summary>
    public const string Tag = "qps";

    /// <summary>The mark before a pseudo text (no game text holds it: a pseudo text's breaks stay the English's).</summary>
    public const char Open = '«';

    /// <summary>The mark after a pseudo text.</summary>
    public const char Close = '»';

    private const string Plain = "AaBbCcDdEeFfGgHhIiJjKkLlMmNnOoPpQqRrSsTtUuVvWwXxYyZz";
    private const string Fancy = "ÅåƁƀÇçÐđÉéƑƒĜĝĤĥÍíĴĵĶķĻļṀṁÑñÓóÞþǪǫŔŕŠšŢţÚúṼṽŴŵẊẋÝýŽž";

    /// <summary>The pseudo form of <paramref name="text"/>.</summary>
    /// <param name="text">Text to transform.</param>
    /// <param name="brackets">Wrap the result in the marks <see cref="Open"/> and <see cref="Close"/>.</param>
    /// <param name="placeables">Treat a brace followed by white space as the start of a Fluent placeable and keep it intact.</param>
    public static string Transform(string text, bool brackets = true, bool placeables = true)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length <= 1)
        {
            return text;
        }

        var sb = new StringBuilder(text.Length + text.Length / 2 + 4);
        if (brackets)
        {
            sb.Append(Open);
        }

        var letters = 0;
        var i = 0;
        while (i < text.Length)
        {
            var c = text[i];
            if (placeables && c == '{' && i + 1 < text.Length && char.IsWhiteSpace(text[i + 1]))
            {
                var end = PlaceableEnd(text, i);
                sb.Append(text, i, end - i);
                i = end;
            }
            else if (c == '<' && text.IndexOf('>', i) is var close && close > i && text.AsSpan(i + 1, close - i - 1).IndexOfAnyExcept("abcdefghijklmnopqrstuvwxyz/0123456789") < 0)
            {
                // a tag of the template (<br>, <page>) stays as written
                sb.Append(text, i, close - i + 1);
                i = close + 1;
            }
            else if (c == '$' && i + 1 < text.Length && char.IsAsciiLetter(text[i + 1]))
            {
                var start = i;
                i++;
                while (i < text.Length && (char.IsAsciiLetterOrDigit(text[i]) || text[i] is '_' or '-'))
                {
                    i++;
                }

                sb.Append(text, start, i - start);
            }
            else if (char.IsAsciiLetter(c))
            {
                sb.Append(Fancy[Plain.IndexOf(c, StringComparison.Ordinal)]);
                letters++;
                i++;
            }
            else
            {
                sb.Append(c);
                i++;
            }
        }

        sb.Append('·', (letters * 35 + 99) / 100);   // middle dots: '~' marks a keyword and parts a request's lines in this game
        if (brackets)
        {
            sb.Append(Close);
        }

        return sb.ToString();
    }

    // Index just past the brace that closes the placeable opened at 'start' (end of text when it never closes).
    private static int PlaceableEnd(string text, int start)
    {
        var depth = 0;
        var inQuote = false;
        for (var i = start; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuote)
            {
                if (c == '\\' && i + 1 < text.Length)
                {
                    i++;
                }
                else if (c == '"')
                {
                    inQuote = false;
                }

                continue;
            }

            if (c == '"')
            {
                inQuote = true;
            }
            else if (c == '{')
            {
                depth++;
            }
            else if (c == '}' && --depth == 0)
            {
                return i + 1;
            }
        }

        return text.Length;
    }
}
