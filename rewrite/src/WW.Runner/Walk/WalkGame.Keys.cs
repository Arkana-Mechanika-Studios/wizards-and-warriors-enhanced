using WW.Core.Composition;
using WW.Core.Interface;
using WW.Core.Screens;
using WW.Runner.Screens;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: the walk's key commands, the original's key bindings that the world screen runs after its frame
public sealed partial class WalkGame
{
    // the original's t (realtime_turnbase) and space bar (pass), run with the keys' bindings after the world frame (ProcessKeyboardIO_ -> KeyBind_Input_); not
    // while the talk takes typed keys: KeyBind_Input_ runs only the cursor and keypad keys' bindings while a text is typed (gKeyBuffer)
    // orig: Cmd_TogglePhaseClock_ (cmd.c); C# (WalkWorld.TogglePhaseClock); KeyBind_Input_ (d6iosys.c), _gKeyBuffer
    // orig: Cmd_Pass_ (cmd.c); it sets the flag the next world turn's end reads, in the world screen (gGamePLoc 1) with the commands on and no text
    // typed (g_keymode)
    // C: the talk's typing stands for gKeyBuffer and g_keymode (not traced); the save screen and the questions are modal and run no world turn
    // the mode hot keys' commands: each asks for a mode ball's mode, taken at the turn's end (WalkInterface.HotKeyMode); hotkey_give (3, not bound) is the use's
    // orig: Cmd_HK_Fight_, Cmd_HK_Spell_, Cmd_HK_Thief_, Cmd_HK_Use_, Cmd_HK_Talk_ (cmd.c)
    // orig: Cmd_HK_Drag_, Cmd_HK_Orders_ (cmd.c); each sets hotkeyMODE in the world screen (gGamePLoc 1), commands on, no text typed
    private static int HotKeyMode(WalkHotKey key) => key switch
    {
        WalkHotKey.Fight => 0,
        WalkHotKey.Spell => 1,
        WalkHotKey.Thief => 2,
        WalkHotKey.Use => 3,
        WalkHotKey.Talk => 4,
        WalkHotKey.Carry => 5,
        WalkHotKey.Map => 7,
        _ => WalkInterface.NoHotKeyMode,
    };

    // the world loop's turn only: a turn of the talk runs none (WorldLoopTurn)
    private void KeyCommands(WalkButtons buttons, WalkHotKey hotKey, WalkCommands commands)
    {
        if (hotKey != WalkHotKey.None)
        {
            Interface.HotKeyMode = HotKeyMode(hotKey);
        }
        if (buttons.HasFlag(WalkButtons.FightClock))
        {
            if (_world.InSession && SharedTimePhase)
            {
                AskTimePhase();                         // D18: a request of this seat's player, the time-phase shared (WalkGame.HostOptions)
            }
            else
            {
                _world.TogglePhaseClock();
            }
        }
        if (buttons.HasFlag(WalkButtons.Pass))
        {
            Interface.PassAsked = true;
        }
        if (commands.HasFlag(WalkCommands.DialogWindow))
        {
            DialogWindowKey();
        }
        if (commands.HasFlag(WalkCommands.Pause))
        {
            Pause();
        }
    }

    // the attack key (ours): the order a left click in the view gives, on the creature under the pointer (none while the pointer is off the view), else on
    // the nearest hostile creature in reach in front of the steered member (AttackKey); with none, the click's refusal sound. Not while the talk or the
    // trap screen is open: their own clicks take the view
    private void AttackKey(uint target)
    {
        var ui = Interface.Screen;
        if (ui.Talk is { Open: true } || ui.Trap is { Open: true } || _world.Clicks is not { } clicks)
        {
            return;
        }
        var chosen = Core.Composition.AttackKey.Target(_world, Interface.Apart, ui.Steered, ui.OffView ? 0 : target);
        if (chosen == 0)
        {
            clicks.Sounds.Play(Core.Sound.InterfaceSounds.Refuse);
            return;
        }
        clicks.Click(chosen);
    }

    // the dialog window's key (the original's w): the window opens to its ten lines over the view, or closes to its four
    // orig: Cmd_WizardEyeToggle_ (cmd.c); C# (KeyCommandRules.DialogWindow); SetDialogWindow_ (dialog.c): the size
    private void DialogWindowKey()
    {
        var ui = Interface.Screen;
        if (KeyCommandRules.DialogWindow(ui.DialogSize, _world.Controls.Modes[ui.Steered]) is { } size)
        {
            ui.DialogSize = size;
        }
    }

    // the pause key (the original's p): the warning card "paused" (commandstr[2]) stands over the world until it is closed; the world stands still behind it
    // while its clock is pumped, as behind any question (QuestionFrame)
    // orig: Cmd_Pause_ (cmd.c); in single play (the walk has no network) D6Warn_ of commandstr[2], text 2902 (commandstr from 2900)
    // C: the card shows in the frame after the key, the rest of the world loop's turn first; the card's overlay flags are drawing, InitTimeThrottleClock_
    // the original's frame pacing after the wait (the host's clock measures each frame of the card itself)
    // C: Cmd_Pause_ does nothing in a network game (real time only, D11 of the design note); with the room's Shared time-phase (D18) the host's key pauses
    // the session for everyone (WalkGame.HostOptions)
    private void Pause()
    {
        if (_world.InSession)
        {
            if (SharedTimePhase)
            {
                HostPause();
            }
            return;
        }
        var text = _start.Texts is { } texts ? texts.Strings.Text(PausedText) : $"string {PausedText}";
        _seat.Question = new ButtonRequest(text, new ClassicRequestLayout(), Sounds, warning: true);
        _seat.Answered = null;
    }

    private const int PausedText = 2902;

    // the keys held that every loop of the original reads (ProcessKeyboardIO_ -> KeyBind_Input_, Process_RepeatingKeys_): the y-axis key's press and its
    // release each switch the mouse's up-down axis, and the view distance's keys move the distance a tile a turn; the options book shows both when it opens
    // and a world built later (a load, a level) keeps them, as the original's globals stay
    // orig: Process_RepeatingKeys_ (mouse.c), Cmd_ToggleY_ (cmd.c); KeyBind_Input_ (d6iosys.c) runs a + command's release
    // C: KeyBind_Input_ runs no Tab while a text is typed (gKeyBuffer: the keypad's + and - still run); the talk stands for it, as for the other commands
    private void HeldKeyCommands(WalkCommands commands, bool typing)
    {
        var yAxis = commands.HasFlag(WalkCommands.YAxisHeld);
        if (yAxis != _seat.YAxisHeld && !typing)
        {
            _seat.YAxisHeld = yAxis;
            _world.SwitchUpDownAxis();
        }
        // The sky and the options book belong to the host.
        if (!_seat.Leads)
        {
            return;
        }
        _world.ViewDistanceKeys(commands.HasFlag(WalkCommands.ViewDistanceIn), commands.HasFlag(WalkCommands.ViewDistanceOut));
        if (_options is { } options)
        {
            var distance = _world.Sky.ViewDistance;
            _options = options with { ViewDistance = distance, ViewSlider = distance == options.ViewDistance ? options.ViewSlider : RuleOptions.SliderOf(distance),
                Mouse = options.Mouse with { TurnsWithY = _world.Mouse.UpDownAxis } };
        }
    }

    /// <summary>
    /// The 2D screen the next turn plays reads Escape: the save/load screen and a question (their requests), the world's sheet and books (their typing), as the
    /// host has always given it to them; in the town between adventures only where the town's own screen reads it (<see cref="TownGame.TakesEscape"/>), and never
    /// in a walk's stand-in hub (it reads no key). The host opens its settings with Escape where this is false.
    /// </summary>
    // orig: Deep6Town_ (townhub.c), Deep6TownInn_ (pccreate.c); the hub's and the inn's loops read no Escape
    public bool ScreenTakesEscape => _saveLoad is not null || _seat.Question is not null || (_atHome && _home is { } home ? home.TakesEscape : _town is null);

    // every screen loop of the original reads the held keys (ProcessKeyboardIO_): the save screen (its name typed), a question, the town, the sheet; the
    // world loop reads them in its own turn (WorldLoopTurn)
    // Fixed (6.13): only the world's own loop reads them, so nothing moves behind a question, a book or a town's screen (a held key acts when it closes)
    private void ScreenLoopKeys(WalkCommands commands)
    {
        if (Rules.IsOn(Core.RuleSets.RuleSwitches.HeldKeysInWorldOnly))
        {
            return;
        }
        if (_saveLoad is not null || _seat.Question is not null || _atHome || _town is not null || _seat.Sheet is not null)
        {
            HeldKeyCommands(commands, typing: _saveLoad is not null);
        }
    }

    /// <summary>
    /// A level starts (a new game's first, a load, a level entered from a town): in time-phase when the settings ask for it, as the original's single
    /// play starts each level; else the fight clock goes on as it was. A segment change within a level is no start. Without options (a replay) nothing changes.
    /// </summary>
    // orig: InitSpoke_ (d6spoke.c); its single play branch is GameTime.StartTurnBased; the choice is ours (planned.md, "Time-phase by default")
    public void LevelStarts() => LevelStarts(null);

    // the start of the given level's world (null: the game's)
    private void LevelStarts(WalkWorld? world)
    {
        if (_options is { StartInTimePhase: true } && !(world ?? _world).InSession)      // a session is real time only (D11)
        {
            (world ?? _world).StartTurnBased();
        }
    }

    // a level's world after a load or an entry: the globals no load sets kept from the world before (WalkWorld.KeepAcrossTheLoad), then the level's start
    // orig: InitSpoke_ (d6spoke.c) runs after the load; see LevelStarts
    private void KeepAndStart(WalkWorld world, WalkWorld before)
    {
        world.KeepAcrossTheLoad(before);
        LevelStarts(world);
    }

    // the host's options set: on the world now (and every world built after), the keys' view distance kept when the book's slider did not move; the book's
    // slider that moved the distance of a walk under way sets the sky up afresh
    // orig: GraphicsOptions_Update_ (config.c): gViewDist, gSkyType -1 and gResetSkyFlag 1 when the slider moved
    private void UseOptions(RuleOptions? value)
    {
        var (before, distance) = (_options, _world.Sky.ViewDistance);
        _options = value is null ? null : Unmoved(before, value);
        Optioned(_world);
        if (before is not null && _world.Sky.ViewDistance != distance)
        {
            _world.ResetSky();
        }
    }

    // the options a host's settings give, with the view distance the keys left when the book's slider did not move (the slider the book showed is the
    // options' last ViewSlider): GraphicsOptions_Update_ sets gViewDist only when the slider moved
    // orig: GraphicsOptions_Update_ (config.c); gConSlider[6].val against s_lastGraphics.dist
    private static RuleOptions Unmoved(RuleOptions? before, RuleOptions after) =>
        before is not null && after.ViewSlider == before.ViewSlider && after.ViewSlider >= 0 ? after with { ViewDistance = before.ViewDistance } : after;
}
