using System.Globalization;
using WW.Core.Composition;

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
/// <param name="Label">What it says.</param>
/// <param name="Value">Its value as text.</param>
/// <param name="Step">The settings with the value one step up (+1) or down (-1).</param>
/// <param name="Restart">A change shows after the program is started again (the window and the GPU device are made once).</param>
// new: a row of our own settings menu
public sealed record SettingRow(string Page, string Label, Func<GameSettings, string> Value, Func<GameSettings, int, GameSettings> Step, bool Restart = false)
{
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

    /// <summary>A key action's label on the Keys page (its id where it has none).</summary>
    public static string KeyLabel(string action) => KeyWords.TryGetValue(action, out var w) ? w.Label : action;

    // the volumes' lines, by place (before All, which reads them)
    private static readonly IReadOnlyList<string> SoundHelp =
    [
        "The volume of every sound but the music; 0 is silent.", "The music's volume.", "The voices' volume.", "The sound effects' volume.",
        "The ambient sounds' volume.",
    ];

    /// <summary>Every row, page by page (the hidden ones too).</summary>
    public static IReadOnlyList<SettingRow> All { get; } =
    [
        // the interface look first: Enhanced (the player's own choices of the rows it sets) or Original (the original's), live; Custom once such a row changes
        new("Display", "Interface look", s => InterfaceLooks.Name(s.Display.InterfaceLook), InterfaceLooks.Stepped)
        {
            Help = "Enhanced: your own choices below. Original: the original's look (Ctrl-F9).",
        },
        new("Display", "Window size", s => $"{s.Display.Width} x {s.Display.Height}", (s, d) =>
        {
            var at = Next(Sizes, (s.Display.Width, s.Display.Height), d);
            return s with { Display = s.Display with { Width = at.Width, Height = at.Height } };
        })
        {
            Help = "The window's size when it is not full screen.",
            Restore = (e, f) => e with { Display = e.Display with { Width = f.Display.Width, Height = f.Display.Height } },
        },
        new("Display", "Full screen", s => OnOff(s.Display.Fullscreen), (s, _) => s with { Display = s.Display with { Fullscreen = !s.Display.Fullscreen } })
        {
            Help = "The game covers the whole display.",
            Restore = (e, f) => e with { Display = e.Display with { Fullscreen = f.Display.Fullscreen } },
        },
        new("Display", "Vertical sync", s => OnOff(s.Display.Vsync), (s, _) => s with { Display = s.Display with { Vsync = !s.Display.Vsync } }, Restart: true)
        {
            Help = "Waits for the display's refresh, so the picture never tears. At the next start.",
            Restore = (e, f) => e with { Display = e.Display with { Vsync = f.Display.Vsync } },
        },
        new("Display", "Anti-aliasing", s => s.Display.Msaa == 1 ? "off" : $"{s.Display.Msaa}x",
            (s, d) => s with { Display = s.Display with { Msaa = Next(DisplaySettings.SampleCounts, s.Display.Msaa, d) } }, Restart: true)
        {
            Help = "Smooths the edges of the 3D world. At the next start.",
            Restore = (e, f) => e with { Display = e.Display with { Msaa = f.Display.Msaa } },
        },
        // the picture's gamma, named as the original names its slider; the settings file keeps display.gamma
        new("Display", "Brightness", s => s.Display.Gamma.ToString("0.0", CultureInfo.InvariantCulture),
            (s, d) => s with { Display = s.Display with { Gamma = Math.Clamp(MathF.Round((s.Display.Gamma + (0.1f * d)) * 10f) / 10f, 0.5f, 3f) } })
        {
            Help = "Brightens or darkens the picture; 1.0 shows the game's own colours.",
            Restore = (e, f) => e with { Display = e.Display with { Gamma = f.Display.Gamma } },
        },
        // the interface's scaling, live
        new("Display", "Interface scaling", s => UiScalingName(s.Display.UiScaling),
            (s, d) => InterfaceLooks.Settle(s with { Display = s.Display with { UiScaling = Next(DisplaySettings.UiScalings, s.Display.UiScaling, d) } }))
        {
            Help = "How the original's 640 x 480 screens are enlarged to the window.",
            Restore = (e, f) => e with { Display = e.Display with { UiScaling = f.Display.UiScaling } },
        },
        // the interface text's lettering, live
        new("Display", "Interface text", s => TextName(s.Display.Text),
            (s, d) => InterfaceLooks.Settle(s with { Display = s.Display with { Text = Next(DisplaySettings.Texts, s.Display.Text, d) } }))
        {
            Help = "How the interface's letters are drawn: sharp HD letters, or the game's own.",
            Restore = (e, f) => e with { Display = e.Display with { Text = f.Display.Text } },
        },
        // the town's view and the sides beside a 4:3 screen, live
        new("Display", "Town view", s => s.Display.TownView == "edges" ? "panels at the edges" : "original 4:3",
            (s, d) => InterfaceLooks.Settle(s with { Display = s.Display with { TownView = Next(DisplaySettings.TownViews, s.Display.TownView, d) } }))
        {
            Help = "In a wide window: the town's panels at the window's edges, or the original 4:3.",
            Restore = (e, f) => e with { Display = e.Display with { TownView = f.Display.TownView } },
        },
        new("Display", "Side bands", s => s.Display.SideBands,
            (s, d) => InterfaceLooks.Settle(s with { Display = s.Display with { SideBands = Next(DisplaySettings.SideBandFills, s.Display.SideBands, d) } }))
        {
            Help = "What fills the window's sides beside a 4:3 screen: its picture blurred, or black.",
            Restore = (e, f) => e with { Display = e.Display with { SideBands = f.Display.SideBands } },
        },
        // the launcher's only: the graphics card's driver (a start that fails with one comes back to the launcher)
        new("Display", "GPU driver", s => s.Display.GpuDriver.Length == 0 ? "automatic" : s.Display.GpuDriver,
            (s, d) => s with { Display = s.Display with { GpuDriver = Next(DisplaySettings.Drivers, s.Display.GpuDriver, d) } }, Restart: true)
        {
            Help = "The graphics card's driver: automatic (best), Vulkan or Direct3D 12. At the next start.",
            Place = RowPlace.Advanced,
            Restore = (e, f) => e with { Display = e.Display with { GpuDriver = f.Display.GpuDriver } },
        },
        // hidden: the software renderer is a check of ours (--renderer cpu)
        new("Display", "Renderer", s => s.Display.Renderer == "gpu" ? "GPU" : "software",
            (s, d) => s with { Display = s.Display with { Renderer = Next(DisplaySettings.Renderers, s.Display.Renderer, d) } }, Restart: true)
        {
            Help = "The GPU renderer, or the software renderer (for testing).",
            Place = RowPlace.Hidden,
            Restore = (e, f) => e with { Display = e.Display with { Renderer = f.Display.Renderer } },
        },

        // hidden: the debug camera (renderer.md section 0.4) and its tactical pick are for testing
        new("Camera", "Start view", s => s.Camera.StartView, (s, d) => s with { Camera = s.Camera with { StartView = Next(CameraSettings.Views, s.Camera.StartView, d) } })
        {
            Help = "The debug camera's view the window starts in (for testing).",
            Place = RowPlace.Hidden,
            Restore = (e, f) => e with { Camera = e.Camera with { StartView = f.Camera.StartView } },
        },
        new("Camera", "Debug views", s => OnOff(s.Camera.DebugViews), (s, _) => s with { Camera = s.Camera with { DebugViews = !s.Camera.DebugViews } })
        {
            Help = "The debug camera's keys F8 to F10 (F7 back) work (for testing).",
            Place = RowPlace.Hidden,
            Restore = (e, f) => e with { Camera = e.Camera with { DebugViews = f.Camera.DebugViews } },
        },
        new("Camera", "Tactical pick", s => OnOff(s.Camera.TacticalPick), (s, _) => s with { Camera = s.Camera with { TacticalPick = !s.Camera.TacticalPick } })
        {
            Help = "A click in the debug camera's overhead or behind view picks there (for testing).",
            Place = RowPlace.Hidden,
        },

        new("Mouse", "Look button", s => LookButtons[s.Mouse.LookButton], (s, d) => s with { Mouse = s.Mouse with { LookButton = Wrap(s.Mouse.LookButton + d, MouseSettings.LookButtons) } })
        {
            Help = "Which mouse buttons look around, and which walk (the original's choices).",
        },
        new("Mouse", "Sideways motion", s => s.Mouse.SidewaysSteps ? "steps" : "turns", (s, _) => s with { Mouse = s.Mouse with { SidewaysSteps = !s.Mouse.SidewaysSteps } })
        {
            Help = "Moving the mouse sideways while looking turns the view, or steps sideways.",
        },
        new("Mouse", "Up-down motion", s => s.Mouse.UpDownWalks ? "walks" : "tilts", (s, _) => s with { Mouse = s.Mouse with { UpDownWalks = !s.Mouse.UpDownWalks } })
        {
            Help = "Moving the mouse up and down while looking tilts the view, or walks.",
        },
        new("Mouse", "Sensitivity", s => s.Mouse.Sensitivity.ToString("0.0#", CultureInfo.InvariantCulture), SteppedSensitivity)
        {
            Help = "How far the view turns and tilts for a motion of the mouse; 1.0 is the original's.",
        },
        new("Mouse", "Invert up-down", s => OnOff(s.Mouse.InvertUpDown), (s, _) => s with { Mouse = s.Mouse with { InvertUpDown = !s.Mouse.InvertUpDown } })
        {
            Help = "Turns the mouse's up and down the other way while looking.",
        },
        // hidden: the up-down dead zone, 0 as in the GOG edition (4 in the original code)
        new("Mouse", "Up-down dead zone", s => s.Mouse.DeadZone == 0 ? "0 (GOG edition)" : "4 (original code)",
            (s, d) => s with { Mouse = s.Mouse with { DeadZone = Next(MouseSettings.DeadZones, s.Mouse.DeadZone, d) } })
        {
            Help = "The small up-down motion that is ignored: 0 (the GOG edition) or 4 (for testing).",
            Place = RowPlace.Hidden,
        },

        .. KeySettings.Actions.Select(action => new SettingRow("Keys", KeyLabel(action), s => string.Join(", ", s.Keys.KeysOf(action)),
            (s, _) => s with { Keys = s.Keys with { Map = new Dictionary<string, IReadOnlyList<string>>(s.Keys.Map) { [action] = KeySettings.Defaults[action] } } })
        {
            KeyAction = action,
            Help = KeyWords.TryGetValue(action, out var w) ? w.Help : action,
            Place = UnshownKeys.Contains(action) ? RowPlace.Hidden : RowPlace.Shown,
        }),

        // the original's game options (its options book's game page), by its names; the manual's lines
        new("Gameplay", "Random monsters", s => SpawnNames[s.Gameplay.Encounters],
            (s, d) => s with { Gameplay = s.Gameplay with { Encounters = Math.Clamp(s.Gameplay.Encounters + d, 0, SpawnNames.Count - 1) } })
        {
            Help = "How often random monsters appear in the world (the original's spawn frequency).",
        },
        new("Gameplay", "Monster difficulty", s => DifficultyNames[s.Gameplay.Difficulty],
            (s, d) => s with { Gameplay = s.Gameplay with { Difficulty = Math.Clamp(s.Gameplay.Difficulty + d, 0, DifficultyNames.Count - 1) } })
        {
            Help = "The monsters' toughness (hit points) and fighting skill.",
        },
        new("Gameplay", "Safeguard mode", s => SafeguardNames[s.Gameplay.SafeMode],
            (s, d) => s with { Gameplay = s.Gameplay with { SafeMode = Math.Clamp(s.Gameplay.SafeMode + d, 0, RuleOptions.SafeModeChoices - 1) } })
        {
            Help = "Protects friendly characters from your clicks; hold Ctrl to override.",
        },
        new("Gameplay", "View distance", s => ViewDistanceName(s.Gameplay.ViewDistance),
            (s, d) => s with { Gameplay = s.Gameplay with { ViewDistance = Math.Clamp(s.Gameplay.ViewDistance + (10 * d), 0, RuleOptions.SliderMost) } })
        {
            Help = "How far you see, and how far creatures notice you: 8 tiles (near) to 16 (far).",
        },
        new("Gameplay", "Game speed", s => GameSpeedName(s.Gameplay.FightSpeed),
            (s, d) => s with { Gameplay = s.Gameplay with { FightSpeed = Math.Clamp(s.Gameplay.FightSpeed + d, 0, RuleOptions.SpeedMost) } })
        {
            Help = "The speed of real time, which the time key (T) switches to from time-phase.",
        },
        new("Gameplay", "Movement arrows", s => OffOnName(s.Gameplay.MoveArrows), (s, _) => s with { Gameplay = s.Gameplay with { MoveArrows = !s.Gameplay.MoveArrows } })
        {
            Help = "Arrow buttons in the world's view to walk with mouse clicks.",
        },
        // the look and move cursors choose the pointer by what a click does (the original stores this option but no code of its reads it: the project's design notes)
        new("Gameplay", "Look/move cursors", s => OffOnName(s.Gameplay.HelpCursors), (s, _) => s with { Gameplay = s.Gameplay with { HelpCursors = !s.Gameplay.HelpCursors } })
        {
            Help = "The animated cursors for looking and moving with the mouse.",
        },
        // the interface's help, live
        new("Gameplay", "Tooltips", s => OffOnName(s.Interface.Tooltips), (s, _) => s with { Interface = s.Interface with { Tooltips = !s.Interface.Tooltips } })
        {
            Help = "A button's name shows when the pointer rests on it.",
        },
        new("Gameplay", "Tooltip delay", s => $"{s.Interface.TooltipDelay} ms",
            (s, d) => s with { Interface = s.Interface with { TooltipDelay = Next(InterfaceSettings.Delays, s.Interface.TooltipDelay, d) } })
        {
            Help = "How long the pointer rests before a tooltip shows.",
        },

        .. Enumerable.Range(0, SoundSettings.Count).Select(i => new SettingRow("Sound", SoundSettings.Names[i],
            s => $"{s.Sound.Volumes[i]}", (s, d) => s with { Sound = s.Sound with { Volumes = [.. s.Sound.Volumes.Select((v, k) => k == i ? Math.Clamp(v + (5 * d), 0, 100) : v)] } })
        {
            Help = SoundHelp[i],
        }),
    ];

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
            "Gameplay" => s with { Gameplay = d.Gameplay, Interface = d.Interface },
            _ => s with { Sound = d.Sound },
        };
    }

    private static string OnOff(bool on) => on ? "on" : "off";

    // the original's options book's Off and On (configstr 35 to 38)
    private static string OffOnName(bool on) => on ? "On" : "Off";

    /// <summary>The view distance slider (0 to 100) as the row shows it: near at 0, far at 100.</summary>
    public static string ViewDistanceName(int slider) => slider switch
    {
        <= 0 => "0 (near)",
        >= RuleOptions.SliderMost => $"{RuleOptions.SliderMost} (far)",
        _ => slider.ToString(CultureInfo.InvariantCulture),
    };

    /// <summary>
    /// The game speed slider (0 to 10) as the row shows it, in the original's direction: 0 real time (the phase clock 100, normal speed), 10 slow time (the
    /// phase clock 1,000, where real time hardly moves).
    /// </summary>
    public static string GameSpeedName(int slider) => slider switch
    {
        <= 0 => "0 (real time)",
        >= RuleOptions.SpeedMost => $"{RuleOptions.SpeedMost} (slow time)",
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
