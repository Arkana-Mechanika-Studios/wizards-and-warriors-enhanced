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
        if ((Interface.Screen.Talk is { Open: false } && _world.Controls.Modes[Interface.Screen.Steered] == WorldInterface.TalkMode)
            || Interface.Screen.Trap is { Open: true, FirstTurn: true })
        {
            _world.Pump((int)input.ElapsedMilliseconds);
        }
        // a held portrait's or skull's loop: its own world frame, without the steering, the mouse's look, the keys or a target
        // orig: DragPC_, ScrollDialog_ (d6spoke.c); each pass: CheckW95Msg_, GetMonsterRamping_, D6ProcessSpoke_, then gTargetId 0
        if (Interface.Screen.PartyDrag.Active || Interface.Screen.Drag.Active)
        {
            _world.LoopTurn((int)input.ElapsedMilliseconds);
            _world.Simulation.ClearTarget();
            target = 0;
        }
        else
        {
            _world.Mouse.TallDialog = Interface.Screen.DialogSize == KeyCommandRules.TallWindow;     // ProcessMouseIO_ reads gDialogYSizeIndex
            _world.Turn(Keys(buttons), (int)input.ElapsedMilliseconds, target, PointerOf(input, buttons));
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
        if (ui.ViewClick)
        {
            _world.Clicks?.Click(target);
        }
        if (!talking && input.Commands.HasFlag(WalkCommands.Attack))
        {
            AttackKey(target);
        }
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

    // the party wiped out: the warning, then the level is left for the temple's graveyard and the town's hub
    // orig: CheckPartyWipe_ (d6spoke.c) -> D6WarnSpoke_ (msgreq.c); Deep6Spoke_ -> ReturnToTown_ (d6spoke.c)
    // orig: PlayDeep6_ (deep6.c) -> PartyToTempleGraveyard_ (pccreate.c)
    // the warning is spokestr[114] and the state 0x12, which ReturnToTown_ is given; the graveyard sets the state 2 (the hub)
    private void WipedOut()
    {
        Interface.Screen.Arrows.Stop();
        var text = _start.Texts is { } texts ? texts.Strings.Text(Core.Frame.PartyWipe.WarningText) : $"string {Core.Frame.PartyWipe.WarningText}";
        _question = new ButtonRequest(text, new ClassicRequestLayout(), Sounds, warning: true);
        _answered = _ => ToGraveyard();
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
        return Core.Interface.PointerRules.World(facts, ui.Steered, ui.OffView ? 0 : _pointerTarget, hold, ui.OffView);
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
}
