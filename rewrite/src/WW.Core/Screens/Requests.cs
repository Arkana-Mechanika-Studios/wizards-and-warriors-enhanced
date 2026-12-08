using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>The named commands of a request: its two buttons (yes or OK on the left, no or cancel on the right).</summary>
// orig: SetMsgButtFields_ (msgreq.c); the requests read the field's number (1, 2), not its value
public enum RequestCommand
{
    /// <summary>Nothing under the cursor.</summary>
    None = 0,
    /// <summary>The left button: yes, OK.</summary>
    Left = 1,
    /// <summary>The right button: no, cancel.</summary>
    Right = 2,
}

/// <summary>The layout of a request's window: where its two buttons are and what the pointer is on. A replacement layout implements it.</summary>
// new: the door between the requests' rules and their places; the original's places are ClassicRequestLayout
public interface IRequestLayout
{
    /// <summary>The request's elements: its text and its two buttons (the left one pressed or the right one, or neither).</summary>
    ScreenLayout Build(string text, int pressed);

    /// <summary>The text request's elements: its prompt's lines, the input field, the line typed (its cursor shown or not) and its two buttons.</summary>
    ScreenLayout BuildText(TextRequestForm form, string prompt, string text, bool cursor, int pressed);

    /// <summary>The button the pointer is on, in the layout as last built.</summary>
    RequestCommand Pick(ScreenPointer pointer);
}

/// <summary>
/// The forms of the text request: where its prompt stands, what its buttons show and in which font its line is written. All four draw the window without
/// its inset, a dark field 220 x 17 at (43, 53) in it, the line typed centred on the window's middle with a blinking cursor after it, OK on the left button.
/// </summary>
// orig: GetNewPCName_, GetPCName_ (pccreate.c), GetEnchantItemName_ (townmage.c), SR_GetDescription_ (sr_game.c)
public enum TextRequestForm
{
    /// <summary>Party creation's name (GetNewPCName_): the prompt at row 12, its second line at row 28; the right button the cancel sign.</summary>
    NewName,
    /// <summary>A member's new name (GetPCName_): the prompt at row 22; OK on both buttons.</summary>
    Name,
    /// <summary>An enchanted item's name (GetEnchantItemName_): the prompt at row 22; the right button the cancel sign.</summary>
    ItemName,
    /// <summary>The save's description (SR_GetDescription_): the prompt at row 22; the cancel sign; the line in font 3 three rows lower, its cursor character 127.</summary>
    Description,
}

/// <summary>The text request's cursor: hidden at first, then shown and hidden in turn each time 200 ms of the turns' time have run out.</summary>
// orig: MsgReqInputStrVerify_ ([ebp-0x24], [ebp-0x34]), MsgReqSpokeInputStrVerify_ ([ebp-0x2c], [ebp-0x30]) (msgreq.c); g_frameMS counted
public sealed class RequestCursor
{
    /// <summary>The time between two changes (ms).</summary>
    public const int BlinkMs = 200;
    private int _left = BlinkMs;

    /// <summary>The cursor is drawn now.</summary>
    public bool Shown { get; private set; }

    /// <summary>One turn of <paramref name="elapsedMs"/>: the countdown, and the change when it runs out.</summary>
    public void Turn(int elapsedMs)
    {
        if (_left > elapsedMs)
        {
            _left -= elapsedMs;
            return;
        }
        Shown = !Shown;
        _left = BlinkMs;
    }
}

/// <summary>
/// The original's request window: 304 x 143 pixels, centred over the view, its bottom 28 pixels above the view's; the two buttons (34 x 34) at 25 and 244
/// pixels from its left, 94 below its top.
/// </summary>
// orig: YNReqSpoke_, D6WarnSpoke_, MsgReqSpokeInputStrVerify_, SetMsgButtFields_ (msgreq.c); the window at
// (320 - w / 2, 374 - h - 28) of gMsgReqBack's size and the buttons at msgButtX[0] and [2]: the window's and the buttons' sizes are the pictures', taken from
// the recorded field table (193,297,227,331 and 412,297,446,331 on every request line of the session and the requests tour)
// tests: RequestsTests, the replays (screen trace hooks 9 to 11)
public sealed class ClassicRequestLayout : IRequestLayout
{
    private const int WindowWidth = 304, WindowHeight = 143, CentreX = 320, ViewBottom = 374, Margin = 28;
    private const int LeftButtonX = 25, RightButtonX = 244, ButtonY = 94, ButtonSize = 34;
    private ScreenLayout _built = ScreenLayout.Empty;

    /// <summary>The window's place.</summary>
    public static ScreenArea Window => new(Left, Top, Left + WindowWidth, Top + WindowHeight);

    private static int Left => CentreX - WindowWidth / 2;

    private static int Top => ViewBottom - WindowHeight - Margin;

    /// <inheritdoc/>
    public ScreenLayout Build(string text, int pressed)
    {
        _built = new ScreenLayout(
        [
            new(0, 0, Window, ScreenElementKind.Text, text),
            new((int)RequestCommand.Left, 0, Button(LeftButtonX), ScreenElementKind.Button, "", pressed == 1),
            new((int)RequestCommand.Right, 1, Button(RightButtonX), ScreenElementKind.Button, "", pressed == 0),
        ]);
        return _built;
    }

    /// <summary>The arguments of the text request's text elements: its prompt's lines (0, 1), the field, the line typed in font 6 or in font 3.</summary>
    public const int PromptLine = 0, InputField = 2, InputLine = 3, InputLineSmall = 4;

    /// <summary>The picture set of the text request's frames: the window without the yes/no request's inset.</summary>
    public const int TextFrameSet = 1;

    /// <summary>The look of a text request's button showing OK (<see cref="ScreenElement.SecondLook"/>) and the cancel sign.</summary>
    public const int OkLook = ScreenElement.SecondLook, CancelLook = 2;

    /// <inheritdoc/>
    // orig: GetNewPCName_ (pccreate.c); the title in font 6 at (x + bw / 2 - w / 2, 374 - bh - 16), the second line at 374 - bh; DrawMsgReq_(x, y, 0)
    // orig: GetPCName_ (pccreate.c), GetEnchantItemName_ (townmage.c), SR_GetDescription_ (sr_game.c); the title at y + 22
    // orig: MsgReqInputStrVerify_ (msgreq.c); D6_Canvas_FillArea_(x + 43, y + 53, 220, 17, 0xE0), the text in font 6 centred on x + 152 at y + 55, '_'
    // orig: MsgReqSpokeInputStrVerify_ (msgreq.c); the same field, the text in font 3 at y + 58 (SR_GetDescription_'s 0x3A), the cursor 0x7F
    // orig: SetMsgButtFields_ (msgreq.c); the pictures 2 (OK) and 3 (TRAPBS0: the cancel sign) of gMsgButt, GetPCName_'s 2 and 2
    public ScreenLayout BuildText(TextRequestForm form, string prompt, string text, bool cursor, int pressed)
    {
        var lines = prompt.Split('~');
        var rows = form == TextRequestForm.NewName ? new[] { 12, 28 } : [22];
        var elements = new List<ScreenElement>();
        for (var i = 0; i < Math.Min(lines.Length, rows.Length); i++)
        {
            elements.Add(new(0, PromptLine + i, new(Left, Top + rows[i], Left + WindowWidth, Top + rows[i] + PromptHeight), ScreenElementKind.Text, lines[i]));
        }
        elements.Add(new(0, InputField, new(Left + FieldX, Top + FieldY, Left + FieldX + FieldWidth - 1, Top + FieldY + FieldHeight - 1), ScreenElementKind.Text));
        // the line's place is centred on the window's middle (x + 152), where the original centres the text
        var line = new ScreenArea(Left + (WindowWidth / 2) - (FieldWidth / 2), Top + FieldY, Left + (WindowWidth / 2) + (FieldWidth / 2) - 1, Top + FieldY + FieldHeight - 1);
        elements.Add(new(0, form == TextRequestForm.Description ? InputLineSmall : InputLine, line, ScreenElementKind.Text, text) { Variant = cursor ? ScreenElement.SecondLook : -1 });
        var right = form == TextRequestForm.Name ? OkLook : CancelLook;
        elements.Add(new((int)RequestCommand.Left, 0, Button(LeftButtonX), ScreenElementKind.Button, "", pressed == 1) { Variant = OkLook });
        elements.Add(new((int)RequestCommand.Right, right, Button(RightButtonX), ScreenElementKind.Button, "", pressed == 0) { Variant = right });
        _built = new ScreenLayout(elements);
        return _built;
    }

    private const int PromptHeight = 16, FieldX = 43, FieldY = 53, FieldWidth = 220, FieldHeight = 17;

    /// <inheritdoc/>
    public RequestCommand Pick(ScreenPointer pointer) => (RequestCommand)_built.FieldAt(pointer.X, pointer.Y);

    private static ScreenArea Button(int x) => new(Left + x, Top + ButtonY, Left + x + ButtonSize, Top + ButtonY + ButtonSize);
}

/// <summary>
/// A request with two buttons, modal: the yes/no question (its answer 1 yes, 0 no) or the warning (two buttons, no answer). A click on a button presses it for
/// 500 ms, then the request closes. No key answers it. The world stands still behind it (single play).
/// </summary>
/// <param name="text">The question or the warning (a <c>~</c> breaks the line).</param>
/// <param name="layout">Where its buttons are.</param>
/// <param name="sounds">Where the interface sounds go; none for a request without sound.</param>
/// <param name="warning">A warning: both buttons show OK (their elements' <see cref="ScreenElement.SecondLook"/>), not yes and no.</param>
// orig: YNReqSpoke_, D6WarnSpoke_ (msgreq.c); as the original behaves. Their world frame runs only in a network game
// C: DrawMsgButt_'s picture: 0 yes and 1 no for the question, 2 (OK) on both buttons for the warning
// tests: RequestsTests, the replays (screen trace hooks 9 and 10)
public sealed class ButtonRequest(string text, IRequestLayout layout, SoundCues? sounds = null, bool warning = false)
{
    private bool _opened;

    /// <summary>How long a pressed button shows before the request closes (ms).</summary>
    public const int PressMs = 500;

    /// <summary>The text.</summary>
    public string Text => text;

    /// <summary>The answer: 1 the left button, 0 the right (the warning's is not read).</summary>
    public int Answer { get; private set; }

    /// <summary>The button shown pressed: 1 the left, 0 the right, -1 none.</summary>
    public int Pressed { get; private set; } = -1;

    /// <summary>The press's time left (ms).</summary>
    public int PressLeft { get; private set; }

    /// <summary>The request has closed: <see cref="Answer"/> is final.</summary>
    public bool Closed { get; private set; }

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>The button the last turn read under the pointer.</summary>
    public RequestCommand LastPick { get; private set; }

    /// <summary>Called once a turn where the original's screen trace writes the request's line (the pointer read); null in a game.</summary>
    // new: an observer, no work of the original's
    public Action? InputRead { get; set; }

    /// <summary>One turn: the buttons registered and the pointer read; a running press counts down and closes the request; else a click presses a button.</summary>
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        Layout = layout.Build(text, Pressed);
        if (warning)
        {
            Layout = new ScreenLayout([.. Layout.Elements.Select(e => e.Kind == ScreenElementKind.Button ? e with { Variant = ScreenElement.SecondLook } : e)]);
        }
        LastPick = layout.Pick(pointer);
        InputRead?.Invoke();
        if (!_opened)
        {
            // orig: YNReqSpoke_, D6WarnSpoke_ (msgreq.c); sfxHandle[25] once, after the first frame of the request
            _opened = true;
            sounds?.Play(InterfaceSounds.Ready);
        }
        if (PressLeft != 0)
        {
            if (PressLeft > elapsedMs)
            {
                PressLeft -= elapsedMs;
            }
            else
            {
                Closed = true;
            }
            return;
        }
        if (!pointer.Clicked || LastPick == RequestCommand.None)
        {
            return;
        }
        // orig: YNReqSpoke_, D6WarnSpoke_ (msgreq.c); sfxHandle[24] when either button is clicked
        sounds?.Play(InterfaceSounds.Done);
        PressLeft = PressMs;
        Answer = Pressed = LastPick == RequestCommand.Left ? 1 : 0;
    }
}

/// <summary>
/// The text request over a screen, modal: a line typed (at most <see cref="MaxLength"/> characters) and confirmed by Enter or the left button (answer 1), dropped
/// by Escape (-1, the text emptied) or the right button (0). A button shows pressed for 500 ms before the request closes; Enter and Escape close it at once. The
/// world stands still behind it (single play). The save screen asks the save's description with it.
/// </summary>
/// <param name="prompt">What is asked.</param>
/// <param name="text">The text to start from.</param>
/// <param name="maxLength">The longest text.</param>
/// <param name="layout">Where its buttons are.</param>
/// <param name="sounds">Where the interface sounds go; none for a request without sound.</param>
/// <param name="buffer">
/// the town's text request (party creation's name) edits this zero-terminated buffer in place, as the original edits the record's name: its text is
/// the start, a character typed writes it and a zero after it, Backspace writes a zero over the last; the bytes after the first zero stay. Enter and Escape both
/// end it with -1 and keep the text; the form feed (the Clear key) writes a zero over the first byte, which empties it. Null: the request over the world, as above.
/// </param>
/// <param name="form">Where its prompt stands, its buttons' pictures and its line's font.</param>
// orig: MsgReqSpokeInputStrVerify_ (msgreq.c); as the original behaves
// orig: MsgReqInputStrVerify_ (msgreq.c); as the original behaves: the town's, with a buffer
// tests: RequestsTests, the replays (screen trace hooks 11 and 12)
public sealed class TextRequest(string prompt, string text, int maxLength, IRequestLayout layout, byte[]? buffer = null, SoundCues? sounds = null,
    TextRequestForm form = TextRequestForm.Description)
{
    private const byte Enter = 0x0D, Backspace = 0x08, Escape = 0x1B, FormFeed = 0x0C;
    private readonly List<byte> _text = buffer is null ? [.. System.Text.Encoding.Latin1.GetBytes(text)] : [.. buffer.TakeWhile(b => b != 0)];
    private readonly RequestCursor _cursor = new();
    private int _pressed = -1;

    /// <summary>The prompt.</summary>
    public string Prompt => prompt;

    /// <summary>The longest text.</summary>
    public int MaxLength => maxLength;

    /// <summary>The text typed.</summary>
    public string Text => System.Text.Encoding.Latin1.GetString([.. _text]);

    /// <summary>The answer: 1 Enter or the left button, 0 the right button, -1 Escape; 0 until one of them.</summary>
    public int Answer { get; private set; }

    /// <summary>The press's time left (ms).</summary>
    public int PressLeft { get; private set; }

    /// <summary>The request has closed: <see cref="Answer"/> and <see cref="Text"/> are final.</summary>
    public bool Closed { get; private set; }

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>The button the last turn read under the pointer.</summary>
    public RequestCommand LastPick { get; private set; }

    /// <summary>Called once a turn where the original's screen trace writes the request's line (the pointer read); null in a game.</summary>
    // new: an observer, no work of the original's
    public Action? InputRead { get; set; }

    /// <summary>One turn: the keys typed (while no button is pressed and the request is open), the buttons registered and the pointer read, then the press.</summary>
    /// <param name="pointer">The pointer as the turn reads it.</param>
    /// <param name="elapsedMs">The frame's milliseconds.</param>
    /// <param name="keys">The keys typed, as the game's key codes.</param>
    public void Turn(ScreenPointer pointer, int elapsedMs, IReadOnlyList<byte> keys)
    {
        _cursor.Turn(elapsedMs);
        foreach (var key in keys.TakeWhile(_ => PressLeft == 0 && !Closed))
        {
            Type(key);
        }
        Layout = layout.BuildText(form, prompt, Text, _cursor.Shown, _pressed);
        LastPick = layout.Pick(pointer);
        InputRead?.Invoke();
        if (PressLeft != 0)
        {
            if (PressLeft > elapsedMs)
            {
                PressLeft -= elapsedMs;
            }
            else
            {
                PressLeft = 0;
                Closed = true;
            }
            return;
        }
        if (pointer.Clicked && LastPick != RequestCommand.None)
        {
            // orig: MsgReqSpokeInputStrVerify_, MsgReqInputStrVerify_ (msgreq.c); sfxHandle[24] when either button is clicked
            sounds?.Play(InterfaceSounds.Done);
            PressLeft = ButtonRequest.PressMs;
            Answer = _pressed = LastPick == RequestCommand.Left ? 1 : 0;
        }
    }

    // one key: Enter confirms, Escape drops the text, Backspace takes a character back, a form feed (the Clear key) empties the text, a character is added while there is
    // room; the town's (a buffer): Enter and Escape end it with -1
    private void Type(byte key)
    {
        switch (key)
        {
            case Enter:
                Answer = buffer is null ? 1 : -1;
                Closed = true;
                break;
            case Escape:
                Answer = -1;
                if (buffer is null)
                {
                    _text.Clear();
                }
                Closed = true;
                break;
            case Backspace:
                if (_text.Count > 0)
                {
                    _text.RemoveAt(_text.Count - 1);
                    if (buffer is not null)
                    {
                        buffer[_text.Count] = 0;
                    }
                }
                break;
            case FormFeed:     // both text requests write a zero over the text's first byte
                _text.Clear();
                buffer?[0] = 0;
                break;
            default:
                if (key != 0 && _text.Count < maxLength)
                {
                    if (buffer is not null)
                    {
                        buffer[_text.Count] = key;
                        buffer[_text.Count + 1] = 0;
                    }
                    _text.Add(key);
                }
                break;
        }
    }
}
