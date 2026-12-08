using System.Globalization;
using WW.Core.Characters;
using WW.Core.Screens;
using WW.Core.Text;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>The spell page's values, the sheet's and creation's: the circle, the cover's balls, the open school's header, its mana and its levels' headers.</summary>
// new: what DrawGreySpell_, DrawSpellMPage_, DrawSpellbookHead_, SpellRequest_ and ChooseSpellReq_ read, handed to a host
internal static class SpellPageValues
{
    // D6STRING: pccrstr[107] "Lvl %d Spells", pccrstr[108] "Mana"
    private const int LevelSpells = 2807, ManaWord = 2808;

    /// <summary>The sheet's spell page: <see cref="Add"/> with the schools the member has points in, and <see cref="AddOpen"/> over the levels of its known spells.</summary>
    // orig: PCSpellBook_, SpellRequest_ (pcspell.c)
    public static void AddSheet(PartyMember m, SpellBook book, StringTable s, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures)
    {
        Add(m, book.School, school => m.MaxMana[school] > 0, pictures);
        AddOpen(m, book.School, book.Known().Select(k => k.Level), s, texts);
    }

    /// <summary>The open school's mana ("Mana" over "now/most") and the header over each of <paramref name="levels"/> ("Lvl n Spells"); nothing on the cover.</summary>
    // orig: SpellRequest_ (pcspell.c), ChooseSpellReq_ (pccreate.c); as the original behaves: "Mana" and "%d/%d" (the school's word at +0x1D8 and
    // its most at +0x1E4) centred on 386 at rows 188 and 199; "Lvl %d Spells" centred on its column, 11 rows over its level's first spell
    public static void AddOpen(PartyMember m, int open, IEnumerable<int> levels, StringTable s, Dictionary<string, string> texts)
    {
        if (open < 0)
        {
            return;
        }
        texts["spell.mana.word"] = s.Text(ManaWord);
        texts["spell.mana"] = CFormat.Sprintf("%d/%d", (int)m.Mana[open], (int)m.MaxMana[open]);
        foreach (var level in levels.Distinct())
        {
            texts[$"spell.level.{level.ToString(CultureInfo.InvariantCulture)}"] = CFormat.Sprintf(s.Text(LevelSpells), level + 1);
        }
    }

    /// <summary>
    /// The spell page's pictures for <paramref name="m"/> with <paramref name="open"/>'s page open (-1 the cover): the circle's schools not
    /// <paramref name="offered"/> greyed, the cover's balls, the open school's header picture.
    /// </summary>
    // orig: DrawGreySpell_ (pcspell.c), DrawSpellMPage_ (pcspell.c), DrawSpellbookHead_ (pccreate.c)
    // as the original behaves: the grey (PCST5DMG over its mask PCST5DMGX) where manaColor[s] for each school not offered (the sheet: whose most points are 0;
    // creation: the role's schools, DrawGreySpellMaxA_); MANACIRCLE at (356, 151), gSpellMPageBall[s]'s last 3 + 30 * points / most rows at
    // MPageBallPOS[s]; an open school's SPHEADnn at (356, 152)
    public static void Add(PartyMember m, int open, Func<int, bool> offered, Dictionary<string, IReadOnlyList<PanelPicture>> pictures) => AddPage(m, open, offered, pictures);

    // the open school on the circle: its name lit, and its mana ball at the circle's middle filled from the bottom by the mana it holds (33 rows full,
    // at least one while any is left, two rows more drawn)
    // orig: HiliteSpellName_ (spellHiNamePos, gSpellHiName: SPIRITT.BMP ...), DrawManaBall_ (gSpellManaBall: SPIRITMANA.BMP ... at 195, 236)
    // (pcspell.c); SpellRequest_ and ChooseSpellReq_ call them for the open school
    private static void OpenSchool(PartyMember m, int open, Dictionary<string, IReadOnlyList<PanelPicture>> pictures)
    {
        const int Rows = 33, Base = 2;
        pictures[$"spell.lit.{open.ToString(CultureInfo.InvariantCulture)}"] = [new($"lit{open.ToString(CultureInfo.InvariantCulture)}", 0)];
        if (m.MaxMana[open] <= 0)
        {
            return;
        }
        var level = m.Mana[open] * Rows / m.MaxMana[open];
        level = level > Rows ? Rows : level > 0 ? level : m.Mana[open] > 0 ? 1 : 0;
        if (level > 0)
        {
            pictures["spell.mana"] = [new($"mana{open.ToString(CultureInfo.InvariantCulture)}", level + Base)];
        }
    }

    private static void AddPage(PartyMember m, int open, Func<int, bool> offered, Dictionary<string, IReadOnlyList<PanelPicture>> pictures)
    {
        const int Schools = 6, BallRows = 30, BallBase = 3;
        var greyed = 0;
        for (var school = 0; school < Schools; school++)
        {
            greyed |= offered(school) ? 0 : 1 << school;
        }
        pictures["spell.grey"] = [new("grey", greyed)];
        if (open >= 0)
        {
            pictures["spell.head"] = [new("head", open)];
            OpenSchool(m, open, pictures);
            return;                                    // a school's list: the layout's names
        }
        pictures["spell.cover"] = [new("cover", 0)];
        for (var school = 0; school < Schools; school++)
        {
            if (m.MaxMana[school] <= 0)
            {
                continue;
            }
            var level = m.Mana[school] * BallRows / m.MaxMana[school];
            level = level > BallRows ? BallRows : level > 0 ? level : m.Mana[school] > 0 ? 1 : 0;
            if (level > 0)
            {
                pictures[$"spell.ball.{school}"] = [new($"ball{school}", level + BallBase)];
            }
        }
    }
}
