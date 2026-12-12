using System.Text;

namespace WW.Core.Text;

/// <summary>
/// The dialog window's lines: a ring of 128 lines of text (80 bytes each) and their colour runs (16 bytes each). Line 0 is the newest; line n is the one n steps
/// back. A message is broken into lines that fit the window's width in the dialog font, '@' breaks a line, ']' ends a page; a byte from 1 to 13 switches the
/// colour and is not shown. The window shows the newest four (size 0); this ring is also the log the player scrolls back through.
/// </summary>
// orig: _gDialogMsgBuffer (dialog.c), _gDialogColorBuffer (dialog.c), _gDialogMsg (dialog.c), _gDialogColor (dialog.c), _gDialogLineZero (dialog.c)
// orig: InitDialogBuffer_ (dialog.c)
// orig: CopyDialogToBuffer_ (dialog.c), DialogFormatMsg_ (dialog.c); tests: WW.FunctionTests Window6Adapters
public sealed class DialogLines
{
    /// <summary>The ring's lines.</summary>
    public const int Lines = 128;
    /// <summary>A line's bytes, its closing zero included.</summary>
    public const int LineBytes = 80;
    /// <summary>A line's colour runs' bytes, the closing zero included.</summary>
    public const int ColorBytes = 16;
    /// <summary>The window's text width at size 0 (<c>gDialogLineW[0]</c>, 408 pixels).</summary>
    // orig: _gDialogLineW (dialog.c); initialised to 408, 408, 188
    public const int LineWidth = 408;
    /// <summary>How many lines the window shows at size 0 (<c>gDialogNumLines[0]</c>).</summary>
    // orig: _gDialogNumLines (dialog.c); initialised to 4, 10, 6
    public const int Shown = 4;

    private const byte LineBreak = (byte)'@', PageBreak = (byte)']', Space = (byte)' ';
    private const byte DefaultColor = 1, LastColorCode = 13;

    private readonly Func<byte[], int, int, int> _strMax;

    // new: each ring line's join to the line before it: null when it starts a message (or follows a '@' or ']' break), else what the break dropped (" ",
    // or "" where a word too long was cut); drawing only (an HD window lays the messages out afresh from it), not the original's memory
    private readonly string?[] _joins = new string?[Lines];

    /// <summary>Builds an empty ring; <paramref name="strMax"/> is the dialog font's "how many characters from here fit in this width" (Font_StrMax_).</summary>
    public DialogLines(Func<byte[], int, int, int> strMax)
    {
        _strMax = strMax;
        Init();
    }

    /// <summary><c>gDialogMsgBuffer</c>: the lines' bytes.</summary>
    public byte[] MessageBuffer { get; } = new byte[Lines * LineBytes];
    /// <summary><c>gDialogColorBuffer</c>: the colour runs' bytes.</summary>
    public byte[] ColorBuffer { get; } = new byte[Lines * ColorBytes];
    /// <summary><c>gDialogLineZero</c>: the ring's newest line.</summary>
    public int LineZero { get; set; }
    /// <summary><c>gDialogMsg[n]</c> as an offset into <see cref="MessageBuffer"/>: line n back.</summary>
    public int[] Message { get; } = new int[Lines];
    /// <summary><c>gDialogColor[n]</c> as an offset into <see cref="ColorBuffer"/>: line n back's colours.</summary>
    public int[] Color { get; } = new int[Lines];

    /// <summary>Empties the ring.</summary>
    // orig: InitDialogBuffer_ (dialog.c)
    public void Init()
    {
        LineZero = 0;
        Array.Clear(MessageBuffer);
        Array.Clear(ColorBuffer);
        Array.Clear(_joins);
        Point();
    }

    // line n of the window is the buffer line n steps back from line zero
    private void Point()
    {
        var m = LineBytes * LineZero;
        var c = ColorBytes * LineZero;
        for (var i = 0; i < Lines; i++)
        {
            Message[i] = m;
            Color[i] = c;
            m -= LineBytes;
            if (m < 0)
            {
                m += MessageBuffer.Length;
            }
            c -= ColorBytes;
            if (c < 0)
            {
                c += ColorBuffer.Length;
            }
        }
    }

    /// <summary>Takes the next line of the ring for <paramref name="message"/> and its colour runs (each a C string); a text too long is cut in the caller's buffer, as the original does.</summary>
    // orig: CopyDialogToBuffer_ (dialog.c); the D6Debug_ lines it writes for a cut are not kept
    public void Copy(byte[] message, byte[] color)
    {
        LineZero = (LineZero + 1) % Lines;
        Point();
        if (CLength(message, 0) >= LineBytes)
        {
            message[LineBytes - 1] = 0;
        }
        if (CLength(color, 0) >= ColorBytes)
        {
            color[ColorBytes - 1] = 0;
        }
        CCopy(message, MessageBuffer, Message[0]);
        CCopy(color, ColorBuffer, Color[0]);
        _joins[LineZero] = null;
    }

    /// <summary>
    /// Writes the message from <paramref name="start"/> into the ring, line by line, until its end, a page break or a line break with more after it; answers where
    /// to go on (after that break), or 0 at the end.
    /// </summary>
    // orig: DialogFormatMsg_ (dialog.c)
    // as the original behaves (no C exists): leading spaces are skipped; a line that does not fit ends at its last space (none: the
    // fitting part); '@' or ']' inside it ends it there; trailing spaces are dropped but counted; the colour runs start as (1, 0), a code 1..13 opens a new run
    // (the first replacing the default one), the runs end with a zero pair; then ']' is stepped over, and '@' with text after it ends the call
    public int Format(byte[] text, int start)
    {
        var off = start;
        if (text[off] == 0)
        {
            return 0;
        }
        string? join = null;                              // new: the next line's join (Joins)
        while (true)
        {
            while (text[off] == Space)
            {
                off++;
                join = join is null ? null : " ";
            }
            var n = _strMax(text, off, LineWidth);
            var fit = n;
            if (n < CLength(text, off))
            {
                while (fit > 0 && text[off + fit - 1] != Space)
                {
                    fit--;
                }
                if (fit <= 0)
                {
                    // BUG (hang, fixed in both modes): a first character wider than the line fits nothing, and the original formats the same place
                    // forever; it takes the line alone
                    fit = Math.Max(1, _strMax(text, off, LineWidth));
                }
            }
            for (var j = 0; j < fit; j++)
            {
                if (text[off + j] is LineBreak or PageBreak)
                {
                    fit = j;
                }
            }
            var spaces = 0;
            while (fit > 0 && text[off + fit - 1] == Space)
            {
                fit--;
                spaces++;
            }
            var (line, runs) = Runs(text, off, fit);
            Copy(line, runs);
            _joins[LineZero] = join;
            off += fit + spaces;
            join = spaces > 0 ? " " : "";
            if (text[off] == PageBreak)
            {
                off++;
                join = null;
            }
            if (text[off] == LineBreak)
            {
                off++;
                if (text[off] != 0)
                {
                    return off;
                }
            }
            if (text[off] == 0)
            {
                return 0;
            }
        }
    }

    // the shown bytes and the colour runs (colour, count) of fit bytes from off; the original's two stack buffers, 80 and 28 bytes, zero ended
    private static (byte[] Line, byte[] Runs) Runs(byte[] text, int off, int fit)
    {
        var line = new byte[fit + 1];
        var runs = new byte[2 * fit + 4];
        runs[0] = DefaultColor;
        var run = -1;
        var shown = 0;
        for (var i = 0; i < fit; i++)
        {
            var c = text[off + i];
            if (c is > 0 and <= LastColorCode)
            {
                run++;
                runs[2 * run] = c;
                runs[2 * run + 1] = 0;
                continue;
            }
            if (run < 0)
            {
                run = 0;
            }
            runs[2 * run + 1]++;
            line[shown++] = c;
        }
        // mov byte ptr [esp + eax*2 + 0x52], dl / [esp + eax*2 + 0x53]: the pair after the last run is zero; with no byte at all, run is -1 and the first pair is
        runs[2 * run + 2] = 0;
        runs[2 * run + 3] = 0;
        line[shown] = 0;
        return (line, runs);
    }

    /// <summary>Line <paramref name="back"/> steps back from the newest, as shown (the '~' marks left out, as the window draws them; colour codes are not stored).</summary>
    // orig: DisplayDialogText_ (dialog.c): a '~' is hidden; the drawing itself is the host's
    public string Text(int back) => StringTable.CString(MessageBuffer[Message[back]..(Message[back] + LineBytes)], 0).Replace("~", string.Empty);

    /// <summary>
    /// Line <paramref name="back"/> as its colour runs: each run's dialog colour (1 to 13) and its shown text ('~' left out), in order; the runs' counts
    /// are of the line's bytes.
    /// </summary>
    // orig: DisplayDialogText_ (dialog.c); each run of gDialogColor[n] drawn in its colour (SetDialogFontColor_) and every '~' hidden
    public IReadOnlyList<(byte Colour, string Text)> Parts(int back)
    {
        var parts = new List<(byte, string)>();
        var (text, runs) = (Message[back], Color[back]);
        var length = CLength(MessageBuffer[text..(text + LineBytes)], 0);
        var at = 0;
        for (var r = 0; r + 1 < ColorBytes && ColorBuffer[runs + r] != 0 && at < length; r += 2)
        {
            var count = Math.Min(ColorBuffer[runs + r + 1], length - at);
            parts.Add((ColorBuffer[runs + r], Encoding.Latin1.GetString(MessageBuffer, text + at, count).Replace("~", string.Empty)));
            at += count;
        }
        if (at < length)
        {
            parts.Add((DefaultColor, Encoding.Latin1.GetString(MessageBuffer, text + at, length - at).Replace("~", string.Empty)));
        }
        return parts;
    }

    /// <summary>
    /// How line <paramref name="back"/> joins the line before it: null when it starts a message (or the original broke it at a '@' or ']'), else what the
    /// break at the window's width dropped (" ", or "" where a word too long for a line was cut). Drawing only: not the original's memory.
    /// </summary>
    // new: the original keeps only the broken lines; an HD window lays the messages out afresh at its own widths
    public string? Joins(int back) => _joins[Message[back] / LineBytes];

    /// <summary>
    /// The messages lines <paramref name="first"/> to <paramref name="first"/> + <paramref name="count"/> - 1 come from, oldest first, each as its colour
    /// runs: the lines the original broke at the window's width joined again (what the break dropped put back), the oldest message from its first line;
    /// the newest ends at line <paramref name="first"/> (a window scrolled back shows no later text). An HD window breaks them at its own widths.
    /// </summary>
    // new: drawing only; the ring, its scrolling and the replays stay the original's lines
    public IReadOnlyList<IReadOnlyList<(byte Colour, string Text)>> Messages(int first, int count)
    {
        var oldest = Math.Min(Lines - 1, first + count - 1);
        while (oldest + 1 < Lines && Joins(oldest) is not null)
        {
            oldest++;
        }
        var messages = new List<List<(byte Colour, string Text)>>();
        for (var back = oldest; back >= first; back--)
        {
            if (Joins(back) is not { } join || messages.Count == 0)
            {
                messages.Add([.. Parts(back)]);
                continue;
            }
            if (join.Length > 0)
            {
                messages[^1].Add((DefaultColor, join));
            }
            messages[^1].AddRange(Parts(back));
        }
        return messages;
    }

    /// <summary>The C string's length from <paramref name="at"/>.</summary>
    public static int CLength(byte[] s, int at)
    {
        var n = 0;
        while (at + n < s.Length && s[at + n] != 0)
        {
            n++;
        }
        return n;
    }

    // strcpy_: the bytes and the closing zero
    private static void CCopy(byte[] from, byte[] to, int at)
    {
        var n = CLength(from, 0);
        Array.Copy(from, 0, to, at, n);
        to[at + n] = 0;
    }

    /// <summary>The C string of <paramref name="text"/> (one byte a character), zero ended.</summary>
    public static byte[] Bytes(string text)
    {
        var b = new byte[text.Length + 1];
        Encoding.Latin1.GetBytes(text, 0, text.Length, b, 0);
        return b;
    }
}
