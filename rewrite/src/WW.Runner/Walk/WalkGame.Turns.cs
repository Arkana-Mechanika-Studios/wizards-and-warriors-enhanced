using WW.Content.Scenes;
using WW.Core.Composition;
using WW.Core.Interface;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

// new: the world loop's turn of a frame, the party's end after it, the party panel's tag and the world's pointer
public sealed partial class WalkGame
{
    /// <summary>
    /// The talk is under way or begins at the next turn (the steered member's talk mode, taken at the last turn's end): the world's turns are the talk's, its
    /// keys typed text. The host then gives Escape to the game (the talk's way out) rather than opening its in-game menu with it.
    /// </summary>
    // orig: InputKeyStr_ (d6spoke.c); Deep6Spoke_ runs it while the member's ready mode is 33
    public bool Talking => Interface.Screen.Talk is { } talk && (talk.Open || _world.Controls.Modes[Interface.Screen.Steered] == WorldInterface.TalkMode);

    /// <summary>The look holds the cursor (<c>gMouseFreeze</c>): the host holds the system pointer with it.</summary>
    public bool LookHoldsCursor => _world.Mouse.Frozen;

    // one turn of the world loop (MovementLoop_, or the talk's InputKeyStr_): the world's frame, then the interface's half
    // orig: MovementLoop_ (d6spoke.c), Cmd_CenterView_ (cmd.c)
    private void WorldLoopTurn(FrameInput input, WalkButtons buttons, uint target)
    {
        // the turn is the talk's when the talk is open or begins in it: its keys are typed, not commands (below)
        var talking = Talking;
        // the talk's first turn: Deep6Spoke_'s pump and the talk loop's own
        // the trap screen's first turn: Deep6Spoke_'s pump and DisarmTrapLoop_'s own
        // (another seat's turn: the world stepped in the leader's frame, the pumps are the controller's)
        if (((Interface.Screen.Talk is { Open: false } && _world.Controls.Modes[Interface.Screen.Steered] == WorldInterface.TalkMode)
            || Interface.Screen.Trap is { Open: true, FirstTurn: true }) && _seat.Leads)
        {
            _world.Pump((int)input.ElapsedMilliseconds);
        }
        // a held portrait's or skull's loop: its own world frame, without the steering, the mouse's look, the keys or a target
        // orig: DragPC_, ScrollDialog_ (d6spoke.c); each pass: CheckW95Msg_, GetMonsterRamping_, D6ProcessSpoke_, then gTargetId 0
        if (Interface.Screen.PartyDrag.Active || Interface.Screen.Drag.Active)
        {
            if (_seat.Leads)
            {
                _world.LoopTurn((int)input.ElapsedMilliseconds);
            }
            _world.Simulation.ClearTarget();
            target = 0;
        }
        else
        {
            _world.Mouse.TallDialog = Interface.Screen.DialogSize == KeyCommandRules.TallWindow;     // ProcessMouseIO_ reads gDialogYSizeIndex
            if (_seat.Leads)
            {
                _world.Turn(Keys(buttons), (int)input.ElapsedMilliseconds, target, PointerOf(input, buttons));
            }
            else
            {
                if (_seat.Mouse is { } mouse)
                {
                    _world.UseMouse(mouse);         // the seat's player's own mouse settings, as its program would turn with them
                }
                _world.PlayerTurn(Keys(buttons), (int)input.ElapsedMilliseconds, target, PointerOf(input, buttons));     // the seat's machine's half
            }
            HeldKeyCommands(input.Commands, typing: Interface.Screen.Talk is { Open: true });     // the loop's ProcessKeyboardIO_, after its mouse
        }
        // the talk acts on the target with a click in the view, inside its turn
        Interface.ViewTarget = target;
        // the interface's half of the turn after the world frame, as MovementLoop_ reads it: a click on an element is its command (balls, portraits, answers), on
        // none it goes into the view (ProcessAction_; the use button is a left click at the cursor); at the end the steering passes on in a fight (EndTurn)
        var ui = Interface.Screen;
        // the centre-view key levels the view in the talk too: the talk's loop reads its keys with g_keymode 0 (ProcessKeyboardIO_(0)), keypad 5 is one of the
        // keys KeyBind_Input_ still binds while a text is typed, and InputKeyStr_ zeroes the angles when gResetRotationFlag is set, as MovementLoop_ does
        // orig: InputKeyStr_ (d6spoke.c); Cmd_CenterView_ (cmd.c) runs unless g_keymode is 2 (the save name's, the journal's typing)
        if (buttons.HasFlag(WalkButtons.CenterView))
        {
            _world.CenterView();
        }
        if (ui.Trap is not { Open: true } && ui.Talk is not { Open: true })
        {
            _world.Controls.TickStolen(ui.Steered, (int)input.ElapsedMilliseconds);       // MovementLoop_'s own, not the talk's or the trap's loop
        }
        ui.Turn(PointerOf(input, buttons), (int)input.ElapsedMilliseconds, Typed(input));
        ActInView(input, target, talking);
        // before the turn's end: a pass asked in this turn is taken at its end (the original reads its keys before the frame); none in a turn of the talk, even
        // one the talk ended in: the Enter that ends the talk is not also the talk's hot key that opens it again (user play-test 7, mark 4)
        // orig: InputKeyStr_ (d6spoke.c): MyKBClear_(1) at its start, KeyBind_Input_ runs no binding but the cursor and keypad keys' while gKeyBuffer is
        // set, a hotkeyMODE 4 met in its loop is dropped, and at its end MyKBClear_(0) and ClearKeyStates_ leave no key down for the world loop after it
        if (!talking)
        {
            KeyCommands(buttons, input.HotKey, input.Commands);
        }
        Interface.EndTurn();
        if (buttons.HasFlag(WalkButtons.Disarm))
        {
            ui.Trap?.Press(TrapRequest.DisarmButton);       // our disarming key presses the trap screen's disarm button (the original has no key for it)
        }
    }

    private FrameOutput SheetFrame(WalkSheet sheet, FrameInput input)
    {
        if (sheet.Rising is { } rise)
        {
            return RisingFrame(sheet, rise, input);
        }
        return FinishModalFrame(BookFrame(sheet, input));
    }

    // A guest can trigger travel while the host reads a book or answers a warning.
    private FrameOutput FinishModalFrame(FrameOutput output) =>
        _seat.Leads && !_seat.InTown && _world.InSession && !_legacySessionRules ? FinishWorldFrame(output) : output;

    // one turn of the open book: the world frame behind the sheet, then the book's turn
    // orig: PCInventory_ (pcinvent.c) and the other books: ShowWorldView_ (D6PCStatusProcessSpoke_) before ProcessMouseIO_
    private FrameOutput BookFrame(WalkSheet sheet, FrameInput input)
    {
        // the world behind the sheet runs in the leader's frame; another seat's sheet stands in the world that frame made
        if (_seat.Leads)
        {
            _clockMs += input.ElapsedMilliseconds;
            _world.StatusTurn((int)input.ElapsedMilliseconds, sheet.Sheet.Current.Member);
        }
        // A player can fall while dragging a gift. Put it back before discarding the click and starting the rescue clock.
        var page = sheet.Sheet.Current;
        var interrupted = _world.InSession && (!_legacySessionRules || page is SpellBook) && sheet.Record(page.Member).Petrified > 0;
        if (interrupted)
        {
            _seat.ReturnHeldItem();
            sheet.Sheet.Close();
            if (_world.CheckPartyWipe((int)input.ElapsedMilliseconds))
            {
                WipedOut();
            }
        }
        else
        {
            GiveMapKeys(sheet, input);
            sheet.Sheet.Turn(PointerOf(input, (WalkButtons)input.PressedButtons), (int)input.ElapsedMilliseconds);
        }
        if (sheet.Sheet.Closed)
        {
            CloseSheet();
            if (interrupted || (_world.InSession && page is SpellBook))
            {
                LastOverlay = Overlay();
                return new FrameOutput(input.FrameNumber, 0, WalkCursor, SeatScene());
            }
        }
        var h = new Fnv1a64();
        h.Add(input.FrameNumber);
        var book = sheet.Sheet.Current;
        h.Add((uint)book.Book);
        h.Add((uint)book.Member);
        foreach (var e in book.Layout.Fields)
        {
            h.Add((uint)e.Argument);
        }
        // the sheet as a 2D screen; ShowWorldView_'s window: the scene is the sheet's camera's world frame, the host draws it in the box of the page's top right
        return new FrameOutput(input.FrameNumber, h.Value, WalkCursor, SeatScene())
        {
            Screen = _seat.SheetFrame.Frame(ScreenKind.MemberSheet, (int)book.Book, book.Member, book.Shown.Elements),
        };
    }

    // In a session the world keeps running while the player answers.
    private FrameOutput QuestionFrame(ButtonRequest question, FrameInput input)
    {
        if (_seat.Leads && !_loadWaits)
        {
            WorldBehindTheQuestion((int)input.ElapsedMilliseconds);
        }
        if (_world.InSession && _world.Wipe.Over)
        {
            // Other players can still take damage, leave, or revive this character.
            LastOverlay = Overlay();
            if (_world.TryRecoverParty())
            {
                // Discard the click meant for the warning so it cannot act on the world underneath.
                (_seat.Question, _seat.Answered) = (null, null);
                return FinishModalFrame(new FrameOutput(input.FrameNumber, 0, WalkCursor, SeatScene()));
            }
        }
        if (!_loadWaits)
            question.Turn(PointerOf(input, (WalkButtons)input.PressedButtons), (int)input.ElapsedMilliseconds);
        if (question.Closed)
        {
            _seat.Question = null;
            var then = _seat.Answered;
            _seat.Answered = null;
            then?.Invoke(question.Answer);
        }
        var screen = _seat.RequestFrame.Frame(ScreenKind.Request, 0, 0, question.Layout.Elements);
        return FinishModalFrame(new FrameOutput(input.FrameNumber, 0, WalkCursor, SeatScene()) { Screen = screen });
    }

    // the party wiped out: the warning, then the level is left for the temple's graveyard and the town's hub
    // orig: CheckPartyWipe_ (d6spoke.c) -> D6WarnSpoke_ (msgreq.c); Deep6Spoke_ -> ReturnToTown_ (d6spoke.c)
    // orig: PlayDeep6_ (deep6.c) -> PartyToTempleGraveyard_ (pccreate.c)
    // the warning is spokestr[114] and the state 0x12, which ReturnToTown_ is given; the graveyard sets the state 2 (the hub)
    private void WipedOut()
    {
        Interface.Screen.Arrows.Stop();
        var text = _start.Texts is { } texts ? texts.Strings.Text(Core.Frame.PartyWipe.WarningText) : $"string {Core.Frame.PartyWipe.WarningText}";
        _seat.Question = new ButtonRequest(text, new ClassicRequestLayout(), Sounds, warning: true);
        _seat.Answered = _ => AfterTheWipe();
    }

    /// <summary>Each member is dealt the damage as a blow deals it, with no attacker (a wipe made on purpose: the screens' tour, as the original's capture run's
    /// test step <c>kill</c>).</summary>
    /// <param name="amount">The damage each member is dealt.</param>
    // orig: DamageMonster_ (combat.c); C# (Damage.Hurt), with no attacker, sound or kind
    public void HurtTheParty(int amount)
    {
        for (var member = 0; member < Core.Creatures.CreatureTable.PartySlots; member++)
        {
            _world.Fight.Damage.Hurt(member, amount, -1, -1, -1);
        }
    }

    /// <summary>
    /// The member is given the skills 1 to <paramref name="skills"/> (100 points where it has fewer) and the traits 0 to <paramref name="traits"/> - 1: a
    /// member past the skill page's 20 and 10, made on purpose (the screens' tour of the scrolled page).
    /// </summary>
    // new: no original counterpart; a tour's set-up (original-register 8.8)
    public void LearnForTour(int member, int skills, int traits)
    {
        var record = _world.Inventory.Members[member]!;
        for (var s = 1; s <= skills; s++)
        {
            record.SkillPoints[s] = Math.Max(record.SkillPoints[s], (short)100);
        }
        for (var t = 0; t < traits; t++)
        {
            record.TraitWords[t >> 5] |= 1u << (t & 31);
        }
    }

    private void ToGraveyard()
    {
        if (_home is null)
        {
            TownAsked.Add("the graveyard without the town's files");
            return;
        }
        ReturnHome(_home.Town, Core.Frame.PartyWipe.GraveyardState);
        _home.Graveyard();
    }

    // the tag of the member under the pointer on the party panel: its kind for the readied action and its help line
    // orig: DrawRosterTargetName_ (d6spoke.c) -> RosterPointerType_; MovementLoop_ draws it instead of DrawTargetName_ (gTagFlag)
    private RosterTag? RosterTag()
    {
        var ui = Interface.Screen;
        if (ui.RosterHover is not { } pick)
        {
            return null;
        }
        var type = Core.Interface.PointerRules.RosterType(new WalkPointerFacts(_world, _start.Spells, Interface.Modes), ui.Steered, pick.Member, out var allowed);
        return new RosterTag(pick.Member, Core.Interface.PointerRules.RosterHintOf(type, allowed, pick.Selectable, ui.Steered, pick.Member, _world.Creatures[pick.Member].Action));
    }

    private Core.Interface.GamePointer WorldPointer()
    {
        var ui = Interface.Screen;
        var facts = new WalkPointerFacts(_world, _start.Spells, Interface.Modes);    // a load replaces the world: read it anew each frame
        if (ui.RosterHover is { } pick)
        {
            return Core.Interface.PointerRules.RosterPointer(Core.Interface.PointerRules.RosterType(facts, ui.Steered, pick.Member, out _));
        }
        var hold = _world.Mouse.Frozen ? _world.Mouse.HoldMode : 0;
        return Core.Interface.PointerRules.World(facts, ui.Steered, ui.OffView ? 0 : _seat.PointerTarget, hold, ui.OffView);
    }

    // a turn of the town between adventures: its screen, then the gate, the load option or the quit it chose
    private FrameOutput HomeFrame(TownGame home, FrameInput input)
    {
        var screen = home.Turn(input.MouseX, input.MouseY, input.Pointer, input.ElapsedMilliseconds, Typed(input));
        // the town's party panels with the screen (read only)
        var output = new FrameOutput(input.FrameNumber, 0, WalkCursor, default) { Screen = screen, Party = home.PartyFrame() };
        if (home.Gate is { } gate)
        {
            LeaveHome(home, gate.Spoke, TownGates.Place(gate.Spoke, gate.Entry, default));
        }
        else if (home.ReturnTrip is { } trip)
        {
            // Fixed (76): Call of Home cast in town takes the party back to where the last one called it from; the calls home are used up
            LeaveHome(home, trip.Spoke, trip.Place);
            _world.UseUpCallsHome();
        }
        else if (home.LoadAsked)
        {
            // the hub's load option: the load screen, then the game loaded (the party then in the world) or the hub again
            // orig: PlayDeep6_ (deep6.c); its case 9: SaveRestore_Display_ in the restore mode, then Deep6Spoke_(gSaveName) when it gave back 0
            OpenSaveLoad(restore: true, s =>
            {
                if (s.Result == 0 && s.Chosen >= 0 && SaveFolder?.Read(s.Chosen) is { } bytes)
                {
                    LoadSaved(bytes);
                    return;
                }
                home.LoadRefused();
            });
        }
        else if (home.Quit)
        {
            // the hub's exit, "Quit The Game?" answered yes: the game is over and the program goes back to its main menu (the host ends the walk)
            // orig: PlayDeep6_ (deep6.c); Deep6Town_ leaves gGameState 0: Deep6Main_ again
            return output with { Ended = true };
        }
        return output;
    }

    /// <summary>The left column's parchment for a member (its mode's word and readied item), as the world's overlay shows the steered member's.</summary>
    // new: the values of DrawReadyData_ for the member the left column shows (the sheet's)
    public PanelValues Parchment(int member) => Values.Parchment(member, 0, null, RosterTag());

    // the name of the item the member readied (the use-item ready mode's slot), or empty; the kind's name, as the save's own item names are not read
    private string ReadiedItem(int slot)
    {
        if (_world.ReadyModes[slot] == WalkClicks.SpellReadyMode)
        {
            // the readied spell (gPCReadyData is its table row; its name is string 9000 + id - 1, as LoadStrings_ fills gSpellData)
            var row = _world.ReadyData[slot];
            return row >= 0 && row < _start.Spells.Count && _start.Texts is { } texts ? $"spell {texts.Strings.Text(SpellNames + _start.Spells[row].Id - 1)}" : $"spell row {row}";
        }
        if (_world.ReadyModes[slot] is not (ModeBalls.UseMode or ModeBalls.UseAllMode) || _world.Inventory.Members[slot] is not { } member
            || (uint)_world.ReadyData[slot] >= (uint)member.Items.Length)
        {
            return string.Empty;
        }
        var kind = member.Items[_world.ReadyData[slot]].Id;
        return _start.Texts?.KindNames is { } names && kind < names.Count ? names[kind] : $"item {kind}";
    }
}
