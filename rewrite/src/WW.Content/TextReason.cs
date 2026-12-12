namespace WW.Content;

/// <summary>
/// A sentence for the player, named rather than written: its key in the table of the program's own words (WW.Runner's <c>MenuTexts</c>, which holds the
/// English and a language pack's words) and its arguments, each a value as written (a string) or a part of the sentence that is put in words too (a
/// <see cref="TextReason"/>). The content layer says why; the host says it in the player's language.
/// </summary>
// new: not in the original; the pure layers name a reason and hold no text table
public sealed record TextReason(string Key, params IReadOnlyList<object> Args)
{
    /// <summary>The reason for a log line or an exception: its key and its arguments ("notice.rulesUnread(notice.record.noMarker)").</summary>
    public override string ToString() => Args.Count == 0 ? Key : $"{Key}({string.Join(", ", Args)})";
}
