using System.Text;
using System.Text.RegularExpressions;

namespace WW.Localization;

/// <summary>An argument a game text takes: its Fluent name (<c>arg0</c> ...), what the original writes there and how the template describes it.</summary>
/// <param name="Name">The Fluent variable's name (<c>arg0</c>, <c>arg1</c> ...: the original's order).</param>
/// <param name="Code">The original's code for it (<c>%s</c>, <c>%d</c>, <c>%2d</c>, <c>$</c>).</param>
/// <param name="IsText">Whether it is a text (a name, a word), which the drawing translates in its turn; else a number or a letter, written as the original writes it.</param>
// new: not in the original; the language packs' arguments
public sealed record GameTextArgument(string Name, string Code, bool IsText)
{
    /// <summary>The template's words for it: "$arg0: a text (%s)".</summary>
    public string Describe() => $"${Name}: " + (Code == "$" ? "a name the game puts in ($)" : IsText ? $"a text ({Code})"
        : Code.EndsWith('c') ? $"a letter ({Code})" : $"a number ({Code})");
}

/// <summary>
/// The game's texts written as Fluent and back. The English as the player's files hold it
/// becomes a message's value: a C format's value (<c>%s</c>, <c>%d</c>, <c>%2d</c>, <c>%c</c>) is <c>{ $arg0 }</c>, <c>{ $arg1 }</c> ... in the original's
/// order, and in a member's line (<c>talk:</c>) the name the game puts at a <c>$</c> is one too; the message's line break <c>@</c> is <c>&lt;br&gt;</c> and its
/// page end <c>]</c> is <c>&lt;page&gt;</c>; braces and angle brackets of the text are Fluent string literals (<c>{"{"}</c>, <c>{"&lt;"}</c>), and a space at
/// the start or the end is <c>{" "}</c> (Fluent drops those). Everything else stays as written: the keyword marks <c>~</c> of the NPCs' lines (around the
/// words a member learns) and the line parts <c>~</c> of the string table's requests are the drawing's, and a translation keeps them where its words go.
/// </summary>
// new: not in the original; Darklands Restoration's writing of C formats as $argN and of control codes as tags, for this game's codes
public static partial class GameTextFormat
{
    /// <summary>The tag of the original's line break '@'.</summary>
    public const string LineTag = "<br>";

    /// <summary>The tag of the original's page end ']'.</summary>
    public const string PageTag = "<page>";

    [GeneratedRegex(@"%(?:%|[-+ #0]*[0-9]*(?:\.[0-9]+)?[lh]?[sdiucxX])")]
    private static partial Regex Format();

    /// <summary>The group of a key: what comes before its ':' (<c>str</c>, <c>npc</c>, <c>item</c> ...).</summary>
    public static string Group(string key) => key.IndexOf(':') is var at && at > 0 ? key[..at] : key;

    /// <summary>Whether a '$' of the group's texts is a name the game puts in (the members' lines), not a dollar sign (the prices' "$%d").</summary>
    public static bool DollarIsName(string group) => group == "talk";

    /// <summary>The group of this program's own texts (<c>ww:</c>: our menus, settings, launcher, key names, notices and tooltips), not the game's.</summary>
    public const string OwnGroup = "ww";

    /// <summary>
    /// Whether the group's texts are this program's own (<see cref="OwnGroup"/>): their arguments are <c>{0}</c>, <c>{1}</c> ... (in order: <c>{ $arg0 }</c>,
    /// <c>{ $arg1 }</c> ...), and '%', '@' and ']' are characters like any other.
    /// </summary>
    public static bool IsOwn(string group) => group == OwnGroup;

    [GeneratedRegex(@"\G\{[0-9]\}")]
    private static partial Regex OwnArgument();

    /// <summary>The arguments the English of <paramref name="key"/> takes, in the original's order.</summary>
    public static IReadOnlyList<GameTextArgument> Arguments(string key, string english)
    {
        var found = new List<GameTextArgument>();
        Walk(key, english, (code, isText) => found.Add(new GameTextArgument("arg" + found.Count, code, isText)), _ => { });
        return found;
    }

    /// <summary>The English of <paramref name="key"/> as the value of its Fluent message (the template's, and the pseudo-language's before its transform).</summary>
    public static string ToFluent(string key, string english)
    {
        var sb = new StringBuilder(english.Length + 16);
        var args = 0;
        var tags = !IsOwn(Group(key));
        Walk(key, english, (_, _) => sb.Append("{ $arg").Append(args++).Append(" }"), c => sb.Append(c switch
        {
            '@' when tags => LineTag,
            ']' when tags => PageTag,
            '{' or '}' or '<' or '>' => "{\"" + c + "\"}",
            _ => c.ToString(),
        }));
        var text = sb.ToString();
        var lead = text.Length - text.TrimStart(' ').Length;
        var trail = text.Length - text.TrimEnd(' ').Length;
        if (lead == text.Length)
        {
            return string.Concat(Enumerable.Repeat("{\" \"}", text.Length));
        }
        return string.Concat(Enumerable.Repeat("{\" \"}", lead)) + text.Trim(' ') + string.Concat(Enumerable.Repeat("{\" \"}", trail));
    }

    /// <summary>A pack's formatted message back in the original's codes: <c>&lt;br&gt;</c> the line break '@', <c>&lt;page&gt;</c> the page end ']'.</summary>
    public static string FromFluent(string text) =>
        text.Replace(LineTag, "@", StringComparison.Ordinal).Replace(PageTag, "]", StringComparison.Ordinal);

    /// <summary>How many line breaks and page ends a text holds (the original's codes): a translation keeps the same, or it is not used.</summary>
    public static (int Lines, int Pages) Breaks(string text) => (text.Count(c => c == '@'), text.Count(c => c == ']'));

    /// <summary>The parts a message's breaks ('@' and ']') make, each trimmed as the dialog window starts a line (its leading spaces skipped).</summary>
    public static string[] Segments(string text) => [.. text.Split('@', ']').Select(s => s.Trim(' '))];

    /// <summary>
    /// The text of <paramref name="key"/> with each character it draws passed through <paramref name="map"/> (a keyboard-coded translation's letters read as
    /// what its fonts draw), its arguments and the codes it does not draw kept as written: in the game's texts the line break '@', the page end ']' and the
    /// keyword mark '~', and a "%%" (one '%' drawn) as "%%".
    /// </summary>
    public static string MapDrawn(string key, string text, Func<char, char> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return MapDrawn(key, text, (c, _) => map(c));
    }

    /// <summary>
    /// <see cref="MapDrawn(string, string, Func{char, char})"/> with each character's place in <paramref name="text"/> given to <paramref name="map"/> too
    /// (a "%%" at its first '%'), for a map that looks at the characters around it.
    /// </summary>
    public static string MapDrawn(string key, string text, Func<char, int, char> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var sb = new StringBuilder(text.Length);
        var own = IsOwn(Group(key));
        Walk(key, text, (code, _) => sb.Append(code), (c, at) => sb.Append(own ? map(c, at).ToString() : c switch
        {
            '@' or ']' or '~' => c.ToString(),
            '%' => "%%",
            _ => map(c, at).ToString(),
        }));
        return sb.ToString();
    }

    // the text's characters and its arguments in order: argument(code, isText) for each, character(c) for every other character (a "%%" is one '%')
    private static void Walk(string key, string english, Action<string, bool> argument, Action<char> character) =>
        Walk(key, english, argument, (c, _) => character(c));

    // Walk with each character's place in the text (a "%%" at its first '%')
    private static void Walk(string key, string english, Action<string, bool> argument, Action<char, int> character)
    {
        var group = Group(key);
        var (dollar, own) = (DollarIsName(group), IsOwn(group));
        for (var i = 0; i < english.Length; i++)
        {
            var c = english[i];
            if (own)
            {
                if (c == '{' && OwnArgument().Match(english, i) is { Success: true } hole)
                {
                    argument(hole.Value, true);
                    i += hole.Length - 1;
                }
                else
                {
                    character(c, i);
                }
                continue;
            }
            if (c == '%' && Format().Match(english, i) is { Success: true, Index: var at } m && at == i)
            {
                if (m.Value == "%%")
                {
                    character('%', i);
                }
                else
                {
                    argument(m.Value, m.Value[^1] == 's');
                }
                i += m.Length - 1;
            }
            else if (c == '$' && dollar)
            {
                argument("$", true);
            }
            else
            {
                character(c, i);
            }
        }
    }

    /// <summary>
    /// The pattern that recognises the English of <paramref name="key"/> as drawn with its arguments filled in (null for a text without one): each literal
    /// part as written, a text argument any characters, a number digits (spaces before them as a width pads), a letter one character.
    /// </summary>
    public static Regex? Pattern(string key, string english) =>
        PatternBody(key, english, capturing: true) is { } body ? new Regex("^" + body + "$", RegexOptions.CultureInvariant | RegexOptions.Singleline) : null;

    /// <summary>
    /// The pattern of <see cref="Pattern"/> without its anchors (null for a text without an argument), each argument a group of its own, or with
    /// <paramref name="capturing"/> false a group that captures nothing (the pattern inside a joined line's, <see cref="TextJoin"/>).
    /// </summary>
    public static string? PatternBody(string key, string english, bool capturing)
    {
        var sb = new StringBuilder();
        var any = false;
        var open = capturing ? "(" : "(?:";
        Walk(key, english, (code, isText) =>
        {
            any = true;
            sb.Append(open).Append(isText ? ".+?)" : code.EndsWith('c') ? ".)" : " *-?[0-9]+)");
        }, c => sb.Append(Regex.Escape(c.ToString())));
        return any ? sb.ToString() : null;
    }

    /// <summary>The literal letters of a text with arguments (what a pattern needs to tell it from other texts): the letters and digits outside its arguments.</summary>
    public static int LiteralLetters(string key, string english)
    {
        var n = 0;
        Walk(key, english, (_, _) => { }, c => n += char.IsLetterOrDigit(c) ? 1 : 0);
        return n;
    }

    /// <summary>
    /// Whether a text has words to translate: a letter outside its arguments. A text without (only arguments, line and page breaks, spaces, digits, signs)
    /// reads the same in every language, so the game's English stands for it.
    /// </summary>
    public static bool HasWords(string key, string english)
    {
        var any = false;
        Walk(key, english, (_, _) => { }, c => any |= char.IsLetter(c));
        return any;
    }

    /// <summary>The longest run of literal characters of a text with arguments (a quick test before its pattern is tried).</summary>
    public static string Anchor(string key, string english)
    {
        var runs = new List<StringBuilder> { new() };
        Walk(key, english, (_, _) => runs.Add(new StringBuilder()), c => runs[^1].Append(c));
        return runs.Select(r => r.ToString()).MaxBy(r => r.Length) ?? "";
    }
}
