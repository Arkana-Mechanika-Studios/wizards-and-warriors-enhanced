using WW.Core.Sound;
using WW.Core.Text;
using static WW.Core.Screens.ClassicOptionsBook;

namespace WW.Core.Screens;

/// <summary>A row of the book's own page (the product's settings the original lacks): its label, its choices' texts, the choice and the default choice.</summary>
/// <param name="Label">What it says.</param>
/// <param name="Choices">Its values as plain names.</param>
/// <param name="Choice">The value chosen.</param>
/// <param name="Default">The value of the page's defaults.</param>
// new: a row of our own page, drawn as the original's drop lists
public sealed record OptionsRow(string Label, IReadOnlyList<string> Choices, int Choice, int Default);

/// <summary>
/// The options book: four pages of the original (sound, graphics, game, keyboard) and one of ours, over a working copy of the option sets. Sliders are dragged
/// by their knob, a drop list opens on its arrow and chooses on a click or on the button's release over a row, a key box waits for the next key (backspace
/// clears, escape keeps), the defaults button sets the page's defaults, the game page's reset adventures asks twice; the exit ball closes the book, which
/// the owner then reads (<see cref="Sets"/>, <see cref="OurRows"/>). Every click plays the click sound; the buttons show pressed 200 ms.
/// </summary>
// orig: ConFig_Display_, ConFig_DoMouseFieldInput_, ConFig_HandleKeys_, HandleDropListSelect_ (config.c)
// orig: HandleKeyPress_, WipeKeyAssignment_, GrabSlider_, UpdateConFOpButtons_ (config.c); tests: OptionsBookTests
public sealed partial class OptionsBook
{
    /// <summary>The key names that clear an action's keys and that leave the key dialog (the host names keys by SDL's names).</summary>
    public const string ClearKey = "Backspace", CancelKey = "Escape";

    private const int PressMs = 200, ListCount = 16;
    // our page: columns of seven rows, each a label and a drop list (their places: OurPageLayout)
    private const int OurTop = 150, OurStep = 26, OurListBottom = 340;

    private readonly OptionSets _defaults;
    private readonly bool _canReset;
    private readonly SoundCues? _sounds;
    private readonly Func<string, int> _width;
    private readonly StringTable _strings;
    private readonly IReadOnlyList<string[]> _items;
    private readonly Dictionary<OptionsCommand, int> _pressed = [];
    private int _activeList = -1, _hovered = -1, _sliding = -1, _slideOffset;
    private bool _dropHeld;
    private ButtonRequest? _request;
    private Action<int>? _answered;
    private OurPageLayout? _ourPlaces;

    /// <summary>
    /// The book over <paramref name="current"/>'s copy, at a page and a key screen (the original keeps both between openings); <paramref name="defaults"/> gives
    /// the keyboard page's defaults; <paramref name="ours"/> our page's rows; <paramref name="canReset"/>: reset adventures can be chosen (in the town, not in
    /// the world); <paramref name="textWidth"/> a text's width in font 3 (D6FNT40), which sizes the drop lists.
    /// </summary>
    public OptionsBook(OptionSets current, OptionSets defaults, IReadOnlyList<OptionsRow> ours, StringTable strings, Func<string, int>? textWidth, SoundCues? sounds,
        int page = FirstPage, int keyScreen = 0, bool canReset = true)
    {
        Sets = current.Copy();
        _defaults = defaults;
        OurRows = [.. ours];
        _strings = strings;
        _width = textWidth ?? (t => 5 * t.Length);
        _sounds = sounds;
        _canReset = canReset;
        Page = page;
        KeyScreen = keyScreen;
        _items = [.. DropLists.Select(l => l.Items.Select(n => strings.Text(ConfigStrings + n)).ToArray()), .. OurRows.Select(r => r.Choices.ToArray())];
    }

    /// <summary>The option sets as changed.</summary>
    public OptionSets Sets { get; }

    /// <summary>Our page's rows as changed.</summary>
    public List<OptionsRow> OurRows { get; }

    /// <summary>The page shown (0 sound, 1 graphics, 2 game, 3 keyboard, 4 ours).</summary>
    public int Page { get; private set; }

    /// <summary>The key list's screen (0 to 2).</summary>
    public int KeyScreen { get; private set; }

    /// <summary>The key action waiting for its key, or -1.</summary>
    public int Binding { get; private set; } = -1;

    /// <summary>The exit ball was clicked: the book is over.</summary>
    public bool Closed { get; private set; }

    /// <summary>Reset adventures was answered yes: the owner resets the adventures (once; it clears this).</summary>
    public bool ResetAsked { get; set; }

    /// <summary>The question open over the book (reset adventures), or null.</summary>
    public ButtonRequest? Request => _request;

    /// <summary>One turn: a question's turn; or the key the dialog waits for (<paramref name="keyName"/>); or the pointer: a slider dragged, a drop list's
    /// row followed, a click; the pressed buttons' time counted down.</summary>
    // orig: RunKeyPressLoop_ (config.c); the key dialog's wait for a key (the host names the key typed)
    // orig: ConFig_Display_ (config.c); one pass of its loop: RunKeyPressLoop_ or the fields, UpdateConFOpButtons_, ConFig_HandleKeys_, the input
    public void Turn(ScreenPointer pointer, int elapsedMs, string? keyName)
    {
        foreach (var button in _pressed.Keys.ToList())
        {
            _pressed[button] -= elapsedMs;
            if (_pressed[button] <= 0)
            {
                _pressed.Remove(button);
            }
        }
        if (_request is { } request)
        {
            request.Turn(pointer, elapsedMs);
            if (request.Closed)
            {
                _request = null;
                _answered?.Invoke(request.Answer);
            }
            return;
        }
        if (Binding >= 0)
        {
            if (keyName is not null)
            {
                PressKey(keyName);
            }
            return;
        }
        Slide(pointer);
        if (_activeList >= 0)
        {
            FollowList(pointer);
        }
        if (pointer.Clicked && _sliding < 0)
        {
            Click(pointer);
        }
    }

    /// <summary>The elements of the page: the tabs, the buttons, the sliders, the drop lists (the open one last), the key list, the key dialog, the info line.</summary>
    // orig: ConFig_SetMFields_Sound_, ConFig_SetMFields_Graphics_, ConFig_SetMFields_Game_ (config.c)
    // orig: ConFig_SetMFields_Keyboard_ (config.c); its places, values and order (exit, defaults, the tabs, the key list, the lists)
    // orig: ConFig_Draw_Sound_, ConFig_Draw_Graphics_, ConFig_Draw_Game_, ConFig_Draw_Keyboard_ (config.c)
    public ScreenLayout Layout
    {
        get
        {
            if (_request is { } request)
            {
                return request.Layout;
            }
            var open = _activeList >= 0;
            List<ScreenElement> e =
            [
                Field(OptionsCommand.Exit, 0, ExitBall, _pressed.ContainsKey(OptionsCommand.Exit)),
                Field(OptionsCommand.Defaults, 0, DefaultsButton, _pressed.ContainsKey(OptionsCommand.Defaults)),
            ];
            foreach (var tab in TabOrder)
            {
                e.Add(Field(OptionsCommand.Tab, tab, Tabs[tab], tab == Page) with { Text = tab == OurPage ? OurTitle : "" });
            }
            if (Page == GamePage)
            {
                // ghosted (refused) in the world: the argument 1
                e.Add(Field(OptionsCommand.Reset, _canReset ? 0 : 1, ResetButton, _pressed.ContainsKey(OptionsCommand.Reset)));
            }
            AddSliders(e);
            if (Page == KeyboardPage)
            {
                AddKeys(e);         // the keyboard page registers its key list before its two lists
            }
            AddLists(e);
            if (Page == OurPage)
            {
                for (var r = 0; r < OurRows.Count; r++)
                {
                    var (_, y) = OurPlace(r);
                    var column = r / OurPageLayout.PerColumn;
                    e.Add(Text(OptionsText.Label, ClassicOptionsBook.Box(OurPlaces.LabelX[column], y + 5, OurPlaces.LabelRoom[column], 14), OurRows[r].Label));
                }
            }
            if (open)
            {
                // while a list is open the original registers its fields only (the page is still drawn under it)
                e = [.. e.Select(element => element with { Inert = true })];
                AddOpenList(e);
            }
            if (Binding >= 0)
            {
                e.Add(Text(OptionsText.KeyDialog, KeyDialog, ""));
            }
            e.Add(Text(OptionsText.InfoLine, InfoBar, _strings.Text(InfoLine)));
            return new ScreenLayout(e);
        }
    }

    // the tabs in the order the original registers them: graphics, sound, game, keyboard; ours last
    // orig: ConFig_SetMFields_Sound_ (config.c); and the other pages' the same: values 1, 0, 2, 3 at (127, 54), (127, 86), (258, 54), (258, 86)
    private static ReadOnlySpan<int> TabOrder => [1, 0, 2, 3, OurPage];

    // a button of the book
    private static ScreenElement Field(OptionsCommand command, int argument, ScreenArea area, bool pressed = false) =>
        new((int)command, argument, area, ScreenElementKind.Button, "", pressed);

    private static ScreenElement Text(OptionsText kind, ScreenArea area, string text) => new(0, (int)kind, area, ScreenElementKind.Text, text);

    // the page's sliders: the knob, and its number box where it has one
    // orig: DrawSliderBoxData_ (config.c); the value "%d" in font 1 in its box (the value kept, the knob made from it)
    // orig: ConFig_Draw_Sound_, ConFig_Draw_Graphics_, ConFig_Draw_Game_ (config.c)
    private void AddSliders(List<ScreenElement> e)
    {
        for (var i = 0; i < Sliders.Count; i++)
        {
            var slider = Sliders[i];
            if (slider.Page != Page)
            {
                continue;
            }
            e.Add(Field(OptionsCommand.Slider, i, ClassicOptionsBook.Box(KnobX(i), slider.Y, KnobWidth, KnobHeight), _sliding == i));
            if (slider.BoxX >= 0)
            {
                e.Add(Text(OptionsText.SliderBox, ClassicOptionsBook.Box(slider.BoxX, slider.BoxY, SliderBoxWidth, SliderBoxHeight),
                    SliderValue(i).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            }
        }
    }

    // the page's closed drop lists: the box with its choice and the arrow; the keyboard's with their labels
    // orig: DrawDropList_, DrawDropListLabel_, SetDropListFields_ (config.c)
    private void AddLists(List<ScreenElement> e)
    {
        foreach (var list in ListsOfPage().Where(l => l != _activeList))
        {
            var (box, arrow) = Places(list);
            e.Add(Text(OptionsText.DropBox, box, _items[list][Choice(list)]));
            e.Add(Field(OptionsCommand.DropArrow, list, arrow));
            if (list is 14 or 15)
            {
                e.Add(Text(OptionsText.Label, ClassicOptionsBook.Box(box.Left - ListLabelOffset, box.Top + 5, ListLabelOffset - 4, 14), _strings.Text(KeyStrings + list - 14)));
            }
        }
    }

    // the open drop list, drawn last: its box, its arrow (open), its rows, the row under the pointer lit
    private void AddOpenList(List<ScreenElement> e)
    {
        var list = _activeList;
        var (box, arrow) = Places(list);
        e.Add(Text(OptionsText.DropBox, box, _items[list][Choice(list)]));
        e.Add(new ScreenElement((int)OptionsCommand.DropArrow, list, arrow, ScreenElementKind.Button, "", Pressed: true));
        // orig: SetDropListFields_ (config.c); the rows' field is the list's width (the box and the arrow's column), 12 a row and 2 more
        var top = RowsTop(list);
        var count = _items[list].Length;
        for (var row = 0; row < count; row++)
        {
            var bottom = top + (RowHeight * (row + 1)) + (row == count - 1 ? 2 : 0);
            e.Add(new ScreenElement((int)OptionsCommand.DropItem, row, new ScreenArea(box.Left, top + (RowHeight * row), arrow.Right, bottom),
                ScreenElementKind.Button, _items[list][row], row == _hovered));
        }
    }

    // the key list's screen: each row's label and box, the arrows to the other screens
    // orig: ConFig_Draw_Keyboard_, DrawKeyboardItem_, SetKeyboardBoxText_ (config.c); configstr 0, or the names
    private void AddKeys(List<ScreenElement> e)
    {
        if (KeyScreen < LastKeyScreen)
        {
            e.Add(Field(OptionsCommand.NextKeys, 0, NextKeys, _pressed.ContainsKey(OptionsCommand.NextKeys)));
        }
        if (KeyScreen > 0)
        {
            e.Add(Field(OptionsCommand.PreviousKeys, 0, PreviousKeys, _pressed.ContainsKey(OptionsCommand.PreviousKeys)));
        }
        foreach (var row in KeyRows.Where(r => r.Screen == KeyScreen))
        {
            var keys = Sets.Keys[row.Action];
            var text = keys.Count == 0 ? _strings.Text(ConfigStrings) : string.Join(", ", keys.Take(2).Select(KeyName));
            e.Add(Text(OptionsText.Label, ClassicOptionsBook.Box(KeyLabelX, row.Y + 2, KeyX - KeyLabelX - 2, 10), _strings.Text(KeyStrings + row.Label)));
            e.Add(new ScreenElement((int)OptionsCommand.KeyBox, row.Action, ClassicOptionsBook.Box(KeyX, row.Y, KeyBoxWidth, KeyBoxHeight), ScreenElementKind.Button,
                text, Binding == row.Action));
        }
    }

    /// <summary>Our page's tab's title (the original's tabs have theirs in the page's picture).</summary>
    public string OurTitle { get; init; } = "display";

    /// <summary>
    /// A text's width on our page as the host draws it in the shown words (a language pack's: its lettering), in the 640 x 480 screen's pixels; null (English):
    /// the list font's measure and the original-style places. Our page is then laid out for the words (<see cref="OurPageLayout"/>), and the original pages'
    /// drop lists widened for them where the page has room (<see cref="ClassicOptionsBook.DropListEnds"/>).
    /// </summary>
    public Func<string, int>? ShownWidth { get; init; }

    // our page's places, laid out once for its rows' words
    private OurPageLayout OurPlaces => _ourPlaces ??= OurPageLayout.Of(OurRows, _width, ShownWidth);

    /// <summary>How a key's name shows in a key box (the host's own names: the original's key items' names where it has them).</summary>
    public Func<string, string> KeyName { get; init; } = name => name.ToUpperInvariant();

    // a click: the field under the pointer, or nothing (an open list closes)
    // orig: ConFig_DoMouseFieldInput_ (config.c); a press edge on a field, its value's case; sfxHandle[23]
    private void Click(ScreenPointer pointer)
    {
        var field = Layout.Field(Layout.FieldAt(pointer.X, pointer.Y));
        if (field is null)
        {
            _activeList = -1;
            return;
        }
        var command = (OptionsCommand)field.Command;
        if (command == OptionsCommand.Reset && !_canReset)
        {
            _sounds?.Play(InterfaceSounds.Refuse);
            return;
        }
        _sounds?.Play(InterfaceSounds.Click);
        switch (command)
        {
            case OptionsCommand.Tab:
                Page = field.Argument;
                break;
            case OptionsCommand.Exit:
                _pressed[command] = PressMs;
                Closed = true;
                break;
            case OptionsCommand.Defaults:
                _pressed[command] = PressMs;
                PageDefaults();
                break;
            case OptionsCommand.Reset:
                _pressed[command] = PressMs;
                Ask(ResetWarning, _ => Ask(ResetQuestion, yes => ResetAsked = yes != 0), warning: true);
                break;
            case OptionsCommand.Slider:
                _sliding = field.Argument;
                _slideOffset = KnobX(field.Argument) - pointer.X;
                break;
            case OptionsCommand.DropArrow:
                OpenOrClose(field.Argument, pointer);
                break;
            case OptionsCommand.DropItem:
                Choose(_activeList, _hovered);         // HandleDropListWindow_: the row the pointer lit last (gDropChoice)
                break;
            case OptionsCommand.KeyBox:
                Binding = field.Argument;
                break;
            case OptionsCommand.NextKeys or OptionsCommand.PreviousKeys:
                _pressed[command] = PressMs;
                KeyScreen = Within(KeyScreen + (command == OptionsCommand.NextKeys ? 1 : -1), 0, LastKeyScreen);
                break;
        }
    }

    // orig: HandleDropListButton_ (config.c): an open list closes; a closed one opens with the row of its choice lit, the button held
    private void OpenOrClose(int list, ScreenPointer pointer)
    {
        if (_activeList == list)
        {
            _activeList = -1;
            return;
        }
        _activeList = list;
        _hovered = Choice(list);
        _dropHeld = pointer.Held;
    }

    // the open list's row under the pointer is lit; the button released over a row (after the press that opened it) chooses that row
    // orig: HandleDropListSelect_ (config.c); gDropFirstPress, gDropFirstRelease
    private void FollowList(ScreenPointer pointer)
    {
        var released = _dropHeld && !pointer.Held;
        _dropHeld &= pointer.Held;
        var (box, arrow) = Places(_activeList);
        var top = RowsTop(_activeList);
        if (pointer.X < box.Left - 1 || pointer.X > arrow.Right - 3)
        {
            return;
        }
        for (var row = 0; row < _items[_activeList].Length; row++)
        {
            if (pointer.Y >= top + (RowHeight * row) && pointer.Y <= top + (RowHeight * (row + 1)))
            {
                _hovered = row;
            }
        }
        if (released && pointer.Y >= top && pointer.Y <= top + (RowHeight * _items[_activeList].Length))
        {
            Choose(_activeList, _hovered);
        }
    }

    // a knob held follows the pointer along its track; released, it stays
    // orig: ConFig_HandleKeys_ (config.c); the knob's x the pointer's and the grab's offset, held to the track; its value (x - left) / 96 * 100
    private void Slide(ScreenPointer pointer)
    {
        if (_sliding < 0)
        {
            return;
        }
        if (!pointer.Held)
        {
            _sliding = -1;
            return;
        }
        var slider = Sliders[_sliding];
        var x = Within(pointer.X + _slideOffset, slider.Left, slider.Left + Track);
        // the original's float product truncated: exact in whole numbers over the 96 pixels; the tenths rounded (floor(v * 0.1 + 0.5))
        var value = (x - slider.Left) * 100 / Track;
        SetSliderValue(_sliding, slider.Tenths ? (value + 5) / 10 : value);
    }

    // the key the dialog waited for: backspace clears the action's keys, escape keeps them, any other is taken from every action and becomes the newest
    // orig: HandleKeyPress_, WipeKeyAssignment_ (config.c)
    private void PressKey(string name)
    {
        var keys = Sets.Keys[Binding];
        if (name == ClearKey)
        {
            keys.Clear();
        }
        else if (name != CancelKey)
        {
            foreach (var other in Sets.Keys)
            {
                other.RemoveAll(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));
            }
            keys.Insert(0, name);
            if (keys.Count > 2)
            {
                keys.RemoveRange(2, keys.Count - 2);
            }
        }
        Binding = -1;
    }

    // a list's row chosen: the list closes, its option changes (a preset list sets its whole set)
    // orig: ConFig_DoMouseFieldInput_ (config.c); the item values' cases
    private void Choose(int list, int row)
    {
        _activeList = -1;
        var g = Sets.Graphics;
        switch (list)
        {
            case 0:
                g[OptionSets.View] = row;
                break;
            case 1:
                Sets.SetGraphicsDefaults(row, g[OptionSets.Driver]);
                break;
            case 2:
                Sets.SetGraphicsDefaults(row != 0 ? 2 : 1, row);
                g[OptionSets.MipDetail] = row != 0 ? 2 : Within(g[OptionSets.MipDetail], 0, 1);
                break;
            case >= 3 and <= 7:
                g[list] = row;
                break;
            case 8:
                Sets.SetGameDefaults(row);
                break;
            case >= 9 and <= 13:
                Sets.Game[list - 8] = row;
                break;
            case 14 or 15:
                Sets.MouseAxes[list - 14] = row;
                break;
            default:
                OurRows[list - ListCount] = OurRows[list - ListCount] with { Choice = row };
                break;
        }
    }

    // the page's defaults
    // orig: SoundOptions_SetDefaults_ (config.c); the sound page's (100, 75, 100, 100, 100)
    // orig: ConFig_DoMouseFieldInput_ (config.c); value 4: SoundOptions_SetDefaults_, GraphicsOptions_SetDefaults_ (High with a 3D driver, else
    // Medium), GameOptions_SetDefaults_(1), KeyboardOptions_SetDefaults_
    private void PageDefaults()
    {
        switch (Page)
        {
            case SoundPage:
                OptionSets.SoundDefaults.ToArray().CopyTo(Sets.Sound, 0);
                break;
            case GraphicsPage:
                var driver = Sets.Graphics[OptionSets.Driver];
                Sets.SetGraphicsDefaults(driver != 0 ? 2 : 1, driver);
                break;
            case GamePage:
                Sets.SetGameDefaults(1);
                break;
            case KeyboardPage:
                _defaults.MouseAxes.CopyTo(Sets.MouseAxes, 0);
                for (var a = 0; a < OptionSets.KeyActions; a++)
                {
                    Sets.Keys[a] = [.. _defaults.Keys[a]];
                }
                break;
            default:
                for (var r = 0; r < OurRows.Count; r++)
                {
                    OurRows[r] = OurRows[r] with { Choice = OurRows[r].Default };
                }
                break;
        }
    }

    // a request over the book (the reset's warning and question)
    // orig: D6Warn_, YNReq_ (msgreq.c) as ConFig_DoMouseFieldInput_'s value 28 calls them
    private void Ask(int text, Action<int> answered, bool warning = false)
    {
        _request = new ButtonRequest(_strings.Text(text), new ClassicRequestLayout(), _sounds, warning);
        _answered = answered;
    }

    // the lists of the page shown: the original's (the keyboard's two on the key list's first screen only), or ours (one a row)
    // orig: ConFig_Draw_Keyboard_ (config.c); lists 14 and 15 with gKeyCurScreen 0
    private IEnumerable<int> ListsOfPage() => Page == OurPage ? Enumerable.Range(ListCount, OurRows.Count)
        : Enumerable.Range(0, ListCount).Where(l => DropLists[l].Page == Page && (Page != KeyboardPage || KeyScreen == 0));

    // a list's choice
    private int Choice(int list) => list switch
    {
        0 => Sets.Graphics[OptionSets.View],
        1 => Sets.Graphics[OptionSets.Level],
        >= 2 and <= 7 => Sets.Graphics[list],
        >= 8 and <= 13 => Sets.Game[list - 8],
        14 or 15 => Sets.MouseAxes[list - 14],
        _ => OurRows[list - ListCount].Choice,
    } is var c && c >= 0 && c < _items[list].Length ? c : 0;

    // the first row's top of a list: under the box, or above it for a list that opens upward
    private int RowsTop(int list)
    {
        var (box, _) = Places(list);
        var height = (RowHeight * _items[list].Length) + 2;
        var up = list < ListCount ? DropLists[list].Up : box.Bottom + height > OurListBottom;
        return up ? box.Top - height + 1 : box.Bottom + 1;
    }

    private (int X, int Y) OurPlace(int row) =>
        (OurPlaces.ListX[row / OurPageLayout.PerColumn], OurTop + (OurStep * (row % OurPageLayout.PerColumn)));

    // a slider's value and its knob's x: left + round(value * 0.96) (the game speed's tenths first)
    private int SliderValue(int slider) => slider switch
    {
        < 5 => Sets.Sound[slider],
        5 => Sets.Graphics[OptionSets.Gamma],
        6 => Sets.Graphics[OptionSets.Distance],
        _ => Sets.Game[OptionSets.GameSpeed],
    };

    private void SetSliderValue(int slider, int value)
    {
        switch (slider)
        {
            case < 5:
                Sets.Sound[slider] = value;
                break;
            case 5:
                Sets.Graphics[OptionSets.Gamma] = value;
                break;
            case 6:
                Sets.Graphics[OptionSets.Distance] = value;
                break;
            default:
                Sets.Game[OptionSets.GameSpeed] = value;
                break;
        }
    }

    // orig: SoundOptions_SetToCurrent_, GameOptions_SetToCurrent_ (config.c): left + floor(value * 0.01 * 96 + 0.5)
    private int KnobX(int slider)
    {
        var s = Sliders[slider];
        var percent = s.Tenths ? SliderValue(slider) * 10 : SliderValue(slider);
        return s.Left + (((percent * Track) + 50) / 100);
    }
}
