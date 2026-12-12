using System.Globalization;
using WW.Core.Characters;
using WW.Core.Screens;
using WW.Core.Text;

namespace WW.Runner.Screens;

/// <summary>
/// The journal book's values. Its first page is the member's experience: the name, the role and level, up to two other roles by their levels, the
/// experience, the next level's, what is still needed (or "Attained"), and the rank in each guild joined. The index's rows and the dark bar of the lit one;
/// an entry's page: its title, its lines on their rows (a heading's in font 10; a language pack's words where the book is laid out in them), its page
/// number; "(more)" under a longer list.
/// </summary>
// orig: JournalExpPage_, MakeRoleLvlString_, Journal_SetIndexPage_, Journal_Draw_ (journal.c); as the original behaves
// orig: Journal_WrapNPCText_ (journal.c); the bar FillArea16_ of 129 x 15 in 0x31A5 (5-6-5)
public static class JournalValues
{
    /// <summary>The prefix of a page's line's value (font 8) and of a heading's (font 10); the row's number follows (<see cref="RowStep"/>).</summary>
    public const string TextLine = "journal.text.", HeadLine = "journal.head.";

    /// <summary>The pixels between two of the page's numbered rows (a line's row is its top less the page's first, over this).</summary>
    public const int RowStep = 6;

    private const int PageNumber = 7600, More = 7611, BarWidth = 129, BarHeight = 15, TextTop = JournalBook.TextTop;
    private const ushort BarColour = 0x31A5;

    /// <summary>The values of the journal book <paramref name="book"/>: its index, its lit row's bar, the experience page or the entry's page.</summary>
    internal static void Add(JournalBook book, PartyMember m, PartyMember saved, StringTable s, Dictionary<string, string> texts, Dictionary<string, Assets.TextureImage> images,
        Core.RuleSets.GameRules rules)
    {
        if (book.ShowsExperience)
        {
            AddExperience(book.Page, m, saved, s, texts, rules);
        }
        for (var r = 0; r < book.IndexRows.Count; r++)
        {
            texts[$"journal.index.{N(r)}"] = book.IndexRows[r].Name;
        }
        if (book.LitRow >= 0)
        {
            images[$"journal.bar.{N(book.LitRow)}"] = Bar();
        }
        if (book.More)
        {
            texts["journal.more"] = s.Text(More);
        }
        if (book.Entry == -1)
        {
            return;
        }
        texts["journal.title"] = book.TitleOf();
        foreach (var line in book.Lines)
        {
            texts[(line.Heading ? HeadLine : TextLine) + N((line.Y - TextTop) / RowStep)] = line.Text;
        }
        texts["journal.page"] = CFormat.Sprintf(s.Text(PageNumber), book.Page + 1);
    }

    // the lit row's dark bar
    private static Assets.TextureImage Bar()
    {
        var rgba = new byte[BarWidth * BarHeight * 4];
        for (var i = 0; i < rgba.Length; i += 4)
        {
            Assets.Rgb565.Write(BarColour, 255, rgba, i);
        }
        return new Assets.TextureImage(BarWidth, BarHeight, rgba);
    }

    // D6STRING: journalstr 7600 + n, jindexDEFSTR 7500 + n, splvlstr 1900, rolestr 1400, guildstr 1000
    private const int Journal = 7600, Index = 7500, Ordinals = 1900, Roles = 1400, Guilds = 1000;
    private const int OrdinalLevel = 1, HighLevel = 2, FirstLevel = 3, Experience = 4, NextLevel = 5, Attained = 6, StillNeeded = 7, Needed = 8, GuildLevel = 10;
    private const int IndexEntries = 3, OrdinalsUpTo = 10;

    // the experience page of <paramref name="m"/> (its name and roles from <paramref name="saved"/>, the walk's record keeping neither); in Fixed (8.9) a
    // member of more than four classes has further pages of its other classes under the name, with the page's number
    private static void AddExperience(int page, PartyMember m, PartyMember saved, StringTable s, Dictionary<string, string> texts, Core.RuleSets.GameRules rules)
    {
        var pages = JournalClasses.Pages(saved, rules);
        if (pages > 1)
        {
            texts["journal.page"] = CFormat.Sprintf(s.Text(PageNumber), page + 1);
        }
        if (page <= 0 || page >= pages)
        {
            Add(m, saved, s, texts, JournalClasses.OnPage(saved, rules, 0));
            return;
        }
        texts["journal.name"] = saved.NameText;
        var line = 0;
        foreach (var role in JournalClasses.OnPage(saved, rules, page))
        {
            texts[$"journal.role.{N(line++)}"] = RoleLevel(saved.RoleLevels[role], role, s);
        }
    }

    private static void Add(PartyMember m, PartyMember saved, StringTable s, Dictionary<string, string> texts, IEnumerable<int> others)
    {
        texts["journal.name"] = saved.NameText;
        texts["journal.role.0"] = RoleLevel(saved.Level, saved.ClassCode, s);
        var line = 1;
        foreach (var role in others)
        {
            texts[$"journal.role.{N(line++)}"] = RoleLevel(saved.RoleLevels[role], role, s);
        }
        texts["journal.exp.label"] = s.Text(Journal + Experience);
        texts["journal.exp"] = N(m.Experience);
        texts["journal.next.label"] = s.Text(Journal + NextLevel);
        texts["journal.next"] = N(m.NextLevelExperience);
        var needed = m.NextLevelExperience - m.Experience;
        texts["journal.needed.label"] = s.Text(Journal + (needed > 0 ? Needed : StillNeeded));
        texts[needed > 0 ? "journal.needed" : "journal.attained"] = needed > 0 ? N(needed) : s.Text(Journal + Attained);
        line = 0;
        for (var guild = 0; guild < PartyMember.ShopGuilds; guild++)
        {
            if (saved.GuildRanks[guild] > 0)
            {
                texts[$"journal.guild.{N(line)}.label"] = s.Text(Guilds + guild);
                texts[$"journal.guild.{N(line++)}"] = CFormat.Sprintf(s.Text(Journal + GuildLevel), (int)saved.GuildRanks[guild]);
            }
        }
    }

    // "1st Level Warrior": the ordinal's word up to the 9th, "%dth" beyond, the first level's line below
    private static string RoleLevel(int level, int role, StringTable s) => level switch
    {
        <= 0 => CFormat.Sprintf(s.Text(Journal + FirstLevel), s.Text(Roles + role)),
        < OrdinalsUpTo => CFormat.Sprintf(s.Text(Journal + OrdinalLevel), s.Text(Ordinals + level), s.Text(Roles + role)),
        _ => CFormat.Sprintf(s.Text(Journal + HighLevel), level, s.Text(Roles + role)),
    };

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
