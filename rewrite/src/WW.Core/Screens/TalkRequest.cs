using WW.Core.Composition;

namespace WW.Core.Screens;

/// <summary>What the talk's text request hands outside its rules: the member's line said, a click in the view, a mode ball's own rules.</summary>
// orig: InputKeyStr_ (d6spoke.c); its calls out of the interface
public interface ITalkSeams
{
    /// <summary>The member says what it typed, or the word it picked, to the NPC nearest that talks with it (or to the party).</summary>
    // orig: SendTalk_ (d6spoke.c); called with -1 (no NPC named)
    void Say(int member);

    /// <summary>A left click in the 3D view: the member acts on what is under the cursor, by its ready mode.</summary>
    // orig: ProcessAction_ (d6spoke.c); with gTargetId, when one is under the cursor
    void ClickView(int member);

    /// <summary>The member's creature can act (gMonster +0x20A, its death state, is 0).</summary>
    bool CanAct(int member);

    /// <summary>The member's creature is in use and alive: a hot key's mode can be taken (<c>CheckHOTMODE_</c>'s test).</summary>
    bool CanTakeMode(int member);
}

/// <summary>
/// The talk's text request: while the steered member is in the talk mode, each turn of the world loop is this request's. The member types a
/// keyword (or picks one of the lexicon's lines) and Enter says it; Escape, an empty Enter, a portrait, the step buttons, an option or another mode ball end
/// the talk, and the mode the member was in before it comes back. The world frame runs before each turn, as in the world loop.
/// </summary>
// orig: InputKeyStr_ (d6spoke.c); as the original behaves; its world frame (GetMonsterRamping_,
// D6ProcessMoveIO_, D6ProcessSpoke_) is the walk's, before the turn
// orig: CheckHOTMODE_, ProcessLexicon_ (d6spoke.c)
// tests: TalkRequestTests, the replays (screen trace hook 8)
public sealed class TalkRequest(WorldInterface ui, MemberLexicon lexicon, PartyControls controls, bool[] panelDirty, ITalkSeams seams)
{
    /// <summary>The longest text typed (the second argument Deep6Spoke_ passes).</summary>
    // orig: Deep6Spoke_ (d6spoke.c); its edx (0x50) before its call of InputKeyStr_
    public const int MostTyped = 0x50;

    private const byte Enter = 0x0D, Backspace = 0x08, Escape = 0x1B;
    private const int InspectMode = 0x24, ShopMode = 0x23, TalkBall = 4, SpellBall = 1, NoMode = -1;

    private int _member = NoMode, _option = NoMode, _jump = NoMode, _select;
    private bool _done;

    /// <summary>The talk is under way: between its first turn and its end.</summary>
    public bool Open { get; private set; }

    /// <summary>Fight can resume without discarding a word, skipping a question or changing a readied action.</summary>
    public bool CanResumeFight => Open && ui.Steered == _member && ui.Answers is null &&
        controls.Modes[_member] == PartyControls.TalkMode && controls.KeptModes[_member] == PartyControls.FightMode &&
        lexicon.Typed.Count == 0 && lexicon.Selected[_member] == MemberLexicon.None;

    /// <summary>Close idle Talk once a strategic strike has passed the normal combat checks.</summary>
    public void ResumeFight()
    {
        if (!CanResumeFight) return;
        Stop();
        End(_member);
    }

    /// <summary>The lexicon the talk shows.</summary>
    public MemberLexicon Lexicon => lexicon;

    /// <summary>The keyword lines of the turn (the page of the member's list), as the layout shows them; empty while an NPC's question waits.</summary>
    public IReadOnlyList<int> Lines { get; private set; } = [];

    /// <summary>The field the pointer is on, as a hover shows it (<c>gLexiHiLite</c>, the field's number; 0 none).</summary>
    public int HiLite { get; private set; }

    /// <summary>The highlight the panel was last drawn with (<c>gLastHiLite</c>).</summary>
    public int LastHiLite { get; private set; }

    /// <summary>The mode ball clicked to take its mode when the talk ends (<c>hotkeyMODE</c>), -1 none.</summary>
    public int HotMode { get; private set; } = NoMode;

    /// <summary>One turn of the talk, after the world frame.</summary>
    /// <param name="pointer">The pointer as the turn reads it.</param>
    /// <param name="elapsedMs">The frame's milliseconds.</param>
    /// <param name="keys">The keys typed, as the game's key codes.</param>
    public void Turn(ScreenPointer pointer, int elapsedMs, IReadOnlyList<byte> keys)
    {
        if (!Open)
        {
            Start();
        }
        var p = _member;
        HiLite = 0;
        if (controls.Modes[p] is InspectMode or ShopMode)
        {
            Stop();
        }
        if (controls.PanelClear != 0)
        {
            controls.PanelClear = 0;
            controls.PanelRefresh = 1;
            HiLite = 0;
        }
        Type(p, keys);
        // LexiReq_ (SetLexiButts_'s rules) where no question waits; ReplyReq_'s answers otherwise (the layout reads them from the interface)
        Lines = ui.Answers is null ? lexicon.Lines(p) : [];
        var pick = ui.ReadPointer(pointer, elapsedMs);
        Carry(p, pick, pointer);
        if (HiLite != LastHiLite)
        {
            LastHiLite = HiLite;
            if (controls.PanelRefresh == 0)
            {
                controls.PanelRefresh = 1;
            }
        }
        if (HotMode != NoMode)
        {
            Stop();
        }
        // LexiRefresh_'s count: the panel is copied to the screen once a turn while it is due
        if (controls.PanelRefresh > 0)
        {
            controls.PanelRefresh--;
        }
        if (_done)
        {
            End(p);
        }
    }

    // the request's set-up: no word picked, the keyboard and the target cleared (the target is the walk's: the replay's pick seam)
    private void Start()
    {
        Open = true;
        _member = ui.Steered;
        _option = _jump = NoMode;
        _select = 0;
        _done = false;
        lexicon.Selected[_member] = MemberLexicon.None;
    }

    // the keys of the turn, before the mouse: Enter says the text (or ends the talk with nothing typed or picked), Backspace takes the last character back,
    // Escape ends the talk, any other code is typed while there is room; keys after the talk ended are dropped (MyKBClear_ at the end)
    private void Type(int p, IReadOnlyList<byte> keys)
    {
        var typed = lexicon.Typed;
        foreach (var key in keys)
        {
            if (_done)
            {
                return;
            }
            switch (key)
            {
                case Enter:
                    if (typed.Count == 0 && lexicon.Selected[p] == MemberLexicon.None)
                    {
                        _done = true;
                    }
                    else
                    {
                        seams.Say(p);
                    }
                    break;
                case Backspace:
                    lexicon.Selected[p] = MemberLexicon.None;
                    if (typed.Count > 0)
                    {
                        typed.RemoveAt(typed.Count - 1);
                    }
                    break;
                case Escape:
                    Stop();
                    break;
                default:
                    if (key != 0 && typed.Count < MostTyped)
                    {
                        lexicon.Selected[p] = MemberLexicon.None;
                        typed.Add(key);
                    }
                    break;
            }
        }
    }

    // the branches by the group of the field under the pointer, in InputKeyStr_'s order
    private void Carry(int p, WorldPick pick, ScreenPointer pointer)
    {
        var clicked = pointer.Clicked;
        if (pick.Field == 0)
        {
            if (clicked)
            {
                seams.ClickView(p);
                if (controls.Modes[p] == InspectMode)
                {
                    Stop();
                }
            }
            return;
        }
        switch (pick.Command)
        {
            case WorldCommand.MoveArrow:
                if (clicked && pick.Argument == 7)
                {
                    ui.Seams.TiltCamera(p);
                }
                break;
            case WorldCommand.Mode:
                if (clicked && seams.CanAct(p))
                {
                    if (pick.Argument != SpellBall || ui.Party.HasSorcery(p))
                    {
                        // orig: InputKeyStr_ (d6spoke.c); sfxHandle[23] when a mode ball is clicked and the member may take it
                        ui.Sounds?.Play(Sound.InterfaceSounds.Click);
                        HotMode = pick.Argument == TalkBall ? NoMode : pick.Argument;
                    }
                    else
                    {
                        ui.Seams.Refuse();
                    }
                }
                break;
            case WorldCommand.Member:
                Member(p, ui.Party.Member(pick.Argument), pointer);
                break;
            case WorldCommand.StepMember:
                if (clicked)
                {
                    // orig: InputKeyStr_ (d6spoke.c); sfxHandle[42] on a step button's click
                    ui.Sounds?.Play(Sound.InterfaceSounds.NextMember);
                    ui.StepPress[pick.Argument] = WorldInterface.PressMs;
                    var next = ui.Step(p, pick.Argument != 0);
                    if (next != p)
                    {
                        Jump(next, 0);
                    }
                }
                break;
            case WorldCommand.Option:
                if (clicked)
                {
                    _done = true;
                    _option = pick.Argument;
                    ui.PressOption(pick.Argument);
                }
                break;
            case WorldCommand.Scroll:
                if (clicked)
                {
                    // orig: InputKeyStr_ (d6spoke.c); sfxHandle[26] on a scroll button's click
                    ui.Sounds?.Play(Sound.InterfaceSounds.Page);
                    ui.ScrollPress[pick.Argument] = WorldInterface.PressMs;
                    if (lexicon.Advance(p, pick.Argument == 0 ? -1 : 1))
                    {
                        HiLite = 0;
                    }
                }
                break;
            case WorldCommand.Keyword:
            case WorldCommand.Answer:
                PickLine(pick, clicked);
                break;
            case WorldCommand.DialogSkull:
                ui.BeginDialogDrag(pointer);
                break;
        }
    }

    // a portrait: a click on the talking member clears its actions; on another, or a right click, it is selected and the talk ends there
    // orig: InputKeyStr_ (d6spoke.c); the party group's branch (gSafeModeOverride's roster action is the town's: not in the world)
    private void Member(int p, int member, ScreenPointer pointer)
    {
        var select = 0;
        if (pointer.Clicked)
        {
            if (member == p)
            {
                // orig: InputKeyStr_ (d6spoke.c); sfxHandle[43] when the portrait clicked is the talking member's
                ui.Sounds?.Play(Sound.InterfaceSounds.SelectMember);
                ui.Seams.ClearActions(p);
            }
            else
            {
                select = ui.Selectable(member) ? 1 : 0;
            }
        }
        else if (pointer.RightClicked)
        {
            select = ui.Selectable(member) ? 3 : 0;
        }
        if (select != 0)
        {
            Jump(member, select);
        }
    }

    // the talk ends to go to another member (and, with bit 2, its sheet)
    private void Jump(int member, int select)
    {
        _jump = member;
        _select = select;
        Stop();
    }

    // ProcessLexicon_: the hover lights the line; a click on a keyword picks it (the text typed is dropped) and marks it seen, on an answer answers the question
    // orig: ProcessLexicon_ (d6spoke.c); as the original behaves. It acts for gPCaop; a keyword only in the talk mode (it is: the talk is open)
    private void PickLine(WorldPick pick, bool clicked)
    {
        var p = ui.Steered;
        HiLite = pick.Field;
        if (!clicked)
        {
            return;
        }
        if (pick.Command == WorldCommand.Answer)
        {
            lexicon.Typed.Clear();
            ui.Seams.Answer(p, pick.Argument);
            lexicon.Selected[p] = MemberLexicon.None;
            controls.PanelRefresh = 2;
            lexicon.Typed.Clear();
            return;
        }
        lexicon.Selected[p] = pick.Argument;
        lexicon.Typed.Clear();
        lexicon.Mark(p, MemberLexicon.KeyOf(pick.Argument));
    }

    // the talk is to end at this turn's end: nothing picked, nothing typed
    private void Stop()
    {
        lexicon.Selected[_member] = MemberLexicon.None;
        lexicon.Typed.Clear();
        _done = true;
    }

    // the end: the mode the member was in comes back, unless something else set its mode (the inspect or shop mode) or a mode ball's mode was taken; then the
    // option clicked, then the member stepped to
    // orig: InputKeyStr_ (d6spoke.c); CheckHOTMODE_ (d6spoke.c) for the mode ball; SetPCReadyMode_'s C# (PartyControls)
    private void End(int p)
    {
        Open = false;
        var restore = true;
        if (controls.Modes[p] is InspectMode or ShopMode)
        {
            lexicon.Selected[p] = MemberLexicon.None;
            lexicon.Typed.Clear();
            HotMode = NoMode;
            restore = false;
        }
        else if (HotMode != NoMode)
        {
            lexicon.Selected[p] = MemberLexicon.None;
            lexicon.Typed.Clear();
            restore = !TakeHotMode();
        }
        if (restore)
        {
            controls.GiveBackKeptMode(p);
            panelDirty[p] = true;
        }
        if (_option != NoMode)
        {
            ui.Seams.Option(p, _option);
        }
        if (_jump != NoMode)
        {
            ui.Seams.ClearActions(_jump);
            if (_jump != ui.Steered)
            {
                ui.SteerTo(_jump);
            }
            if ((_select & 2) != 0)
            {
                ui.Seams.Sheet(ui.Steered, 2);
            }
        }
    }

    // CheckHOTMODE_: the hot key's mode is taken by the mode ball's rules when the steered member is in use and alive
    private bool TakeHotMode()
    {
        var mode = HotMode;
        HotMode = NoMode;
        if (!seams.CanTakeMode(ui.Steered))
        {
            return false;
        }
        ui.Seams.Mode(ui.Steered, mode);
        return true;
    }
}
