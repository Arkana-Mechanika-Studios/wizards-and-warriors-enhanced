using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WW.Localization;

/// <summary>A drawn text recognised as a game text: its key, which part of the key's English it is (-1 the whole), and the arguments drawn into it.</summary>
/// <param name="Key">The game text's key.</param>
/// <param name="Segment">The part of a message its breaks ('@', ']') make (-1: the whole text).</param>
/// <param name="Arguments">The arguments as drawn, by their Fluent names (empty for a text without one).</param>
// new: not in the original; the draw side's overlay
public sealed record RecognisedText(string Key, int Segment, IReadOnlyDictionary<string, string> Arguments);

/// <summary>
/// The draw side's overlay of a language pack: the game's logic keeps the English bytes of the player's own
/// files in every rule, its timing, its saves and its replays, and only where a text is drawn is it turned into the pack's words. A drawn text is
/// recognised by its English: the whole text of a key (or one part of a message its '@' and ']' break into, as the message window shows it; the
/// keyword marks '~' as drawn or left out; runs of spaces as one), its capitals (a caps-only label), or a text with arguments by its pattern (the longest
/// literal wins; each text argument recognised in its turn, a name inside a sentence); a speaker's "NAME: " before a line, or a speaker's "NAME:" drawn
/// alone, is recognised apart; a lower-case-only text by its key's English lowered (a shop strip's names); a text with "..." the game adds after a said word
/// by the word. A text the pack does not translate, or that no key's English gives, is drawn as it is. Answers are kept, so a screen drawn every frame
/// recognises its texts once.
/// </summary>
// new: not in the original, which draws its English bytes; Darklands Restoration asks by key where its screens draw, this game's screens draw the English
public sealed class TextOverlay
{
    private const int MostKept = 16384, Deepest = 3;

    private readonly ILocalizer _pack;
    private readonly CultureInfo _culture;
    private readonly Dictionary<string, List<Entry>> _exact = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<Entry>> _capitals = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Pattern> _patterns = [];
    private readonly Dictionary<string, string?> _kept = new(StringComparer.Ordinal);
    private readonly HashSet<string> _unknown = new(StringComparer.Ordinal);       // the kept texts no key's English gives
    private readonly HashSet<string> _drawn = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _english = new(StringComparer.Ordinal);

    // one key's English (or one of its parts) as an index holds it
    // new: not in the original; the overlay's index entry
    private sealed record Entry(string Key, int Segment, int Segments, bool Marks);

    // a key's English with arguments: its pattern, its literal letters (the longest wins), its longest literal run (a quick test), its arguments
    // new: not in the original; the overlay's pattern of a formatted text
    private sealed record Pattern(string Key, Regex Regex, int Letters, string Anchor, IReadOnlyList<GameTextArgument> Arguments, bool Marks);

    // a line the game joins (TextJoin) as the overlay recognises it: its pattern (each part a group "pN"), the same without groups (a repeated part's),
    // for a part of keys (OneOf, Head, Several) the keys each drawn English is, and for a part of several texts the pattern of one of them ("one")
    // new: not in the original; the overlay's pattern of a joined line
    private sealed record Join(TextJoin Line, Regex Regex, string Body, IReadOnlyList<IReadOnlyDictionary<string, List<string>>?> Keys, IReadOnlyList<Regex?> Pieces);

    private readonly List<Join> _joins = [];

    // the player's own words (the members' names, the words typed in talk): a part of a drawn text that is one stays as drawn
    private readonly HashSet<string> _player = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The overlay of the pack <paramref name="pack"/> (its localizer, of language <paramref name="language"/>) over the game's English texts, and the lines
    /// the game joins from them (<paramref name="joins"/>; a join whose parts the game's files do not give is left out).
    /// </summary>
    public TextOverlay(IEnumerable<(string Key, string English)> english, ILocalizer pack, string language, IEnumerable<TextJoin>? joins = null)
    {
        _pack = pack;
        _culture = CultureOf(language);
        foreach (var (key, text) in english)
        {
            _english[key] = text;
            Index(key, text);
        }
        // the longest first, a tie in the texts' order: a stable sort, so a key added elsewhere does not change which of two equal patterns wins
        var longestFirst = _patterns.OrderByDescending(p => p.Letters).ToList();
        _patterns.Clear();
        _patterns.AddRange(longestFirst);
        foreach (var line in joins ?? [])
        {
            Compile(line);
        }
    }

    /// <summary>
    /// A player's own word (a member's name, a word typed in talk): where a drawn text holds it as a part (a pattern's or a joined line's argument, a
    /// speaker's name, a said word), it stays as drawn, whatever key's English it matches in any case. (A whole text the player typed is drawn without the
    /// overlay where the drawing knows it: the host's places.)
    /// </summary>
    public void PlayerWord(string word)
    {
        var core = Spaced(word.Trim(' '));
        if (core.Length > 0 && _player.Count < MostKept && _player.Add(core))
        {
            _kept.Clear();               // an answer kept before the word was known may have translated it
            _unknown.Clear();
        }
    }

    private bool IsPlayers(string part) => _player.Count > 0 && _player.Contains(Spaced(part.Trim(' ')));

    /// <summary>The English of every key the overlay knows.</summary>
    public IReadOnlyDictionary<string, string> English => _english;

    /// <summary>Drawn texts no key's English gave (the pseudo-language's run counts them); at most a few thousand are kept.</summary>
    public HashSet<string> Unrecognised { get; } = new(StringComparer.Ordinal);

    // the text's whole and its parts (with and without the keyword marks), or its pattern
    private void Index(string key, string text)
    {
        var arguments = GameTextFormat.Arguments(key, text);
        foreach (var marks in text.Contains('~') ? new[] { true, false } : [true])
        {
            var shown = marks ? text : text.Replace("~", "", StringComparison.Ordinal);
            if (arguments.Count > 0)
            {
                // as the original behaves as drawn texts are looked up: without the spaces at their ends (a line's own "%dlbs ")
                var core = shown.Trim(' ');
                if (GameTextFormat.LiteralLetters(key, core) >= 2 && GameTextFormat.Pattern(key, Spaced(core)) is { } regex)
                {
                    _patterns.Add(new Pattern(key, regex, GameTextFormat.LiteralLetters(key, core), Spaced(GameTextFormat.Anchor(key, core)), arguments, marks));
                }
                continue;
            }
            var segments = GameTextFormat.Segments(shown);
            Add(Spaced(shown.Trim(' ')), new Entry(key, -1, segments.Length, marks));
            for (var s = 0; segments.Length > 1 && s < segments.Length; s++)
            {
                Add(Spaced(segments[s]), new Entry(key, s, segments.Length, marks));
            }
        }
    }

    private void Add(string text, Entry entry)
    {
        if (text.Length == 0)
        {
            return;
        }
        foreach (var map in new[] { _exact, _capitals })
        {
            if (!map.TryGetValue(text, out var list))
            {
                map[text] = list = [];
            }
            list.Add(entry);
        }
    }

    // a joined line's pattern: each part's (the English of its keys, a key's pattern, any text, a number, the lines of a join compiled before) in the
    // join's literal text; left out when a part's keys give no English
    private void Compile(TextJoin line)
    {
        var bodies = new List<string>();
        var keys = new List<IReadOnlyDictionary<string, List<string>>?>();
        var pieces = new List<Regex?>();
        foreach (var part in line.Parts)
        {
            Dictionary<string, List<string>>? words = null;
            Regex? piece = null;
            string? body;
            switch (part.Kind)
            {
                case JoinPartKind.OneOf or JoinPartKind.Head:
                    words = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                    foreach (var (key, english) in _english.Where(e => part.Takes!(e.Key)).OrderBy(e => e.Key, StringComparer.Ordinal))
                    {
                        var shown = part.Kind == JoinPartKind.Head ? Head(english) : english;
                        if (shown is { Length: > 0 })
                        {
                            (words.TryGetValue(Spaced(shown), out var list) ? list : words[Spaced(shown)] = []).Add(key);
                        }
                    }
                    body = words.Count == 0 ? null : string.Join('|', words.Keys.OrderByDescending(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).Select(Regex.Escape))
                        + (part.Optional ? "|" : "");
                    break;
                case JoinPartKind.Several:
                    // each text a key's whole English (the longest first) or a key's pattern; one or more, the separator between them
                    words = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                    var patterns = new List<string>();
                    foreach (var (key, english) in _english.Where(e => part.Takes!(e.Key) && e.Value.Length > 0).OrderBy(e => e.Key, StringComparer.Ordinal))
                    {
                        if (GameTextFormat.Arguments(key, english).Count > 0)
                        {
                            patterns.Add(GameTextFormat.PatternBody(key, Spaced(english), capturing: false) ?? Regex.Escape(Spaced(english)));
                        }
                        else
                        {
                            (words.TryGetValue(Spaced(english), out var list) ? list : words[Spaced(english)] = []).Add(key);
                        }
                    }
                    var one = string.Join('|', words.Keys.OrderByDescending(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).Select(Regex.Escape).Concat(patterns));
                    var separator = Regex.Escape(part.Separator);
                    body = one.Length == 0 ? null : $"(?:{one})(?:{separator}(?:{one}))*";
                    piece = new Regex($@"\G(?<one>{one})(?:{separator}|$)", RegexOptions.CultureInvariant | RegexOptions.Singleline);
                    break;
                case JoinPartKind.Formatted:
                    var formats = _english.Where(e => part.Takes!(e.Key)).OrderBy(e => e.Key, StringComparer.Ordinal)
                        .Select(e => GameTextFormat.PatternBody(e.Key, Spaced(e.Value), capturing: false) ?? Regex.Escape(Spaced(e.Value))).Distinct().ToList();
                    body = formats.Count == 0 ? null : string.Join('|', formats.Select(f => $"(?:{f})"));
                    break;
                case JoinPartKind.Text:
                    body = ".+?";
                    break;
                case JoinPartKind.Number:
                    body = "-?[0-9]+";
                    break;
                case JoinPartKind.Typed:
                    body = ".*?";
                    break;
                default:
                    body = _joins.FirstOrDefault(j => j.Line.Key == part.Inner) is { } inner
                        ? $"(?:{inner.Body})(?:{Regex.Escape(part.Separator)}(?:{inner.Body}))*" : null;
                    break;
            }
            if (body is null)
            {
                return;
            }
            bodies.Add(body);
            keys.Add(words);
            pieces.Add(piece);
        }
        string Pattern(bool groups) => string.Concat(Regex.Split(line.English, @"(\{[0-9]\})").Select(piece =>
            piece is ['{', var digit, '}'] && char.IsAsciiDigit(digit) ? (groups ? $"(?<p{digit}>" : "(?:") + bodies[digit - '0'] + ")" : Regex.Escape(piece)));
        _joins.Add(new Join(line, new Regex("^" + Pattern(true) + "$", RegexOptions.CultureInvariant | RegexOptions.Singleline), Pattern(false), keys, pieces));
    }

    // what stands before the last '$' of a natural weapon's name ("bites at $"); null without one
    private static string? Head(string text) => text.LastIndexOf('$') is var at and >= 0 ? text[..at] : null;

    /// <summary>
    /// The pack's words for a drawn text, or null when it is drawn as it is (no key's English gives it, or the pack does not translate it, or it is the
    /// pack's own words already). A text no key's English gives is counted in <see cref="Unrecognised"/>.
    /// </summary>
    public string? Translate(string drawn) => Translate(drawn, count: true);

    /// <summary>
    /// As <see cref="Translate(string)"/>, but a text no key's English gives is not counted: a part of a message looked up before the message whole (its
    /// speaker's name, a keyword's colour run), which the drawing may not show as it is.
    /// </summary>
    public string? Try(string drawn) => Translate(drawn, count: false);

    private string? Translate(string drawn, bool count)
    {
        if (drawn.Length == 0 || _drawn.Contains(drawn))
        {
            return null;
        }
        if (!_kept.TryGetValue(drawn, out var shown))
        {
            shown = Looked(drawn);
        }
        if (count && shown is null && _unknown.Contains(drawn) && Unrecognised.Count < MostKept)
        {
            Unrecognised.Add(Spaced(drawn.Trim(' ')));
        }
        return shown;
    }

    // a drawn text looked up and kept (with whether no key's English gives it)
    private string? Looked(string drawn)
    {
        var core = Spaced(drawn.Trim(' '));
        var words = Whole(core, 0, out var known);
        var spoken = false;
        if (words is null)
        {
            words = Spoken(core, out spoken);
        }
        var shown = words is null ? null : drawn[..(drawn.Length - drawn.TrimStart(' ').Length)] + words + drawn[drawn.TrimEnd(' ').Length..];
        if (_kept.Count >= MostKept)
        {
            _kept.Clear();
            _unknown.Clear();
        }
        _kept[drawn] = shown;
        if (!known && !spoken)
        {
            _unknown.Add(drawn);
        }
        if (shown is not null && _drawn.Count < MostKept)
        {
            _drawn.Add(shown);
        }
        return shown;
    }

    /// <summary>
    /// A text the drawing makes of the pack's words (a translated message broken into lines): marked as the pack's, so it is not looked up again (a line
    /// that happens to read as another English text stays as it is).
    /// </summary>
    public void Drawn(string text)
    {
        if (_drawn.Count < MostKept)
        {
            _drawn.Add(text);
        }
    }

    /// <summary>
    /// Whether <paramref name="text"/> is some key's whole English as it is (not a part of one, nor a pattern's text): the game's own text, which a text of ours
    /// that reads the same may be drawn as (v18a: a text of ours is otherwise never looked up, <c>LanguageOverlay.Ours</c>).
    /// </summary>
    public bool IsWholeEnglish(string text) => _exact.TryGetValue(Spaced(text.Trim(' ')), out var entries) && entries.Any(e => e.Segment < 0);

    /// <summary>Whether <paramref name="text"/> is the pack's words (a translation given, or a text marked by <see cref="Drawn"/>): fitted whole to its box where drawn.</summary>
    public bool IsPacks(string text) => _drawn.Contains(text);

    /// <summary>What key's English a drawn text is (the whole or a part of a message, or a pattern's), whether the pack translates it or not; null when none.</summary>
    public RecognisedText? Recognise(string drawn)
    {
        var text = Spaced(drawn.Trim(' '));
        if (_exact.TryGetValue(text, out var entries))
        {
            return new RecognisedText(entries[0].Key, entries[0].Segment, new Dictionary<string, string>());
        }
        foreach (var p in _patterns.Where(p => text.Contains(p.Anchor, StringComparison.Ordinal)))
        {
            if (p.Regex.Match(text) is { Success: true } m)
            {
                return new RecognisedText(p.Key, -1, p.Arguments.Select((a, i) => (a.Name, m.Groups[i + 1].Value)).ToDictionary(a => a.Name, a => a.Value));
            }
        }
        foreach (var j in _joins)
        {
            if (j.Regex.Match(text) is { Success: true } m)
            {
                return new RecognisedText(j.Line.Key, -1, Enumerable.Range(0, j.Line.Parts.Count).ToDictionary(i => "arg" + Digit(i), i => m.Groups["p" + Digit(i)].Value));
            }
        }
        return null;
    }

    private static string Digit(int i) => i.ToString(CultureInfo.InvariantCulture);

    // the pack's words for a whole text (no speaker split): its exact English, its capitals or its lower case, a line the game joins, its pattern, or a said
    // word and the "..." the game adds to it; known: some key's English gives the text (translated or not)
    private string? Whole(string text, int depth, out bool known)
    {
        known = true;
        if (_exact.TryGetValue(text, out var entries))
        {
            return First(entries, null);
        }
        if (_capitals.TryGetValue(text, out entries) && text.Any(char.IsLetter) && text.ToUpperInvariant() == text)
        {
            return First(entries, null)?.ToUpper(_culture);
        }
        if (_capitals.TryGetValue(text, out entries) && text.Any(char.IsLetter) && text.ToLowerInvariant() == text)
        {
            return First(entries, null)?.ToLower(_culture);
        }
        if (_capitals.TryGetValue(text, out entries) && text.Any(char.IsLetter))
        {
            return First(entries, null);        // a name the game drew in its own case (a skill's or trait's in title case, UpperLowerCaseName_): the pack's as written
        }
        if (depth < Deepest && text.Contains('\n', StringComparison.Ordinal))
        {
            return Lines(text, depth, out known);
        }
        foreach (var j in _joins)
        {
            if (j.Regex.Match(text) is { Success: true } m)
            {
                var joined = Joined(j, m, depth);
                return joined == text ? null : joined;
            }
        }
        if (Patterned(text, depth, out var formatted))
        {
            return formatted;
        }
        // a member's said word in the dialog: the word and the "..." the game adds (the original's PCReplyMsg_, npc.c, and GMPCReplyMsg_, guild.c)
        if (depth < Deepest && text.Length > Ellipsis.Length && text.EndsWith(Ellipsis, StringComparison.Ordinal))
        {
            if (IsPlayers(text[..^Ellipsis.Length]))
            {
                return null;                // a word the player typed, said back as typed
            }
            var said = Whole(text[..^Ellipsis.Length], depth + 1, out known);
            return said is null ? null : said + Ellipsis;
        }
        known = false;
        return null;
    }

    // a text of lines a break parts (the item box's notice of what an item taught): each line looked up on its own; known when each is a key's
    private string? Lines(string text, int depth, out bool known)
    {
        known = true;
        var (lines, any) = (text.Split('\n'), false);
        for (var i = 0; i < lines.Length; i++)
        {
            var core = Spaced(lines[i].Trim(' '));
            if (core.Length == 0)
            {
                continue;
            }
            var words = Whole(core, depth + 1, out var lineKnown);
            known &= lineKnown;
            if (words is not null)
            {
                (lines[i], any) = (words, true);
            }
        }
        return any ? string.Join('\n', lines) : null;
    }

    // a text by its key's pattern (the longest literal first): the pack's sentence with the arguments drawn (a text argument in the pack's words); as the original behaves:
    // some key's pattern gives the text (null words where the pack does not translate it)
    private bool Patterned(string text, int depth, out string? words)
    {
        words = null;
        foreach (var p in _patterns)
        {
            if (!text.Contains(p.Anchor, StringComparison.Ordinal) || p.Regex.Match(text) is not { Success: true } m)
            {
                continue;
            }
            if (!_pack.IsTranslated(p.Key))
            {
                _pack.Missing.Record(p.Key, MissingKind.Untranslated);
                return true;
            }
            var args = new Dictionary<string, object?>(StringComparer.Ordinal);
            for (var i = 0; i < p.Arguments.Count; i++)
            {
                var value = m.Groups[i + 1].Value;
                args[p.Arguments[i].Name] = p.Arguments[i].IsText ? Part(value, depth) : value;
            }
            words = Shown(GameTextFormat.FromFluent(_pack.Get(p.Key, args)), p.Marks).Trim(' ');      // the drawn text's own spaces go round it
            return true;
        }
        return false;
    }

    // what the game adds after a said word that does not end a sentence
    private const string Ellipsis = "...";

    // a text part of a drawn text (a pattern's argument, a joined line's): the pack's words for it with its spaces at the ends kept; a player's own word,
    // or a part past the deepest nesting, as drawn
    private string Part(string value, int depth)
    {
        var core = Spaced(value.Trim(' '));
        if (depth >= Deepest || core.Length == 0 || IsPlayers(core) || Whole(core, depth + 1, out _) is not { } words)
        {
            return value;
        }
        return value[..(value.Length - value.TrimStart(' ').Length)] + words + value[value.TrimEnd(' ').Length..];
    }

    // a joined line in the pack's words: each part in the pack's words (a key's part its key's, a natural weapon's head the words before the '$' of its
    // key's), then the pack's sentence for the join with them, or the join's English with them where the pack has none
    private string Joined(Join j, Match m, int depth)
    {
        var parts = new List<string>();
        for (var i = 0; i < j.Line.Parts.Count; i++)
        {
            var value = m.Groups["p" + Digit(i)].Value;
            var part = j.Line.Parts[i];
            parts.Add(part.Kind switch
            {
                JoinPartKind.OneOf => value.Length == 0 ? value : KeyWords(j.Keys[i]![Spaced(value)]) ?? value,
                JoinPartKind.Several when j.Pieces[i] is { } piece => string.Join(part.Separator, piece.Matches(value).Select(p => p.Groups["one"].Value)
                    .Select(one => j.Keys[i]!.TryGetValue(Spaced(one), out var keys) ? KeyWords(keys) ?? one : Patterned(one, depth, out var words) ? words ?? one : one)),
                JoinPartKind.Head => KeyWords(j.Keys[i]![Spaced(value)]) is { } words ? Head(words) ?? words + " " : value,
                JoinPartKind.Text or JoinPartKind.Formatted => Part(value, depth),
                JoinPartKind.Repeated when depth < Deepest && _joins.FirstOrDefault(n => n.Line.Key == part.Inner) is { } inner =>
                    string.Join(part.Separator, value.Split(part.Separator).Select(piece => inner.Regex.Match(piece) is { Success: true } im ? Joined(inner, im, depth + 1) : piece)),
                _ => value,
            });
        }
        if (_pack.IsTranslated(j.Line.Key))
        {
            return GameTextFormat.FromFluent(_pack.Get(j.Line.Key, parts.Select((p, i) => (Name: "arg" + Digit(i), Value: (object?)p))
                .ToDictionary(a => a.Name, a => a.Value, StringComparer.Ordinal)));
        }
        _pack.Missing.Record(j.Line.Key, MissingKind.Untranslated);
        return j.Line.Filled(parts);
    }

    // the pack's words for the first of the keys it translates; null when it translates none
    private string? KeyWords(List<string> keys)
    {
        foreach (var key in keys.Where(_pack.IsTranslated))
        {
            return GameTextFormat.FromFluent(_pack.Get(key));
        }
        _pack.Missing.Record(keys[0], MissingKind.Untranslated);
        return null;
    }

    // a line "NAME: words" (a speaker's), or the speaker's "NAME:" drawn alone before the words: each side recognised apart, null when neither is the
    // pack's; known: either side is a key's English
    private string? Spoken(string text, out bool known)
    {
        known = false;
        var at = text.EndsWith(':') && !text.Contains(": ", StringComparison.Ordinal) ? text.Length - 1 : text.IndexOf(": ", StringComparison.Ordinal);
        if (at <= 0)
        {
            return null;
        }
        var (name, words) = (text[..at], at + 2 <= text.Length ? text[(at + 2)..] : "");
        var nameKnown = IsPlayers(name);                    // a member's name stays as the player typed it
        var nameShown = nameKnown ? null : Whole(name, 1, out nameKnown);
        var wordsKnown = false;
        var wordsShown = words.Length > 0 ? Whole(words, 1, out wordsKnown) : null;
        known = nameKnown || wordsKnown;
        return nameShown is null && wordsShown is null ? null : (nameShown ?? name) + (at == text.Length - 1 ? ":" : ": " + (wordsShown ?? words));
    }

    // the first entry the pack translates, its words (the part a message's part asks for); null when it translates none of them
    private string? First(List<Entry> entries, IReadOnlyDictionary<string, object?>? args)
    {
        foreach (var e in entries)
        {
            if (!_pack.IsTranslated(e.Key))
            {
                continue;
            }
            var words = GameTextFormat.FromFluent(_pack.Get(e.Key, args));
            if (e.Segment < 0)
            {
                return Shown(e.Segments > 1 ? words : words.Trim(' '), e.Marks);
            }
            var parts = GameTextFormat.Segments(words);
            if (parts.Length == e.Segments)
            {
                return Shown(parts[e.Segment], e.Marks);
            }
        }
        _pack.Missing.Record(entries[0].Key, MissingKind.Untranslated);
        return null;
    }

    // the words as the drawing shows them: the keyword marks kept where the English was drawn with them, else left out
    private static string Shown(string words, bool marks) => marks ? words : words.Replace("~", "", StringComparison.Ordinal);

    // runs of spaces as one (the message window's joined lines put one space where the original broke its line)
    private static string Spaced(string text)
    {
        if (!text.Contains("  ", StringComparison.Ordinal))
        {
            return text;
        }
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (c != ' ' || sb.Length == 0 || sb[^1] != ' ')
            {
                sb.Append(c);
            }
        }
        return sb.ToString();
    }

    private static CultureInfo CultureOf(string language)
    {
        try
        {
            return CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
