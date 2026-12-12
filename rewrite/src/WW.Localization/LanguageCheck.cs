namespace WW.Localization;

/// <summary>
/// The language pack's check (<c>--check-language-pack</c>, and <c>--check-pack</c> on a language pack
/// check"), as Darklands Restoration's: each message against the game's English of its key. Problems: a Fluent syntax error, a message of no known
/// key, an argument the English has that the translation lost (its value would be missing) or one it does not have, a letter no face of the HD text
/// has; warnings: a different count of line breaks or pages, a different count of <c>~</c> (a keyword's marks, a request's line parts), a text wider than its box, a typed word that
/// two keywords share (this game's keyboard keys are not translated, so that is its hot-key check). Nothing here reads files: the caller gives them.
/// </summary>
// new: Darklands Restoration's pack check (its --check-language-pack), for this game's keys
public static class LanguageCheck
{
    /// <summary>One finding: an error (the text cannot be shown right) or a warning (it can, but may look wrong).</summary>
    /// <param name="Error">An error, else a warning.</param>
    /// <param name="Where">The file and line, or the pack.</param>
    /// <param name="Text">What is wrong.</param>
    // new: Darklands Restoration's check lines
    public readonly record struct Finding(bool Error, string Where, string Text)
    {
        /// <inheritdoc/>
        public override string ToString() => $"{(Error ? "error" : "warning")}: {Where}: {Text}";
    }

    /// <summary>
    /// Checks <paramref name="pack"/> against <paramref name="english"/> (key, the game's English). <paramref name="drawable"/> says whether a letter can
    /// be drawn (a face of the HD text has it); <paramref name="width"/> measures a text in a box's font (null: not measured); <paramref name="boxes"/>
    /// gives the boxes by key.
    /// </summary>
    public static IReadOnlyList<Finding> Run(LanguagePack pack, IEnumerable<(string Key, string English)> english, Func<char, bool> drawable,
        IReadOnlyDictionary<string, TextBox>? boxes = null, Func<string, string, int?>? width = null)
    {
        var findings = pack.Problems.Select(p => new Finding(true, p.Source + (p.Line > 0 ? ":" + p.Line : ""), p.Message)).ToList();
        var byId = new Dictionary<string, (string Key, string English)>(StringComparer.Ordinal);
        foreach (var (key, text) in english)
        {
            byId.TryAdd(KeyMangling.ToFluentId(key), (key, text));
        }
        var lacked = new SortedSet<char>();
        foreach (var (file, message) in pack.Messages)
        {
            var where = $"{file}:{message.Line}";
            if (!byId.TryGetValue(message.Id, out var known))
            {
                findings.Add(new Finding(true, where, $"{message.Id} is no text of the game's (a key misspelt, or a text of another version)"));
                continue;
            }
            findings.AddRange(Message(where, known.Key, known.English, message, boxes?.GetValueOrDefault(known.Key), width));
            lacked.UnionWith(message.Value.Where(c => c > '~' && !char.IsWhiteSpace(c) && !drawable(c)));
        }
        if (lacked.Count > 0)
        {
            findings.Add(new Finding(true, pack.Name, $"no HD face has these letters: {string.Join(' ', lacked)} (give the pack a face that has them: fonts/ and hd-fonts.json)"));
        }
        var typed = new TypedWords(byId.Values, pack.Localizer);
        findings.AddRange(typed.Clashes.Select(c => new Finding(false, pack.Name, $"the typed word \"{c.Word}\" is both {c.Kept}'s and {c.Lost}'s: typing it says {c.Kept}")));
        return findings;
    }

    // one message's findings against its English (as a Fluent value)
    private static IEnumerable<Finding> Message(string where, string key, string original, FtlSource.Message message, TextBox? box, Func<string, string, int?>? width)
    {
        var english = GameTextFormat.ToFluent(key, original);
        var wanted = FtlSource.Variables(english);
        foreach (var lost in wanted.Except(message.Variables).Order(StringComparer.Ordinal))
        {
            yield return new Finding(true, where, $"{key}: the argument {{ ${lost} }} is missing ({Described(key, original, lost)})");
        }
        foreach (var extra in message.Variables.Except(wanted).Order(StringComparer.Ordinal))
        {
            yield return new Finding(true, where, $"{key}: {{ ${extra} }} is no argument of this text");
        }
        foreach (var tag in new[] { GameTextFormat.LineTag, GameTextFormat.PageTag })
        {
            if (Count(english, tag) != Count(message.Value, tag))
            {
                yield return new Finding(false, where, $"{key}: {Count(message.Value, tag)} {tag} where the English has {Count(english, tag)}");
            }
        }
        if (Count(message.Value, "~") != Count(english, "~"))
        {
            yield return new Finding(false, where, $"{key}: {Count(message.Value, "~")} ~ where the English has {Count(english, "~")} (a keyword's marks, a request's line parts)");
        }
        if (box is { Windowed: false } && width?.Invoke(box.Font, Plain(message.Value)) is { } wide && wide > box.Room)
        {
            yield return new Finding(false, where, $"{key}: {wide} px wide in a box of {box.Room} px (the English is {box.English} px): it is narrowed to fit");
        }
    }

    // what an argument is, for the line
    private static string Described(string key, string english, string name) =>
        GameTextFormat.Arguments(key, english).FirstOrDefault(a => a.Name == name)?.Describe() ?? name;

    // a value with its placeables as sample words, for measuring
    private static string Plain(string value) => System.Text.RegularExpressions.Regex.Replace(value, @"\{[^}]*\}", "0000");

    private static int Count(string text, string part)
    {
        var n = 0;
        for (var at = text.IndexOf(part, StringComparison.Ordinal); at >= 0; at = text.IndexOf(part, at + part.Length, StringComparison.Ordinal))
        {
            n++;
        }
        return n;
    }
}
