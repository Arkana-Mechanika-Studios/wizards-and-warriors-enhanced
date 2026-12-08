using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>
/// The skill page's lists past their page (ours, original-register 8.8): a member with 25 skills and 15 traits reaches every one by the arrows and the wheel
/// on the skill book, and raises its 25th skill in the level-up's pick; a member with 20 skills and 10 traits or fewer gets the original's places exactly
/// (SkillRequest_, TraitRequest_, ChooseSkillReq_) and no arrow. Members built here; no game files.
/// </summary>
// new: tests ScrolledList, SkillPageScroll, SkillBook, SkillChoice, ClassicSheetLayout.Skills, ClassicCreationLayout.Skills
public sealed class ScrolledSkillsTests
{
    private const ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;
    private const int TurnMs = 45, Roles = 15;

    private sealed class Party(PartyMember record) : ISheetParty
    {
        public int Count => 1;

        public int Member(int place) => place;

        public bool InPlay(int member) => true;

        public bool CanShow(int member) => true;

        public PartyMember Record(int member) => record;

        public Creature Creature(int member) => new();
    }

    private sealed class Seams : ISheetSeams
    {
        public void LevelUp(int member)
        {
        }

        public void Refuse()
        {
        }
    }

    // a member with skills 1 to n (100 points each, level 1) and traits 0 to t - 1
    private static PartyMember Member(int skills, int traits)
    {
        var m = new PartyMember();
        for (var s = 1; s <= skills; s++)
        {
            m.SkillPoints[s] = 100;
        }
        for (var t = 0; t < traits; t++)
        {
            m.TraitWords[t >> 5] |= 1u << (t & 31);
        }
        return m;
    }

    private static SkillBook Book(PartyMember m)
    {
        var party = new Party(m);
        return new SkillBook(0, party, new SheetPanel(party, new Seams()), new ClassicSheetLayout(null, WW.Core.Text.FontMetrics.None));
    }

    private static IEnumerable<ScreenElement> Shown(ScreenLayout layout, int group) =>
        layout.Elements.Where(e => e.Command == (int)SheetCommand.BookElement && e.Group == group);

    private static ScreenElement Arrow(ScreenLayout layout, int command, int argument) => layout.Elements.Single(e => e.Command == command && e.Argument == argument);

    private static ScreenPointer On(ScreenElement e, ScreenButtons buttons = Click) => new(e.Area.Left + 2, e.Area.Top + 2, buttons);

    [Fact]
    public void TwentyFiveSkillsAndFifteenTraitsAreEachReachedByTheArrowsAndTheWheel()
    {
        var book = Book(Member(25, 15));
        book.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs);
        Assert.Equal(Enumerable.Range(1, 18), Shown(book.Layout, 0).Select(e => e.Argument));
        Assert.Equal(Enumerable.Range(0, 9), Shown(book.Layout, 1).Select(e => e.Argument));
        Assert.Equal(4, book.Layout.Elements.Count(e => e.Command == (int)SheetCommand.ListScroll));
        var seenSkills = Shown(book.Layout, 0).Select(e => e.Argument).ToHashSet();
        var seenTraits = Shown(book.Layout, 1).Select(e => e.Argument).ToHashSet();

        // the skills' down arrow: a column on (10 to 25), then the end holds; the arrow shows pressed
        for (var i = 0; i < 3; i++)
        {
            book.Turn(On(Arrow(book.Layout, (int)SheetCommand.ListScroll, 1)), TurnMs);
            seenSkills.UnionWith(Shown(book.Layout, 0).Select(e => e.Argument));
        }
        Assert.Equal(Enumerable.Range(10, 16), Shown(book.Layout, 0).Select(e => e.Argument));
        Assert.True(Arrow(book.Layout, (int)SheetCommand.ListScroll, 1).Pressed);
        // the wheel up on a skill: back to the first column
        book.Turn(On(Shown(book.Layout, 0).First(), ScreenButtons.WheelUp), TurnMs);
        Assert.Equal(Enumerable.Range(1, 18), Shown(book.Layout, 0).Select(e => e.Argument));

        // the traits: the wheel down on a trait moves them a row; the down arrow to the end (6 to 14)
        book.Turn(On(Shown(book.Layout, 1).First(), ScreenButtons.WheelDown), TurnMs);
        Assert.Equal(Enumerable.Range(1, 9), Shown(book.Layout, 1).Select(e => e.Argument));
        Assert.Equal(Enumerable.Range(1, 18), Shown(book.Layout, 0).Select(e => e.Argument));
        for (var i = 0; i < 10; i++)
        {
            book.Turn(On(Arrow(book.Layout, (int)SheetCommand.ListScroll, 3)), TurnMs);
            seenTraits.UnionWith(Shown(book.Layout, 1).Select(e => e.Argument));
        }
        Assert.Equal(Enumerable.Range(6, 9), Shown(book.Layout, 1).Select(e => e.Argument));
        Assert.Equal(Enumerable.Range(1, 25), seenSkills.Order());
        Assert.Equal(Enumerable.Range(0, 15), seenTraits.Order());

        // a pointed skill past the 20th shows its description
        book.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs);
        for (var i = 0; i < 2; i++)
        {
            book.Turn(On(Arrow(book.Layout, (int)SheetCommand.ListScroll, 1)), TurnMs);
        }
        var last = Shown(book.Layout, 0).Single(e => e.Argument == 25);
        book.Turn(On(last, ScreenButtons.None), TurnMs);
        Assert.Equal((0, 25), book.Pointed);

        // every field on the page: nothing past the lists' boxes
        Assert.All(book.Layout.Elements.Where(e => e.Command is (int)SheetCommand.BookElement or (int)SheetCommand.ListScroll),
            e => Assert.True(e.Area.Left >= 109 && e.Area.Right <= 531 && e.Area.Top >= 169 && e.Area.Bottom <= 360, $"{e.Text} at {e.Area}"));
    }

    [Theory]
    [InlineData(20, 10)]
    [InlineData(3, 2)]
    [InlineData(0, 0)]
    public void TwentySkillsAndTenTraitsOrFewerKeepTheOriginalsPlaces(int skills, int traits)
    {
        var book = Book(Member(skills, traits));
        book.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs);
        var page = book.Layout.Elements.Where(e => e.Command is (int)SheetCommand.BookElement or (int)SheetCommand.ListScroll).ToList();
        // the original's: skills ten a column from (115, 182), 139 apart, rows 17 apart, 123 by 14; the traits at column 400
        var expected = Enumerable.Range(0, skills).Select(i => (i + 1, 0, new ScreenArea(115 + 139 * (i / 10), 182 + 17 * (i % 10), 238 + 139 * (i / 10), 196 + 17 * (i % 10))))
            .Concat(Enumerable.Range(0, traits).Select(i => (i, 1, new ScreenArea(400, 182 + 17 * i, 523, 196 + 17 * i))));
        Assert.Equal(expected, page.Select(e => (e.Argument, e.Group, e.Area)));
        // the wheel changes nothing
        book.Turn(new ScreenPointer(200, 200, ScreenButtons.WheelDown), TurnMs);
        Assert.Equal(page, book.Layout.Elements.Where(e => e.Command is (int)SheetCommand.BookElement or (int)SheetCommand.ListScroll));
    }

    // creation's tables: the role 0 trains the skills given
    private static CreationTables Tables(params int[] trains)
    {
        var skills = new byte[PartyMember.SkillCount * Roles];
        foreach (var s in trains)
        {
            skills[s * Roles] = 1;
        }
        return new CreationTables([], [], [], [], [], [], [], skills, 1);
    }

    private static SkillChoice Choice(PartyMember m, CreationTables tables) => new(m, false, tables, new ClassicCreationLayout(_ => -1, _ => 0));

    [Fact]
    public void TheLevelUpsPickScrollsToTheTwentyFifthSkillAndRaisesIt()
    {
        var m = Member(25, 0);
        var choice = Choice(m, Tables(26, 30));
        choice.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs);
        // every skill with points and the role's two others: 27, the first 18 shown with the arrows
        Assert.Equal([.. Enumerable.Range(1, 26), 30], choice.Listed());
        Assert.Equal(Enumerable.Range(1, 18), choice.Layout.Elements.Where(e => e.Command == (int)CreationCommand.Skill).Select(e => e.Argument));
        // the wheel down a column (to the end: 10 to 30); the down arrow then holds
        choice.Turn(new ScreenPointer(0, 0, ScreenButtons.WheelDown), TurnMs);
        choice.Turn(On(Arrow(choice.Layout, (int)CreationCommand.Scroll, 1)), TurnMs);
        Assert.False(choice.Closed);
        Assert.Equal([.. Enumerable.Range(10, 17), 30], choice.Layout.Elements.Where(e => e.Command == (int)CreationCommand.Skill).Select(e => e.Argument));
        choice.Turn(On(choice.Layout.Elements.Single(e => e.Command == (int)CreationCommand.Skill && e.Argument == 25)), TurnMs);
        Assert.Equal((200, true, 1), ((int)m.SkillPoints[25], choice.Closed, choice.Result));
    }

    [Theory]
    [InlineData(20, new[] { 21, 25, 32 })]
    [InlineData(5, new[] { 2, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29 })]
    [InlineData(0, new[] { 4, 31 })]
    public void TwentySkillsOrFewerListAndPlaceAsTheOriginals(int skills, int[] trains)
    {
        var m = Member(skills, 0);
        var tables = Tables(trains);
        var choice = Choice(m, tables);
        choice.Turn(new ScreenPointer(0, 0, ScreenButtons.WheelDown), TurnMs);
        // the original's list: the skills with points by number while under 20, then the role's from the last while under 20; by number
        var listed = new bool[PartyMember.SkillCount];
        var count = 0;
        for (var s = 1; s < PartyMember.SkillCount; s++)
        {
            if (count < 20 && m.SkillPoints[s] > 0)
            {
                (listed[s], count) = (true, count + 1);
            }
        }
        for (var s = PartyMember.SkillCount - 1; s >= 1; s--)
        {
            if (count < 20 && !listed[s] && tables.CanTrain(s, 0))
            {
                (listed[s], count) = (true, count + 1);
            }
        }
        var original = Enumerable.Range(1, PartyMember.SkillCount - 1).Where(s => listed[s]).ToList();
        Assert.Equal(original, choice.Listed());
        var expected = original.Select((s, i) => (s, new ScreenArea(115 + 139 * (i / 10), 182 + 17 * (i % 10), 238 + 139 * (i / 10), 196 + 17 * (i % 10))));
        Assert.Equal(expected, choice.Layout.Elements.Where(e => e.Command == (int)CreationCommand.Skill).Select(e => (e.Argument, e.Area)));
        Assert.DoesNotContain(choice.Layout.Elements, e => e.Command == (int)CreationCommand.Scroll);
    }

    /// <summary>
    /// With the original's limits (a replay of the original's recordings) nothing scrolls: 24 skills show the first 20 in the original's places and 24 traits
    /// the first 10, with no arrow and no move.
    /// </summary>
    [Fact]
    public void TheOriginalsLimitsShowTheFirstTwentySkillsAndTenTraitsWithoutScrolling()
    {
        var (skills, traits) = (new ScrolledList(2) { OriginalLimits = true }, new ScrolledList(1) { OriginalLimits = true });
        Assert.False(skills.Scrolls(24) || traits.Scrolls(24));
        Assert.Equal(Enumerable.Range(0, 20).Select(i => (i, i / 10, i % 10)), skills.Shown(24));
        Assert.Equal(Enumerable.Range(0, 10).Select(i => (i, 0, i)), traits.Shown(24));
        skills.Move(1, 24);
        Assert.Equal(0, skills.Top);
    }
}
