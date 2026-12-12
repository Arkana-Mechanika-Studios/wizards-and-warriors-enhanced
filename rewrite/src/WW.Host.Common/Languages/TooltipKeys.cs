using WW.Host.Common.Ui;
using WW.Localization;

namespace WW.Host.Common.Languages;

/// <summary>
/// Our tooltips' names as a language pack's keys: the shipped names (<c>classic-names.json</c>)
/// each under <c>ww:tooltip/SCREEN/KEY</c> (<c>ww:tooltip/World/Mode:4</c>, Fluent id <c>ww-tooltip-world-mode-4</c>; the screen "*" is <c>all</c>), their
/// English the shipped name. A pack's names apply over the skin's (and over a <c>translation.json</c>'s tooltips).
/// </summary>
// new: not in the original; the tooltips are ours
internal static class TooltipKeys
{
    /// <summary>The key of a tooltip's name on a screen ("*": every screen).</summary>
    public static string Of(string screen, string key) => $"ww:tooltip/{(screen == "*" ? "all" : screen)}/{key}";

    /// <summary>Every shipped tooltip's key and English name.</summary>
    public static IEnumerable<(string Key, string English)> English() =>
        Skin.Classic.NameTable.SelectMany(s => s.Value.Where(n => n.Value.Length > 0).Select(n => (Of(s.Key, n.Key), n.Value)));

    /// <summary>The names a pack translates, by screen and key (the skin's name table's shape).</summary>
    public static IReadOnlyDictionary<string, Dictionary<string, string>> Translated(ILocalizer pack) =>
        Skin.Classic.NameTable
            .Select(s => (s.Key, Names: s.Value.Where(n => pack.IsTranslated(Of(s.Key, n.Key))).ToDictionary(n => n.Key, n => pack.Get(Of(s.Key, n.Key)), StringComparer.OrdinalIgnoreCase)))
            .Where(s => s.Names.Count > 0)
            .ToDictionary(s => s.Key, s => s.Names, StringComparer.OrdinalIgnoreCase);
}
