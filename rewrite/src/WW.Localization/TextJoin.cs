namespace WW.Localization;

/// <summary>What a part of a joined line is (<see cref="JoinPart"/>).</summary>
// new: not in the original; the joined lines of the language packs
public enum JoinPartKind
{
    /// <summary>The whole English of one of the keys the part takes (a race, a parry word): drawn in that key's words.</summary>
    OneOf,

    /// <summary>The English of one of the keys the part takes, its arguments filled in (a height and weight line, a save's date): drawn as that key's pattern is.</summary>
    Formatted,

    /// <summary>Any text (a name, an item's name): drawn as the overlay draws it alone, a player's own word as it is.</summary>
    Text,

    /// <summary>What stands before the '$' in the English of one of the keys the part takes (a natural weapon's "bites at "): the key's words before their '$'.</summary>
    Head,

    /// <summary>A whole number, drawn as it is.</summary>
    Number,

    /// <summary>What the player typed (a save's description), maybe nothing: drawn as it is, whatever key's English it matches.</summary>
    Typed,

    /// <summary>One or more lines of another join (<see cref="JoinPart.Inner"/>) with <see cref="JoinPart.Separator"/> between them, each drawn as that join is.</summary>
    Repeated,

    /// <summary>
    /// One or more texts of the keys the part takes (each a key's whole English, or its pattern with the arguments filled in), <see cref="JoinPart.Separator"/>
    /// between them, each drawn in its key's words (an item's special attacks, its bonuses).
    /// </summary>
    Several,
}

/// <summary>A part of a joined line: what it is, the keys it takes, and the template's words for it.</summary>
/// <param name="Kind">What the part is.</param>
/// <param name="Takes">The keys whose English the part may be (<see cref="JoinPartKind.OneOf"/>, <see cref="JoinPartKind.Formatted"/>, <see cref="JoinPartKind.Head"/>); null for the others.</param>
/// <param name="Description">The template's words for it ("the race (str:1300 ...)").</param>
// new: not in the original; a part of a joined line (TextJoin)
public sealed record JoinPart(JoinPartKind Kind, Func<string, bool>? Takes, string Description)
{
    /// <summary>The join whose lines a <see cref="JoinPartKind.Repeated"/> part holds (its key).</summary>
    public string Inner { get; init; } = "";

    /// <summary>What stands between a <see cref="JoinPartKind.Repeated"/> or <see cref="JoinPartKind.Several"/> part's pieces.</summary>
    public string Separator { get; init; } = "";

    /// <summary>A <see cref="JoinPartKind.OneOf"/> part that may also be empty (a key the game leaves empty: a race's second line of adjustments).</summary>
    public bool Optional { get; init; }

    /// <summary>A part that is the English of one of <paramref name="keys"/>.</summary>
    public static JoinPart OneOf(string description, IEnumerable<string> keys)
    {
        var set = keys.ToHashSet(StringComparer.Ordinal);
        return new JoinPart(JoinPartKind.OneOf, set.Contains, description);
    }

    /// <summary>A part that is the English of one of <paramref name="keys"/> with its arguments filled in.</summary>
    public static JoinPart Formatted(string description, params string[] keys) => new(JoinPartKind.Formatted, keys.Contains, description);

    /// <summary>A part that is what the player typed, maybe nothing.</summary>
    public static JoinPart Typed(string description) => new(JoinPartKind.Typed, null, description);

    /// <summary>A part that is any text.</summary>
    public static JoinPart Text(string description) => new(JoinPartKind.Text, null, description);

    /// <summary>A part that is what stands before the '$' of the English of a key <paramref name="takes"/> accepts.</summary>
    public static JoinPart Head(string description, Func<string, bool> takes) => new(JoinPartKind.Head, takes, description);

    /// <summary>A part that is a whole number.</summary>
    public static JoinPart Number(string description) => new(JoinPartKind.Number, null, description);

    /// <summary>A part that is one or more texts of the keys <paramref name="keys"/>, <paramref name="separator"/> between them.</summary>
    public static JoinPart Several(string description, IEnumerable<string> keys, string separator)
    {
        var set = keys.ToHashSet(StringComparer.Ordinal);
        return new JoinPart(JoinPartKind.Several, set.Contains, description) { Separator = separator };
    }

    /// <summary>A part that is one or more lines of the join <paramref name="inner"/>, <paramref name="separator"/> between them.</summary>
    public static JoinPart Repeated(string description, string inner, string separator) =>
        new(JoinPartKind.Repeated, null, description) { Inner = inner, Separator = separator };
}

/// <summary>
/// A line the game joins from parts: a race, a sex and an alignment; a height and an age; a fight's
/// attacker, verb and target. It is a key of ours (<c>ww:join.NAME</c>) whose English is the join as the game makes it, <c>{0}</c>, <c>{1}</c> ... standing
/// for its parts in order; the overlay recognises the drawn line by the join's parts (<see cref="Parts"/>), puts each part in the pack's words, and draws
/// the pack's sentence for the key with them, in the pack's own word order (the English order with the parts' words where the pack has no sentence).
/// </summary>
/// <param name="Key">The key (<c>ww:join.raceSexAlignment</c>).</param>
/// <param name="English">The join as the game makes it (<c>{0} {1} - {2}</c>).</param>
/// <param name="Parts">Its parts, in the order of their numbers.</param>
// new: not in the original, which draws the joined English; Darklands Restoration has no such lines (its screens ask by key)
public sealed record TextJoin(string Key, string English, IReadOnlyList<JoinPart> Parts)
{
    /// <summary>The join's English with <paramref name="parts"/> in place of <c>{0}</c>, <c>{1}</c> ...</summary>
    public string Filled(IReadOnlyList<string> parts) =>
        System.Text.RegularExpressions.Regex.Replace(English, @"\{([0-9])\}", m => parts[m.Groups[1].Value[0] - '0']);

    /// <summary>The template's words for the join's arguments ("$arg0: the race (str:1300 ...); $arg1: ...").</summary>
    public string Described() => string.Join("; ", Parts.Select((p, i) => $"$arg{i.ToString(System.Globalization.CultureInfo.InvariantCulture)}: {p.Description}"));
}
