namespace WW.Core.Screens;

/// <summary>
/// The original's places of party creation: the pictures of a choice (59 x 65) in one or two rows over the page, the eight abilities' lines, the skills in
/// two columns of ten, an open spellbook's names centred in two columns, the status book's six tabs, and the balls on the left panel (back at (67, 286),
/// continue at (67, 252), 29 x 29). The fields come out in the order the original registers them; the screen trace compares them every turn.
/// </summary>
// orig: ClanReq_, GenderReq_, FaceReq_, RoleReq_, SetABILButtFields_
// orig: SetCREATEGOButtons_ (pccreate.c)
// orig: ChooseSkillReq_, ChooseSpellReq_, SetPcstBookFields_ (pccreate.c), SetSHOPOPField_ (shopball.c)
// as the original behaves
//; the balls' size from the recorded fields (67,286,96,315 and 67,252,96,281)
// tests: NewGameTests, CreationReplayTests (the replay: screen trace hooks 16 to 19)
public sealed class ClassicCreationLayout(Func<ScreenPointer, int> schoolAt, Func<string, int> spellNameWidth) : ICreationLayout
{
    private const int PictureWidth = 59, PictureHeight = 65, PictureStep = 79, FirstRow = 160, SecondRow = 265, SingleRow = 212;
    private const int RaceLeft = 132, SexLeft = 251, RoleLeft = 172, LikenessArea = 440, LikenessGap = 20, PageLeft = 100;
    private const int BallX = 67, BackY = 286, ContinueY = 252, BackOp = 4, ContinueOp = 5;
    private const int AbilityLeft = 110, AbilityRight = 257;
    private const int SkillLeft = 115, SkillTop = 182, SkillStep = 17, SkillWidth = 123, SkillHeight = 14, SkillColumn = 139;
    private const int SpellLineTop = 189, SpellLineStep = 10, SpellHeight = 10, LeftColumn = 386, RightColumn = 480, LeftLevels = 3, TabLeft = 108, TabStep = 34, TabTop = 88;
    private static readonly ScreenSize Ball = new(29, 29), Tab = new(29, 29), Picture = new(PictureWidth, PictureHeight);

    // orig: ABILButtReq_ (pccreate.c); the abilities' rows AbilY, by ability (Str Int Spi Dex Agi Fort Will Pres)
    private static ReadOnlySpan<int> AbilityY => [286, 192, 210, 304, 322, 340, 228, 246];

    /// <summary>The classic layout over the spell mask's school test (the sheet's).</summary>
    public ClassicCreationLayout(ClassicSheetLayout sheet, Func<string, int> spellNameWidth) : this(sheet.SchoolAt, spellNameWidth)
    {
    }

    /// <inheritdoc/>
    public ScreenLayout Pictures(CreationStage stage, int count)
    {
        var e = new List<ScreenElement>();
        for (var k = 0; k < count; k++)
        {
            var (x, y) = stage switch
            {
                CreationStage.Race => (RaceLeft + PictureStep * (k % 5), k < 5 ? FirstRow : SecondRow),
                CreationStage.Sex => (SexLeft + PictureStep * k, SingleRow),
                CreationStage.Role => (RoleLeft + PictureStep * k, SingleRow),
                _ => Likeness(k, count),
            };
            e.Add(new((int)CreationCommand.Picture, k, ScreenArea.OfPicture(x, y, Picture), ScreenElementKind.Button, $"{stage} {k}"));
        }
        e.Add(BackBall());
        return new ScreenLayout(e);
    }

    // orig: FaceReq_ (pccreate.c); more than four likenesses in two rows (the first the larger), centred in the 440 pixels of the page
    private static (int X, int Y) Likeness(int k, int count)
    {
        static int Left(int n) => (LikenessArea - PictureWidth * n - LikenessGap * (n - 1)) / 2;
        if (count <= 4)
        {
            return (Left(count) + PageLeft + PictureStep * k, SingleRow);
        }
        var first = (count + 1) / 2;
        return k < first ? (Left(first) + PageLeft + PictureStep * k, FirstRow) : (Left(count - first) + PageLeft + PictureStep * (k - first), SecondRow);
    }

    /// <inheritdoc/>
    public ScreenLayout Abilities(bool done)
    {
        var e = new List<ScreenElement>();
        for (var i = 0; i < AbilityY.Length; i++)
        {
            e.Add(new((int)CreationCommand.Ability, i, new ScreenArea(AbilityLeft, AbilityY[i] - 2, AbilityRight, AbilityY[i] + 16), ScreenElementKind.Text, $"ability {i}"));
        }
        Balls(e, done);
        return new ScreenLayout(e);
    }

    /// <inheritdoc/>
    // the original stops at 20 (columns while x < 393); a longer list shows its scroll's part, nine rows a column, and its arrows (the skill book's)
    public ScreenLayout Skills(IReadOnlyList<int> skills, bool done, ScrolledList scroll)
    {
        var e = new List<ScreenElement>();
        foreach (var (i, column, row) in scroll.Shown(skills.Count))
        {
            var (x, y) = (SkillLeft + SkillColumn * column, SkillTop + SkillStep * row);
            e.Add(new((int)CreationCommand.Skill, skills[i], new ScreenArea(x, y, x + SkillWidth, y + SkillHeight), ScreenElementKind.Text, $"skill {skills[i]}"));
        }
        if (scroll.Scrolls(skills.Count))
        {
            ClassicSheetLayout.ScrollArrows(e, (int)CreationCommand.Scroll, 0, false, scroll);
        }
        Balls(e, done);
        return new ScreenLayout(e);
    }

    /// <inheritdoc/>
    public ScreenLayout Spells(IReadOnlyList<(int Row, int Level, string Name, bool Field)> spells, bool done)
    {
        var e = new List<ScreenElement>();
        var line = 0;
        for (var i = 0; i < spells.Count; i++)
        {
            var (row, level, name, field) = spells[i];
            line = i > 0 && spells[i - 1].Level == level ? line + 1 : 0;
            var centre = level < LeftLevels ? LeftColumn : RightColumn;
            var y = SpellLineTop + SpellLineStep * line + (level < LeftLevels ? 44 + 44 * level : -132 + 44 * level);
            var width = spellNameWidth(name);
            var x = centre - width / 2 - 1;
            // the chosen spell, once known, is shown without a field
            e.Add(new(field ? (int)CreationCommand.Spell : 0, row, new ScreenArea(x, y, x + width + 2, y + SpellHeight), ScreenElementKind.Text, name));
        }
        for (var tab = 0; tab < 6; tab++)
        {
            e.Add(new((int)CreationCommand.Book, tab, ScreenArea.OfPicture(TabLeft + TabStep * tab, TabTop, Tab), ScreenElementKind.Button));
        }
        Balls(e, done);
        return new ScreenLayout(e);
    }

    /// <inheritdoc/>
    public int SchoolAt(ScreenPointer pointer) => schoolAt(pointer);

    // orig: SetCREATEGOButtons_ (pccreate.c); the back ball always (op 4), the continue ball when the section is done (op 5)
    private static void Balls(List<ScreenElement> e, bool done)
    {
        e.Add(BackBall());
        if (done)
        {
            e.Add(new((int)CreationCommand.Continue, ContinueOp, ScreenArea.OfPicture(BallX, ContinueY, Ball), ScreenElementKind.Button, "continue"));
        }
    }

    private static ScreenElement BackBall() => new((int)CreationCommand.Back, BackOp, ScreenArea.OfPicture(BallX, BackY, Ball), ScreenElementKind.Button, "back");
}
