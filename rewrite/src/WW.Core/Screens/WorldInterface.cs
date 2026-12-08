using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>The named commands of the world's main screen: what a click on an element of its interface means, whatever the layout looks like.</summary>
// orig: MovementLoop_ (d6spoke.c); its branches by the group of the mouse field under the cursor, in their order
public enum WorldCommand
{
    /// <summary>Nothing under the cursor: a click goes into the 3D view.</summary>
    None = 0,
    /// <summary>A move arrow (argument: its value; 7 tilts the camera).</summary>
    MoveArrow,
    /// <summary>A mode ball (argument: the mode, 0 to 7): the steered member's ready mode.</summary>
    Mode,
    /// <summary>The previous (0) or next (1) member.</summary>
    StepMember,
    /// <summary>The dialog window's scroll button (0 up, 1 down): in a mode with a list, the list's previous or next entry.</summary>
    Scroll,
    /// <summary>A repeat button (0 or 1): which list the use or shop mode steps through.</summary>
    Repeat,
    /// <summary>An option of the options bar (argument: the option's value: 20 quit, 50 save, 52 options).</summary>
    Option,
    /// <summary>A member's name bar (argument: the place in the party): dragged to another place.</summary>
    DragMember,
    /// <summary>A member's portrait (argument: the place in the party): a click steers it, a right click opens its sheet.</summary>
    Member,
    /// <summary>An answer line of the dialog window (argument: the answer's number).</summary>
    Answer,
    /// <summary>The dialog window's skull: dragged, it scrolls the window.</summary>
    DialogSkull,
    /// <summary>A keyword line of the talk's lexicon (argument: the word's number in the lexicon): picked, it is said by the next Enter.</summary>
    Keyword,
    /// <summary>A button of the trap screen (argument: 0 disarm, 1 bash, 2 stop).</summary>
    // orig: SetTRAPField_ (d6spoke.c); buttVal 0 to 2
    TrapButton,
    /// <summary>The outline of the place a dragged portrait would land in (shown, not a field).</summary>
    // orig: PCPartyBox_ (d6pc.c): D6_Canvas_OutLArea_ in colour 0x25 at (540, gDragBox * 80)
    DragTarget,
    /// <summary>The outline of the dragged portrait's box, which follows the pointer (shown, not a field).</summary>
    // orig: PCPartyBox_ (d6pc.c): D6_Canvas_OutLArea_ in colour 0xF at (540, gDragY)
    DragHolder,
}

/// <summary>A member under the pointer on the party panel, whose tag replaces the world's name line.</summary>
/// <param name="Member">The member (<c>gPartyI</c> of the field's value).</param>
/// <param name="Selectable">Without the override: the member is the steered one or may be steered (<c>MaybeSelectNewPC_</c>).</param>
// orig: SetRosterPointer_ (d6spoke.c); its arguments to DrawRosterTargetName_
public readonly record struct RosterPick(int Member, bool Selectable);

/// <summary>What the pointer is on in the world screen's layout: the command, its argument and the field's number as the original counts it.</summary>
/// <param name="Command">The command of the element under the cursor.</param>
/// <param name="Argument">Its argument (the field's buttVal).</param>
/// <param name="Field">The element's field number (1 the first), 0 for none: <c>ProcessMouseIO_</c>'s answer without its sign.</param>
// orig: ProcessMouseIO_ (mouse.c); the field number MovementLoop_ (d6spoke.c) gets and the buttVal it reads for it
public readonly record struct WorldPick(WorldCommand Command, int Argument, int Field);

/// <summary>The layout of the world's main screen: where its interface's elements are and what the pointer is on. The rules ask it and never see a place.</summary>
// new: the door between MovementLoop_'s rules and its places; the original's places are ClassicWorldLayout
public interface IWorldLayout
{
    /// <summary>Builds the layout as the interface stands: the original registers its mouse fields again every frame.</summary>
    ScreenLayout Build(WorldInterface ui);

    /// <summary>What the pointer is on, in the layout as last built.</summary>
    WorldPick Pick(ScreenPointer pointer);

    /// <summary>The pointer is over the 3D view, where a click acts on what the picture has under it.</summary>
    bool InView(ScreenPointer pointer);
}

/// <summary>What the world screen's interface reads of the party and the world: the members' records and creatures, as facts.</summary>
// orig: MovementLoop_ (d6spoke.c) and its callees; gPartyN, gPartyI, gMonster's words and pc's
public interface IWorldParty
{
    /// <summary>How many members the party has (<c>gPartyN</c>).</summary>
    int Count { get; }

    /// <summary>The member (its creature slot) at a place of the party (<c>gPartyI</c>).</summary>
    int Member(int place);

    /// <summary>The member's creature is in use (gMonster +8): it has a name bar and a portrait.</summary>
    bool InPlay(int member);

    /// <summary>
    /// The member can be stepped to: in play, alive (+0x20A), not charmed (+0x248) nor confused (+0x228), its action (+0x108) none or walking, and played on this
    /// machine.
    /// </summary>
    // orig: PCNextButton_, PCPrevButton_ (d6spoke.c); the six tests of their loop
    bool CanStepTo(int member);

    /// <summary>Why the member cannot be steered: 0 it can, 1 another player's, 2 charmed (+0x248), 3 confused (+0x228).</summary>
    // orig: SelectNewPC_ (d6spoke.c); its three tests
    int SelectRefusal(int member);

    /// <summary>The member's creature is in another shape (gMonster +0x0A not 0): its mode balls refuse.</summary>
    bool Transformed(int member);

    /// <summary>The member has mana in some school (pc +0x1E4): the spell ball works.</summary>
    // orig: CheckSorceryOK_ (d6spoke.c)
    bool HasSorcery(int member);

    /// <summary>The member waits on an NPC's question: its answers' texts, or null.</summary>
    IReadOnlyList<string>? Answers(int member);
}

/// <summary>What the world screen's interface hands to other screens and to the rules of the modes: each a screen or a rule outside the interface.</summary>
// orig: MovementLoop_ (d6spoke.c); its calls out of the interface
public interface IWorldInterfaceSeams
{
    /// <summary>A mode ball was clicked for the steered member: the mode's rules.</summary>
    // orig: ProcessModeOp_ (d6spoke.c)
    void Mode(int member, int mode);

    /// <summary>A scroll button in a mode with a list: the list's next (+1) or previous (-1) entry, by the member's ready mode.</summary>
    // orig: AdvancePCLexicon_, AdvanceSpellMemory_, ScrollUseOption_, ScrollShopOption_ (d6spoke.c)
    // orig: NetMsg_REQSWAPWEAP_ (network.c)
    void ScrollList(int member, int step);

    /// <summary>A repeat button in the use or shop mode: the list to step through (0 or 1).</summary>
    void PickList(int member, int list);

    /// <summary>An option of the options bar: the save screen, the options screen or the quit question.</summary>
    // orig: ExecSystemOption_ (d6spoke.c)
    void Option(int member, int value);

    /// <summary>The steered member becomes another.</summary>
    // orig: SetPCAOP_ (d6spoke.c)
    void Steer(int member);

    /// <summary>The member's queued actions are cleared.</summary>
    // orig: ClearActionQ_ (d6spoke.c)
    void ClearActions(int member);

    /// <summary>A member's sheet is opened at a book (2 the inventory).</summary>
    // orig: PCStatusSwitchBox_ (pcstatus.c)
    void Sheet(int member, int book);

    /// <summary>An answer of the waiting question is picked (its number, 0 the first).</summary>
    // orig: ProcessLexicon_ (d6spoke.c) -> NPCOpReply_ (npc.c)
    void Answer(int member, int answer);

    /// <summary>A member's portrait was let go on another place: the party's order changes (the seam keeps the copies of the order the world holds).</summary>
    // orig: DragPC_ (d6spoke.c): gPartyI shifted between the two places
    void MoveMember(int from, int to)
    {
    }

    /// <summary>The tilt slider is taken: the view's tilt follows the pointer while the button is held.</summary>
    // orig: ScrollCamUD_ (d6spoke.c)
    void TiltCamera(int member);

    /// <summary>
    /// With the safe mode's override held, a member's portrait was clicked: the steered member's readied action is done on that member, or refused.
    /// </summary>
    // orig: ProcessRosterAction_ (d6spoke.c)
    void RosterAction(int member, int target)
    {
    }

    /// <summary>The pointer is on the move arrows: the target is let go.</summary>
    // orig: ClearTarget_ (d6spoke.c); ProcessMouseIO_ (mouse.c), MovementLoop_ (d6spoke.c)
    // the first calls it on an arrow, the second clears the same on the slider
    void ClearTarget()
    {
    }

    /// <summary>The refusal sound of a mode ball.</summary>
    // orig: Audio__WavePlay_ (audio.c) with sfxHandle[22]
    void Refuse();
}

/// <summary>
/// The interface of the world's main screen: the party panel, the options bar, the mode balls, the step buttons and the dialog window's buttons. One <see cref="Turn"/>
/// is the interface's half of a turn of the original's world loop: the layout is registered again, the pointer read through it, and a click carried out as a named
/// command. A click on no element is the 3D view's (<see cref="ViewClick"/>), which the world's own click rules take.
/// </summary>
// orig: MovementLoop_ (d6spoke.c); the interface between its world frame and its turn's end: UpdateOps_, AddOp_ (d6pc.c), the fields that
// PCUpdateCheck_, OptionMenu_, ReplyReq_, MoveArrows_, SetModeButtons_, SetRepeatButtons_ and SetDialogSkull_ register, the press timers, the branches by group
// orig: SelectNewPC_, PCNextButton_, PCPrevButton_, CheckSorceryOK_ (d6spoke.c)
// read from the original
// tests: SessionReplayTests (the world's recorded turns), WorldInterfaceTests
public sealed partial class WorldInterface
{
    /// <summary>A press of a step, scroll or option button shows this long (ms).</summary>
    public const int PressMs = 200;

    /// <summary>The ready modes whose lists the repeat buttons step through: use (17), use all (31), shop (35).</summary>
    public const int UseMode = 17, UseAllMode = 31, ShopMode = 35;

    /// <summary>The talk mode: the dialog window lists the member's keywords.</summary>
    public const int TalkMode = 33;

    /// <summary>The options' values in single play: quit, options, save.</summary>
    // orig: MovementLoop_ (d6spoke.c); AddOp_(20, 0, ..), AddOp_(52, 1, ..), AddOp_(50, 2, ..) (in a network game -1 for the third)
    public static ReadOnlySpan<int> OptionValues => [20, 52, 50];

    private const int SpellBall = 1;
    private readonly IWorldParty _party;
    private readonly IWorldInterfaceSeams _seams;
    private readonly IWorldLayout _layout;
    private readonly int[] _readyModes;
    private readonly int[] _optionPress = new int[3];
    private readonly SoundCues? _sounds;

    /// <summary>The interface over a party, its ready modes (<c>gPCReadyMode</c>, shared with the world) and the steered member.</summary>
    public WorldInterface(IWorldParty party, int[] readyModes, int steered, IWorldInterfaceSeams seams, IWorldLayout layout,
        SoundCues? sounds = null)
    {
        _sounds = sounds;
        _party = party;
        _readyModes = readyModes;
        Steered = steered;
        _seams = seams;
        _layout = layout;
    }

    /// <summary>The steered member (<c>gPCaop</c>).</summary>
    public int Steered { get; set; }

    /// <summary>Where the interface sounds go (the talk's loop shares them); none for an interface without sound.</summary>
    public SoundCues? Sounds => _sounds;

    /// <summary>The party, as the layout reads it.</summary>
    public IWorldParty Party => _party;

    /// <summary>The ready mode of a member.</summary>
    public int ReadyMode(int member) => _readyModes[member];

    /// <summary>
    /// Read-only, for the drawing: the mode ball (0 fight, 1 spell, 2 steal, 3 use, 4 talk, 5 guard, 6 special, 7 map) of the steered member's ready mode,
    /// which the original draws glowing; -1 for a ready mode no ball stands for.
    /// </summary>
    // orig: SetModeButtons_ (d6spoke.c); the ball of gPCReadyMode drawn in its state 1 (gBallIcon[3 * ball + 1]); the modes of ProcessModeOp_'s cases
    public int SelectedBall => (uint)Steered < (uint)_readyModes.Length ? _readyModes[Steered] switch
    {
        ModeBalls.FightMode => 0,
        ModeBalls.SpellMode => 1,
        ModeBalls.StealMode => 2,
        ModeBalls.UseMode or ModeBalls.UseAllMode or ModeBalls.ShopMode => 3,
        ModeBalls.TalkMode => 4,
        ModeBalls.GuardMode => 5,
        ModeBalls.SpecialMode => 6,
        ModeBalls.MapMode => 7,
        _ => -1,
    } : -1;

    /// <summary>The dialog window's size (<c>gDialogYSizeIndex</c>): 0 small, 1 middle, 2 large.</summary>
    public int DialogSize { get; set; }

    /// <summary>The move arrows and the tilt slider (<c>gMoveArrowFlag</c>, <c>gMoveArrowY</c>).</summary>
    public MoveArrowPanel Arrows { get; init; } = new();

    /// <summary>A member's view pitch (<c>PCCamRotation[3m]</c>), which places the slider's thumb; 0 where no world is wired.</summary>
    public Func<int, float> Pitch { get; set; } = _ => 0f;

    /// <summary>Whether a move arrow's press time runs (<c>gMoveArrowStatus</c>), the mouse look's; none where no world is wired.</summary>
    public Func<int, bool> ArrowPressed { get; set; } = _ => false;

    /// <summary>The safe mode's override key is held (<c>gSafeModeOverride</c>); never where no world is wired.</summary>
    public Func<bool> SafeModeOverride { get; set; } = () => false;

    /// <summary>The look holds the cursor (<c>gMouseFreeze</c>); never where no world is wired.</summary>
    public Func<bool> LookHolds { get; set; } = () => false;

    /// <summary>The member the pointer is on on the party panel in the last turn of the world loop, or null: its tag is drawn instead of the world's name.</summary>
    public RosterPick? RosterHover { get; private set; }

    /// <summary>The steered member's dialog scroll in pixels (the middle dword of <c>_PCLexicon</c>): the skull rises with it.</summary>
    public int DialogScroll => Drag.Pixels;

    /// <summary>The held skull and its selected history line.</summary>
    public DialogDrag Drag { get; } = new();

    /// <summary>Each step button's press time left (<c>gPCNextPress</c>).</summary>
    public int[] StepPress { get; } = new int[2];

    /// <summary>Each scroll button's press time left (<c>gScrollPress</c>).</summary>
    public int[] ScrollPress { get; } = new int[2];

    /// <summary>An option shows pressed.</summary>
    public bool OptionPressed(int slot) => _optionPress[slot] > 0;

    /// <summary>The steered member's answers while it waits on a question, else null.</summary>
    public IReadOnlyList<string>? Answers => _party.Answers(Steered);

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>What the pointer was on in the last turn.</summary>
    public WorldPick LastPick { get; private set; }

    /// <summary>The pointer the last turn read.</summary>
    public ScreenPointer LastPointer { get; private set; }

    /// <summary>
    /// Called once a turn where the original's screen trace writes its world line: the layout registered and the pointer read, before the command is carried out.
    /// The replay compares the interface here; null in a game.
    /// </summary>
    // new: an observer, no work of the original's
    public Action? InputRead { get; set; }

    /// <summary>The last turn's left click fell on no element: the 3D view's click rules take it (<c>ProcessAction_</c>).</summary>
    public bool ViewClick { get; private set; }

    /// <summary>The pointer was outside the 3D view (or below the large dialog window): the target is cleared.</summary>
    public bool OffView { get; private set; }

    /// <summary>The interface's half of one turn of the world loop.</summary>
    /// <param name="pointer">The pointer as the turn reads it.</param>
    /// <param name="elapsedMs">The frame's milliseconds.</param>
    /// <param name="keys">The keys typed in the turn, as the game's key codes (the talk reads them); null or empty for none.</param>
    // orig: MovementLoop_ (d6spoke.c); from UpdateOps_ to the last branch by group, in its order
    // orig: Deep6Spoke_ (d6spoke.c); its loop runs InputKeyStr_ in place of MovementLoop_ while the steered member talks (ready mode 33)
    public void Turn(ScreenPointer pointer, int elapsedMs, IReadOnlyList<byte>? keys = null)
    {
        RosterHover = null;
        if (Trap is { Open: true } trap)
        {
            ViewClick = false;
            trap.Turn(pointer, elapsedMs);
            return;
        }
        LoopTurn(pointer, elapsedMs, keys);
    }

    // the movement loop's or the talk's turn; the talk's loop runs while it is open: a mode set from outside (the trade's shop mode, the inspect mode) ends it
    // orig: Deep6Spoke_ (d6spoke.c); MovementLoop_, or InputKeyStr_ in the talk mode
    private void LoopTurn(ScreenPointer pointer, int elapsedMs, IReadOnlyList<byte>? keys)
    {
        if (HeldTurn(pointer, elapsedMs))
        {
            return;
        }
        if (Talk is { } talk && (talk.Open || _readyModes[Steered] == TalkMode))
        {
            ViewClick = false;
            talk.Turn(pointer, elapsedMs, keys ?? []);
            return;
        }
        var pick = ReadPointer(pointer, elapsedMs);
        RosterHover = Roster(pick);
        ViewClick = pick.Field == 0 && pointer.Clicked;
        if (pick.Field == 0)
        {
            return;
        }
        // a branch runs for the hover too (the tag); its click is "mouse > 0": the left button went down this turn
        var clicked = pointer.Clicked;
        switch (pick.Command)
        {
            case WorldCommand.MoveArrow:
                Arrow(pick.Argument, clicked);
                break;
            case WorldCommand.Mode:
                ModeClick(pick, clicked);
                break;
            case WorldCommand.StepMember:
                if (clicked)
                {
                    // orig: MovementLoop_ (d6spoke.c); sfxHandle[42] on a step button's click
                    _sounds?.Play(InterfaceSounds.NextMember);
                    StepPress[pick.Argument] = PressMs;
                    var next = Step(Steered, pick.Argument != 0);
                    if (next != Steered)
                    {
                        SteerTo(next);
                    }
                }
                break;
            case WorldCommand.Scroll:
                if (clicked)
                {
                    // orig: MovementLoop_ (d6spoke.c); sfxHandle[26] on a scroll button's click
                    _sounds?.Play(InterfaceSounds.Page);
                    ScrollPress[pick.Argument] = PressMs;
                    _seams.ScrollList(Steered, pick.Argument != 0 ? 1 : -1);
                }
                break;
            case WorldCommand.Repeat:
                if (clicked)
                {
                    // orig: MovementLoop_ (d6spoke.c); sfxHandle[26] on a repeat button's click
                    _sounds?.Play(InterfaceSounds.Page);
                    _seams.PickList(Steered, pick.Argument);
                }
                break;
            case WorldCommand.Option:
                if (clicked)
                {
                    PressOption(pick.Argument);
                    _seams.Option(Steered, pick.Argument);
                }
                break;
            case WorldCommand.DragMember:
                if (clicked)
                {
                    // orig: MovementLoop_ (d6spoke.c): DragPC_ for a name bar's click in single play
                    PartyDrag.Begin(pick.Argument, pointer.Y);
                }
                break;
            case WorldCommand.Member:
                Member(pointer, pick.Argument);
                break;
            case WorldCommand.Answer:
                if (clicked && Answers is not null)
                {
                    _seams.Answer(Steered, pick.Argument);
                }
                break;
            case WorldCommand.DialogSkull:
                BeginDialogDrag(pointer);
                break;
        }
    }

    /// <summary>
    /// The interface's input of a turn: the options' and buttons' press timers run down, the layout is registered again, the pointer is read through it (the
    /// replay's <see cref="InputRead"/> here). Shared by the world's loop and the talk's.
    /// </summary>
    // orig: MovementLoop_, InputKeyStr_ (d6spoke.c); UpdateOps_ (d6pc.c), the field registrations, ProcessMouseIO_ (mouse.c)
    internal WorldPick ReadPointer(ScreenPointer pointer, int elapsedMs)
    {
        // UpdateOps_: the options' press timers
        CountDown(_optionPress, elapsedMs);
        OffView = !_layout.InView(pointer) || DialogSize == 1 && pointer.Y >= 289;
        // SetPCNEXTField_ and SetSCROLLField_ count their press timers down as they register the buttons
        CountDown(StepPress, elapsedMs);
        CountDown(ScrollPress, elapsedMs);
        Layout = _layout.Build(this);
        var pick = _layout.Pick(pointer);
        // the original: ProcessMouseIO_ answers 0 for the six arrows (gMoveArrowButtI to +5) and lets go of the target itself; only the slider is a field
        // orig: ProcessMouseIO_ (mouse.c)
        if (pick.Command == WorldCommand.MoveArrow && pick.Argument < MoveArrowPanel.Arrows)
        {
            _seams.ClearTarget();
            pick = default;
        }
        LastPick = pick;
        LastPointer = pointer;
        InputRead?.Invoke();
        return pick;
    }

    /// <summary>The fields are registered again without a read of the pointer (a loop the world loop entered, as the tilt slider's).</summary>
    // orig: ScrollCamUD_ (d6spoke.c); its PCUpdateCheck_, ReplyReq_ or LexiReq_, MoveArrows_ and SetModeButtons_ each pass
    public void Register() => Layout = _layout.Build(this);

    /// <summary>The talk's text request: its turns replace the world loop's while the steered member talks; null where the talk is not wired.</summary>
    public TalkRequest? Talk { get; set; }

    /// <summary>The trap screen: its turns replace the world loop's while the steered member stands in the inspect mode; null where it is not wired.</summary>
    public TrapRequest? Trap { get; set; }

    /// <summary>The seams the interface calls (the talk calls the same).</summary>
    internal IWorldInterfaceSeams Seams => _seams;

    /// <summary>An option's press shows (<c>PressOp_</c>): the options' slot of the value.</summary>
    // orig: PressOp_ (d6pc.c); its timer of 200 ms
    internal void PressOption(int value)
    {
        // orig: PressOp_ (d6pc.c); sfxHandle[23] whenever an option is pressed
        _sounds?.Play(InterfaceSounds.Click);
        var slot = OptionSlot(value);
        if (slot >= 0)
        {
            _optionPress[slot] = PressMs;
        }
    }

    // the tilt slider (the arrows never come here: ReadPointer): the target let go; a click takes it
    // orig: MovementLoop_ (d6spoke.c)
    private void Arrow(int value, bool clicked)
    {
        _seams.ClearTarget();
        if (clicked && value == MoveArrowPanel.Slider)
        {
            _seams.TiltCamera(Steered);
        }
    }

    // the member under the pointer on the party panel (a name bar's or a portrait's field), not while the look holds the cursor
    // orig: SetRosterPointer_, MaybeSelectNewPC_ (d6spoke.c); the drag fields' and the party fields' values, below gPartyN
    private RosterPick? Roster(WorldPick pick)
    {
        if (LookHolds() || pick.Command is not (WorldCommand.Member or WorldCommand.DragMember) || pick.Argument >= _party.Count)
        {
            return null;
        }
        var member = _party.Member(pick.Argument);
        return new RosterPick(member, !SafeModeOverride() && (member == Steered || _party.SelectRefusal(member) == 0));
    }

    // a portrait: with the override held a click does the readied action on the member; else a click on the steered member clears its actions, on another
    // steers it; a right click steers it and opens its sheet
    // orig: MovementLoop_ (d6spoke.c); the party group's branch
    private void Member(ScreenPointer pointer, int place)
    {
        var member = _party.Member(place);
        var selected = 0;
        if (pointer.Clicked && SafeModeOverride())
        {
            _seams.RosterAction(Steered, member);
            return;
        }
        if (pointer.Clicked)
        {
            if (member == Steered)
            {
                // orig: MovementLoop_ (d6spoke.c); sfxHandle[43] when the portrait clicked is the steered member's
                _sounds?.Play(InterfaceSounds.SelectMember);
                _seams.ClearActions(member);
            }
            else
            {
                selected = Selectable(member) ? 1 : 0;
            }
        }
        else if (pointer.RightClicked)
        {
            selected = Selectable(member) ? 3 : 0;
        }
        if (selected == 0)
        {
            return;
        }
        _seams.ClearActions(member);
        if (member != Steered)
        {
            SteerTo(member);
        }
        if ((selected & 2) != 0)
        {
            _seams.Sheet(Steered, 2);
        }
    }

    // orig: SelectNewPC_ (d6spoke.c); the seam handles refusal feedback.
    internal bool Selectable(int member)
    {
        if (_party.SelectRefusal(member) == 0)
        {
            return true;
        }
        _seams.Refuse();
        return false;
    }

    // the steering's sound is SetPCAOP_'s own, played by the seam's world half (WalkWorld.SetSteered)
    internal void SteerTo(int member)
    {
        Steered = member;
        _seams.Steer(member);
    }

    /// <summary>The member after (or before) <paramref name="member"/> in the party's order that can be stepped to; the member itself when none can.</summary>
    // orig: PCNextButton_, PCPrevButton_ (d6spoke.c); as the original behaves
    public int Step(int member, bool next)
    {
        var count = _party.Count;
        var place = 0;
        while (place < count && _party.Member(place) != member)
        {
            place++;
        }
        while (true)
        {
            place = next ? (place + 1) % count : (count + place - 1) % count;
            var candidate = _party.Member(place);
            if (candidate == member || _party.CanStepTo(candidate))
            {
                return candidate;
            }
        }
    }

    private static int OptionSlot(int value) => OptionValues.IndexOf(value);

    private static void CountDown(int[] timers, int elapsedMs)
    {
        for (var i = 0; i < timers.Length; i++)
        {
            timers[i] = timers[i] > elapsedMs ? timers[i] - elapsedMs : 0;
        }
    }
}
