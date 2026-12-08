using WW.Core.Characters;
using WW.Core.Screens;
using WW.Core.Scripts;
using WW.Core.Composition;

namespace WW.Core.Tests;

/// <summary>
/// The talk's text request (InputKeyStr_) driven through a layout of our own, and the save/load screen (sr_game.c) with its requests, without the
/// game's files. The expected values are as the original behaves.
/// </summary>
public sealed class TalkAndSaveScreenTests
{
    private static readonly ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;
    private static byte[] Keys(string text) => System.Text.Encoding.Latin1.GetBytes(text);

    // a layout of our own: the pointer's column is the command, its row the argument
    private sealed class ColumnLayout : IWorldLayout
    {
        public ScreenLayout Build(WorldInterface ui) => ScreenLayout.Empty;

        public WorldPick Pick(ScreenPointer p) => p.X == 0 ? default : new WorldPick((WorldCommand)p.X, p.Y, 1);

        public bool InView(ScreenPointer p) => p.X == 0;
    }

    private sealed class Party : IWorldParty
    {
        public int Count => 3;

        public int Member(int place) => place;

        public bool InPlay(int member) => true;

        public bool CanStepTo(int member) => true;

        public int SelectRefusal(int member) => 0;

        public bool Transformed(int member) => false;

        public bool HasSorcery(int member) => false;

        public IReadOnlyList<string>? Answers(int member) => null;
    }

    private sealed class Seams : IWorldInterfaceSeams, ITalkSeams, ILexiconWorld
    {
        public readonly List<string> Calls = [];
        public readonly PartyMember[] Records = [.. Enumerable.Range(0, 6).Select(_ => new PartyMember())];
        public void Mode(int member, int mode) => Calls.Add($"mode {member} {mode}");

        public void ScrollList(int member, int step) => Calls.Add($"scroll {step}");

        public void PickList(int member, int list) => Calls.Add($"list {list}");

        public void Option(int member, int value) => Calls.Add($"option {value}");

        public void Steer(int member) => Calls.Add($"steer {member}");

        public void ClearActions(int member) => Calls.Add($"clear {member}");

        public void Sheet(int member, int book) => Calls.Add($"sheet {member} {book}");

        public void DragMember(int member, int place) => Calls.Add($"drag {member}");

        public void Answer(int member, int answer) => Calls.Add($"answer {answer}");

        public void DragDialog(int member)
        {
        }

        public void TiltCamera(int member) => Calls.Add("tilt");

        public void Refuse() => Calls.Add("refuse");

        public MemberLexicon? Lexicon;

        public void Say(int member)
        {
            Calls.Add($"say {System.Text.Encoding.Latin1.GetString([.. Lexicon!.Typed])}|{Lexicon.Selected[member]}");
            Lexicon.Said(member);
        }

        public void ClickView(int member) => Calls.Add("view");

        public bool CanAct(int member) => true;

        public bool CanTakeMode(int member) => true;

        public int PartyCount => 3;

        public int Member(int place) => place;

        public PartyMember Record(int member) => Records[member];

        public int Row(int member) => 0;

        public int RowLeader(int row) => 0;

        public IReadOnlyList<int> ActiveNpcs => [];

        public bool InUse(int creature) => true;

        public ScriptStrings? Keywords(int npc) => null;

        public bool TalksWith(int npc, int member) => false;

        public int Steered => 0;

        public int LocalPlayer => 0;
    }

    // the party's controls with member 0 in the fight mode, then the talk ball pressed: the fight mode is kept aside
    private static (WorldInterface Ui, Seams Seams, PartyControls Controls) MakeTalk()
    {
        var controls = new PartyControls();
        controls.SetReadyMode(0, PartyControls.FightMode, 0, 1);
        var seams = new Seams();
        seams.Records[0].Words.AddRange([0, -1, 2]);
        var lexicon = new MemberLexicon(new Lexicon([Keys("hail"), Keys("goodbye"), Keys("trade")], [0, 0, 0]), seams, controls);
        seams.Lexicon = lexicon;
        var ui = new WorldInterface(new Party(), controls.Modes, 0, seams, new ColumnLayout());
        ui.Talk = new TalkRequest(ui, lexicon, controls, new bool[6], seams);
        controls.SetReadyMode(0, PartyControls.TalkMode, 0, 1);
        return (ui, seams, controls);
    }

    private static ScreenPointer At(WorldCommand command, int argument, bool click = true) => new((int)command, argument, click ? Click : ScreenButtons.None);

    [Fact]
    public void ATypedWordIsSaidByEnterAndTheTalkGoesOn()
    {
        var (ui, seams, controls) = MakeTalk();
        ui.Turn(default, 45, Keys("haix\bl\r"));
        Assert.Contains("say hail|-1", seams.Calls);
        Assert.True(ui.Talk!.Open);
        Assert.Equal(PartyControls.TalkMode, controls.Modes[0]);
        Assert.Equal([0, -1, 2], ui.Talk.Lines);
    }

    [Fact]
    public void AnEmptyEnterEndsTheTalkAndTheKeptModeComesBack()
    {
        var (ui, _, controls) = MakeTalk();
        ui.Turn(default, 45, Keys("\r"));
        Assert.False(ui.Talk!.Open);
        Assert.Equal((PartyControls.FightMode, 0, 1), (controls.Modes[0], controls.Data[0], controls.Targets[0]));
    }

    [Fact]
    public void APickedKeywordIsMarkedAndSaidByEnter()
    {
        var (ui, seams, _) = MakeTalk();
        ui.Turn(At(WorldCommand.Keyword, 1), 45, []);
        Assert.Equal(1, ui.Talk!.Lexicon.Selected[0]);
        Assert.Equal([0, 1, 2], seams.Records[0].Words);
        ui.Turn(default, 45, Keys("\r"));
        Assert.Contains("say |1", seams.Calls);
        Assert.Equal(MemberLexicon.None, ui.Talk.Lexicon.Selected[0]);
    }

    [Fact]
    public void AnOptionEndsTheTalkThenOpens()
    {
        var (ui, seams, controls) = MakeTalk();
        ui.Turn(At(WorldCommand.Option, 50), 45, []);
        Assert.Equal(PartyControls.FightMode, controls.Modes[0]);
        Assert.Equal("option 50", seams.Calls[^1]);
    }

    [Fact]
    public void AnotherModeBallEndsTheTalkInThatMode()
    {
        var (ui, seams, controls) = MakeTalk();
        ui.Turn(At(WorldCommand.Mode, 2), 45, []);
        Assert.False(ui.Talk!.Open);
        Assert.Contains("mode 0 2", seams.Calls);
        Assert.Equal(PartyControls.TalkMode, controls.Modes[0]);
    }

    [Fact]
    public void AnotherPortraitEndsTheTalkAndSteersIt()
    {
        var (ui, seams, controls) = MakeTalk();
        ui.Turn(At(WorldCommand.Member, 1), 45, []);
        Assert.Equal(1, ui.Steered);
        Assert.Equal(PartyControls.FightMode, controls.Modes[0]);
        Assert.Equal(["clear 1", "steer 1"], seams.Calls);
    }

    // ---- the save/load screen ----

    private sealed class Slots : ISaveLoadSeams
    {
        public readonly SaveSlot?[] Saved = new SaveSlot?[7];
        public readonly List<string> Writes = [];

        public SaveSlot? Read(int slot) => Saved[slot];

        public int Save(int slot, string description, string date)
        {
            Writes.Add($"{slot} {description} {date}");
            Saved[slot] = new SaveSlot(description, date, []);
            return 0;
        }

        public string Date() => "November 15, 2026   3:16 AM";
    }

    private static readonly SaveLoadTexts Texts = new("Overwrite Existing Game?", "Savegame Description", "Delete This Game?",
        ["%s %2d, %4d  12:%02d AM", "%s %2d, %4d  %2d:%02d PM", "%s %2d, %4d  %2d:%02d PM", "%s %2d, %4d  %2d:%02d AM"],
        ["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December"]);

    private static ScreenPointer On(ScreenLayout layout, int value) => layout.Fields.First(f => f.Argument == value).Area is var a ? new(a.Left + 1, a.Top + 1, Click) : default;

    private static ScreenPointer OnRequest(int button) => new ClassicRequestLayout().Build("", -1).Field(button)!.Area is var a ? new(a.Left + 1, a.Top + 1, Click) : default;

    private static SaveLoadScreen Screen(Slots slots, bool restore, SaveLoadState? state = null)
    {
        var s = new SaveLoadScreen(restore, state ?? new SaveLoadState(), slots, new ClassicSaveLoadLayout(), new ClassicRequestLayout(), Texts);
        s.Turn(default, 45, []);
        return s;
    }

    [Fact]
    public void TheClassicScreenHasItsButtonsAndSevenSlotsWhereTheOriginalRegistersThem()
    {
        var s = Screen(new Slots(), restore: false);
        Assert.Equal("105,338,134,367,2;330,338,359,367,0;108,32,353,68,4;108,75,353,111,5;108,118,353,154,6;108,161,353,197,7;108,204,353,240,8;108,247,353,283,9;108,291,353,327,10",
            string.Join(";", s.Layout.Fields.Select(f => $"{f.Area.Left},{f.Area.Top},{f.Area.Right},{f.Area.Bottom},{f.Argument}")));
        Assert.True(s.WorldFrameDue is false);
    }

    [Fact]
    public void AnEmptySlotIsSavedWithItsDescriptionAndTheScreenStays()
    {
        var slots = new Slots();
        var s = Screen(slots, restore: false);
        s.Turn(On(s.Layout, 5), 45, []);
        Assert.Equal(1, s.State.Slot);
        s.Turn(On(s.Layout, 0), 45, []);
        Assert.NotNull(s.Description);
        s.Turn(default, 45, Keys("tour\r"));
        Assert.Equal(["1 tour November 15, 2026   3:16 AM"], slots.Writes);
        Assert.Equal((0, false), (s.Result, s.Closed));
        Assert.Equal("tour", s.SlotHeaders[1]!.Description);
    }

    [Fact]
    public void AFullSlotIsOverwrittenOnlyAfterAYes()
    {
        var slots = new Slots();
        slots.Saved[0] = new SaveSlot("Start", "", []);
        var s = Screen(slots, restore: false);
        s.Turn(On(s.Layout, 0), 45, []);
        Assert.NotNull(s.Question);
        s.Turn(OnRequest(2), 45, []);
        for (var t = 0; t < 12; t++)
        {
            s.Turn(default, 45, []);
        }
        Assert.Null(s.Question);
        Assert.Null(s.Description);
        Assert.Empty(slots.Writes);
        s.Turn(On(s.Layout, 0), 45, []);
        s.Turn(OnRequest(1), 45, []);
        for (var t = 0; t < 12; t++)
        {
            s.Turn(default, 45, []);
        }
        Assert.Equal("Start", s.Description!.Text);
        s.Turn(default, 45, Keys("\r"));
        Assert.Equal(["0 Start November 15, 2026   3:16 AM"], slots.Writes);
    }

    [Fact]
    public void AFullSlotIsResumedAndAnEmptyOneIsNot()
    {
        var slots = new Slots();
        slots.Saved[2] = new SaveSlot("tour", "", []);
        var state = new SaveLoadState();
        var s = Screen(slots, restore: true, state);
        s.Turn(On(s.Layout, 1), 45, []);
        Assert.False(s.Closed);
        s.Turn(On(s.Layout, 6), 45, []);
        s.Turn(On(s.Layout, 1), 45, []);
        Assert.Equal((true, 0, 2), (s.Closed, s.Result, s.Chosen));
        Assert.Equal(2, Screen(slots, restore: false, state).State.Slot);
    }

    [Fact]
    public void TheExitClosesTheScreenGivingOne()
    {
        var s = Screen(new Slots(), restore: false);
        s.Turn(On(s.Layout, 2), 45, []);
        Assert.Equal((true, 1), (s.Closed, s.Result));
    }

    [Fact]
    public void TheDateTakesTheFormatOfItsHour()
    {
        Assert.Equal("November 15, 2026   3:16 AM", Texts.Date(2026, 11, 15, 3, 16));
        Assert.Equal("January  1, 2027  12:05 AM", Texts.Date(2027, 1, 1, 0, 5));
        Assert.Equal("May  2, 2026  12:30 PM", Texts.Date(2026, 5, 2, 12, 30));
        Assert.Equal("May  2, 2026  11:59 PM", Texts.Date(2026, 5, 2, 23, 59));
    }

    [Fact]
    public void QuitWithoutASaveAsksAndEndsTheGameOnYes()
    {
        var log = new List<string>();
        var options = new Options(log);
        SystemOptions.Run(SystemOptions.Quit, "Exit The Game~Without Saving?", options);
        options.CloseScreen(1);
        options.Answer(0);
        Assert.Equal(["save screen", "ask Exit The Game~Without Saving?"], log);
        SystemOptions.Run(SystemOptions.Quit, "q", options);
        options.CloseScreen(1);
        options.Answer(1);
        SystemOptions.Run(SystemOptions.Quit, "q", options);
        options.CloseScreen(0);
        Assert.Equal(2, log.Count(l => l == "leave"));
    }

    private sealed class Options(List<string> log) : ISystemOptionSeams
    {
        private Action<int>? _closed, _answered;

        public void SaveScreen(Action<int> closed)
        {
            log.Add("save screen");
            _closed = closed;
        }

        public void Ask(string question, Action<int> answered)
        {
            log.Add($"ask {question}");
            _answered = answered;
        }

        public void OptionsScreen() => log.Add("options");

        public void LeaveGame() => log.Add("leave");

        public void CloseScreen(int result) => _closed!(result);

        public void Answer(int yes) => _answered!(yes);
    }
}
