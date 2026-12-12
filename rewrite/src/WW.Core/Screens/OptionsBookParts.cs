namespace WW.Core.Screens;

/// <summary>The options book's commands: what a click on an element gives.</summary>
// orig: ConFig_DoMouseFieldInput_ (config.c); the field values it switches on, grouped
public enum OptionsCommand
{
    /// <summary>Nothing (a text, a picture).</summary>
    None = 0,
    /// <summary>A page's tab (argument: the page; values 0 to 3, our page 4).</summary>
    Tab,
    /// <summary>The exit ball: the options kept, the book closed (value 81).</summary>
    Exit,
    /// <summary>The page's defaults (value 4).</summary>
    Defaults,
    /// <summary>Reset adventures, the game page (value 28).</summary>
    Reset,
    /// <summary>A slider's knob (argument: the slider; values 5 to 9, 26, 27, 42).</summary>
    Slider,
    /// <summary>A drop list's arrow (argument: the list).</summary>
    DropArrow,
    /// <summary>A row of the open drop list (argument: the row).</summary>
    DropItem,
    /// <summary>A key list's box: the next key pressed is bound (argument: the key action; values 43 to 74).</summary>
    KeyBox,
    /// <summary>The key list's next screen (value 75).</summary>
    NextKeys,
    /// <summary>The key list's previous screen (value 76).</summary>
    PreviousKeys,
}

/// <summary>What an element without a command shows, as its argument: the drawer's way to tell the book's texts and pictures apart.</summary>
// new: the kinds of the book's texts, for a host's skin
public enum OptionsText
{
    /// <summary>A drop list's box with its choice (font 3, white, on black in its border).</summary>
    DropBox = 1,
    /// <summary>A slider's number box (slid_box.bmp, font 1).</summary>
    SliderBox,
    /// <summary>A key list row's or a keyboard list's label (font 3, gold).</summary>
    Label,
    /// <summary>The key dialog: "Press desired key..." (keydlg.bmp).</summary>
    KeyDialog,
    /// <summary>The info bar's line.</summary>
    InfoLine,
}

/// <summary>A drop list of the book: where it stands, its items' strings, whether it opens upward.</summary>
/// <param name="Page">Its page.</param>
/// <param name="X">The box's left.</param>
/// <param name="Y">The box's top.</param>
/// <param name="Items">Its items' texts.</param>
/// <param name="Up">It opens upward.</param>
// orig: CreateDropList_, AddDropListItem_ (config.c); InitConFigBook_'s lists 0 to 15
public sealed record OptionsDropList(int Page, int X, int Y, IReadOnlyList<string> Items, bool Up = false);

/// <summary>A slider of the book: its page, knob row, track's left, its number box's place (none: -1) and the value's scale (1, or 0.1 for 0 to 10).</summary>
/// <param name="Page">Its page.</param>
/// <param name="Y">The knob's row.</param>
/// <param name="Left">The track's left: the knob's x at 0 (96 more at the most).</param>
/// <param name="BoxX">The number box's left, -1 for none.</param>
/// <param name="BoxY">The number box's top.</param>
/// <param name="Tenths">The value runs 0 to 10 (the game speed), else 0 to 100.</param>
// orig: ConFig_Display_ (config.c): gConSlider's places; DrawSliderBoxData_ (config.c): the boxes' places and scales
public sealed record OptionsSlider(int Page, int Y, int Left, int BoxX, int BoxY, bool Tenths = false);

/// <summary>A row of the key list: its screen, its key action, its label's string and its row.</summary>
/// <param name="Screen">The key list's screen (0 to 2).</param>
/// <param name="Action">The key action (gKeyList's index).</param>
/// <param name="Label">The label's string (keyfigstr: 4300 + n).</param>
/// <param name="Y">The row's top.</param>
// orig: KeyboardOptions_Init_ (config.c); ConFig_Draw_Keyboard_: the rows each screen shows
public sealed record OptionsKeyRow(int Screen, int Action, int Label, int Y);

/// <summary>The classic book's places and its lists' strings (configstr: 4000 + n), as the original makes them.</summary>
// orig: InitConFigBook_, ConFig_SetMFields_Sound_, ConFig_SetMFields_Graphics_, ConFig_SetMFields_Game_ (config.c)
public static class ClassicOptionsBook
{
    /// <summary>The pages: sound, graphics, game, keyboard, and ours (the product's own settings).</summary>
    public const int SoundPage = 0, GraphicsPage = 1, GamePage = 2, KeyboardPage = 3, OurPage = 4;

    /// <summary>The page the book first opens at: the game's.</summary>
    // orig: _gCurFDrop (config.c); 2 in the EXE's data
    public const int FirstPage = GamePage;

    /// <summary>The page's picture place: 440 x 374 at (100, 0).</summary>
    public const int PageX = 100, PageY = 0;

    /// <summary>The configstr strings' first id.</summary>
    public const int ConfigStrings = 4000;

    /// <summary>The keyfigstr strings' first id.</summary>
    public const int KeyStrings = 4300;

    /// <summary>The info bar's line over the options ball ("Go To Game Options Screen"), which the book leaves shown.</summary>
    public const int InfoLine = 8518;

    /// <summary>The warning and the question of reset adventures (configstr 44, 45).</summary>
    public const int ResetWarning = 4044, ResetQuestion = 4045;

    /// <summary>The tabs' places (104 x 29), by page; ours stands in the box the world view uses in the world.</summary>
    public static IReadOnlyList<ScreenArea> Tabs { get; } =
        [Box(127, 86, 104, 29), Box(127, 54, 104, 29), Box(258, 54, 104, 29), Box(258, 86, 104, 29), Box(410, 86, 104, 29)];

    /// <summary>The exit ball, the defaults button, reset adventures, the key list's next and previous arrows.</summary>
    public static ScreenArea ExitBall => Box(105, 342, 29, 29);

    /// <inheritdoc cref="ExitBall"/>
    public static ScreenArea DefaultsButton => Box(277, 346, 88, 22);

    /// <inheritdoc cref="ExitBall"/>
    public static ScreenArea ResetButton => Box(418, 138, 88, 22);

    /// <inheritdoc cref="ExitBall"/>
    public static ScreenArea NextKeys => Box(455, 342, 29, 29);

    /// <inheritdoc cref="ExitBall"/>
    public static ScreenArea PreviousKeys => Box(415, 342, 29, 29);

    /// <summary>The key dialog's place (keydlg.bmp, 215 x 128).</summary>
    public static ScreenArea KeyDialog => Box(212, 189, 215, 128);

    /// <summary>The info bar's line.</summary>
    public static ScreenArea InfoBar => new(146, 455, 493, 470);

    /// <summary>The knob's size (slider.bmp), the number box's (slid_box.bmp), a drop list's arrow (adown_up.bmp), a list row's height, a key box's size.</summary>
    public const int KnobWidth = 17, KnobHeight = 20, SliderBoxWidth = 29, SliderBoxHeight = 16, Arrow = 23, RowHeight = 12, KeyBoxWidth = 140, KeyBoxHeight = 12;

    /// <summary>The track's length: the knob's x runs over 96 pixels.</summary>
    public const int Track = 96;

    /// <summary>The key list's column and its label's offset to the left.</summary>
    public const int KeyX = 290, KeyLabelX = 178;

    /// <summary>The sliders: 0 to 4 the sound page's (master, music, speech, sound effects, ambient), 5 gamma, 6 view distance, 7 the game speed.</summary>
    public static IReadOnlyList<OptionsSlider> Sliders { get; } =
    [
        new(SoundPage, 153, 259, 302, 179), new(SoundPage, 216, 150, 192, 242), new(SoundPage, 290, 152, 194, 316), new(SoundPage, 216, 366, 408, 242),
        new(SoundPage, 291, 367, 409, 317), new(GraphicsPage, 194, 426, -1, 0), new(GraphicsPage, 272, 426, -1, 0), new(GamePage, 303, 395, 438, 327, Tenths: true),
    ];

    /// <summary>The drop lists 0 to 15, with their items' configstr numbers.</summary>
    public static IReadOnlyList<(int Page, int X, int Y, int[] Items, bool Up)> DropLists { get; } =
    [
        (GraphicsPage, 434, 159, [1, 2], false), (GraphicsPage, 205, 160, [3, 4, 5], false), (GraphicsPage, 205, 192, [6, 7, 46, 47], false),
        (GraphicsPage, 205, 238, [8, 9], false), (GraphicsPage, 434, 239, [10, 11], false), (GraphicsPage, 205, 269, [12, 13, 14], false),
        (GraphicsPage, 204, 316, [15, 16, 17, 18], true), (GraphicsPage, 434, 316, [19, 20, 21], true),
        (GamePage, 233, 138, [22, 23, 24], false), (GamePage, 233, 177, [25, 26, 27], false), (GamePage, 233, 212, [28, 29, 30], false),
        (GamePage, 233, 246, [31, 32, 33, 34], false), (GamePage, 466, 177, [35, 36], false), (GamePage, 466, 212, [37, 38], false),
        (KeyboardPage, 230, 138, [39, 40], false), (KeyboardPage, 450, 138, [39, 40], false),
    ];

    /// <summary>
    /// Where the page has something next on each drop list's row (0 to 15), the room a list widened for a language pack's words may take up to: the left of
    /// the page picture's painted label or button to its right (measured on the pages' pictures), the keyboard's second list's label, or the page's right end
    /// (532, where our page's arrows end) for a list with nothing to its right.
    /// </summary>
    // new: the original sizes each list on its English items (ReCalcDropListSize_); these ends are ours, for the longer words of a translation
    public static IReadOnlyList<int> DropListEnds { get; } = [532, 363, 383, 347, 532, 335, 336, 532, 419, 335, 329, 532, 532, 532, 370, 532];

    /// <summary>The keyboard lists' labels (keyfigstr 0 and 1: "X Axis Action:", "Y Axis Action:"), 80 pixels left of their box.</summary>
    public const int ListLabelOffset = 80;

    /// <summary>The key list's rows by screen, in the order the original registers their fields (screen 1's by entry, each at its own row).</summary>
    // orig: ConFig_SetMFields_Keyboard_ (config.c); screen 1's entries 17 to 24 at rows 194, 138, 152, 166, 208, 222, 180, 236
    public static IReadOnlyList<OptionsKeyRow> KeyRows { get; } =
    [
        .. new[] { (0, 2), (1, 3), (2, 4), (3, 5), (4, 6), (5, 7), (6, 8), (7, 9), (8, 10), (9, 11), (10, 12), (12, 25) }.Select((r, i) => new OptionsKeyRow(0, r.Item1, r.Item2, 166 + (14 * i))),
        .. new[] { (17, 22, 194), (18, 18, 138), (19, 19, 152), (20, 20, 166), (21, 23, 208), (22, 24, 222), (23, 21, 180), (24, 26, 236) }
            .Select(r => new OptionsKeyRow(1, r.Item1, r.Item2, r.Item3)),
        .. new[] { (26, 28), (27, 29), (28, 30), (25, 27), (29, 31), (30, 32), (31, 33) }.Select((r, i) => new OptionsKeyRow(2, r.Item1, r.Item2, 138 + (14 * i))),
    ];

    /// <summary>The key list's last screen.</summary>
    public const int LastKeyScreen = 2;

    /// <summary>A value held between two others.</summary>
    public static int Within(int value, int least, int most) => value < least ? least : value > most ? most : value;

    /// <summary>A box at a corner of a size, both corners inside (as the original's fields: <c>SetMField_(x, y, x + w, y + h)</c>).</summary>
    public static ScreenArea Box(int x, int y, int width, int height) => new(x, y, x + width, y + height);
}
