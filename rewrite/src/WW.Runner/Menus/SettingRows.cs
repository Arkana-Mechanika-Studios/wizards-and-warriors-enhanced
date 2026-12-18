using System.Globalization;
using WW.Core.Composition;
using WW.Core.RuleSets;

namespace WW.Runner.Menus;

/// <summary>Where a settings row is offered: on the game's settings and the launcher's pages, on the launcher's only (under "Advanced"), or nowhere.</summary>
// new: the player-facing rows of release 0.9.0
public enum RowPlace
{
    /// <summary>On the game's settings page and, where the launcher offers the page, on the launcher's.</summary>
    Shown,

    /// <summary>On the launcher's page only, under its "Advanced" heading.</summary>
    Advanced,

    /// <summary>On no page: the settings file and the command line set it (for testing; rewrite/packaging/the project's design notes).</summary>
    Hidden,
}

/// <summary>
/// One row of the settings menu as data: its page, label, how its value reads, how a step changes it, and whether the change waits for a restart. A key row binds the
/// next key pressed instead of stepping.
/// </summary>
/// <param name="Page">The page it is on.</param>
/// <param name="Label">What it says, in English (the launcher's label; the game's menu draws <see cref="SettingRow.NameIn"/>).</param>
/// <param name="Shows">Its value as text, in the words of a translation (<see cref="MenuTexts"/>).</param>
/// <param name="Step">The settings with the value one step up (+1) or down (-1).</param>
/// <param name="Restart">A change shows after the program is started again (the window and the GPU device are made once).</param>
// new: a row of our own settings menu
public sealed record SettingRow(string Page, string Label, Func<GameSettings, MenuTexts, string> Shows, Func<GameSettings, int, GameSettings> Step, bool Restart = false)
{
    /// <summary>The row's id in the translation's keys (<c>settings.row.windowSize</c>; a key row's is its action's, <c>keys.Forward</c>).</summary>
    public string Id { get; init; } = "";

    /// <summary>Its value as text, in English (what the launcher shows and the menu compares).</summary>
    public string Value(GameSettings settings) => Shows(settings, MenuTexts.English);

    /// <summary>The start of the row's keys in the translation: <c>settings.row.ID</c>, or <c>keys.ACTION</c> for a key row.</summary>
    public string TextKey => KeyAction is { } action ? $"keys.{action}" : $"settings.row.{Id}";

    /// <summary>Its label in a translation's words (the English label where the table has no key for it: a row the game's menu never shows).</summary>
    public string NameIn(MenuTexts texts) => MenuTexts.EnglishTable.ContainsKey(TextKey + ".name") ? texts[TextKey + ".name"] : Label;

    /// <summary>Its line in a translation's words (the English where the table has no key for it).</summary>
    public string HelpIn(MenuTexts texts) => MenuTexts.EnglishTable.ContainsKey(TextKey + ".help") ? texts[TextKey + ".help"] : Help;

    /// <summary>The key action the row binds, or null for a row that steps.</summary>
    public string? KeyAction { get; init; }

    /// <summary>The line that explains the row, shown while it is hovered or selected (from the original's manual where it has one).</summary>
    public string Help { get; init; } = "";

    /// <summary>Where the row is offered (<see cref="RowPlace"/>).</summary>
    public RowPlace Place { get; init; } = RowPlace.Shown;

    /// <summary>
    /// The edited settings with this row's own fields put back to what <c>file</c> holds (the launcher saves a row a flag fixed this way, so the flag never
    /// reaches the file). The default keeps the edited settings.
    /// </summary>
    public Func<GameSettings, GameSettings, GameSettings> Restore { get; init; } = static (edited, _) => edited;
}

/// <summary>
/// The settings menu's pages and rows: every setting of <see cref="GameSettings"/> but the paths (which a command line or the file gives). <see cref="All"/>
/// holds every row, the hidden ones too (the launcher restores a flag's row through it); a page shows its <see cref="RowPlace.Shown"/> rows.
/// </summary>
// new: the rows of our own settings menu; the gameplay rows' values are the original's options' (GameplaySettings), named as the original's options book
// names them (configstr 25 to 38 of D6STRING.DAT: ConfigStrings, DropLists in OptionsBookParts)
public static class SettingRows
{
    /// <summary>The pages, in order.</summary>
    public static IReadOnlyList<string> Pages { get; } = ["Display", "Mouse", "Keys", "Gameplay", "Sound"];

    /// <summary>The window sizes the size row steps through.</summary>
    public static IReadOnlyList<(int Width, int Height)> Sizes { get; } = [(640, 480), (800, 600), (1024, 768), (1280, 720), (1600, 900), (1920, 1080), (2560, 1440)];

    /// <summary>The spawn frequency's names by choice, the original's options book's (configstr 25 to 27).</summary>
    public static IReadOnlyList<string> SpawnNames { get; } = ["Seldom", "Average", "Often"];

    /// <summary>The monster difficulty's names by choice (configstr 28 to 30).</summary>
    public static IReadOnlyList<string> DifficultyNames { get; } = ["Easy", "Normal", "Hard"];

    /// <summary>The safeguard mode's names by choice (configstr 31 to 34); <c>gSafeMode</c> is 3 less the choice (<see cref="RuleOptions.SafeModeOf"/>).</summary>
    public static IReadOnlyList<string> SafeguardNames { get; } = ["Safe", "Protected", "Guarded", "Deathmatch"];

    /// <summary>The mouse sensitivity's least and most, and its step.</summary>
    public const float LeastSensitivity = 0.25f, MostSensitivity = 3f, SensitivityStep = 0.25f;

    private static readonly IReadOnlyList<string> LookButtons = ["left looks, right looks and walks", "right looks (1)", "right looks (2)"];

    // the key actions' labels and lines, in the player's words (the original manual's key list: Forward, Back, Turn, Look Up, Center View, Run, Jump, Real
    // Time Toggle, Pass, Talk, Fight, Magic; its "Time key" and "override key"); short enough for the Keys page's two columns in the original's lettering
    // (HdTextTests); the action ids of keys.map stay as they are
    private static readonly IReadOnlyDictionary<string, (string Label, string Help)> KeyWords = new Dictionary<string, (string, string)>
    {
        ["Forward"] = ("Forward", "Walks forward."),
        ["Back"] = ("Back", "Walks back."),
        ["StepLeft"] = ("Step left", "Steps sideways to the left."),
        ["StepRight"] = ("Step right", "Steps sideways to the right."),
        ["TurnLeft"] = ("Turn left", "Turns to the left."),
        ["TurnRight"] = ("Turn right", "Turns to the right."),
        ["LookUp"] = ("Look up", "Tilts the view up."),
        ["LookDown"] = ("Look down", "Tilts the view down."),
        ["Run"] = ("Run", "Hold to run."),
        ["Jump"] = ("Jump", "Jumps, climbs or swims."),
        ["Pass"] = ("Pass", "Passes the turn in time-phase."),
        ["FightClock"] = ("Time key", "Switches between time-phase (turn by turn) and real time."),
        ["Disarm"] = ("Disarm", "Disarms a trap."),
        ["Menu"] = ("Menu", "Opens the menu: save, load, settings, quit."),
        ["CenterView"] = ("Centre view", "Looks straight ahead again."),
        ["SafemodeOverride"] = ("Override", "Hold to target anyone, whatever the safeguard mode (the override key)."),
        ["ViewDistanceIn"] = ("Distance in", "Brings the view distance nearer."),
        ["ViewDistanceOut"] = ("Distance out", "Takes the view distance farther."),
        ["ViewResolution"] = ("View resolution", "The original's half-size view: not in this program."),
        ["YAxisToggle"] = ("Up-down axis", "Switches the mouse's up and down motion between tilting and walking."),
        ["Pause"] = ("Pause", "Pauses the game."),
        ["DialogWindow"] = ("Dialog window", "Makes the dialog window larger or smaller."),
        ["TalkHotkey"] = ("Talk", "Chooses the talk action."),
        ["FightHotkey"] = ("Fight", "Chooses the fight action."),
        ["Attack"] = ("Attack", "Attacks the creature pointed at, else the nearest foe ahead."),
        ["MagicHotkey"] = ("Magic", "Chooses the magic action."),
        ["StealHotkey"] = ("Steal", "Chooses the steal action."),
        ["UseHotkey"] = ("Use", "Chooses the use (and give) action."),
        ["CarryHotkey"] = ("Carry", "Chooses the carry action."),
        ["AutomapHotkey"] = ("Automap", "Opens the map."),
        ["Settings"] = ("Open settings", "Opens these settings, on every screen."),
        ["InterfaceLook"] = ("Switch look", "Switches the interface look between enhanced and original."),
    };

    /// <summary>The key actions the Keys page leaves out: the original's r (the view's half resolution), which no command of this program has.</summary>
    public static IReadOnlyList<string> UnshownKeys { get; } = ["ViewResolution"];

    /// <summary>A key action's label on the Keys page, in English (its id where it has none).</summary>
    public static string KeyLabel(string action) => KeyWords.TryGetValue(action, out var w) ? w.Label : action;

    // the volumes' lines, by place (before All, which reads them)
    private static readonly IReadOnlyList<string> SoundHelp =
    [
        "The volume of every sound but the music; 0 is silent.", "The music's volume.", "The voices' volume.", "The sound effects' volume.",
        "The ambient sounds' volume.",
    ];

    // the volumes' ids in the translation's keys, by place (before All, which reads them)
    private static readonly IReadOnlyList<string> SoundIds = ["masterVolume", "musicVolume", "speechVolume", "effectsVolume", "ambientVolume"];

    /// <summary>Every row, page by page (the hidden ones too).</summary>
    public static IReadOnlyList<SettingRow> All { get; } =
    [
        // the interface look first: Enhanced (the player's own choices of the rows it sets) or Original (the original's), live; Custom once such a row changes
        new("Display", "Interface look", (s, t) => t[$"settings.value.interfaceLook.{s.Display.InterfaceLook}"], InterfaceLooks.Stepped)
        {
            Id = "interfaceLook",
            Help = "Enhanced: your own choices below. Original: the original's look (Ctrl-F9).",
        },
        new("Display", "Window size", (s, t) => t.Of("settings.value.size", Number(s.Display.Width), Number(s.Display.Height)), (s, d) =>
        {
            var at = Next(Sizes, (s.Display.Width, s.Display.Height), d);
            return s with { Display = s.Display with { Width = at.Width, Height = at.Height } };
        })
        {
            Id = "windowSize",
            Help = "The window's size when it is not full screen.",
            Restore = (e, f) => e with { Display = e.Display with { Width = f.Display.Width, Height = f.Display.Height } },
        },
        new("Display", "Full screen", (s, t) => OnOff(s.Display.Fullscreen, t), (s, _) => s with { Display = s.Display with { Fullscreen = !s.Display.Fullscreen } })
        {
            Id = "fullScreen",
            Help = "The game covers the whole display.",
            Restore = (e, f) => e with { Display = e.Display with { Fullscreen = f.Display.Fullscreen } },
        },
        new("Display", "Vertical sync", (s, t) => OnOff(s.Display.Vsync, t), (s, _) => s with { Display = s.Display with { Vsync = !s.Display.Vsync } }, Restart: true)
        {
            Id = "verticalSync",
            Help = "Waits for the display's refresh, so the picture never tears. At the next start.",
            Restore = (e, f) => e with { Display = e.Display with { Vsync = f.Display.Vsync } },
        },
        new("Display", "Anti-aliasing", (s, t) => s.Display.Msaa == 1 ? t["settings.value.off"] : t.Of("settings.value.times", Number(s.Display.Msaa)),
            (s, d) => s with { Display = s.Display with { Msaa = Next(DisplaySettings.SampleCounts, s.Display.Msaa, d) } }, Restart: true)
        {
            Id = "antiAliasing",
            Help = "Smooths the edges of the 3D world. At the next start.",
            Restore = (e, f) => e with { Display = e.Display with { Msaa = f.Display.Msaa } },
        },
        // the picture's gamma, named as the original names its slider; the settings file keeps display.gamma
        new("Display", "Brightness", (s, _) => s.Display.Gamma.ToString("0.0", CultureInfo.InvariantCulture),
            (s, d) => s with { Display = s.Display with { Gamma = Math.Clamp(MathF.Round((s.Display.Gamma + (0.1f * d)) * 10f) / 10f, 0.5f, 3f) } })
        {
            Id = "brightness",
            Help = "Brightens or darkens the picture; 1.0 shows the game's own colours.",
            Restore = (e, f) => e with { Display = e.Display with { Gamma = f.Display.Gamma } },
        },
        // the interface's scaling, live
        new("Display", "Interface scaling", (s, t) => t[$"settings.value.interfaceScaling.{s.Display.UiScaling}"],
            (s, d) => InterfaceLooks.Settle(s with { Display = s.Display with { UiScaling = Next(DisplaySettings.UiScalings, s.Display.UiScaling, d) } }))
        {
            Id = "interfaceScaling",
            Help = "How the original's 640 x 480 screens are enlarged to the window.",
            Restore = (e, f) => e with { Display = e.Display with { UiScaling = f.Display.UiScaling } },
        },
        // the interface text's lettering, live
        new("Display", "Interface text", (s, t) => t[$"settings.value.interfaceText.{s.Display.Text}"],
            (s, d) => InterfaceLooks.Settle(s with { Display = s.Display with { Text = Next(DisplaySettings.Texts, s.Display.Text, d) } }))
        {
            Id = "interfaceText",
            Help = "How the interface's letters are drawn: sharp HD letters, or the game's own.",
            Restore = (e, f) => e with { Display = e.Display with { Text = f.Display.Text } },
        },
        // the language pack's movie subtitles, after the language (WithLanguage puts that row before this); read when a movie starts
        new("Display", "Movie subtitles", (s, t) => OnOff(s.Packs.Subtitles, t), (s, _) => s with { Packs = s.Packs with { Subtitles = !s.Packs.Subtitles } })
        {
            Id = "subtitles",
            Help = "Subtitles over the movies, where the language pack has them.",
            Restore = (e, f) => e with { Packs = e.Packs with { Subtitles = f.Packs.Subtitles } },
        },
        // the town's view and the sides beside a 4:3 screen, live
        new("Display", "Town view", (s, t) => t[$"settings.value.townView.{s.Display.TownView}"],
            (s, d) => InterfaceLooks.Settle(s with { Display = s.Display with { TownView = Next(DisplaySettings.TownViews, s.Display.TownView, d) } }))
        {
            Id = "townView",
            Help = "In a wide window: the town's panels at the window's edges, or the original 4:3.",
            Restore = (e, f) => e with { Display = e.Display with { TownView = f.Display.TownView } },
        },
        new("Display", "Side bands", (s, t) => t[$"settings.value.sideBands.{s.Display.SideBands}"],
            (s, d) => InterfaceLooks.Settle(s with { Display = s.Display with { SideBands = Next(DisplaySettings.SideBandFills, s.Display.SideBands, d) } }))
        {
            Id = "sideBands",
            Help = "What fills the window's sides beside a 4:3 screen: its picture blurred, or black.",
            Restore = (e, f) => e with { Display = e.Display with { SideBands = f.Display.SideBands } },
        },
        // the launcher's only: the graphics card's driver (a start that fails with one comes back to the launcher)
        new("Display", "GPU driver", (s, t) => s.Display.GpuDriver.Length == 0 ? t["settings.value.gpuDriver.automatic"] : s.Display.GpuDriver,
            (s, d) => s with { Display = s.Display with { GpuDriver = Next(DisplaySettings.Drivers, s.Display.GpuDriver, d) } }, Restart: true)
        {
            Id = "gpuDriver",
            Help = "The graphics card's driver: automatic (best), Vulkan or Direct3D 12. At the next start.",
            Place = RowPlace.Advanced,
            Restore = (e, f) => e with { Display = e.Display with { GpuDriver = f.Display.GpuDriver } },
        },
        // hidden: the software renderer is a check of ours (--renderer cpu)
        new("Display", "Renderer", (s, _) => s.Display.Renderer == "gpu" ? "GPU" : "software",
            (s, d) => s with { Display = s.Display with { Renderer = Next(DisplaySettings.Renderers, s.Display.Renderer, d) } }, Restart: true)
        {
            Id = "renderer",
            Help = "The GPU renderer, or the software renderer (for testing).",
            Place = RowPlace.Hidden,
            Restore = (e, f) => e with { Display = e.Display with { Renderer = f.Display.Renderer } },
        },

        // hidden: the debug camera (renderer.md section 0.4) and its tactical pick are for testing
        new("Camera", "Start view", (s, _) => s.Camera.StartView, (s, d) => s with { Camera = s.Camera with { StartView = Next(CameraSettings.Views, s.Camera.StartView, d) } })
        {
            Id = "startView",
            Help = "Start in first person, an experimental view or a debug view.",
            Place = RowPlace.Hidden,
            Restore = (e, f) => e with { Camera = e.Camera with { StartView = f.Camera.StartView } },
        },
        new("Camera", "Debug views", (s, t) => OnOff(s.Camera.DebugViews, t), (s, _) => s with { Camera = s.Camera with { DebugViews = !s.Camera.DebugViews } })
        {
            Id = "debugViews",
            Help = "Enable the debug camera keys F8, Shift+F9 and F10.",
            Place = RowPlace.Hidden,
            Restore = (e, f) => e with { Camera = e.Camera with { DebugViews = f.Camera.DebugViews } },
        },
        new("Camera", "Tactical pick", (s, t) => OnOff(s.Camera.TacticalPick, t), (s, _) => s with { Camera = s.Camera with { TacticalPick = !s.Camera.TacticalPick } })
        {
            Id = "tacticalPick",
            Help = "A click in the debug camera's overhead or behind view picks there (for testing).",
            Place = RowPlace.Hidden,
        },

        new("Mouse", "Look button", (s, t) => t[$"settings.value.lookButton.{s.Mouse.LookButton}"],
            (s, d) => s with { Mouse = s.Mouse with { LookButton = Wrap(s.Mouse.LookButton + d, MouseSettings.LookButtons) } })
        {
            Id = "lookButton",
            Help = "Which mouse buttons look around, and which walk (the original's choices).",
        },
        new("Mouse", "Sideways motion", (s, t) => t[s.Mouse.SidewaysSteps ? "settings.value.sidewaysMotion.steps" : "settings.value.sidewaysMotion.turns"],
            (s, _) => s with { Mouse = s.Mouse with { SidewaysSteps = !s.Mouse.SidewaysSteps } })
        {
            Id = "sidewaysMotion",
            Help = "Moving the mouse sideways while looking turns the view, or steps sideways.",
        },
        new("Mouse", "Up-down motion", (s, t) => t[s.Mouse.UpDownWalks ? "settings.value.upDownMotion.walks" : "settings.value.upDownMotion.tilts"],
            (s, _) => s with { Mouse = s.Mouse with { UpDownWalks = !s.Mouse.UpDownWalks } })
        {
            Id = "upDownMotion",
            Help = "Moving the mouse up and down while looking tilts the view, or walks.",
        },
        new("Mouse", "Sensitivity", (s, _) => s.Mouse.Sensitivity.ToString("0.0#", CultureInfo.InvariantCulture), SteppedSensitivity)
        {
            Id = "sensitivity",
            Help = "How far the view turns and tilts for a motion of the mouse; 1.0 is the original's.",
        },
        new("Mouse", "Invert up-down", (s, t) => OnOff(s.Mouse.InvertUpDown, t), (s, _) => s with { Mouse = s.Mouse with { InvertUpDown = !s.Mouse.InvertUpDown } })
        {
            Id = "invertUpDown",
            Help = "Turns the mouse's up and down the other way while looking.",
        },
        // hidden: the up-down dead zone, 0 as in the GOG edition (4 in the original code)
        new("Mouse", "Up-down dead zone", (s, _) => s.Mouse.DeadZone == 0 ? "0 (GOG edition)" : "4 (original code)",
            (s, d) => s with { Mouse = s.Mouse with { DeadZone = Next(MouseSettings.DeadZones, s.Mouse.DeadZone, d) } })
        {
            Id = "deadZone",
            Help = "The small up-down motion that is ignored: 0 (the GOG edition) or 4 (for testing).",
            Place = RowPlace.Hidden,
        },

        .. KeySettings.Actions.Select(action => new SettingRow("Keys", KeyLabel(action), (s, t) => string.Join(", ", s.Keys.KeysOf(action).Select(k => KeyName(k, t))),
            (s, _) => s with { Keys = s.Keys with { Map = new Dictionary<string, IReadOnlyList<string>>(s.Keys.Map) { [action] = KeySettings.Defaults[action] } } })
        {
            Id = action,
            KeyAction = action,
            Help = KeyWords.TryGetValue(action, out var w) ? w.Help : action,
            Place = UnshownKeys.Contains(action) ? RowPlace.Hidden : RowPlace.Shown,
        }),

        // the original's game options (its options book's game page), by its names; the manual's lines
        new("Gameplay", "Random monsters", (s, t) => t[$"settings.value.randomMonsters.{s.Gameplay.Encounters}"],
            (s, d) => s with { Gameplay = s.Gameplay with { Encounters = Math.Clamp(s.Gameplay.Encounters + d, 0, SpawnNames.Count - 1) } })
        {
            Id = "randomMonsters",
            Help = "How often random monsters appear in the world (the original's spawn frequency).",
        },
        new("Gameplay", "Monster difficulty", (s, t) => t[$"settings.value.monsterDifficulty.{s.Gameplay.Difficulty}"],
            (s, d) => s with { Gameplay = s.Gameplay with { Difficulty = Math.Clamp(s.Gameplay.Difficulty + d, 0, DifficultyNames.Count - 1) } })
        {
            Id = "monsterDifficulty",
            Help = "The monsters' toughness (hit points) and fighting skill.",
        },
        new("Gameplay", "Safeguard mode", (s, t) => t[$"settings.value.safeguardMode.{s.Gameplay.SafeMode}"],
            (s, d) => s with { Gameplay = s.Gameplay with { SafeMode = Math.Clamp(s.Gameplay.SafeMode + d, 0, RuleOptions.SafeModeChoices - 1) } })
        {
            Id = "safeguardMode",
            Help = "Protects friendly characters from your clicks; hold Ctrl to override.",
        },
        new("Gameplay", "View distance", (s, t) => ViewDistanceName(s.Gameplay.ViewDistance, t),
            (s, d) => s with { Gameplay = s.Gameplay with { ViewDistance = Math.Clamp(s.Gameplay.ViewDistance + (10 * d), 0, RuleOptions.SliderMost) } })
        {
            Id = "viewDistance",
            Help = "How far you see, and how far creatures notice you: 8 tiles (near) to 16 (far).",
        },
        new("Gameplay", "Game speed", (s, t) => GameSpeedName(s.Gameplay.FightSpeed, t),
            (s, d) => s with { Gameplay = s.Gameplay with { FightSpeed = Math.Clamp(s.Gameplay.FightSpeed + d, 0, RuleOptions.SpeedMost) } })
        {
            Id = "gameSpeed",
            Help = "The speed of real time, which the time key (T) switches to from time-phase.",
        },
        new("Gameplay", "Fights start in", (s, t) => t[s.Gameplay.StartInTimePhase ? "settings.value.fightsStart.timePhase" : "settings.value.fightsStart.realTime"],
            (s, _) => s with { Gameplay = s.Gameplay with { StartInTimePhase = !s.Gameplay.StartInTimePhase } })
        {
            Id = "fightsStart",
            Help = "Each level starts in time-phase (fights wait for orders) or real time; T switches.",
        },
        new("Gameplay", "Movement arrows", (s, t) => OffOnName(s.Gameplay.MoveArrows, t), (s, _) => s with { Gameplay = s.Gameplay with { MoveArrows = !s.Gameplay.MoveArrows } })
        {
            Id = "movementArrows",
            Help = "Arrow buttons in the world's view to walk with mouse clicks.",
        },
        // the look and move cursors choose the pointer by what a click does (the original stores this option but no code of its reads it: the project's design notes)
        new("Gameplay", "Look/move cursors", (s, t) => OffOnName(s.Gameplay.HelpCursors, t), (s, _) => s with { Gameplay = s.Gameplay with { HelpCursors = !s.Gameplay.HelpCursors } })
        {
            Id = "lookMoveCursors",
            Help = "The animated cursors for looking and moving with the mouse.",
        },
        // the interface's help, live
        new("Gameplay", "Tooltips", (s, t) => OffOnName(s.Interface.Tooltips, t), (s, _) => s with { Interface = s.Interface with { Tooltips = !s.Interface.Tooltips } })
        {
            Id = "tooltips",
            Help = "A button's name shows when the pointer rests on it.",
        },
        new("Gameplay", "Tooltip delay", (s, t) => t.Of("settings.value.milliseconds", s.Interface.TooltipDelay.ToString(CultureInfo.InvariantCulture)),
            (s, d) => s with { Interface = s.Interface with { TooltipDelay = Next(InterfaceSettings.Delays, s.Interface.TooltipDelay, d) } })
        {
            Id = "tooltipDelay",
            Help = "How long the pointer rests before a tooltip shows.",
        },

        // the rules of new games, ours; the game being played keeps its own (SettingsMenu's "Rules for this game")
        new("Gameplay", RulesForNewGames, (s, t) => PresetName(s.Rules, t),
            (s, d) => s with { Rules = Next([.. RulePresets.Offered.Select(RulePresets.Name)], s.Rules, d) })
        {
            Id = "rulesForNewGames",
            Help = "Fixed: bugs fixed. Classic: the original's, bugs included. For new games.",
        },

        .. Enumerable.Range(0, SoundSettings.Count).Select(i => new SettingRow("Sound", SoundSettings.Names[i],
            (s, _) => $"{s.Sound.Volumes[i]}", (s, d) => s with { Sound = s.Sound with { Volumes = [.. s.Sound.Volumes.Select((v, k) => k == i ? Math.Clamp(v + (5 * d), 0, 100) : v)] } })
        {
            Id = SoundIds[i],
            Help = SoundHelp[i],
        }),
    ];

    /// <summary>
    /// The translation's keys of the rows the game's menu shows, with their English: each row's name and line, the pages' names, the values' words, and the
    /// key names of the Keys page (<see cref="MenuTexts.EnglishTable"/>).
    /// </summary>
    internal static List<(string Key, string English)> Texts()
    {
        var texts = new List<(string Key, string English)>();
        foreach (var row in All.Where(r => r.Place != RowPlace.Hidden).Append(LanguageRow([])))
        {
            texts.Add((row.TextKey + ".name", row.Label));
            texts.Add((row.TextKey + ".help", row.Help));
        }
        foreach (var page in Pages)
        {
            texts.Add(($"settings.page.{page.ToLowerInvariant()}", page));
        }
        texts.AddRange(ValueWords().Select(w => ($"settings.value.{w.Key}", w.English)));
        return texts;
    }

    // the values' words by key after "settings.value.", with their English (the rows' value functions and lists hold it)
    private static List<(string Key, string English)> ValueWords()
    {
        var texts = new List<(string Key, string English)>();
        foreach (var look in InterfaceLooks.Looks)
        {
            texts.Add(($"interfaceLook.{look}", InterfaceLooks.Name(look)));
        }
        foreach (var scaling in DisplaySettings.UiScalings)
        {
            texts.Add(($"interfaceScaling.{scaling}", UiScalingName(scaling)));
        }
        foreach (var text in DisplaySettings.Texts)
        {
            texts.Add(($"interfaceText.{text}", TextName(text)));
        }
        texts.Add(("townView.edges", "panels at the edges"));
        texts.Add(("townView.original", "original 4:3"));
        foreach (var fill in DisplaySettings.SideBandFills)
        {
            texts.Add(($"sideBands.{fill}", fill));
        }
        for (var i = 0; i < LookButtons.Count; i++)
        {
            texts.Add(($"lookButton.{i}", LookButtons[i]));
        }
        texts.Add(("sidewaysMotion.turns", "turns"));
        texts.Add(("sidewaysMotion.steps", "steps"));
        texts.Add(("upDownMotion.tilts", "tilts"));
        texts.Add(("upDownMotion.walks", "walks"));
        foreach (var (id, names) in new[] { ("randomMonsters", SpawnNames), ("monsterDifficulty", DifficultyNames), ("safeguardMode", SafeguardNames) })
        {
            for (var i = 0; i < names.Count; i++)
            {
                texts.Add(($"{id}.{i}", names[i]));
            }
        }
        texts.Add(("viewDistance.near", "0 (near)"));
        texts.Add(("viewDistance.far", $"{RuleOptions.SliderMost} (far)"));
        texts.Add(("gameSpeed.realTime", "0 (real time)"));
        texts.Add(("gameSpeed.slowTime", $"{RuleOptions.SpeedMost} (slow time)"));
        texts.Add(("fightsStart.timePhase", "time-phase"));
        texts.Add(("fightsStart.realTime", "real time"));
        texts.Add(("on", "on"));
        texts.Add(("off", "off"));
        texts.Add(("optionOn", "On"));                       // the original's options book's Off and On (configstr 35 to 38)
        texts.Add(("optionOff", "Off"));
        texts.Add(("milliseconds", "{0} ms"));
        texts.Add(("gpuDriver.automatic", "automatic"));
        texts.Add(("language.english", "English"));
        texts.Add(("language.missing", "{0} (not installed)"));
        foreach (var preset in RulePresets.Offered)
        {
            texts.Add(($"rules.{RulePresets.Name(preset)}", preset.ToString()));
        }
        return texts;
    }

    /// <summary>A key's name on the Keys page in a translation's words (<see cref="KeyNames.Shown"/>).</summary>
    public static string KeyName(string key, MenuTexts texts) => KeyNames.Shown(key, texts);

    /// <summary>
    /// The row of the language the texts are drawn in (<c>packs.language</c>): English, then each language pack installed (<paramref name="packs"/>: its id
    /// and its name, as the host's pack catalog lists them); a pack the settings name that is not installed is shown so,
    /// and a step leaves it. On the Display page, after the interface text; the language is read at the start, so a change shows after a restart.
    /// </summary>
    public static SettingRow LanguageRow(IReadOnlyList<(string Id, string Name)> packs) =>
        new("Display", "Language", (s, t) => LanguageName(s.Packs.Language, packs, t),
            (s, d) => s with { Packs = s.Packs with { Language = Next([.. packs.Select(p => p.Id).Prepend("")], s.Packs.Language, d) } }, Restart: true)
        {
            Id = "language",
            Help = "The language of the texts: English, or a language pack installed in packs/languages.",
            Restore = (e, f) => e with { Packs = e.Packs with { Language = f.Packs.Language } },
        };

    /// <summary>The rows <paramref name="rows"/> of a page with the language row after the interface text (where the page has it).</summary>
    public static IReadOnlyList<SettingRow> WithLanguage(IReadOnlyList<SettingRow> rows, SettingRow? language)
    {
        var at = rows.ToList().FindIndex(r => r.Id == "interfaceText");
        return language is null || at < 0 ? rows : [.. rows.Take(at + 1), language, .. rows.Skip(at + 1)];
    }

    // a language pack's name by its id: English for none, the pack's own name, or the id marked as not installed
    private static string LanguageName(string id, IReadOnlyList<(string Id, string Name)> packs, MenuTexts texts) =>
        id.Length == 0 ? texts["settings.value.language.english"]
        : packs.FirstOrDefault(p => p.Id == id) is { Name: { } name } ? name : texts.Of("settings.value.language.missing", id);

    /// <summary>The rows the game's settings page shows (<see cref="RowPlace.Shown"/>).</summary>
    public static IReadOnlyList<SettingRow> Of(int page) => [.. All.Where(r => r.Page == Pages[page] && r.Place == RowPlace.Shown)];

    /// <summary>The rows the launcher shows on a page: the shown ones, then the advanced ones (under its "Advanced" heading).</summary>
    public static IReadOnlyList<SettingRow> OnLauncher(string page) =>
        [.. All.Where(r => r.Page == page && r.Place == RowPlace.Shown), .. All.Where(r => r.Page == page && r.Place == RowPlace.Advanced)];

    /// <summary>A page's values back to their defaults (the rest kept, and the page's hidden and launcher-only settings too).</summary>
    public static GameSettings Defaults(GameSettings s, int page)
    {
        var d = new GameSettings();
        return Pages[page] switch
        {
            "Display" => s with { Display = d.Display with { GpuDriver = s.Display.GpuDriver, Renderer = s.Display.Renderer } },
            "Mouse" => s with { Mouse = d.Mouse with { DeadZone = s.Mouse.DeadZone } },
            "Keys" => s with { Keys = d.Keys },
            "Gameplay" => s with { Gameplay = d.Gameplay, Interface = d.Interface, Rules = d.Rules },
            _ => s with { Sound = d.Sound },
        };
    }

    /// <summary>The label of the row of the rules of new games, and of the game being played (<see cref="SettingsMenu"/>'s own row).</summary>
    public const string RulesForNewGames = "Rules for new games", RulesForThisGame = "Rules for this game";

    /// <summary>A preset's name for the player ("Fixed", "Classic") from its name in the file, in a translation's words (none: English).</summary>
    public static string PresetName(string name, MenuTexts? texts = null) =>
        (texts ?? MenuTexts.English)[$"settings.value.rules.{RulePresets.Name(RulePresets.Parse(name) ?? RulePresets.ForNewGames)}"];

    // a number as the settings show it (digits only, whatever the culture)
    private static string Number(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string OnOff(bool on, MenuTexts texts) => texts[on ? "settings.value.on" : "settings.value.off"];

    // the original's options book's Off and On (configstr 35 to 38)
    private static string OffOnName(bool on, MenuTexts texts) => texts[on ? "settings.value.optionOn" : "settings.value.optionOff"];

    /// <summary>The view distance slider (0 to 100) as the row shows it: near at 0, far at 100.</summary>
    public static string ViewDistanceName(int slider, MenuTexts texts) => slider switch
    {
        <= 0 => texts["settings.value.viewDistance.near"],
        >= RuleOptions.SliderMost => texts["settings.value.viewDistance.far"],
        _ => slider.ToString(CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// The game speed slider (0 to 10) as the row shows it, in the original's direction: 0 real time (the phase clock 100, normal speed), 10 slow time (the
    /// phase clock 1,000, where real time hardly moves).
    /// </summary>
    public static string GameSpeedName(int slider, MenuTexts texts) => slider switch
    {
        <= 0 => texts["settings.value.gameSpeed.realTime"],
        >= RuleOptions.SpeedMost => texts["settings.value.gameSpeed.slowTime"],
        _ => slider.ToString(CultureInfo.InvariantCulture),
    };

    // the sensitivity a step up or down: to the nearest quarter, then a quarter on, held to 0.25 .. 3
    private static GameSettings SteppedSensitivity(GameSettings s, int d)
    {
        var quarters = MathF.Round(s.Mouse.Sensitivity / SensitivityStep) + d;
        return s with { Mouse = s.Mouse with { Sensitivity = Math.Clamp(quarters * SensitivityStep, LeastSensitivity, MostSensitivity) } };
    }

    /// <summary>A row's words for an interface scaling (<see cref="DisplaySettings.UiScalings"/>).</summary>
    public static string UiScalingName(string scaling) => scaling switch
    {
        "smooth" => "smooth, fills the window",
        "integer" => "whole steps (pixels exact)",
        "fsr" => "FSR 1 upscaler (GPU)",
        _ => "sharp, fills the window",
    };

    /// <summary>A row's words for an interface text lettering (<see cref="DisplaySettings.Texts"/>).</summary>
    public static string TextName(string text) => text switch
    {
        "hdOriginal" => "HD original (the game's letters, smoothed)",
        "original" => "original (the game's letters, scaled)",
        _ => "HD (EB Garamond)",
    };

    private static int Wrap(int value, int count) => ((value % count) + count) % count;

    // the choice a step from the current one, wrapping round; a value not among the choices steps from the first
    private static T Next<T>(IReadOnlyList<T> choices, T current, int step)
    {
        var at = Math.Max(0, choices.ToList().IndexOf(current));
        return choices[Wrap(at + step, choices.Count)];
    }
}
