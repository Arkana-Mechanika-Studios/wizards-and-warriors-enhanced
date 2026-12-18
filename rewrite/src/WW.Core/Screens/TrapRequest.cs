using WW.Core.Composition;
using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>What the trap screen hands outside its rules: the member's chances and abilities, the message that ends a try, a sound at the member.</summary>
// orig: DisarmTrapLoop_ (d6spoke.c); its calls out of the screen
public interface ITrapScreenSeams
{
    /// <summary>The member's chance in percent to disarm a trap of a level (5 to 95).</summary>
    // orig: DisarmSkill_ (traps.c)
    int DisarmChance(int member, int level);

    /// <summary>The member's strength (the first ability, pc +0x1E), its class (pc +0x1C) and its level in the mage line (<c>ClassExpLevel_(pc, 8)</c>).</summary>
    (int Strength, int ClassCode, int MageLevel) Basher(int member);

    /// <summary>The try's end: with flags the trap is set off, else disarmed (practice: the trap's kind).</summary>
    // orig: NetMsg_DISARMTRAP_ (network.c)
    void Send(int member, int tag, int practice, int flags);

    /// <summary>A sound at the member's creature.</summary>
    // orig: NetMsg_SFX_Ex_ (network.c); type 1
    void Sound(int sound, int member);

    /// <summary>The member's creature can act (gMonster +0x20A, its death state, is 0).</summary>
    bool CanAct(int member);

    /// <summary>The member's creature is in use and alive: a hot key's mode can be taken (<c>CheckHOTMODE_</c>'s test).</summary>
    bool CanTakeMode(int member);

    /// <summary>Whether another player has already opened the box or lock being inspected.</summary>
    bool AlreadyOpened(int tag);

    /// <summary>The member's disarming ends in a wait, the sequence played first.</summary>
    // orig: SetMonsterWait_ (d6spoke.c) seam
    void EndDisarming(int member, int sequence);
}

/// <summary>
/// The trap screen: while the steered member stands in the inspect mode before a trapped box or a lock, each turn of the world loop is this screen's. Nine
/// devices in a grid, some live (the trap's mask, or for a lock a drawn set); the disarm button works the devices one by one against the member's chance
/// within ten seconds, a failure late in the time may set the trap off; the bash button hits them all at once and always sets the trap off; the stop button,
/// a mode ball, another member or an option leave it with nothing sent. The world frame runs before each turn, as in the world loop.
/// </summary>
// orig: DisarmTrapLoop_, InitTrapDevices_, DrawTrapDevices_, SetTRAPField_ (d6spoke.c)
// orig: DisarmTrapReq_ (d6spoke.c); the panel's values (TrapPanel); spec the project's study files
// its world frame (GetMonsterRamping_, D6ProcessMoveIO_, D6ProcessSpoke_) is the walk's, before the turn; its play step is the next turn's, after this one
// tests: TrapRequestTests
public sealed class TrapRequest(WorldInterface ui, PartyControls controls, bool[] panelDirty, GameRandom random, ITrapScreenSeams seams)
{
    /// <summary>The buttons: disarm, bash, stop (their field values).</summary>
    public const int DisarmButton = 0, BashButton = 1, StopButton = 2, Buttons = 3;

    /// <summary>The devices of the grid.</summary>
    public const int Devices = 9;

    /// <summary>A device's picture: normal, twitching (the current one blinks), a live device cleared, a decoy cleared.</summary>
    public const int Normal = 0, Twitch = 1, Cleared = 2, Decoy = 3;

    private const int PressMs = 500, AttemptMs = 10000, BlinkMs = 100, BashStepMs = 1200, StepBaseMs = 1200, StepPerChance = 10;
    private const int Idle = 0, Disarming = 1, Bashing = 2, NoMode = -1, SpellBall = 1, TrapWindow = 2, MainWindow = 0;
    private const int BashSound = 686, Lock = 0, EndSequence = 173;
    private const int SetOff = 1, Bashed = 2, BashedOpen = 6, Mage = 8, Fighter = 0;

    // the live devices of each trap kind (a word table of the EXE; a lock's are drawn)
    // orig: InitTrapDevices_ (d6spoke.c); the words by kind
    private static ReadOnlySpan<int> KindMasks => [0x000, 0x055, 0x10A, 0x0CC, 0x13A, 0x0B1, 0x175, 0x063, 0x0DC, 0x16A, 0x19E, 0x0B4, 0x11A, 0x111, 0x00C, 0x000];

    // the sounds of a bash, one drawn
    // orig: _bashSfx (d6spoke.c)
    private static ReadOnlySpan<int> BashSounds => [1, 16, 17, 21, 2, 19, 563, 564];

    // deviceState (one more byte: a bash leaves its counter at 9, and the play's step writes there), deviceFrame
    private readonly int[] _states = new int[Devices + 1];
    private readonly int[] _frames = new int[Devices];
    private readonly int[] _press = new int[Buttons];
    private int _member, _phase, _done, _flags, _mask, _current, _chance, _stepMs, _stepLeft, _timeLeft, _blinkClock, _option, _jump, _select;
    private bool _ok;

    /// <summary>The screen is under way: between its entry and its end.</summary>
    public bool Open { get; private set; }

    /// <summary>The screen was entered and has not had its first turn: the world loop's pass that enters it pumps, and the screen's loop pumps at its top.</summary>
    // orig: Deep6Spoke_ (d6spoke.c); DisarmTrapLoop_ (d6spoke.c), its loop's CheckW95Msg_
    public bool FirstTurn { get; private set; }

    /// <summary>The trap's kind (0 a lock, 1 to 13 the traps).</summary>
    public int Kind { get; private set; }

    /// <summary>The trap's level.</summary>
    public int Level { get; private set; }

    /// <summary>The time bar's share in percent (the bash shows it empty).</summary>
    public int Percent => _phase == Bashing ? 0 : _percent;

    private int _percent;

    /// <summary>The mode ball clicked to take its mode when the screen ends (<c>hotkeyMODE</c>), -1 none.</summary>
    public int HotMode { get; private set; } = NoMode;

    /// <summary>A button shows pressed (its 500 ms after a press).</summary>
    public bool Pressed(int button) => _press[button] > 0;

    /// <summary>The picture of device <paramref name="device"/>: <see cref="Normal"/>, <see cref="Twitch"/>, <see cref="Cleared"/> or <see cref="Decoy"/>.</summary>
    // orig: DrawTrapDevices_ (d6spoke.c); state 1 shows the twitch on its frame 0, the normal picture on its frame 1
    public int Device(int device) => _states[device] switch
    {
        1 => _frames[device] == 0 ? Twitch : Normal,
        2 => Cleared,
        3 => Decoy,
        _ => Normal,
    };

    /// <summary>The screen starts for <paramref name="member"/>, from its inspect mode's trap: the devices are set and the first is drawn.</summary>
    // orig: DisarmTrapLoop_ (d6spoke.c)
    public void Enter(int member)
    {
        Open = true;
        FirstTurn = true;
        _member = member;
        ui.DialogSize = TrapWindow;                     // SetDialogWindow_(2): the dialog's six narrow lines inside the panel
        Array.Clear(_press);
        (_phase, _select, _flags, _ok, _done) = (Idle, 0, 0, false, 0);
        (Kind, Level, _timeLeft) = (controls.InspectTrap[member], controls.InspectLevel[member], AttemptMs);
        controls.DisarmLock[member] = 1;
        (_option, _percent, _blinkClock, _jump, HotMode) = (NoMode, 100, BlinkMs, NoMode, NoMode);
        _mask = InitDevices(Kind, Level);
        do
        {
            _current = random.Next(Devices);
        }
        while (_states[_current] != 0);
    }

    // the live devices: the kind's mask, or for a lock clamp(level / 2 + 2, 2, 9) drawn ones (a draw on a device already taken is drawn again)
    // orig: InitTrapDevices_ (d6spoke.c); C: level / 2 toward zero
    private int InitDevices(int kind, int level)
    {
        var mask = kind >= 0 && kind < KindMasks.Length ? KindMasks[kind] : 0;
        if (kind == Lock)
        {
            mask = 0;
            for (var left = Within(level / 2 + 2, 2, Devices); left > 0;)
            {
                var device = random.Next(Devices);
                if ((mask & (1 << device)) == 0)
                {
                    mask |= 1 << device;
                    left--;
                }
            }
        }
        Array.Clear(_frames);
        Array.Clear(_states);
        return mask;
    }

    private static int Within(int value, int least, int most) => value < least ? least : value > most ? most : value;

    /// <summary>One turn of the screen, after the world frame: the panel's timers, the pointer's field, the end's tests; then the next turn's play step.</summary>
    /// <param name="pointer">The pointer as the turn reads it.</param>
    /// <param name="elapsedMs">The frame's milliseconds (<c>g_frameMS</c>).</param>
    // orig: DisarmTrapLoop_ (d6spoke.c); then the loop's top (the exit, or the play's step)
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        FirstTurn = false;
        var p = _member;
        // A second player may finish first, including with a key or spell. Discard any
        // pending bash before processing input or sending another attempt.
        if (seams.AlreadyOpened(controls.InspectTag[p]))
        {
            (_flags, _ok) = (0, false);
            End(p);
            return;
        }
        if (ui.Drag.Active)
        {
            ui.Drag.Move(pointer);
            ui.Register();
            if (ui.Drag.Active)
            {
                return;
            }
            Play(elapsedMs);
            return;
        }
        _jump = NoMode;
        if (controls.PanelClear != 0)
        {
            controls.PanelClear = 0;
            controls.PanelRefresh = 1;
        }
        Blink(elapsedMs);
        for (var b = 0; b < Buttons; b++)
        {
            _press[b] = _press[b] > elapsedMs ? _press[b] - elapsedMs : 0;      // SetTRAPField_ counts the press down as it registers the button
        }
        Carry(p, ui.ReadPointer(pointer, elapsedMs), pointer);
        if (ui.Drag.Active)
        {
            return;
        }
        if (HotMode != NoMode || !seams.CanAct(p) || controls.DisarmLock[p] == 0)
        {
            _done = 1;
        }
        if (controls.PanelRefresh > 0)
        {
            controls.PanelRefresh--;
        }
        if (_done != 0)
        {
            End(p);
            return;
        }
        Play(elapsedMs);
    }

    /// <summary>A button pressed from outside the pointer (our disarming key presses <see cref="DisarmButton"/>; the original has no key for it).</summary>
    public void Press(int button)
    {
        if (Open)
        {
            PressButton(_member, button);
        }
    }

    // the current device blinks: one clock for all, 100 ms a frame, counted once per twitching device drawn
    // orig: DrawTrapDevices_ (d6spoke.c); trapFrameClock, deviceMaxFrames 2 for every device
    private void Blink(int elapsedMs)
    {
        for (var d = 0; d < Devices; d++)
        {
            if (_states[d] != 1)
            {
                continue;
            }
            if (_blinkClock > elapsedMs)
            {
                _blinkClock -= elapsedMs;
            }
            else
            {
                _frames[d] = (_frames[d] + 1) % 2;
                _blinkClock = BlinkMs;
            }
        }
    }

    // the play's step, once a button started it: the time runs out (the trap goes off), or the current device's step ends: the bash's end, or one disarming draw
    // orig: DisarmTrapLoop_ (d6spoke.c); C: the percent from the time before the frame's, signed division
    private void Play(int elapsedMs)
    {
        if (_phase == Idle)
        {
            return;
        }
        _percent = _timeLeft * 100 / AttemptMs;
        _timeLeft -= elapsedMs;
        _percent = _percent > 100 ? 100 : _percent;
        if (_percent <= 0)
        {
            (_flags, _done, _percent) = (SetOff, 1, 0);
            return;
        }
        _states[_current] = 1;
        if (_stepLeft > elapsedMs)
        {
            _stepLeft -= elapsedMs;
            return;
        }
        (_blinkClock, _stepLeft) = (BlinkMs, _stepMs);
        if (_phase == Bashing)
        {
            (_flags, _done, _percent) = (_mask == 0 ? BashedOpen : Bashed, 1, 0);
            return;
        }
        if (random.Next(100) < _chance)
        {
            Clear(_current);
            if (_mask > 0)
            {
                do
                {
                    _current = random.Next(Devices);
                }
                while (_states[_current] != 0);
            }
            else
            {
                (_done, _ok) = (1, true);
            }
        }
        else if (random.Next(50) > _percent && 100 - _chance > random.Next(100))
        {
            (_flags, _done, _percent) = (SetOff, 1, 0);
        }
    }

    // a device cleared: live (in the mask, which loses it) or a decoy
    private void Clear(int device)
    {
        _states[device] = (_mask & (1 << device)) != 0 ? 2 : 3;
        _mask &= ~(1 << device);
    }

    // the branches by the group of the field under the pointer, in DisarmTrapLoop_'s order
    // orig: DisarmTrapLoop_ (d6spoke.c)
    private void Carry(int p, WorldPick pick, ScreenPointer pointer)
    {
        var clicked = pointer.Clicked;
        switch (pick.Command)
        {
            case WorldCommand.Mode when clicked && seams.CanAct(p):
                if (pick.Argument != SpellBall || ui.Party.HasSorcery(p))
                {
                    // orig: DisarmTrapLoop_ (d6spoke.c); sfxHandle[23] when a mode ball is clicked and the member may take it
                    ui.Sounds?.Play(InterfaceSounds.Click);
                    HotMode = pick.Argument;
                }
                else
                {
                    ui.Seams.Refuse();
                }
                break;
            case WorldCommand.Member:
                Member(p, ui.Party.Member(pick.Argument), pointer);
                break;
            case WorldCommand.StepMember when clicked:
                // orig: DisarmTrapLoop_ (d6spoke.c); sfxHandle[42] on a step button's click
                ui.Sounds?.Play(InterfaceSounds.NextMember);
                ui.StepPress[pick.Argument] = WorldInterface.PressMs;
                if (ui.Step(p, pick.Argument != 0) is var next && next != p)
                {
                    (_jump, _done) = (next, 1);
                }
                break;
            case WorldCommand.Option when clicked:
                (_done, _option) = (1, pick.Argument);
                ui.PressOption(pick.Argument);
                break;
            case WorldCommand.Scroll when clicked:
                // orig: DisarmTrapLoop_ (d6spoke.c); sfxHandle[26] on a scroll button's click
                ui.Sounds?.Play(InterfaceSounds.Page);
                ui.ScrollPress[pick.Argument] = WorldInterface.PressMs;
                break;
            case WorldCommand.Answer when clicked:
                ui.Seams.Answer(p, pick.Argument);                  // ProcessLexicon_ on a waiting question's answer (ReplyReq_ in the panel's place)
                controls.PanelRefresh = 2;
                break;
            case WorldCommand.DialogSkull when clicked && pointer.Held:
                ui.Drag.Begin(pointer.Y, trap: true);
                break;
            case WorldCommand.TrapButton when clicked:
                PressButton(p, pick.Argument);
                break;
        }
    }

    // a portrait: a click on the member clears its actions; on another, or a right click, it is selected and the screen ends there
    // orig: DisarmTrapLoop_ (d6spoke.c); the party group's branch (gSafeModeOverride is the town's)
    private void Member(int p, int member, ScreenPointer pointer)
    {
        var select = 0;
        if (pointer.Clicked && member == p)
        {
            // orig: DisarmTrapLoop_ (d6spoke.c); sfxHandle[43] when the portrait clicked is the member's
            ui.Sounds?.Play(InterfaceSounds.SelectMember);
            ui.Seams.ClearActions(p);
        }
        else if (pointer.Clicked)
        {
            select = ui.Selectable(member) ? 1 : 0;
        }
        else if (pointer.RightClicked)
        {
            select = ui.Selectable(member) ? 3 : 0;
        }
        if (select != 0)
        {
            (_select, _jump, _done) = (select, member, 1);
        }
    }

    // the three buttons: disarm and bash start the play once, stop leaves (not during a bash); each press shows 500 ms with the click
    // orig: DisarmTrapLoop_ (d6spoke.c)
    private void PressButton(int p, int button)
    {
        var accepted = button switch
        {
            DisarmButton or BashButton => _phase == Idle,
            _ => _phase != Bashing && _done == 0,
        };
        if (!accepted)
        {
            return;
        }
        ui.Sounds?.Play(InterfaceSounds.Click);
        _press[button] = PressMs;
        switch (button)
        {
            case DisarmButton:
                _chance = seams.DisarmChance(p, Level);
                _stepMs = _stepLeft = StepBaseMs - StepPerChance * _chance;
                _phase = Disarming;
                break;
            case BashButton:
                Bash(p);
                break;
            default:
                _done = -1;
                break;
        }
    }

    // the bash: two sounds at the member, its chance from its strength, class and mage line against the level, one draw for each device not yet cleared
    // orig: DisarmTrapLoop_ (d6spoke.c); C: S / 2 toward zero; the counter ends at 9
    private void Bash(int p)
    {
        seams.Sound(BashSound, p);
        seams.Sound(BashSounds[random.Next(BashSounds.Length)], p);
        var (s, cls, mage) = seams.Basher(p);
        _chance = 3 * s + s / 2 + (cls == Mage ? s : 0) + (cls == Fighter ? s / 2 : 0) + 3 * (mage - Level);
        _stepMs = _stepLeft = BashStepMs;
        _phase = Bashing;
        for (_current = 0; _current < Devices; _current++)
        {
            if (_states[_current] == 0 && random.Next(100) < _chance)
            {
                Clear(_current);
            }
        }
    }

    // the end: the message (a set-off, or a disarming that cleared every live device), the dialog back, the lock released, the kept mode back unless a mode
    // ball's mode was taken; then the option clicked, then the member stepped to
    // orig: DisarmTrapLoop_ (d6spoke.c); CheckHOTMODE_ (d6spoke.c)
    // orig: SetMonsterWait_ (d6spoke.c); DisarmTrapLoop_ (d6spoke.c) calls it at its end with 173
    private void End(int p)
    {
        Open = false;
        if (_flags != 0)
        {
            seams.Send(p, controls.InspectTag[p], Kind, _flags);
        }
        else if (_ok)
        {
            seams.Send(p, controls.InspectTag[p], _phase == Bashing ? 0 : Kind, 0);
        }
        ui.DialogSize = MainWindow;
        controls.DisarmLock[p] = 0;
        controls.PanelClear = 1;
        if (HotMode == NoMode || !TakeHotMode())
        {
            controls.GiveBackKeptMode(p);
            panelDirty[p] = true;
        }
        seams.EndDisarming(p, EndSequence);
        HotMode = NoMode;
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

    // CheckHOTMODE_: the hot key's mode is taken by the mode ball's rules when the member is in use and alive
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
