using WW.HostApi;
using WW.Runner.Menus;

namespace WW.Host.Common;

// The host's settings on every screen: the settings key (Alt-T) opens them over whatever is shown (the front end, the
// town's screens, a building, character creation, the load screen, the walk, a movie), Escape opens them where the original binds nothing to it, and the
// interface look key (Ctrl-F9) switches the look anywhere. While they are open nothing of the game turns (no frame, no screen's turn, no movie frame) and the
// screen stays under them, dimmed; closing them draws it again as it was and its own turns go on from there.
// new: no original counterpart; the original's options book opens from the hub's and the world's options balls only
internal sealed partial class MenuHost
{
    private IMarkSurface? _pausedUnder;                       // the picture the menus are drawn over (null: the plain menus' own screen)
    private Action<ICanvas>? _menuLayer;                      // the menus' layer over it as last drawn (what the marker draws over the paused picture)
    private ulong? _hashBefore;                               // the screen's hash when the settings opened over it, checked on its first picture after
    private bool _scriptSettings, _scriptLook, _scriptMenu;   // a script's settings key, look key and menu key, as the window's would be
    private bool _scriptEscape;                               // a script's Escape typed into the next screen's turn (with its menu key)
    private readonly Dictionary<long, string[]> _scriptedTurns = [];

    // the menu key of this turn: the window's or a script's
    private bool MenuAsked() => _window.TakeMenuAsked() | Take(ref _scriptMenu);

    private static bool Take(ref bool flag)
    {
        var was = flag;
        flag = false;
        return was;
    }

    // a script's keys for this turn (--menu-keys tN:... at a turn of the host's loop, or FRAME:... at a frame of the walk); "settings", "look" and "menu" are the
    // keys of those names, "escape" the menu key with Escape typed into the screen's next turn, the rest the menus' keys pressed one a turn. A walk's frame
    // whose keys start with none of those opens the in-game menu first, as before.
    private void ScriptTurn(long turn)
    {
        string[]? tokens = null;
        if (_scriptedTurns.Remove(turn, out var atTurn))
        {
            tokens = atTurn;
        }
        else if (_mode == Mode.Playing && _session is { } session && _scriptedMenus.Remove(session.Played, out var atFrame))
        {
            tokens = atFrame.Length > 0 && HostToken(atFrame[0]) ? atFrame : ["menu", .. atFrame];
        }
        foreach (var token in tokens ?? [])
        {
            switch (token)
            {
                case "settings":
                    _scriptSettings = true;
                    break;
                case "look":
                    _scriptLook = true;
                    break;
                case "menu":
                    _scriptMenu = true;
                    break;
                case "escape":
                    (_scriptMenu, _scriptEscape) = (true, true);
                    break;
                default:
                    _scriptedKeys.Enqueue(Enum.Parse<MenuKey>(token, ignoreCase: true));
                    break;
            }
        }
    }

    private static bool HostToken(string token) => token is "settings" or "look" or "menu" or "escape";

    // the settings key and the look key of this turn, before the mode's own turn: on every screen but the marker's note and the original's options book (the
    // book is a settings screen of its own, whose closing writes what it shows); while a key row waits for a key, the key is the row's
    private void PauseKeys()
    {
        var settings = _window.TakeSettingsAsked() | Take(ref _scriptSettings);
        var look = _window.TakeLookAsked() | Take(ref _scriptLook);
        if (!(settings || look) || _mode is Mode.Done or Mode.Marking || _settingsMenu is { Binding: not null })
        {
            return;
        }
        _window.TakeKeyName();                                // the chord's name is not a key for the screen (a movie leaves on any key)
        if (_mode == Mode.Options)
        {
            Say(_texts["menus.notice.optionsBookOpen"]);
            return;
        }
        if (look)
        {
            ToggleLook();
        }
        if (settings && _mode == Mode.Settings)
        {
            CloseSettings();
        }
        else if (settings)
        {
            OpenSettings();
        }
    }

    // the settings open over the mode shown; the game it paused waits under them
    private void OpenSettings()
    {
        _settings = _settings.AsPlayed(_session?.Game);      // the view distance and the y-axis as the keys left them
        // the game's own rules row while a walk is played (and not over a new game's town, which has no save yet)
        _settingsMenu = new SettingsMenu(_settings, _session?.Game, _texts)
        {
            Applied = Apply,
            RulesSwitched = preset => _recorder.Note("rules:" + preset),
            LanguageRow = _languages is { } languages ? SettingRows.LanguageRow(languages) : null,
        };
        _settingsPointer = null;
        _settingsFrom = _mode;
        if (_mode is not (Mode.GameMenu or Mode.MainMenu))
        {
            _pausedUnder = Surface();
            _hashBefore = ShownHash();
        }
        Console.WriteLine($"settings: open over {_pausedUnder?.ScreenName ?? _mode.ToString()} at turn {_turns}" + (_session is { } s && _settingsFrom == Mode.Playing ? $", frame {s.Played}" : "")
            + (_hashBefore is { } hash ? $" (screen hash {hash:X16})" : ""));
        Enter(Mode.Settings);
    }

    // the pointer moved over the settings: the row under it gives the line under the rows its explanation (a row's label, value or step buttons)
    private void HoverSettings((int X, int Y) pointer)
    {
        if (_settingsPointer == pointer)
        {
            return;
        }
        _settingsPointer = pointer;
        var (command, argument) = _frames.Pick(pointer.X, pointer.Y);
        _settingsMenu!.Hover(command is MenuCommand.Row or MenuCommand.Increase or MenuCommand.Decrease ? argument : null);
    }

    private (int X, int Y)? _settingsPointer;

    // the settings close (Back, Escape or their key again): the screen under them is drawn again as it was, and its mode goes on where it stopped (the walk's
    // clock and the screens' turn clock restarted, so the time they were open does not count)
    private void CloseSettings()
    {
        _settingsMenu = null;
        var back = _settingsFrom;
        Console.WriteLine($"settings: closed, back to {_pausedUnder?.ScreenName ?? back.ToString()}");
        if (back is Mode.GameMenu or Mode.MainMenu)
        {
            Enter(back);
            return;
        }
        DrawUnder(null);                                      // the screen's own placement and picture back, before its next turn reads the pointer
        _pausedUnder = null;
        if (back == Mode.Playing)
        {
            Resume();
            return;
        }
        _turnClock.Restart();
        Enter(back);
    }

    // the look key: the original's look, or back to the player's enhanced choices; applied live and written, said on the screen
    private void ToggleLook()
    {
        var toggled = _settings.AsPlayed(_session?.Game).LookToggled();
        ApplyLook(toggled);
        _settingsMenu?.LookChanged(toggled);
        Say(_texts.Of("menus.notice.lookSwitched", toggled.LookName(_texts)));
    }

    // a look applied: the settings written and the interface's drawing changed at once; nothing the rules read changes, so the walk is not told
    private void ApplyLook(GameSettings settings)
    {
        _settings = settings;
        _flow.Settings = Played(settings);
        SettingsFile.Write(_settingsPath, settings);
        foreach (var drawing in new[] { _menuDrawing, _session?.Drawing })
        {
            InterfaceSkin.Apply(drawing?.Skin, settings);
        }
        if (_session is not null)
        {
            _recorder.SettingsChanged(RecordedSettings());
        }
    }

    // a menu of ours over the paused picture (dimmed under it), or alone where nothing was paused (the plain main menu)
    private void ShowMenu(in ScreenFrame frame, string name, IReadOnlyDictionary<string, string>? tips = null)
    {
        if (_pausedUnder is null)
        {
            Show(_session?.Drawing ?? _menuDrawing, frame, name, _window.MousePixel);
            return;
        }
        _menuLayer = MenuLayer(_pausedUnder.Drawing.Skin, frame, tips);
        DrawUnder(_menuLayer);
    }

    // a menu's layer over a picture: the skin's menu over it, dimmed (with the menu's tooltips, R6), or the plain painter's
    private Action<ICanvas> MenuLayer(Ui.SkinPainter? skin, ScreenFrame shown, IReadOnlyDictionary<string, string>? tips)
    {
        var (cursor, values) = (_window.MousePixel, tips is { Count: > 0 } ? TipValues(tips) : null);
        return skin is null ? canvas => ScreenPainter.Paint(shown, canvas) : canvas => skin.MenuOver(shown, canvas, cursor, values);
    }

    // the paused picture drawn again with a layer over it (the walk keeps its pick for its next frame), the pointer off it
    private void DrawUnder(Action<ICanvas>? over)
    {
        if (_pausedUnder is WalkSession walk)
        {
            walk.DrawUnder(over);
        }
        else
        {
            _pausedUnder?.DrawAgain(WalkSession.OffPicture, over);
        }
    }

    // the drawing the menus' pointer is read through: the paused picture's (the menu placed over it last), else the menus' own
    private IWalkDrawing MenuDrawing => _pausedUnder?.Drawing ?? _session?.Drawing ?? _menuDrawing;

    // the hash of the screen the host last showed (a 2D screen outside the walk), or null (the walk, a movie): what the settings must leave as it was
    private ulong? ShownHash() => _pausedUnder is ScreenView && _shownMovie is null && _shownDrawing is not null ? ScreenHash(_shownFrame) : null;

    // the first picture of a screen after the settings closed over it: its hash beside the one it had when they opened (a scripted check reads the line)
    private void CheckReturn(in ScreenFrame frame)
    {
        if (_hashBefore is not { } before || _mode == Mode.Settings)
        {
            return;
        }
        _hashBefore = null;
        var after = ScreenHash(frame);
        Console.WriteLine($"settings: the screen after them: hash {after:X16}, {(after == before ? "as before" : "changed")}");
    }

    /// <summary>A 64-bit FNV-1a hash of a screen frame: its kind, picture set, picture, width, and each element with its text.</summary>
    internal static ulong ScreenHash(in ScreenFrame frame)
    {
        var hash = 14695981039346656037UL;
        void Add(long value)
        {
            for (var i = 0; i < 8; i++)
            {
                hash = (hash ^ (byte)(value >> (8 * i))) * 1099511628211UL;
            }
        }
        Add((long)frame.Kind);
        Add(frame.PictureSet);
        Add(frame.Picture);
        Add(frame.WideColumns);
        foreach (ref readonly var e in frame.ElementSpan)
        {
            Add(e.Command);
            Add(e.Argument);
            Add((long)e.Kind);
            Add(((long)e.Left << 48) | ((long)e.Top << 32) | ((long)e.Right << 16) | (long)(ushort)e.Bottom);
            Add(e.Pressed);
            Add(e.Variant);
            foreach (var c in frame.TextOf(e))
            {
                Add(c);
            }
        }
        return hash;
    }
}
