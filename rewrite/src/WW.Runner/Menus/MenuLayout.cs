using WW.Core.Screens;
using WW.Runner.Screens;
using ScreenElement = WW.Core.Screens.ScreenElement;
using ScreenElementKind = WW.Core.Screens.ScreenElementKind;
using ScreenFrame = WW.HostApi.ScreenFrame;
using ScreenKind = WW.HostApi.ScreenKind;

namespace WW.Runner.Menus;

/// <summary>A box on the 640 x 480 screen, both corners inside (as <see cref="ScreenArea"/>).</summary>
/// <param name="Left">The first column.</param>
/// <param name="Top">The first row.</param>
/// <param name="Right">The last column.</param>
/// <param name="Bottom">The last row.</param>
// new: a place of our own menus' layout, as plain numbers a layout file holds
public sealed record MenuBox(int Left, int Top, int Right, int Bottom)
{
    /// <summary>The box moved by a number of steps.</summary>
    public ScreenArea At(int steps, int stepX, int stepY) => new(Left + (steps * stepX), Top + (steps * stepY), Right + (steps * stepX), Bottom + (steps * stepY));
}

/// <summary>
/// The menus' layout as data: where the title, the entries, the settings' tabs, rows and buttons go, in the 640 x 480 screen a host scales. A redesign
/// changes these numbers (in code, or in a layout file the host reads), or replaces <see cref="MenuScreens"/>'s building with its own; the models and their commands
/// stay as they are.
/// </summary>
// new: the layout of our own menus; nothing of the original's
public sealed record MenuLayout
{
    /// <summary>The title of a list menu.</summary>
    public MenuBox Title { get; init; } = new(120, 60, 519, 100);

    /// <summary>The first entry of a list menu.</summary>
    public MenuBox FirstItem { get; init; } = new(200, 140, 439, 171);

    /// <summary>From one entry to the next, down.</summary>
    public int ItemStep { get; init; } = 44;

    /// <summary>The line under the entries or rows.</summary>
    public MenuBox Notice { get; init; } = new(20, 440, 619, 459);

    /// <summary>The first page's tab of the settings.</summary>
    public MenuBox FirstTab { get; init; } = new(14, 14, 110, 40);

    /// <summary>From one tab to the next, across.</summary>
    public int TabStep { get; init; } = 103;

    /// <summary>The first row's label.</summary>
    public MenuBox FirstLabel { get; init; } = new(20, 60, 289, 83);

    /// <summary>The first row's value.</summary>
    public MenuBox FirstValue { get; init; } = new(296, 60, 539, 83);

    /// <summary>The first row's step-down button.</summary>
    public MenuBox FirstDecrease { get; init; } = new(546, 60, 579, 83);

    /// <summary>The first row's step-up button.</summary>
    public MenuBox FirstIncrease { get; init; } = new(586, 60, 619, 83);

    /// <summary>From one row to the next, down.</summary>
    public int RowStep { get; init; } = 28;

    /// <summary>The first bottom button (Apply, Defaults, Back).</summary>
    public MenuBox FirstButton { get; init; } = new(130, 404, 249, 431);

    /// <summary>From one bottom button to the next, across.</summary>
    public int ButtonStep { get; init; } = 130;
}

/// <summary>
/// Builds the menus' screens from their models and a <see cref="MenuLayout"/>: elements with their commands, in a <see cref="ScreenLayout"/> a host draws and the
/// models are clicked through (<see cref="ScreenLayout.FieldAt"/>: the first element the cursor is on).
/// </summary>
// new: our own menus' screens, in the screens' element form
public sealed class MenuScreens(MenuLayout layout)
{
    /// <summary>The default layout.</summary>
    public static MenuScreens Default { get; } = new(new MenuLayout());

    /// <summary>The layout's numbers.</summary>
    public MenuLayout Layout { get; } = layout;

    /// <summary>A list menu: its title, its entries (the selected one pressed; an entry that cannot be chosen is text only) and its notice.</summary>
    public ScreenLayout Build(ListMenu menu)
    {
        var elements = new List<ScreenElement> { Text(Layout.Title.At(0, 0, 0), menu.Title) };
        for (var i = 0; i < menu.Items.Count; i++)
        {
            var item = menu.Items[i];
            var area = Layout.FirstItem.At(i, 0, Layout.ItemStep);
            elements.Add(item.Enabled
                ? new ScreenElement((int)item.Command, 0, area, ScreenElementKind.Button, item.Label, i == menu.Selected)
                : Text(area, item.Label));
        }
        elements.Add(Text(Layout.Notice.At(0, 0, 0), menu.Notice));
        return new ScreenLayout(elements);
    }

    /// <summary>The settings: the tabs (the page shown pressed), each row's label, value and step buttons (the selected row's value pressed), the bottom buttons
    /// and the line under them (the notice, or the hovered or selected row's explanation).</summary>
    public ScreenLayout Build(SettingsMenu menu)
    {
        var elements = new List<ScreenElement>();
        // the tabs narrower when there are more than the screen's width holds at their step (each keeps its gap to the next)
        const int ScreenWidth = 640;
        var pages = SettingRows.Pages.Count;
        var tabStep = Math.Min(Layout.TabStep, (ScreenWidth - (2 * Layout.FirstTab.Left)) / pages);
        var tab = Layout.FirstTab with { Right = Math.Min(Layout.FirstTab.Right, Layout.FirstTab.Right - Layout.TabStep + tabStep) };
        for (var page = 0; page < pages; page++)
        {
            elements.Add(new ScreenElement((int)MenuCommand.Tab, page, tab.At(page, tabStep, 0), ScreenElementKind.Button,
                menu.Texts[$"settings.page.{SettingRows.Pages[page].ToLowerInvariant()}"], page == menu.Page));
        }
        var (rows, t) = (menu.Rows, menu.Texts);
        var (columns, perColumn, step) = Columns(rows.Count);
        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            var value = menu.Binding == row.KeyAction && row.KeyAction is not null ? t["settings.value.pressAKey"] : row.Shows(menu.Draft, t);
            var selected = r == menu.Selected;
            var (label, valueBox, decrease, increase) = RowBoxes(r / perColumn, columns, r % perColumn, step);
            elements.Add(new ScreenElement((int)MenuCommand.Row, r, label, ScreenElementKind.NameBar, row.NameIn(t) + (row.Restart ? " *" : ""), selected));
            elements.Add(new ScreenElement((int)MenuCommand.Increase, r, valueBox, ScreenElementKind.Button, value, selected));
            elements.Add(new ScreenElement((int)MenuCommand.Decrease, r, decrease, ScreenElementKind.Button, t[row.KeyAction is null ? "settings.button.decrease" : "settings.button.keyDefault"]));
            elements.Add(new ScreenElement((int)MenuCommand.Increase, r, increase, ScreenElementKind.Button, t[row.KeyAction is null ? "settings.button.increase" : "settings.button.keySet"]));
        }
        for (var b = 0; b < SettingsMenu.Buttons.Count; b++)
        {
            var command = SettingsMenu.Buttons[b];
            elements.Add(new ScreenElement((int)command, 0, Layout.FirstButton.At(b, Layout.ButtonStep, 0), ScreenElementKind.Button,
                t[$"settings.button.{command.ToString().ToLowerInvariant()}"], menu.Selected == rows.Count + b));
        }
        elements.Add(Text(Layout.Notice.At(0, 0, 0), menu.Line));
        return new ScreenLayout(elements);
    }

    // a page's columns, rows a column and step down: one column at the layout's step while its rows fit above the bottom buttons; a longer page (the keys')
    // in two columns, the rows closer together where even half of them do not fit
    private (int Columns, int PerColumn, int Step) Columns(int rows)
    {
        var room = Layout.FirstButton.Top - Layout.FirstLabel.Top;
        if (rows * Layout.RowStep <= room)
        {
            return (1, Math.Max(1, rows), Layout.RowStep);
        }
        var perColumn = (rows + 1) / 2;
        return (2, perColumn, Math.Min(Layout.RowStep, room / perColumn));
    }

    // a row's four boxes: in one column the layout's own, moved down; in two, each column half the width, its label, value and buttons in the same
    // proportions, and every box a row's step high less the gap between rows, so that no two rows' boxes meet
    private (ScreenArea Label, ScreenArea Value, ScreenArea Decrease, ScreenArea Increase) RowBoxes(int column, int columns, int row, int step)
    {
        var (label, value, decrease, increase) = (Layout.FirstLabel, Layout.FirstValue, Layout.FirstDecrease, Layout.FirstIncrease);
        var gap = Layout.RowStep - (label.Bottom - label.Top + 1);
        var height = Math.Min(label.Bottom - label.Top + 1, step - gap);
        if (columns == 1)
        {
            return (Moved(label), Moved(value), Moved(decrease), Moved(increase));
        }
        const int ColumnGap = 10, ButtonWidth = 24, Space = 4;
        var width = (increase.Right - label.Left + 1 - ColumnGap) / 2;
        var left = label.Left + (column * (width + ColumnGap));
        var labelWidth = (width - (2 * ButtonWidth) - (3 * Space)) / 2;
        var valueLeft = left + labelWidth + Space;
        var decreaseLeft = left + width - (2 * ButtonWidth) - Space;
        return (Box(left, valueLeft - Space - 1), Box(valueLeft, decreaseLeft - Space - 1), Box(decreaseLeft, decreaseLeft + ButtonWidth - 1),
            Box(left + width - ButtonWidth, left + width - 1));

        ScreenArea Moved(MenuBox b) => new(b.Left, b.Top + (row * step), b.Right, b.Top + (row * step) + height - 1);
        ScreenArea Box(int from, int to) => new(from, label.Top + (row * step), to, label.Top + (row * step) + height - 1);
    }

    /// <summary>The command and argument of the element under the cursor (640 x 480), or None.</summary>
    public static (MenuCommand Command, int Argument) Pick(ScreenLayout screen, int x, int y) =>
        screen.Field(screen.FieldAt(x, y)) is { } field ? ((MenuCommand)field.Command, field.Argument) : (MenuCommand.None, 0);

    private static ScreenElement Text(ScreenArea area, string text) => new(0, 0, area, ScreenElementKind.Text, text);
}

/// <summary>
/// The menus as the plain frames a host draws (<see cref="ScreenKind.Menu"/>), and a click's command on the last frame drawn: the host's whole view of a menu's
/// layout. It keeps the last layout so that a click is picked on what was shown.
/// </summary>
/// <param name="screens">How the menus are laid out.</param>
// new: the runner's half of the menus' drawer interface (as ScreenFrameBuffer is the game screens')
public sealed class MenuFrames(MenuScreens screens)
{
    private readonly ScreenFrameBuffer _buffer = new();
    /// <summary>The layout used for both the last picture and the next click.</summary>
    public ScreenLayout LastLayout { get; private set; } = ScreenLayout.Empty;

    /// <summary>The frame of a list menu.</summary>
    public ScreenFrame Frame(ListMenu menu) => Shown(screens.Build(menu));

    /// <summary>The frame of the settings.</summary>
    public ScreenFrame Frame(SettingsMenu menu) => Shown(screens.Build(menu));

    /// <summary>The frame of the host's player list or its kick question (R6): the hosts name no layout of the core's.</summary>
    public ScreenFrame Frame(PlayerList list) => Shown(list.Layout());

    /// <summary>The frame of a layout made elsewhere (a session's wizard and game room, round R5), with the picture set a skin draws it over (<see cref="MultiplayerLook"/>).</summary>
    public ScreenFrame Frame(ScreenLayout layout, int set = 0) => Shown(layout, set);

    /// <summary>The command and argument under the cursor (640 x 480) in the last frame, or None.</summary>
    public (MenuCommand Command, int Argument) Pick(int x, int y) => MenuScreens.Pick(LastLayout, x, y);

    private ScreenFrame Shown(ScreenLayout layout, int set = 0)
    {
        LastLayout = layout;
        return _buffer.Frame(ScreenKind.Menu, set, 0, layout.Elements);
    }
}

/// <summary>The settings' rule inputs set on a walk: what a game started from the menus plays with.</summary>
// new: the settings to the walk, in the runner's types only (a host does not see the core's)
public static class SettingsToWalk
{
    /// <summary>The original's options these settings choose, set on the game (and on every world it builds after).</summary>
    public static void ApplyTo(this GameSettings settings, Walk.WalkGame game) => game.Options = settings.RuleInputs();

    /// <summary>Keep the room's rules when the local mouse or display settings change.</summary>
    public static void ApplyTo(this GameSettings settings, Walk.WalkGame game, RoomOptions options) =>
        game.Options = settings.RuleInputs() with
        {
            SafeMode = options.Safeguard, Difficulty = options.Difficulty, SpawnFrequency = options.Encounters,
        };

    /// <summary>
    /// The settings as the options book shows them when it opens over a walk: the view distance's slider and the mouse's up-down axis as the game's keys
    /// left them (the keypad's + and -, Tab); a walk without options leaves the settings as they are.
    /// </summary>
    // orig: ConFig_Display_ (config.c) -> GraphicsOptions_Query_ (gViewDist to the slider), KeyboardOptions_SetToCurrent_
    // (g_mouse_Y_axis to its drop list)
    public static GameSettings AsPlayed(this GameSettings settings, Walk.WalkGame? game) => game?.Options is { } o && o.ViewSlider >= 0
        ? settings with { Gameplay = settings.Gameplay with { ViewDistance = o.ViewSlider }, Mouse = settings.Mouse with { UpDownWalks = o.Mouse.TurnsWithY != 0 } }
        : settings;
}
