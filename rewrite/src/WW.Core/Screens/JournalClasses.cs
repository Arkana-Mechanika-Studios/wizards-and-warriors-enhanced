using WW.Core.Characters;
using WW.Core.RuleSets;

namespace WW.Core.Screens;

/// <summary>
/// The classes the journal's experience page lists under the member's current one: the other roles with a level, highest first (an equal level keeps the
/// roles' order). The original lists two (three classes in all). Fixed (8.9) lists every one: the first page the three highest (the fourth line stands above
/// the experience), each further page twelve more on the rows from under the name, turned by the page arrows as an entry's pages.
/// </summary>
// orig: JournalExpPage_ (journal.c); its loop over pc +0x279C, which stops at two (cmp ecx, 2)
public static class JournalClasses
{
    /// <summary>The other roles the original lists.</summary>
    public const int OriginalOthers = 2;

    /// <summary>The other roles on Fixed's first page (the page's room: rows 200 to 224 above the experience at 236).</summary>
    public const int FirstPageOthers = 3;

    /// <summary>The roles on each further page of Fixed: rows 188 to 320, under the name and above the page number.</summary>
    public const int LaterPageRows = 12;

    /// <summary>Every other role with a level, highest first; the original's two at most where the rules don't list every class.</summary>
    public static IReadOnlyList<int> Others(PartyMember saved, GameRules rules)
    {
        var others = Enumerable.Range(0, saved.RoleLevels.Length).Where(r => saved.RoleLevels[r] > 0).OrderByDescending(r => saved.RoleLevels[r]);
        return [.. rules.IsOn(RuleSwitches.JournalAllClasses) ? others : others.Take(OriginalOthers)];
    }

    /// <summary>How many pages the experience page has: one, or in Fixed one more for each twelve roles past the first page's three.</summary>
    public static int Pages(PartyMember saved, GameRules rules)
    {
        var past = Others(saved, rules).Count - FirstPageOthers;
        return past <= 0 ? 1 : 1 + (past + LaterPageRows - 1) / LaterPageRows;
    }

    /// <summary>The other roles on page <paramref name="page"/>: the first page's three (two in the original), or a further page's twelve.</summary>
    public static IReadOnlyList<int> OnPage(PartyMember saved, GameRules rules, int page)
    {
        var others = Others(saved, rules);
        return page <= 0 ? [.. others.Take(FirstPageOthers)] : [.. others.Skip(FirstPageOthers + LaterPageRows * (page - 1)).Take(LaterPageRows)];
    }
}
