using System.Globalization;

namespace WW.Core.Items;

/// <summary>
/// Our lines of a pouch that holds items (switch 2.2.4, Fixed), in English, in one place: the game's string tables have none, since the original's pouch
/// holds nothing. Each is a text of ours with a key (<see cref="Texts"/>: the <c>ww:</c> keys a language pack translates
/// own texts"), its arguments <c>{0}</c>, <c>{1}</c> ...; the game says it in English (<see cref="Say"/>) and the drawing recognises it by its English, as
/// it recognises the game's own lines.
/// </summary>
// new: not in the original
public static class PouchLines
{
    /// <summary>An NPC does not buy a pouch that holds something: the member's name, the pouch's name.</summary>
    public const string NotEmpty = "{0} doesn't take {1}: empty it first";

    /// <summary>The info bar's line of a pouch that holds something: the pouch's line (its name), how many items it holds.</summary>
    public const string Holds = "{0} - holds {1}";

    /// <summary>The lines by key (the table of our words, <c>WW.Runner.Menus.MenuTexts</c>; a pack's <c>ww:pouch.notEmpty</c> ...).</summary>
    public static IEnumerable<(string Key, string English)> Texts() => [("pouch.notEmpty", NotEmpty), ("pouch.holds", Holds)];

    /// <summary>A line in English with <c>{0}</c>, <c>{1}</c> ... replaced by the arguments.</summary>
    public static string Say(string line, params object[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            line = line.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", Convert.ToString(args[i], CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }
        return line;
    }
}
