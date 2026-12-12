using System.Globalization;
using System.Text;

namespace WW.Localization;

/// <summary>
/// A keyboard-coded translation's letter table (rewrite/packaging/the project's design notes): an old translation
/// that kept the game's 128 codes and redrew its fonts writes each of its letters as the code whose glyph its fonts draw as that letter (a Russian one on the
/// ЙЦУКЕН keyboard: <c>а</c> as <c>f</c>, <c>Г</c> as <c>U</c>, <c>ж</c> as the code 0x17). The table turns such a text back into its letters; a code the
/// table does not name stays as written (digits, punctuation, spaces), except a letter A to Z or a control code, which the fonts drew as some other letter the
/// table does not know: those are counted as not mapped.
/// </summary>
// new: not in the original; the converter of keyboard-coded translations
public sealed class KeyboardLetters
{
    private readonly Dictionary<char, char> _letters;

    /// <summary>A table of codes (0 to 127) and the letters their glyphs draw.</summary>
    public KeyboardLetters(IReadOnlyDictionary<char, char> letters)
    {
        ArgumentNullException.ThrowIfNull(letters);
        _letters = new Dictionary<char, char>(letters);
    }

    /// <summary>The codes and the letters they stand for.</summary>
    public IReadOnlyDictionary<char, char> Letters => _letters;

    /// <summary>
    /// The table of a text file in the form a translator writes it: one pair a line, <c>а = f</c> (the letter, then the code; the other way round is read
    /// too: the code is the side below 128), a code above the printable ones as <c>\u0017</c>; empty lines and lines starting with '#' are passed over.
    /// A letter may have more codes than one (a translation that wrote ж both as 0x17 and as '`'); a line that names no
    /// letter and code, or a code named twice, is a problem (the line is left out).
    /// </summary>
    public static KeyboardLetters Parse(string text, out IReadOnlyList<string> problems)
    {
        ArgumentNullException.ThrowIfNull(text);
        var found = new List<string>();
        var letters = new Dictionary<char, char>();
        var lines = text.Replace("\r", "", StringComparison.Ordinal).TrimStart('﻿').Split('\n');
        for (var n = 0; n < lines.Length; n++)
        {
            var line = lines[n].Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }
            // "а = f", or "а=f" (the '=' after the first character, so a code '=' is read too)
            var spaced = line.IndexOf(" = ", StringComparison.Ordinal);
            var (at, width) = spaced >= 0 ? (spaced, 3) : (line.IndexOf('=', 1), 1);
            if (at < 0 || One(line[..at].Trim()) is not { } left || One(line[(at + width)..].Trim()) is not { } right || (left < 128) == (right < 128))
            {
                found.Add($"line {n + 1}: not a letter and a code (\"я = z\")");
                continue;
            }
            var (letter, code) = left < 128 ? (right, left) : (left, right);
            if (letters.TryGetValue(code, out var had))
            {
                found.Add($"line {n + 1}: the code {Name(code)} is already {had}");
            }
            else
            {
                letters[code] = letter;
            }
        }
        problems = found;
        return new KeyboardLetters(letters);
    }

    // one character, or one written \uXXXX; null for anything else
    private static char? One(string text) =>
        text.Length == 1 ? text[0]
        : text.Length == 6 && text.StartsWith("\\u", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(text.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code) ? (char)code
        : null;

    /// <summary>A code as the table's file writes it: printable as itself, else <c>\u0017</c>.</summary>
    public static string Name(char code) => code is >= ' ' and < (char)127 ? code.ToString() : $"\\u{(int)code:X4}";

    /// <summary>Whether the code is one the translation's fonts drew as a letter the table must name: A to Z, a to z, or a control code.</summary>
    public static bool NeedsLetter(char code) => code is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or < ' ';

    /// <summary>
    /// The text of <paramref name="key"/> in its letters: each code the table names as its letter, the arguments and the game's codes kept
    /// (<see cref="GameTextFormat.MapDrawn(string, string, Func{char, int, char})"/>), and a letter code written between two digits kept as written
    /// (<see cref="BetweenDigits"/>). A code the table does not name is kept and added to <paramref name="unmapped"/> when it
    /// <see cref="NeedsLetter"/>, or when it is a sign the table leaves out that stands inside a word (<see cref="InWords"/>).
    /// </summary>
    public string Decode(string key, string coded, ISet<char>? unmapped = null)
    {
        ArgumentNullException.ThrowIfNull(coded);
        var text = GameTextFormat.MapDrawn(key, coded, (c, at) =>
        {
            if (BetweenDigits(coded, at))
            {
                return c;
            }
            if (_letters.TryGetValue(c, out var letter))
            {
                return letter;
            }
            if (NeedsLetter(c))
            {
                unmapped?.Add(c);
            }
            return c;
        });
        foreach (var sign in InWords(text))
        {
            unmapped?.Add(sign);
        }
        return text;
    }

    /// <summary>
    /// Whether the code at <paramref name="at"/> of <paramref name="coded"/> is a letter A to Z written right between two digits, as the 'x' of a size
    /// "1024x768": a number's sign, not a word's letter (the translation's fonts drew a letter of their own on it, a Russian one ч), so <see cref="Decode"/>
    /// keeps it as written.
    /// </summary>
    public static bool BetweenDigits(string coded, int at)
    {
        ArgumentNullException.ThrowIfNull(coded);
        return at > 0 && at + 1 < coded.Length && char.IsAsciiLetter(coded[at]) && char.IsAsciiDigit(coded[at - 1]) && char.IsAsciiDigit(coded[at + 1]);
    }

    // the signs a text's words touch as punctuation (a comma or a full stop without its space, a dash, brackets, quotes), and the game's codes
    private const string Punctuation = ".,;:!?-'\"()/&*#+=~@]%$";

    /// <summary>
    /// The signs of a decoded text that touch a letter past 127 (a word's) and are not <see cref="Punctuation"/> (nor A to Z, a digit or a space): a letter
    /// the table does not name, most likely (a Russian translation's ё written as '`').
    /// </summary>
    public static IEnumerable<char> InWords(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        static bool Letter(char c) => c > '~' && char.IsLetter(c);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c is > ' ' and < (char)127 && !char.IsAsciiLetterOrDigit(c) && !Punctuation.Contains(c, StringComparison.Ordinal)
                && (i > 0 && Letter(text[i - 1]) || i + 1 < text.Length && Letter(text[i + 1])))
            {
                yield return c;
            }
        }
    }

    /// <summary>The table as its text file writes it (<see cref="Parse"/> reads it back), sorted by letter.</summary>
    public string Write()
    {
        var sb = new StringBuilder();
        foreach (var (code, letter) in _letters.OrderBy(p => p.Value))
        {
            sb.Append(letter).Append(" = ").Append(Name(code)).Append('\n');
        }
        return sb.ToString();
    }
}
