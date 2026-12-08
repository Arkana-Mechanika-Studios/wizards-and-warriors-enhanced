using WW.Core.Characters;
using WW.Core.Screens;
using WW.Core.Scripts;
using WW.Core.Composition;

namespace WW.Core.Tests;

/// <summary>
/// The requests, the talk's text request, the member's lexicon and the save/load screen without the game's files. The
/// expected values are read as YNReqSpoke_ behaves, MsgReqSpokeInputStrVerify_ (msgreq.c), InputKeyStr_, AdvancePCLexicon_, MarkLexiWord_ (d6spoke.c),
/// NpcMakeLexiconList_, NpcMsgAddKeys_, FindInputKey_ (npc.c) and sr_game.c; the original's recorded turns are compared by RequestsReplayTests.
/// </summary>
public sealed class RequestsTests
{
    private static readonly ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;
    private static ScreenPointer On(ScreenArea a, bool click = false) => new(a.Left + 1, a.Top + 1, click ? Click : ScreenButtons.None);
    private static ScreenArea Left => new ClassicRequestLayout().Build("", -1).Field(1)!.Area;
    private static ScreenArea Right => new ClassicRequestLayout().Build("", -1).Field(2)!.Area;
    private static byte[] Keys(string text) => System.Text.Encoding.Latin1.GetBytes(text);

    [Fact]
    public void TheClassicRequestHasItsTwoButtonsWhereTheOriginalRegistersThem()
    {
        var layout = new ClassicRequestLayout().Build("Quit The Game?", -1);
        Assert.Equal([new ScreenArea(193, 297, 227, 331), new ScreenArea(412, 297, 446, 331)], layout.Fields.Select(f => f.Area));
    }

    [Fact]
    public void AYesShowsPressedForHalfASecondThenAnswers()
    {
        var q = new ButtonRequest("Overwrite Existing Game?", new ClassicRequestLayout());
        q.Turn(On(Left, click: true), 45);
        Assert.Equal((1, 1, 500, false), (q.Answer, q.Pressed, q.PressLeft, q.Closed));
        for (var t = 0; t < 11; t++)
        {
            q.Turn(On(Right, click: true), 45);
        }
        Assert.False(q.Closed);
        Assert.Equal(5, q.PressLeft);
        q.Turn(default, 45);
        Assert.True(q.Closed);
        Assert.Equal(1, q.Answer);
    }

    [Fact]
    public void ANoAnswersZero()
    {
        var q = new ButtonRequest("Exit The Game~Without Saving?", new ClassicRequestLayout());
        q.Turn(On(Right), 45);
        Assert.Equal(-1, q.Pressed);
        q.Turn(On(Right, click: true), 45);
        Assert.Equal(0, q.Answer);
        Assert.Equal(0, q.Pressed);
    }

    [Fact]
    public void TheTextRequestTypesTakesBackAndConfirmsWithEnter()
    {
        var t = new TextRequest("Savegame Description", "", 28, new ClassicRequestLayout());
        t.Turn(default, 45, Keys("toux\br"));
        Assert.Equal("tour", t.Text);
        Assert.False(t.Closed);
        t.Turn(default, 45, Keys("\r"));
        Assert.Equal((1, true), (t.Answer, t.Closed));
    }

    [Fact]
    public void EscapeDropsTheTextAndAFormFeedEmptiesIt()
    {
        var t = new TextRequest("", "test", 28, new ClassicRequestLayout());
        t.Turn(default, 45, Keys("ab\fx"));
        Assert.Equal("x", t.Text);
        t.Turn(default, 45, Keys("\u001b"));
        Assert.Equal((-1, "", true), (t.Answer, t.Text, t.Closed));
    }

    /// <summary>The town's name request (MsgReqInputStrVerify_) edits the record's own bytes: capitals, digits and punctuation are kept as typed, the form feed writes a zero over the first byte, a name stops at 14 characters.</summary>
    [Fact]
    public void TheNameRequestKeepsWhatIsTypedAndStopsAtItsLength()
    {
        var name = new byte[16];
        var t = new TextRequest("", "", 14, new ClassicRequestLayout(), name);
        t.Turn(default, 45, Keys("Quickmix 2! (a)"));
        Assert.Equal("Quickmix 2! (a", t.Text);
        Assert.Equal("Quickmix 2! (a", System.Text.Encoding.Latin1.GetString(name).TrimEnd('\0'));
        t.Turn(default, 45, Keys("\f"));
        Assert.Equal(("", 0), (t.Text, name[0]));
        t.Turn(default, 45, Keys("Zed"));
        Assert.Equal("Zed", System.Text.Encoding.Latin1.GetString(name).Split('\0')[0]);
    }

    [Fact]
    public void TheTextStopsAtItsLengthAndKeysWaitWhileAButtonIsPressed()
    {
        var t = new TextRequest("", "", 3, new ClassicRequestLayout());
        t.Turn(default, 45, Keys("abcd"));
        Assert.Equal("abc", t.Text);
        t.Turn(On(Right, click: true), 45, []);
        t.Turn(default, 45, Keys("\b"));
        Assert.Equal("abc", t.Text);
        Assert.Equal(0, t.Answer);
    }

    /// <summary>
    /// The text request's form as GetNewPCName_ and MsgReqInputStrVerify_ draw it: the prompt's two lines at rows 215 and 231 (374 - bh - 16, 374 - bh),
    /// the field 220 x 17 at (211, 256), the line centred on 320, OK and the cancel sign at the yes/no request's places.
    /// </summary>
    [Fact]
    public void TheNameRequestHasItsPromptFieldLineAndOkAndCancelButtons()
    {
        var t = new TextRequest("Enter Character Name~Leave Blank To Abort", "", 14, new ClassicRequestLayout(), new byte[16], form: TextRequestForm.NewName);
        t.Turn(default, 45, Keys("Nimru"));
        var texts = t.Layout.Elements.Where(e => e.Command == 0).ToList();
        Assert.Equal([(0, 215, "Enter Character Name"), (1, 231, "Leave Blank To Abort"), (2, 256, ""), (3, 256, "Nimru")],
            texts.Select(e => (e.Argument, e.Area.Top, e.Text)));
        Assert.Equal(new ScreenArea(211, 256, 430, 272), texts[2].Area);
        Assert.Equal(320, (texts[3].Area.Left + texts[3].Area.Right + 1) / 2);
        Assert.Equal([new ScreenArea(193, 297, 227, 331), new ScreenArea(412, 297, 446, 331)], t.Layout.Fields.Select(f => f.Area));
        Assert.Equal([ClassicRequestLayout.OkLook, ClassicRequestLayout.CancelLook], t.Layout.Fields.Select(f => f.Variant));
    }

    /// <summary>GetPCName_ shows OK on both buttons and its one line at y + 22; SR_GetDescription_'s line is in font 3 (its own argument).</summary>
    [Fact]
    public void TheRenameShowsOkTwiceAndTheDescriptionItsSmallLine()
    {
        var rename = new ClassicRequestLayout().BuildText(TextRequestForm.Name, "Enter New Name", "Zed", false, -1);
        Assert.Equal([(0, 225), (2, 256), (3, 256)], rename.Elements.Where(e => e.Command == 0).Select(e => (e.Argument, e.Area.Top)));
        Assert.Equal([ClassicRequestLayout.OkLook, ClassicRequestLayout.OkLook], rename.Fields.Select(f => f.Variant));
        var description = new ClassicRequestLayout().BuildText(TextRequestForm.Description, "Savegame Description", "tour", true, -1);
        Assert.Contains(description.Elements, e => e.Argument == ClassicRequestLayout.InputLineSmall && e.Variant == ScreenElement.SecondLook && e.Text == "tour");
    }

    /// <summary>The cursor is hidden first and changes each time 200 ms of the turns' time have run out (the countdown is compared with g_frameMS).</summary>
    [Fact]
    public void TheCursorBlinksEvery200Ms()
    {
        var cursor = new RequestCursor();
        var shown = new List<bool>();
        for (var turn = 0; turn < 10; turn++)
        {
            cursor.Turn(45);
            shown.Add(cursor.Shown);
        }
        // 200 -> 155, 110, 65, 20; then 20 is not more than 45: shown and 200 again; the fifth turn after that hides it
        Assert.Equal([false, false, false, false, true, true, true, true, true, false], shown);
    }

    // ---- the lexicon ----

    private sealed class World : ILexiconWorld
    {
        public readonly PartyMember[] Records = [.. Enumerable.Range(0, 6).Select(_ => new PartyMember())];
        public readonly int[] Rows = new int[6];
        public readonly Dictionary<int, (ScriptStrings Keys, HashSet<int> Talks)> Npcs = [];

        public int PartyCount { get; set; } = 3;

        public int Member(int place) => place;

        public PartyMember Record(int member) => Records[member];

        public int Row(int member) => Rows[member];

        public int RowLeader(int row) => row;

        public IReadOnlyList<int> ActiveNpcs => [.. Npcs.Keys];

        public bool InUse(int creature) => true;

        public ScriptStrings? Keywords(int npc) => Npcs.TryGetValue(npc, out var n) ? n.Keys : null;

        public bool TalksWith(int npc, int member) => Npcs.TryGetValue(npc, out var n) && n.Talks.Contains(member);

        public int Steered { get; set; }

        public int LocalPlayer => 0;
    }

    // a lexicon of six keywords: hail 0, goodbye 1, trade 2, castle 3, old road 4, valeia 5
    private static Lexicon Lexicon() => new([.. new[] { "hail", "goodbye", "trade", "castle", "old road", "valeia" }.Select(Keys)], [0, 0, 0, 0, 0, 0]);

    private static (MemberLexicon Lexicon, World World, PartyControls Controls) MakeLexicon()
    {
        var world = new World();
        var controls = new PartyControls();
        return (new MemberLexicon(Lexicon(), world, controls), world, controls);
    }

    [Fact]
    public void TheListIsTheWordsANearNpcAnswersElseEveryWord()
    {
        var (lexicon, world, _) = MakeLexicon();
        world.Records[0].Words.AddRange([0, 1, -3, 4]);
        lexicon.MakeList(0);
        Assert.Equal([0, 1, -3, 4], lexicon.List);
        world.Npcs[20] = (new ScriptStrings([Keys("HAIL"), Keys("castle")]), [1]);
        lexicon.MakeList(0);
        Assert.Equal([0, -3], lexicon.List);
    }

    [Fact]
    public void APageStepsByEightWithinTheList()
    {
        var (lexicon, world, controls) = MakeLexicon();
        world.Records[0].Words.AddRange(Enumerable.Range(0, 11).Select(i => (short)i));
        lexicon.MakeList(0);
        Assert.False(lexicon.Advance(0, -1));
        Assert.True(lexicon.Advance(0, 1));
        Assert.Equal((8, 2), (lexicon.First[0], controls.PanelRefresh));
        Assert.False(lexicon.Advance(0, 1));
        Assert.Equal(3, lexicon.Lines(0).Count);
    }

    [Fact]
    public void APickedWordIsMarkedSeenInTheRowAndTheList()
    {
        var (lexicon, world, _) = MakeLexicon();
        world.Records[0].Words.AddRange([0, -3]);
        world.Records[1].Words.AddRange([-3, 2]);
        world.Records[1].Player = 1;
        world.Rows[1] = 1;
        world.Records[2].Words.AddRange([-3]);
        lexicon.MakeList(0);
        lexicon.Mark(0, 3);
        Assert.Equal([0, 3], world.Records[0].Words);
        Assert.Equal([-3, 2], world.Records[1].Words);
        Assert.Equal([3], world.Records[2].Words);
        Assert.Equal([0, 3], lexicon.List);
    }

    [Fact]
    public void AMessageTeachesItsMarkedKeywordsAsNewWords()
    {
        var (lexicon, world, controls) = MakeLexicon();
        world.Records[0].Words.AddRange([0]);
        world.Npcs[20] = (new ScriptStrings([]), [0]);
        controls.Modes[0] = PartyControls.TalkMode;
        lexicon.AddKeys(Keys("Go to the ~castle~ by the ~old_road~, not ~nowhere~ or ~hail"), 20, 0);
        Assert.Equal([0, -3, -4], world.Records[0].Words);
        Assert.Equal([-3, -4], world.Records[1].Words);
        Assert.Equal(1, controls.PanelClear);
    }

    [Fact]
    public void ATypedTextMeansTheKeywordTheNpcAnswersWithTheMostWords()
    {
        var (lexicon, world, _) = MakeLexicon();
        Assert.Equal(MemberLexicon.None, lexicon.FindTyped(-1, Keys("what?")));
        Assert.Equal(0, lexicon.FindTyped(-1, Keys("Hail, the old road!")));
        world.Npcs[20] = (new ScriptStrings([Keys("Old Road"), Keys("hail")]), []);
        Assert.Equal(4, lexicon.FindTyped(20, Keys("Hail, the old road!")));
        Assert.Equal(MemberLexicon.None, lexicon.FindTyped(20, Keys("castle")));
    }

    [Fact]
    public void EachWordOfASaidLineIsCapitalised()
    {
        var text = Keys("hail o'brien,the-old road");
        WalkNpcTalk.Capitalise(text);
        Assert.Equal("Hail O'brien,The-Old Road", System.Text.Encoding.Latin1.GetString(text));
    }
}
