using WW.Core.PartyMovement;
using WW.Core.Composition;
using WW.Core.RuleSets;

namespace WW.Runner.Menus;

/// <summary>
/// The host's settings: plain data with defaults, kept in a settings file by the host and edited by the settings menu.
/// Display, camera, keys and sound are this platform's own; the gameplay values and the mouse's look button, axes and dead zone are the original's options, with the
/// original's values and defaults, which the rules read (<see cref="RuleOptions"/>).
/// </summary>
// new: replaces the original's option sets and their file gameopt.dat (ConfigOptions_Load_, ConfigOptions_Write_, config.c) with our own
public sealed record GameSettings
{
    /// <summary>The window and the drawing.</summary>
    public DisplaySettings Display { get; init; } = new();

    /// <summary>The debug camera and the tactical pick.</summary>
    public CameraSettings Camera { get; init; } = new();

    /// <summary>The mouse.</summary>
    public MouseSettings Mouse { get; init; } = new();

    /// <summary>The keys of the walk.</summary>
    public KeySettings Keys { get; init; } = new();

    /// <summary>The original's options that rules read.</summary>
    public GameplaySettings Gameplay { get; init; } = new();

    /// <summary>The volumes the host plays the sounds and the music at.</summary>
    public SoundSettings Sound { get; init; } = new();

    /// <summary>Where the game's files, the saves and the new game's start are.</summary>
    public PathSettings Paths { get; init; } = new();

    /// <summary>The interface's help: the tooltips.</summary>
    public InterfaceSettings Interface { get; init; } = new();

    /// <summary>The original's graphics page's choices (kept; our renderer draws its own way).</summary>
    public GraphicsSettings Graphics { get; init; } = new();

    /// <summary>The language pack and the mods of new games (<c>packs</c> in the file).</summary>
    public PackSettings Packs { get; init; } = new();

    /// <summary>
    /// The rules of new games (<c>rules</c> in the file): <c>"fixed"</c> (the default) or <c>"classic"</c> (<see cref="RulePresets"/>). A saved game keeps the rules
    /// it was started with whatever this says.
    /// </summary>
    public string Rules { get; init; } = RulePresets.Name(RulePresets.ForNewGames);

    /// <summary>The rules a new game starts with: the preset <see cref="Rules"/> names.</summary>
    public GameRules RulesForNewGames() => GameRules.Of(RulePresets.Parse(Rules) ?? RulePresets.ForNewGames);

    /// <summary>The settings with every value in its range: a value out of range or unknown is replaced by its default, and named in <paramref name="problems"/>.</summary>
    public GameSettings Validated(out IReadOnlyList<string> problems)
    {
        var found = new List<string>();
        var valid = this with
        {
            Display = Display.Validated(found),
            Camera = Camera.Validated(found),
            Mouse = Mouse.Validated(found),
            Keys = Keys.Validated(found),
            Gameplay = Gameplay.Validated(found),
            Sound = Sound.Validated(found),
            Paths = Paths ?? new PathSettings(),
            Interface = (Interface ?? new InterfaceSettings()).Validated(found),
            Graphics = (Graphics ?? new GraphicsSettings()).Validated(found),
            Packs = (Packs ?? new PackSettings()).Validated(found),
            Rules = OneOf(Rules, [.. RulePresets.Offered.Select(RulePresets.Name)], RulePresets.Name(RulePresets.ForNewGames), "rules", found),
        };
        problems = found;
        return InterfaceLooks.Settle(valid);         // a look that says "original" while a part was changed by hand reads "custom"
    }

    /// <summary>The settings with the interface look switched: to the original's when it is not exactly that, else back to the player's enhanced choices.</summary>
    public GameSettings LookToggled() => InterfaceLooks.Toggled(this);

    /// <summary>The interface look's name as the settings menu shows it (Enhanced, Original, Custom).</summary>
    public string LookName(MenuTexts? texts = null) => (texts ?? MenuTexts.English)[$"settings.value.interfaceLook.{Display.InterfaceLook}"];

    /// <summary>
    /// The settings a scripted run plays with (a playthrough, a key or click script): the mouse's sensitivity and inversion are the original's (1, off), so a
    /// script's mouse motion moves the look as it did when the script was made, whatever the player chose; a new game plays Classic, as the original whose
    /// recordings the scripts follow, with no pack; levels start in real time, as the scripts were recorded; everything else is kept.
    /// </summary>
    public GameSettings ForScriptedRun() => this with { Mouse = Mouse with { Sensitivity = 1f, InvertUpDown = false }, Rules = RulePresets.Name(RulePreset.Classic),
        Packs = new PackSettings(), Gameplay = Gameplay with { StartInTimePhase = false } };

    /// <summary>The rule inputs these settings choose, for the walk.</summary>
    public RuleOptions RuleInputs() => new(Gameplay.Encounters, Gameplay.Difficulty, RuleOptions.SafeModeOf(Gameplay.SafeMode), RuleOptions.ViewDistanceOf(Gameplay.ViewDistance),
        RuleOptions.PhaseClockOf(Gameplay.FightSpeed),
        Mouse.Options()) { MoveArrows = Gameplay.MoveArrows, ViewSlider = Gameplay.ViewDistance, StartInTimePhase = Gameplay.StartInTimePhase };

    // a whole number in its range, or the default and a problem
    internal static int Within(int value, int least, int most, int fallback, string name, List<string> problems)
    {
        if (value >= least && value <= most)
        {
            return value;
        }
        problems.Add($"{name} {value} is not in {least} to {most}: {fallback} is used");
        return fallback;
    }

    // a value replaced by its default, the problem named
    internal static T Replaced<T>(List<string> problems, string text, T fallback)
    {
        problems.Add(text);
        return fallback;
    }

    // one of the named choices (case ignored), or the default and a problem
    internal static string OneOf(string? value, IReadOnlyList<string> choices, string fallback, string name, List<string> problems)
    {
        if (choices.FirstOrDefault(c => string.Equals(c, value, StringComparison.OrdinalIgnoreCase)) is { } choice)
        {
            return choice;
        }
        problems.Add($"{name} '{value}' is not one of {string.Join(", ", choices)}: '{fallback}' is used");
        return fallback;
    }
}

/// <summary>The interface's help, our own platform's: an element's name in a tooltip when the pointer rests on it.</summary>
// new: no original counterpart as a setting (the original shows its button tags at once, always: SB_SetTag_, shopball.c)
public sealed record InterfaceSettings
{
    /// <summary>The delays a tooltip may wait, in milliseconds.</summary>
    public static IReadOnlyList<int> Delays { get; } = [0, 250, 500, 1000];

    /// <summary>Tooltips are shown.</summary>
    public bool Tooltips { get; init; } = true;

    /// <summary>How long the pointer rests before the tooltip shows (<see cref="Delays"/>).</summary>
    public int TooltipDelay { get; init; } = 500;

    internal InterfaceSettings Validated(List<string> problems)
    {
        var d = new InterfaceSettings();
        return this with
        {
            TooltipDelay = Delays.Contains(TooltipDelay) ? TooltipDelay
                : GameSettings.Replaced(problems, $"tooltip delay {TooltipDelay} is not one of 0, 250, 500, 1000: {d.TooltipDelay} is used", d.TooltipDelay),
        };
    }
}

/// <summary>The window and the drawing: our own platform's.</summary>
// new: replaces the original's graphics options (GraphicsOptions_Update_, config.c: the driver, the resolution, the detail, the mip maps, the gamma), which are its DirectDraw's
public sealed record DisplaySettings
{
    /// <summary>The GPU drivers SDL can be asked for on this system (<see cref="GpuDrivers.On"/>: Direct3D 12 on Windows only); empty: SDL's choice (Vulkan where it runs).</summary>
    public static IReadOnlyList<string> Drivers { get; } = GpuDrivers.On(OperatingSystem.IsWindows());

    /// <summary>The renderers: our GPU renderer, or the software renderer.</summary>
    public static IReadOnlyList<string> Renderers { get; } = ["gpu", "cpu"];

    /// <summary>
    /// How the game's 640 x 480 interface is scaled to the window: to fit, sharp-bilinear (whole steps with the nearest texel, the rest bilinear); to fit,
    /// bilinear; by whole numbers; to fit through AMD's FSR 1 (on the GPU; the software renderer draws it sharp).
    /// </summary>
    public static IReadOnlyList<string> UiScalings { get; } = ["sharp", "smooth", "integer", "fsr"];

    /// <summary>The samples a pixel the GPU renderer may take.</summary>
    public static IReadOnlyList<int> SampleCounts { get; } = [1, 2, 4, 8];

    /// <summary>The town's hub in a window wider than 4:3: its panels at the window's edges with the original's frame between them, or the original's 4:3.</summary>
    public static IReadOnlyList<string> TownViews { get; } = ["edges", "original"];

    /// <summary>What fills the window's sides beside a 4:3 screen: the screen's own picture enlarged, blurred and darkened, or black.</summary>
    public static IReadOnlyList<string> SideBandFills { get; } = ["blurred", "black"];

    /// <summary>The interface text's letterings a settings file may say.</summary>
    public static IReadOnlyList<string> Texts { get; } = ["hd", "hdOriginal", "original"];

    /// <summary>The window's width.</summary>
    public int Width { get; init; } = 1280;

    /// <summary>The window's height.</summary>
    public int Height { get; init; } = 720;

    /// <summary>The window covers the display.</summary>
    public bool Fullscreen { get; init; }

    /// <summary>The picture waits for the display's refresh.</summary>
    public bool Vsync { get; init; } = true;

    /// <summary>The GPU renderer's samples a pixel.</summary>
    public int Msaa { get; init; } = 4;

    /// <summary>The GPU driver (<see cref="Drivers"/>).</summary>
    public string GpuDriver { get; init; } = "";

    /// <summary>The renderer (<see cref="Renderers"/>).</summary>
    public string Renderer { get; init; } = "gpu";

    /// <summary>The picture's gamma (1 draws the files' colours as they are). 1 by default, as the original's brightness slider (g_GammaVal) is 0 in all its presets;
    /// it was 1.2 while our shading washed the colours out (see renderer.md, Sky 1).</summary>
    public float Gamma { get; init; } = 1f;

    /// <summary>The interface's scaling (<see cref="UiScalings"/>). Sharp by default (the user, 2026-12-06): the original's 640 x 480 interface fills the window's
    /// height at any size as smooth did (smooth's default, 2026-11-28: whole steps are 1x below 960 pixels high) but stays crisp; a settings file that says
    /// "smooth" keeps smooth (no migration).</summary>
    public string UiScaling { get; init; } = "sharp";

    /// <summary>
    /// The town's view (<see cref="TownViews"/>): the panels at the window's edges by default; our own deviation (the user's choice of 2026-11-29; the
    /// rules stay the original's).
    /// </summary>
    public string TownView { get; init; } = "edges";

    /// <summary>The sides beside a 4:3 screen (<see cref="SideBandFills"/>).</summary>
    public string SideBands { get; init; } = "blurred";

    /// <summary>
    /// The interface text's lettering (<see cref="Texts"/>): <c>"hd"</c> (drawn afresh at the window's resolution in EB Garamond, in the original's places,
    /// colours and sizes; the default, the user's decision of 2026-12-06), <c>"hdOriginal"</c> (the player's own bitmap glyphs smoothed at the window's
    /// resolution: the original look's) or <c>"original"</c> (the bitmap glyphs scaled as the interface's pictures).
    /// </summary>
    public string Text { get; init; } = "hd";

    /// <summary>
    /// The interface's look (<see cref="InterfaceLooks"/>): <c>"enhanced"</c> (the player's own choices of the parts, the default), <c>"original"</c> (each part
    /// set to the original's) or <c>"custom"</c> (the original's, then a part changed).
    /// </summary>
    public string InterfaceLook { get; init; } = InterfaceLooks.Enhanced;

    /// <summary>
    /// The player's enhanced choices of the look's parts (a part's name to its value), kept while the look is the original's or custom so that Enhanced brings
    /// them back; empty while the look is enhanced (the parts' own values are the choices then).
    /// </summary>
    public IReadOnlyDictionary<string, string> EnhancedLook { get; init; } = new Dictionary<string, string>();

    internal DisplaySettings Validated(List<string> problems)
    {
        var d = new DisplaySettings();
        return this with
        {
            Width = GameSettings.Within(Width, 320, 7680, d.Width, "display width", problems),
            Height = GameSettings.Within(Height, 240, 4320, d.Height, "display height", problems),
            Msaa = SampleCounts.Contains(Msaa) ? Msaa : GameSettings.Replaced(problems, $"msaa {Msaa} is not one of 1, 2, 4, 8: {d.Msaa} is used", d.Msaa),
            GpuDriver = GameSettings.OneOf(GpuDriver ?? "", Drivers, d.GpuDriver, "gpu driver", problems),
            Renderer = GameSettings.OneOf(Renderer, Renderers, d.Renderer, "renderer", problems),
            Gamma = Gamma is >= 0.5f and <= 3f ? Gamma : GameSettings.Replaced(problems, $"gamma {Gamma} is not in 0.5 to 3: {d.Gamma} is used", d.Gamma),
            UiScaling = GameSettings.OneOf(UiScaling == "xbrz" ? d.UiScaling : UiScaling, UiScalings, d.UiScaling, "interface scaling", problems),  // "xbrz" (dropped before 0.9.0 for its licence, 2026-12-07) loads as the default, silently
            TownView = GameSettings.OneOf(TownView, TownViews, d.TownView, "town view", problems),
            SideBands = GameSettings.OneOf(SideBands, SideBandFills, d.SideBands, "side bands", problems),
            Text = GameSettings.OneOf(Text, Texts, d.Text, "interface text", problems),
            InterfaceLook = GameSettings.OneOf(InterfaceLook, InterfaceLooks.Looks, d.InterfaceLook, "interface look", problems),
            EnhancedLook = InterfaceLooks.ValidatedChoices(EnhancedLook, problems),
        };
    }
}

/// <summary>
/// The mouse: the look's button, the axes and the dead zone are the original's options (<see cref="MouseOptions"/>); the sensitivity and the inversion are ours, on
/// the host's mouse motion where the original scales it.
/// </summary>
// orig: _gMouseConfigType (mouse.c), _g_mouse_X_axis, _g_mouse_Y_axis (config.c)
// orig: KeyboardOptions_Update_ (config.c); sets the axes
public sealed record MouseSettings
{
    /// <summary>The look's button choices (<c>gMouseConfigType</c>): 0 the left looks and the right looks and walks, 1 and 2 the right looks.</summary>
    public const int LookButtons = 3;

    /// <summary>The dead zones: the original code's 4, the GOG edition's 0 (its patch removes it).</summary>
    public static IReadOnlyList<int> DeadZones { get; } = [0, 4];

    /// <summary>Which buttons look (<c>gMouseConfigType</c>, 0 to 2).</summary>
    public int LookButton { get; init; }

    /// <summary>The up-down motion's dead zone: 0 (GOG, the user's game) or 4 (the original code).</summary>
    public int DeadZone { get; init; }

    /// <summary>The sideways motion steps sideways instead of turning (<c>g_mouse_X_axis</c>).</summary>
    public bool SidewaysSteps { get; init; }

    /// <summary>The up-down motion walks instead of tilting the view (<c>g_mouse_Y_axis</c>).</summary>
    public bool UpDownWalks { get; init; }

    /// <summary>
    /// Our factor on the host's mouse motion (the original has none), 0.25 to 3: the look's turn, step and steady-mode scales are multiplied by it
    /// (<c>MouseLook.Look</c>), in every host (the SDL host's GPU and software drawing alike); 1 is the original's. A scripted run keeps 1
    /// (<see cref="GameSettings.ForScriptedRun"/>).
    /// </summary>
    public float Sensitivity { get; init; } = 1f;

    /// <summary>Our inversion of the up-down motion (the original has none): its sign turned before the dead zone. A scripted run keeps it off.</summary>
    public bool InvertUpDown { get; init; }

    /// <summary>The original's mouse options these choose (the smoothing, the steady mode and the left button while looking stay the original's).</summary>
    public MouseOptions Options() => new(TurnsWithX: SidewaysSteps ? 1 : 0, TurnsWithY: UpDownWalks ? 1 : 0, ButtonUse: LookButton, DeadZone: DeadZone,
        Sensitivity: Sensitivity, InvertUpDown: InvertUpDown);

    internal MouseSettings Validated(List<string> problems) => this with
    {
        LookButton = GameSettings.Within(LookButton, 0, LookButtons - 1, 0, "mouse look button", problems),
        DeadZone = DeadZones.Contains(DeadZone) ? DeadZone : GameSettings.Replaced(problems, $"mouse dead zone {DeadZone} is not 0 or 4: 0 is used", 0),
        Sensitivity = Sensitivity is >= SettingRows.LeastSensitivity and <= SettingRows.MostSensitivity ? Sensitivity
            : GameSettings.Replaced(problems, $"mouse sensitivity {Sensitivity} is not in 0.25 to 3: 1 is used", 1f),
    };
}

/// <summary>The walk's keys as data: each action and the keys bound to it, by SDL's key names (a host of another kind maps the names its own way).</summary>
// new: replaces the original's key bindings (KeyboardOptions_SetDefaults_, KeyboardOptions_Update_, config.c, and autoexec.kbd's "bind" lines) with our own map
public sealed record KeySettings
{
    /// <summary>The actions, in the menu's order.</summary>
    public static IReadOnlyList<string> Actions { get; } =
    [
        "Forward", "Back", "StepLeft", "StepRight", "TurnLeft", "TurnRight", "LookUp", "LookDown", "Run", "Jump", "Pass", "FightClock", "Disarm", "Menu",
        "CenterView", "SafemodeOverride", "ViewDistanceIn", "ViewDistanceOut", "ViewResolution", "YAxisToggle", "Pause", "DialogWindow", "TalkHotkey",
        "FightHotkey", "Attack", "MagicHotkey", "StealHotkey", "UseHotkey", "CarryHotkey", "AutomapHotkey", "Settings", "InterfaceLook",
    ];

    /// <summary>
    /// The actions whose keys may be chords (<c>Alt+T</c>, <c>Ctrl+F9</c>): the program's own keys that work on every screen. A chord's key is taken by them alone
    /// (not typed, not the walk's); every other action binds a key without its modifiers.
    /// </summary>
    public static IReadOnlyList<string> ChordActions { get; } = ["Settings", "InterfaceLook"];

    /// <summary>A chord's name: the modifiers held (<c>Ctrl+</c>, <c>Alt+</c>, in that order) before the key's name; the key alone without them.</summary>
    public static string Chord(bool ctrl, bool alt, string key) => (ctrl ? CtrlPrefix : "") + (alt ? AltPrefix : "") + key;

    /// <summary>A key name's modifiers and key (<c>Alt+T</c>: Alt and T; <c>Keypad +</c>: none and itself).</summary>
    public static (bool Ctrl, bool Alt, string Key) Split(string name)
    {
        var (ctrl, alt) = (false, false);
        while (true)
        {
            if (name.StartsWith(CtrlPrefix, StringComparison.OrdinalIgnoreCase) && name.Length > CtrlPrefix.Length)
            {
                (ctrl, name) = (true, name[CtrlPrefix.Length..]);
            }
            else if (name.StartsWith(AltPrefix, StringComparison.OrdinalIgnoreCase) && name.Length > AltPrefix.Length)
            {
                (alt, name) = (true, name[AltPrefix.Length..]);
            }
            else
            {
                return (ctrl, alt, name);
            }
        }
    }

    /// <summary>A key name without its modifiers (what an action that takes no chord binds).</summary>
    public static string Bare(string name) => Split(name).Key;

    private const string CtrlPrefix = "Ctrl+", AltPrefix = "Alt+";

    /// <summary>
    /// The default map: the original's default bindings (<c>+forward</c>, <c>+back</c>, <c>+moveleft</c>, <c>+moveright</c>, <c>+lookleft</c>,
    /// <c>+lookright</c>, <c>+lookup</c>, <c>+lookdown</c>, <c>+run</c>, <c>+jump</c>, <c>pass</c>, <c>realtime_turnbase</c>, <c>centerview</c>,
    /// <c>+safemode_override</c>, <c>pause</c>, <c>wizardeye</c> (the dialog window's key: <c>DialogWindow</c>), <c>+Y_axis_toggle</c>, <c>+viewdistin</c>,
    /// <c>+viewdistout</c>, <c>viewres</c> and the hot keys), by SDL's key names; Escape for the menu, and the disarming key on X, which the original
    /// leaves unbound. <c>ViewResolution</c> is kept for the options book's key page and read by no code: the original's r halves the software renderer's
    /// view, which the product's renderer does not have.
    /// </summary>
    // orig: KeyboardOptions_SetDefaults_ (config.c); its "bind" lines, the same as default.kbd's
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Defaults { get; } = new Dictionary<string, IReadOnlyList<string>>
    {
        ["Forward"] = ["Keypad 8", "Up"],
        ["Back"] = ["Keypad 2", "Down"],
        ["StepLeft"] = ["Left", "Keypad 7"],
        ["StepRight"] = ["Right", "Keypad 1"],
        ["TurnLeft"] = ["Keypad 4"],
        ["TurnRight"] = ["Keypad 6"],
        ["LookUp"] = ["PageUp", "Keypad 9"],
        ["LookDown"] = ["PageDown", "Keypad 3"],
        ["Run"] = ["Left Shift", "Right Shift"],
        ["Jump"] = ["Keypad 0"],
        ["Pass"] = ["Space"],
        ["FightClock"] = ["T"],
        ["Disarm"] = ["X"],
        ["Menu"] = ["Escape"],
        ["CenterView"] = ["Keypad 5"],
        ["SafemodeOverride"] = ["Left Ctrl", "Right Ctrl"],
        ["ViewDistanceIn"] = ["Keypad -"],
        ["ViewDistanceOut"] = ["Keypad +"],
        ["ViewResolution"] = ["R"],
        ["YAxisToggle"] = ["Tab"],
        ["Pause"] = ["P"],
        ["DialogWindow"] = ["W"],
        ["TalkHotkey"] = ["Return"],
        ["FightHotkey"] = ["F1"],
        ["MagicHotkey"] = ["F2"],
        ["StealHotkey"] = ["F3"],
        ["UseHotkey"] = ["F4"],
        ["CarryHotkey"] = ["F5"],
        ["AutomapHotkey"] = ["F6"],
        // new: the program's own keys on every screen: the settings (Darklands Restoration's Alt-T) and the interface look's switch (beside the report tools'
        // Ctrl-F10 to F12), and the attack key; the original binds no Alt chord, nothing from F7 to F12 and nothing to F (KeyboardOptions_SetDefaults_)
        ["Settings"] = ["Alt+T"],
        ["InterfaceLook"] = ["Ctrl+F9"], ["Attack"] = ["F"],
    };

    /// <summary>Each action's keys; an action missing here takes its default keys.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Map { get; init; } = Defaults;

    /// <summary>The keys of an action (its defaults where the map lacks it).</summary>
    public IReadOnlyList<string> KeysOf(string action) => Map.TryGetValue(action, out var keys) ? keys : Defaults.GetValueOrDefault(action, []);

    /// <summary>The map with <paramref name="action"/> bound to <paramref name="key"/> alone, the key taken from any other action that had it.</summary>
    public KeySettings Bound(string action, string key)
    {
        var map = Actions.ToDictionary(a => a, a => (IReadOnlyList<string>)[.. KeysOf(a).Where(k => !string.Equals(k, key, StringComparison.OrdinalIgnoreCase))]);
        map[action] = [key];
        return this with { Map = map };
    }

    // the earlier names of actions in saved maps: TextWindow is the dialog window's key (the original's wizardeye)
    private static readonly IReadOnlyDictionary<string, string> Renamed = new Dictionary<string, string> { ["TextWindow"] = "DialogWindow" };

    internal KeySettings Validated(List<string> problems)
    {
        var map = new Dictionary<string, IReadOnlyList<string>>();
        // a saved map's earlier action names read as the new ones (a key bound under the old name is kept)
        var saved = Map is null ? null : Map.Where(e => !Renamed.ContainsKey(e.Key) || !Map.ContainsKey(Renamed[e.Key]))
            .ToDictionary(e => Renamed.GetValueOrDefault(e.Key, e.Key), e => e.Value);
        foreach (var action in Actions)
        {
            map[action] = saved is not null && saved.TryGetValue(action, out var keys) && keys is not null ? [.. keys.Where(k => !string.IsNullOrWhiteSpace(k))] : Defaults[action];
        }
        // an action a saved map lacks takes its defaults, less the keys another action of the map already has (a map saved before the fight
        // clock had the disarming key on T)
        foreach (var action in Actions.Where(a => saved is null || !saved.ContainsKey(a)))
        {
            var taken = Actions.Where(a => a != action).SelectMany(a => map[a]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var key in map[action].Where(taken.Contains))
            {
                problems.Add($"key {key} of '{action}' is bound to another action: left out");
            }
            map[action] = [.. map[action].Where(k => !taken.Contains(k))];
        }
        foreach (var unknown in (saved ?? Defaults).Keys.Except(Actions))
        {
            problems.Add($"key action '{unknown}' is not known: left out");
        }
        if (map["Menu"].Count == 0)
        {
            problems.Add("the menu has no key: Escape is used");
            map["Menu"] = Defaults["Menu"];
        }
        return this with { Map = map };
    }
}

/// <summary>
/// The original's game options (its options screen's game page), by the values the screen chooses; the defaults are the original's Medium set (the values it takes when
/// gameopt.dat is absent). Encounters, difficulty, safe mode, view distance, the move arrows and the fight speed (the phase clock) are rule inputs the walk reads
/// (<see cref="RuleOptions"/>, set on the world by <c>WalkWorld.UseOptions</c>; the difficulty also reaches the creatures a level makes, <c>StartingGame.Difficulty</c>).
/// The help cursors are stored and read by no code of the original either (renderer.md): the pointer's shape is the host's.
/// </summary>
// orig: GameOptions_Update_, GameOptions_SetDefaults_, ConfigOptions_Load_, GraphicsOptions_Update_ (config.c)
// orig: _s_defGameMedium, _s_defGraphicsMedium (config.c)
public sealed record GameplaySettings
{
    /// <summary>The game page's basic setting (<c>s_curGame.v[0]</c>): 0 easy, 1 normal, 2 hard; it chose the others' starting values. Default 1.</summary>
    public int Preset { get; init; } = 1;

    /// <summary>How often random encounters come (<c>s_curGame.v[1]</c>, <c>gMonsterSpawnFreq</c>): 0 to 2, default 1.</summary>
    public int Encounters { get; init; } = 1;

    /// <summary>The creatures' difficulty (<c>v[2]</c>, <c>gMonsterDifficulty</c>): 0 easy, 1 normal, 2 hard; default 1.</summary>
    public int Difficulty { get; init; } = 1;

    /// <summary>The safe mode's choice (<c>v[3]</c>; <c>gSafeMode</c> is 3 less it): 0 to 3, default 2.</summary>
    public int SafeMode { get; init; } = 2;

    /// <summary>The move arrows shown (<c>v[4]</c>, <c>gMoveArrowFlag</c>): default off. A rule input.</summary>
    public bool MoveArrows { get; init; }

    /// <summary>The help cursors (<c>v[5]</c>, <c>gHelpCursors</c>): default on. Stored.</summary>
    public bool HelpCursors { get; init; } = true;

    /// <summary>The fight speed slider (<c>v[7]</c>): 0 to 10, the phase clock 100 to 1,000; default 0. Stored.</summary>
    public int FightSpeed { get; init; }

    /// <summary>Each level starts in time-phase, as the original's single play (<c>InitSpoke_</c>); off: real time. Default on. A rule input.</summary>
    public bool StartInTimePhase { get; init; } = true;

    /// <summary>The view distance slider (the graphics page's <c>dist</c>): 0 to 100, 8 to 16 tiles (<c>gViewDist</c>); default 100 (16 tiles, drawn to 32).</summary>
    // new: the original's Medium set starts at 50 (12 tiles); ours starts at the top, the play tests' best view (2026-12-06)
    public int ViewDistance { get; init; } = RuleOptions.SliderMost;

    /// <summary>The original's Medium set's view distance slider, 50 (12 tiles): the scripted runs and tests made against the original use it.</summary>
    public const int OriginalViewDistance = 50;

    /// <summary>The settings with the original's Medium view distance (<see cref="OriginalViewDistance"/>) in place of ours.</summary>
    public static GameSettings WithOriginalViewDistance(GameSettings settings) =>
        settings with { Gameplay = settings.Gameplay with { ViewDistance = OriginalViewDistance } };

    internal GameplaySettings Validated(List<string> problems) => this with
    {
        Preset = GameSettings.Within(Preset, 0, 2, 1, "basic setting", problems),
        Encounters = GameSettings.Within(Encounters, 0, 2, 1, "encounters", problems),
        Difficulty = GameSettings.Within(Difficulty, 0, 2, 1, "difficulty", problems),
        SafeMode = GameSettings.Within(SafeMode, 0, RuleOptions.SafeModeChoices - 1, 2, "safe mode", problems),
        FightSpeed = GameSettings.Within(FightSpeed, 0, RuleOptions.SpeedMost, 0, "fight speed", problems),
        ViewDistance = GameSettings.Within(ViewDistance, 0, RuleOptions.SliderMost, RuleOptions.SliderMost, "view distance", problems),
    };
}

/// <summary>
/// The volumes, 0 to 100, as the original's five sound sliders: the master's (over every sound but the music), the music's, the speech's, the sound effects' and
/// the ambient sounds'. The host plays the game's sounds under them (0 silent; 1 to 100 from -20 dB to 0 dB) and the music under its own (0 to 127 on Miles' scale).
/// </summary>
// orig: SoundOptions_Update_ (config.c); _s_defSound (config.c): 100, 75, 100, 100, 100
// orig: Audio__SetPanANDVolume_ (audioc.c); which slider a sound's type adds: 0 always, 2 speech, 3 effects, 4 ambient sounds and the bell
public sealed record SoundSettings
{
    /// <summary>The number of volumes.</summary>
    public const int Count = 5;

    /// <summary>The master volume's place in <see cref="Volumes"/>.</summary>
    public const int Master = 0;

    /// <summary>The music's volume's place in <see cref="Volumes"/> (MP3Play reads <c>gSoundVolumeControl[1]</c>).</summary>
    public const int Music = 1;

    /// <summary>The speech's volume's place in <see cref="Volumes"/>.</summary>
    public const int Speech = 2;

    /// <summary>The sound effects' volume's place in <see cref="Volumes"/>.</summary>
    public const int Effects = 3;

    /// <summary>The ambient sounds' volume's place in <see cref="Volumes"/>.</summary>
    public const int Ambient = 4;

    /// <summary>The volumes' names, by place.</summary>
    public static IReadOnlyList<string> Names { get; } = ["Master volume", "Music volume", "Speech volume", "Effects volume", "Ambient volume"];

    /// <summary>The five volumes.</summary>
    public IReadOnlyList<int> Volumes { get; init; } = [100, 75, 100, 100, 100];

    internal SoundSettings Validated(List<string> problems)
    {
        var defaults = new SoundSettings().Volumes;
        var given = Volumes ?? defaults;
        if (given.Count != Count)
        {
            problems.Add($"sound has {given.Count} volumes, not {Count}: the defaults are used");
            return this with { Volumes = defaults };
        }
        return this with { Volumes = [.. given.Select((v, i) => GameSettings.Within(v, 0, 100, defaults[i], $"volume {i}", problems))] };
    }
}

/// <summary>
/// The original's graphics page's choices, kept as the original's values (Medium's without a 3D driver: the texture detail High): render quality, resolution
/// (the view's size), driver, mip maps, lighting quality (the software cache), mip detail, polygon detail, texture detail, gamma (0 to 100). Our renderer draws
/// its own way and reads none of them (registered, not honoured: the original's software cache and Direct3D drivers, mip levels, polygon and texture detail have no
/// counterpart in a renderer that draws every surface on the graphics card; the render quality preset only chose those); the gamma slider is not mapped either (the
/// renderer's own gamma is <c>DisplaySettings.Gamma</c>); the resolution choice (the view's size) could be honoured by a smaller 3D view and is not. The view distance,
/// which the rules read, is <see cref="GameplaySettings.ViewDistance"/> (the graphics page's slider).
/// </summary>
// orig: _s_defGraphicsMedium (config.c); ConfigOptions_Load_ (config.c): the Medium set with texMip 2 when gameopt.dat is absent
public sealed record GraphicsSettings
{
    /// <summary>The render quality (the preset): 0 low, 1 medium, 2 high.</summary>
    public int Level { get; init; } = 1;

    /// <summary>The resolution (the view's size): 0 low (half), 1 high (full).</summary>
    public int View { get; init; } = 1;

    /// <summary>The driver: 0 software, 1 to 3 Direct3D at 640 x 480, 800 x 600, 1024 x 768.</summary>
    public int Driver { get; init; }

    /// <summary>The mip maps: 0 off, 1 on.</summary>
    public int MipMaps { get; init; } = 1;

    /// <summary>The lighting quality: 0 low, 1 high.</summary>
    public int Lighting { get; init; }

    /// <summary>The mip detail: 0 low, 1 medium, 2 high.</summary>
    public int MipDetail { get; init; } = 1;

    /// <summary>The polygon detail: 0 lowest to 3 high.</summary>
    public int PolygonDetail { get; init; } = 2;

    /// <summary>The texture detail: 0 low, 1 medium, 2 high.</summary>
    public int TextureDetail { get; init; } = 2;

    /// <summary>The gamma slider: 0 to 100.</summary>
    public int Gamma { get; init; }

    internal GraphicsSettings Validated(List<string> problems) => this with
    {
        Level = GameSettings.Within(Level, 0, 2, 1, "render quality", problems),
        View = GameSettings.Within(View, 0, 1, 1, "resolution", problems),
        Driver = GameSettings.Within(Driver, 0, 3, 0, "driver", problems),
        MipMaps = GameSettings.Within(MipMaps, 0, 1, 1, "mip maps", problems),
        Lighting = GameSettings.Within(Lighting, 0, 1, 0, "lighting quality", problems),
        MipDetail = GameSettings.Within(MipDetail, 0, 2, 1, "mip detail", problems),
        PolygonDetail = GameSettings.Within(PolygonDetail, 0, 3, 2, "polygon detail", problems),
        TextureDetail = GameSettings.Within(TextureDetail, 0, 2, 2, "texture detail", problems),
        Gamma = GameSettings.Within(Gamma, 0, 100, 0, "gamma", problems),
    };
}
