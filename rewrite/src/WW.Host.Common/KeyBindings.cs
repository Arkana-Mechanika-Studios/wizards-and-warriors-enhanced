using WW.HostApi;
using WW.Runner.Menus;

namespace WW.Host.Common;

/// <summary>
/// The key map of the settings (<see cref="KeySettings"/>) by key names: each walking button and the menu's key. The names are the host's own spelling
/// (SDL's key names today), made one spelling by the host's <c>canonical</c> function: a name the host does not know is left out (and said once on the console).
/// The host asks by a pressed key's canonical name, or gives the test "is this key held" for the keys held now.
/// </summary>
// new: replaces the original's key bindings (cmd_bindings, filled by "bind" lines: KeyboardOptions_Update_, config.c) with our own map
internal sealed class KeyBindings
{
    // the walking buttons by the map's action names
    private static readonly IReadOnlyDictionary<string, WalkButtons> Buttons = new Dictionary<string, WalkButtons>
    {
        ["Forward"] = WalkButtons.Forward, ["Back"] = WalkButtons.Back, ["StepLeft"] = WalkButtons.StepLeft, ["StepRight"] = WalkButtons.StepRight,
        ["TurnLeft"] = WalkButtons.TurnLeft, ["TurnRight"] = WalkButtons.TurnRight, ["LookUp"] = WalkButtons.LookUp, ["LookDown"] = WalkButtons.LookDown,
        ["Run"] = WalkButtons.Run, ["Jump"] = WalkButtons.Jump,
    };

    // the mode hot keys by the map's action names
    private static readonly IReadOnlyDictionary<string, WalkHotKey> HotKeyActions = new Dictionary<string, WalkHotKey>
    {
        ["FightHotkey"] = WalkHotKey.Fight, ["MagicHotkey"] = WalkHotKey.Spell, ["StealHotkey"] = WalkHotKey.Thief, ["UseHotkey"] = WalkHotKey.Use,
        ["TalkHotkey"] = WalkHotKey.Talk, ["CarryHotkey"] = WalkHotKey.Carry, ["AutomapHotkey"] = WalkHotKey.Map,
    };

    // the key commands beyond the buttons by the map's action names: the pressed ones (once a press) and the held ones (while held); the map's
    // ViewResolution (the original's r, viewres) is bound to none: the product's renderer has no half-size view
    private static readonly IReadOnlyDictionary<string, WalkCommands> PressedActions = new Dictionary<string, WalkCommands>
    {
        ["Pause"] = WalkCommands.Pause, ["DialogWindow"] = WalkCommands.DialogWindow, ["Attack"] = WalkCommands.Attack,
    };

    private static readonly IReadOnlyDictionary<string, WalkCommands> HeldActions = new Dictionary<string, WalkCommands>
    {
        ["YAxisToggle"] = WalkCommands.YAxisHeld, ["ViewDistanceIn"] = WalkCommands.ViewDistanceIn, ["ViewDistanceOut"] = WalkCommands.ViewDistanceOut,
    };

    private readonly (WalkButtons Button, string Key)[] _walking;
    private readonly (WalkCommands Command, string Key)[] _heldCommands;
    private readonly Dictionary<string, WalkCommands> _pressedCommands = [];
    private readonly Dictionary<string, WalkHotKey> _hotKeys = [];
    private readonly HashSet<string> _disarm, _menu, _fightClock, _pass, _centerView, _override, _settings, _look;

    /// <summary>
    /// The bindings of a key map. <paramref name="canonical"/> gives a key name its one spelling, or null for a name the host does not know; without it the
    /// names stand as written.
    /// </summary>
    public KeyBindings(KeySettings keys, Func<string, string?>? canonical = null)
    {
        canonical ??= name => name;
        _walking = [.. Buttons.SelectMany(b => Names(keys.KeysOf(b.Key), canonical).Select(c => (b.Value, c)))];
        _heldCommands = [.. HeldActions.SelectMany(a => Names(keys.KeysOf(a.Key), canonical).Select(c => (a.Value, c)))];
        foreach (var (action, command) in PressedActions)
        {
            foreach (var name in Names(keys.KeysOf(action), canonical))
            {
                _pressedCommands[name] = _pressedCommands.GetValueOrDefault(name) | command;
            }
        }
        _disarm = [.. Names(keys.KeysOf("Disarm"), canonical)];
        _fightClock = [.. Names(keys.KeysOf("FightClock"), canonical)];
        _pass = [.. Names(keys.KeysOf("Pass"), canonical)];
        _centerView = [.. Names(keys.KeysOf("CenterView"), canonical)];
        _override = [.. Names(keys.KeysOf("SafemodeOverride"), canonical)];
        _menu = [.. Names(keys.KeysOf("Menu"), canonical)];
        _settings = [.. Chords(keys.KeysOf("Settings"), canonical)];
        _look = [.. Chords(keys.KeysOf("InterfaceLook"), canonical)];
        foreach (var (action, hotKey) in HotKeyActions)
        {
            foreach (var name in Names(keys.KeysOf(action), canonical))
            {
                _hotKeys[name] = hotKey;
            }
        }
    }

    /// <summary>The default map's bindings (the names as the settings write them).</summary>
    public static KeyBindings Default { get; } = new(new KeySettings());

    /// <summary>The walking buttons whose keys are held now; <paramref name="isHeld"/> asks the host about a key by its canonical name.</summary>
    public WalkButtons Held(Func<string, bool> isHeld)
    {
        var held = WalkButtons.None;
        foreach (var (button, key) in _walking)
        {
            if (isHeld(key))
            {
                held |= button;
            }
        }
        return held;
    }

    /// <summary>The held key commands whose keys are held now; <paramref name="isHeld"/> asks the host about a key by its canonical name.</summary>
    public WalkCommands HeldCommands(Func<string, bool> isHeld)
    {
        var held = WalkCommands.None;
        foreach (var (command, key) in _heldCommands)
        {
            if (isHeld(key))
            {
                held |= command;
            }
        }
        return held;
    }

    /// <summary>The key commands a press of the key gives (the pause, the dialog window, the attack), or none.</summary>
    public WalkCommands PressedCommands(string key) => _pressedCommands.GetValueOrDefault(key);

    /// <summary>The key disarms a trap.</summary>
    public bool Disarms(string key) => _disarm.Contains(key);

    /// <summary>The key switches the fight's clock (the original's t).</summary>
    public bool SwitchesFightClock(string key) => _fightClock.Contains(key);

    /// <summary>The key passes the steered member's turn (the original's space bar).</summary>
    public bool Passes(string key) => _pass.Contains(key);

    /// <summary>The key levels the view (the original's keypad 5).</summary>
    public bool CentersView(string key) => _centerView.Contains(key);

    /// <summary>A key of the safe mode's override (the original's Ctrl keys) is held now.</summary>
    public bool OverrideHeld(Func<string, bool> isHeld) => _override.Any(isHeld);

    /// <summary>The mode hot key a key is bound to, or <see cref="WalkHotKey.None"/>.</summary>
    public WalkHotKey HotKey(string key) => _hotKeys.GetValueOrDefault(key);

    /// <summary>The key opens the in-game menu.</summary>
    public bool OpensMenu(string key) => _menu.Contains(key);

    /// <summary>The chord (<see cref="KeySettings.Chord"/> of the modifiers held and the key's canonical name) opens the settings.</summary>
    public bool OpensSettings(string chord) => _settings.Contains(chord);

    /// <summary>The chord switches the interface look.</summary>
    public bool TogglesLook(string chord) => _look.Contains(chord);

    // the canonical names of chords (Alt+T): the key's canonical name after the modifiers; unknown keys are said and left out
    private static IEnumerable<string> Chords(IEnumerable<string> names, Func<string, string?> canonical)
    {
        foreach (var name in names)
        {
            var (ctrl, alt, key) = KeySettings.Split(name);
            foreach (var known in Names([key], canonical))
            {
                yield return KeySettings.Chord(ctrl, alt, known);
            }
        }
    }

    // the canonical names of key names; unknown names are said and left out
    private static IEnumerable<string> Names(IEnumerable<string> names, Func<string, string?> canonical)
    {
        foreach (var name in names)
        {
            if (canonical(name) is not { } key)
            {
                Console.WriteLine($"keys: no key named '{name}'; left out");
                continue;
            }
            yield return key;
        }
    }
}
