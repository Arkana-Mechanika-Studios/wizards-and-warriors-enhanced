using System.Globalization;
using WW.Content.Text;
using WW.Core.Screens;
using WW.Core.Sound;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;

namespace WW.Runner.Menus;

/// <summary>
/// The original's options book (<see cref="OptionsBook"/>) over the host's settings: the settings' values shown as the original's option sets, our own
/// settings the original lacks on a page of ours, and the settings changed when the book closes (<see cref="Settings"/>). The book's frames are
/// <see cref="ScreenKind.Options"/> (the page its picture set) or the reset's questions.
/// </summary>
// orig: ConFig_Display_ (config.c); ExecSystemOption_ (d6spoke.c) and the town hub's options ball open it; the settings file is ours
public sealed class OptionsScreen
{
    // the font of the drop lists' texts: gFont[3]
    private const string ListFont = "D6FNT40.FNT";

    // the key list's actions (gKeyList's index) by our key map's names; 11, 13 to 16 and 32 to 34 are not shown
    // orig: GetKeyField_, GetKeyFieldInverse_ (config.c); the product's own input names the keys (the original's key items' names)
    private static IReadOnlyDictionary<int, string> KeyActions { get; } = new Dictionary<int, string>
    {
        [0] = "Forward", [1] = "Back", [2] = "StepRight", [3] = "StepLeft", [4] = "TurnRight", [5] = "TurnLeft", [6] = "LookUp", [7] = "LookDown",
        [8] = "CenterView", [9] = "Run", [10] = "Jump", [12] = "SafemodeOverride", [17] = "Pause", [18] = "ViewDistanceIn", [19] = "ViewDistanceOut",
        [20] = "ViewResolution", [21] = "DialogWindow", [22] = "FightClock", [23] = "YAxisToggle", [24] = "Pass", [25] = "TalkHotkey", [26] = "FightHotkey",
        [27] = "MagicHotkey", [28] = "StealHotkey", [29] = "UseHotkey", [30] = "CarryHotkey", [31] = "AutomapHotkey",
    };

    // the original's key items' names (s_keyitems) of SDL's key names; a key not among them shows its SDL name in capitals (each a key of the table:
    // BookKeyName)
    // orig: _s_keyitems (config.c)
    private static IReadOnlyDictionary<string, string> OriginalKeyNames { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Left Shift"] = "LSHIFT", ["Right Shift"] = "RSHIFT", ["Return"] = "RETURN", ["Keypad Enter"] = "ENTER", ["PageUp"] = "PGUP", ["PageDown"] = "PGDN",
        ["Insert"] = "INS", ["Delete"] = "DEL", ["Keypad -"] = "SUBTRACT", ["Keypad +"] = "ADD", ["Keypad *"] = "MULTIPLY", ["Keypad ."] = "DECIMAL",
        ["Keypad /"] = "DIVIDE", ["Left Ctrl"] = "LCTRL", ["Right Ctrl"] = "RCTRL",
    };

    private readonly OptionsBook _book;
    private readonly GameSettings _settings;
    private readonly IReadOnlyList<Func<GameSettings, int, GameSettings>> _ours;
    private readonly IReadOnlyList<int> _opened;          // our rows' choices as the book opened
    private readonly SoundCues _sounds = new();
    private readonly SoundFrameBuffer _soundFrame = new();
    private readonly ScreenFrameBuffer _frame = new();

    /// <summary>
    /// The book over the settings and the game's files (its strings and its list font), at a page and a key screen; reset adventures offered or not; the
    /// page of ours in a translation's words (none: English), laid out for them by <paramref name="shownWidth"/>, a text's width as the host draws it in the
    /// pack's lettering (none: the original-style places, <see cref="OptionsBook.ShownWidth"/>).
    /// </summary>
    public OptionsScreen(GameSettings settings, IGameFiles files, int page, int keyScreen, bool canReset, MenuTexts? texts = null, Func<string, int>? shownWidth = null)
    {
        _settings = settings;
        var strings = TextReaders.ReadStrings(files.Read(TextReaders.StringFile));
        var font = files.Exists(ListFont) ? TextReaders.ReadFont(files.Read(ListFont), ListFont) : null;
        var t = texts ?? MenuTexts.English;
        var rows = OurRows(t);
        _ours = [.. rows.Select(r => r.Set)];
        _opened = [.. rows.Select(r => r.Get(settings))];
        _book = new OptionsBook(SetsOf(settings), SetsOf(new GameSettings()), [.. rows.Select(r => r.Row(settings))], strings, font is null ? null : new Func<string, int>(font.StrWidth),
            _sounds, page, keyScreen, canReset)
        {
            KeyName = name => BookKeyName(name, t),
            OurTitle = t["book.title"],
            ShownWidth = shownWidth,
        };
    }

    /// <summary>The prefix of a key box's key names in the table (<c>book.key.Keypad 8</c>, English <c>NUMPAD8</c>; in a pack <c>ww:book.key.keypad-8</c>).</summary>
    public const string KeyNamePrefix = "book.key.";

    // SDL's key names (KeyNames.All) by any spelling of theirs: a settings file may write "keypad 8"
    private static readonly IReadOnlyDictionary<string, string> KnownKeys = KeyNames.All.ToDictionary(n => n, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// A key's name in a key box in a translation's words: a key SDL names (<see cref="KeyNames.All"/>) by its key <c>book.key.SDLNAME</c>, whose English is
    /// the original's style (<c>NUMPAD8</c>, <c>LSHIFT</c>, <c>F1</c>); any other in capitals, as the original's style has it.
    /// </summary>
    public static string BookKeyName(string name, MenuTexts texts) =>
        KnownKeys.TryGetValue(name, out var known) ? texts[KeyNamePrefix + known] : OriginalKeyName(name);

    // a key's name as the original's key items call it: NUMPAD8 for SDL's "Keypad 8", LSHIFT for "Left Shift"; others in capitals
    private static string OriginalKeyName(string name) =>
        OriginalKeyNames.TryGetValue(name, out var original) ? original
        : name.StartsWith("Keypad ", StringComparison.OrdinalIgnoreCase) && name.Length == 8 && char.IsDigit(name[7]) ? "NUMPAD" + name[7]
        : name.ToUpperInvariant();

    /// <summary>The book is closed (the exit ball).</summary>
    public bool Closed => _book.Closed;

    /// <summary>The widest box the book can give a text of its drop lists or our page's labels (<see cref="OptionsBook.LargestBox"/>); null for another text.</summary>
    public int? LargestBox(string text) => _book.LargestBox(text);

    /// <summary>The page shown, and the key list's screen (the host keeps them for the next opening, as the original does).</summary>
    public (int Page, int KeyScreen) Place => (_book.Page, _book.KeyScreen);

    /// <summary>A key box waits for its key: the host gives the next key's name.</summary>
    public bool WaitsForKey => _book.Binding >= 0;

    /// <summary>Reset adventures was answered yes (once: reading clears it).</summary>
    public bool TakeReset()
    {
        var asked = _book.ResetAsked;
        _book.ResetAsked = false;
        return asked;
    }

    /// <summary>One turn: the cursor (640 x 480), the buttons, the key named (SDL's name) while a key box waits; the frame to draw.</summary>
    public ScreenFrame Turn(short x, short y, PointerButtons buttons, uint ms, string? keyName)
    {
        _book.Turn(new ScreenPointer(x, y, (ScreenButtons)(byte)buttons), (int)ms, keyName);
        // a yes/no request's frame carries picture set 0: its window with the inset (picture set 1 is the text request's)
        return _book.Request is null ? _frame.Frame(ScreenKind.Options, _book.Page, 0, _book.Layout.Elements) : _frame.Frame(ScreenKind.Request, 0, 0, _book.Layout.Elements);
    }

    /// <summary>The sound requests since the last call (the clicks, the questions' bells).</summary>
    public SoundFrame TakeSounds() => _soundFrame.Frame(_sounds.Take());

    /// <summary>The settings with the book's changes.</summary>
    public GameSettings Settings
    {
        get
        {
            var sets = _book.Sets;
            var g = sets.Graphics;
            var s = _settings with
            {
                Sound = _settings.Sound with { Volumes = [.. sets.Sound] },
                Graphics = new GraphicsSettings
                {
                    Level = g[OptionSets.Level], View = g[OptionSets.View], Driver = g[OptionSets.Driver], MipMaps = g[OptionSets.MipMaps], Lighting = g[OptionSets.Lighting],
                    MipDetail = g[OptionSets.MipDetail], PolygonDetail = g[OptionSets.PolygonDetail], TextureDetail = g[OptionSets.TextureDetail], Gamma = g[OptionSets.Gamma],
                },
                Gameplay = _settings.Gameplay with
                {
                    Preset = sets.Game[OptionSets.Preset], Encounters = sets.Game[OptionSets.Spawn], Difficulty = sets.Game[OptionSets.Difficulty],
                    SafeMode = sets.Game[OptionSets.SafeMode], MoveArrows = sets.Game[OptionSets.MoveArrows] != 0, HelpCursors = sets.Game[OptionSets.HelpCursors] != 0,
                    FightSpeed = sets.Game[OptionSets.GameSpeed], ViewDistance = g[OptionSets.Distance],
                },
                Mouse = _settings.Mouse with { SidewaysSteps = sets.MouseAxes[0] != 0, UpDownWalks = sets.MouseAxes[1] != 0 },
                Keys = KeysOf(_settings.Keys, sets),
            };
            // a row of ours sets its setting only when its choice was changed: a value between the book's choices (a sensitivity of 1.25, a brightness of 1.1
            // from our settings screen) stays as it is
            for (var r = 0; r < _ours.Count; r++)
            {
                if (_book.OurRows[r].Choice != _opened[r])
                {
                    s = _ours[r](s, _book.OurRows[r].Choice);
                }
            }
            return InterfaceLooks.Settle(s);           // the book's Interface, Town view or Side bands changed in the original's look: Custom
        }
    }

    // the settings as the original's option sets
    // orig: GraphicsOptions_SetToCurrent_, KeyboardOptions_SetToCurrent_ (config.c); the pages' choices from the sets in use
    private static OptionSets SetsOf(GameSettings s)
    {
        var g = s.Graphics;
        var p = s.Gameplay;
        var sets = new OptionSets
        {
            Sound = [.. s.Sound.Volumes],
            Graphics = [g.Level, g.View, g.Driver, g.MipMaps, g.Lighting, g.MipDetail, g.PolygonDetail, g.TextureDetail, g.Gamma, p.ViewDistance],
            Game = [p.Preset, p.Encounters, p.Difficulty, p.SafeMode, p.MoveArrows ? 1 : 0, p.HelpCursors ? 1 : 0, OptionSets.GameDefaults[1][6], p.FightSpeed],
            MouseAxes = [s.Mouse.SidewaysSteps ? 1 : 0, s.Mouse.UpDownWalks ? 1 : 0],
        };
        foreach (var (index, action) in KeyActions)
        {
            sets.Keys[index].AddRange(s.Keys.KeysOf(action).Take(2));
        }
        return sets;
    }

    // the key map with the book's actions' keys; a key the book gave an action is taken from our own actions (the disarming key, the menu's)
    private static KeySettings KeysOf(KeySettings keys, OptionSets sets)
    {
        var map = KeySettings.Actions.ToDictionary(a => a, a => (IReadOnlyList<string>)[.. keys.KeysOf(a)]);
        foreach (var (index, action) in KeyActions)
        {
            map[action] = [.. sets.Keys[index]];
        }
        var taken = KeyActions.Values.SelectMany(a => map[a]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var own in KeySettings.Actions.Except(KeyActions.Values))
        {
            map[own] = [.. map[own].Where(k => !taken.Contains(k))];
        }
        return keys with { Map = map };
    }

    // our page's rows: the product's settings the original lacks, as plain names; each with how it reads and how a choice sets it
    // new: a row of our own page
    private sealed record OurRow(string Label, IReadOnlyList<string> Choices, Func<GameSettings, int> Get, Func<GameSettings, int, GameSettings> Set, int Default)
    {
        public OptionsRow Row(GameSettings s) => new(Label, Choices, Get(s), Default);
    }

    private static float[] Brightness => [0.8f, 1.0f, 1.2f, 1.4f, 1.6f, 1.8f, 2.0f];
    private static float[] Sensitivity => [0.5f, 0.75f, 1f, 1.5f, 2f];

    // our page's words by key, with their English: its tab's title (OptionsBook.OurTitle's), the rows' labels (book.row.ID) and the choices that are words (book.value.ID.CHOICE)
    private static readonly IReadOnlyList<(string Key, string English)> Words =
    [
        ("book.title", "display"),
        ("book.row.windowSize", "Window size"), ("book.row.fullScreen", "Full screen"), ("book.row.verticalSync", "Vertical sync"),
        ("book.row.smoothing", "Smoothing"), ("book.row.renderer", "Renderer"), ("book.row.mouseLook", "Mouse look"), ("book.row.cardDriver", "Card driver"),
        ("book.row.brightness", "Brightness"), ("book.row.interface", "Interface"), ("book.row.townView", "Town view"), ("book.row.sideBands", "Side bands"),
        ("book.row.helpTexts", "Help texts"), ("book.row.helpDelay", "Help delay"), ("book.row.mouseSpeed", "Mouse speed"),
        ("book.value.renderer.gpu", "Graphics card"), ("book.value.renderer.cpu", "Software"),
        ("book.value.mouseLook.0", "Both buttons"), ("book.value.mouseLook.1", "Right button"), ("book.value.mouseLook.2", "Right, other"),
        ("book.value.cardDriver.automatic", GpuDrivers.Label("")),
        ("book.value.interface.sharp", "Sharp"), ("book.value.interface.smooth", "Smooth"), ("book.value.interface.integer", "Whole steps"),
        ("book.value.interface.fsr", "FSR"),
        ("book.value.townView.edges", "Panels at edges"), ("book.value.townView.original", "Original 4:3"),
        ("book.value.sideBands.blurred", "Blurred"), ("book.value.sideBands.black", "Black"),
    ];

    /// <summary>
    /// The translation's keys of the book (our page's words, and the key boxes' key names, <see cref="BookKeyName"/>), with their English
    /// (<see cref="MenuTexts.EnglishTable"/>).
    /// </summary>
    internal static IEnumerable<(string Key, string English)> Texts() => Words.Concat(KeyNames.All.Select(n => (KeyNamePrefix + n, OriginalKeyName(n))));

    // two columns of seven: the window, the drawing, the mouse's look button, the driver (left); the brightness, the interface, the town's view, the side
    // bands, the help texts, the mouse's speed (right); the labels and the words in a translation's
    private static List<OurRow> OurRows(MenuTexts t)
    {
        var d = new GameSettings();
        var sizes = SettingRows.Sizes;
        string[] offOn = [t["settings.value.optionOff"], t["settings.value.optionOn"]];
        static string Number(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        int Index<T>(IReadOnlyList<T> list, T value) => Math.Max(0, list.ToList().IndexOf(value));
        int Nearest(float[] list, float value) => Array.IndexOf(list, list.MinBy(v => Math.Abs(v - value)));
        string[] Choices(string id, IEnumerable<string> values) => [.. values.Select(v => t[$"book.value.{id}.{v}"])];
        List<OurRow> rows =
        [
            new(t["book.row.windowSize"], [.. sizes.Select(z => t.Of("settings.value.size", Number(z.Width), Number(z.Height)))], s => Index(sizes, (s.Display.Width, s.Display.Height)),
                (s, c) => s with { Display = s.Display with { Width = sizes[c].Width, Height = sizes[c].Height } }, 0),
            new(t["book.row.fullScreen"], offOn, s => s.Display.Fullscreen ? 1 : 0, (s, c) => s with { Display = s.Display with { Fullscreen = c == 1 } }, 0),
            new(t["book.row.verticalSync"], offOn, s => s.Display.Vsync ? 1 : 0, (s, c) => s with { Display = s.Display with { Vsync = c == 1 } }, 0),
            new(t["book.row.smoothing"], [.. DisplaySettings.SampleCounts.Select(n => n == 1 ? offOn[0] : t.Of("settings.value.times", Number(n)))], s => Index(DisplaySettings.SampleCounts, s.Display.Msaa),
                (s, c) => s with { Display = s.Display with { Msaa = DisplaySettings.SampleCounts[c] } }, 0),
            new(t["book.row.renderer"], Choices("renderer", DisplaySettings.Renderers), s => s.Display.Renderer == "cpu" ? 1 : 0,
                (s, c) => s with { Display = s.Display with { Renderer = DisplaySettings.Renderers[c] } }, 0),
            new(t["book.row.mouseLook"], Choices("mouseLook", ["0", "1", "2"]), s => s.Mouse.LookButton, (s, c) => s with { Mouse = s.Mouse with { LookButton = c } }, 0),
            new(t["book.row.cardDriver"], [.. DisplaySettings.Drivers.Select(v => v.Length == 0 ? t["book.value.cardDriver.automatic"] : GpuDrivers.Label(v))],
                s => Index(DisplaySettings.Drivers, s.Display.GpuDriver), (s, c) => s with { Display = s.Display with { GpuDriver = DisplaySettings.Drivers[c] } }, 0),
            new(t["book.row.brightness"], [.. Brightness.Select(b => b.ToString("0.0", CultureInfo.InvariantCulture))], s => Nearest(Brightness, s.Display.Gamma),
                (s, c) => s with { Display = s.Display with { Gamma = Brightness[c] } }, 0),
            new(t["book.row.interface"], Choices("interface", DisplaySettings.UiScalings), s => Index(DisplaySettings.UiScalings, s.Display.UiScaling),
                (s, c) => s with { Display = s.Display with { UiScaling = DisplaySettings.UiScalings[c] } }, 0),
            new(t["book.row.townView"], Choices("townView", DisplaySettings.TownViews), s => Index(DisplaySettings.TownViews, s.Display.TownView),
                (s, c) => s with { Display = s.Display with { TownView = DisplaySettings.TownViews[c] } }, 0),
            new(t["book.row.sideBands"], Choices("sideBands", DisplaySettings.SideBandFills), s => Index(DisplaySettings.SideBandFills, s.Display.SideBands),
                (s, c) => s with { Display = s.Display with { SideBands = DisplaySettings.SideBandFills[c] } }, 0),
            new(t["book.row.helpTexts"], offOn, s => s.Interface.Tooltips ? 1 : 0, (s, c) => s with { Interface = s.Interface with { Tooltips = c == 1 } }, 0),
            new(t["book.row.helpDelay"], [.. InterfaceSettings.Delays.Select(ms => t.Of("settings.value.milliseconds", ms.ToString(CultureInfo.InvariantCulture)))],
                s => Index(InterfaceSettings.Delays, s.Interface.TooltipDelay), (s, c) => s with { Interface = s.Interface with { TooltipDelay = InterfaceSettings.Delays[c] } }, 0),
            new(t["book.row.mouseSpeed"], [.. Sensitivity.Select(v => v.ToString("0.##", CultureInfo.InvariantCulture))], s => Nearest(Sensitivity, s.Mouse.Sensitivity),
                (s, c) => s with { Mouse = s.Mouse with { Sensitivity = Sensitivity[c] } }, 0),
        ];
        // each row's default: the default settings' choice
        return [.. rows.Select(r => r with { Default = r.Get(d) })];
    }
}
