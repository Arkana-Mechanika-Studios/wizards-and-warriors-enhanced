using WW.Core.Text;

namespace WW.Core.Screens;

/// <summary>
/// The sheet's text page: a numbered message laid out into lines of the parchment's width (up to 32 kept, the first 12 shown), shown over the item box
/// when an item is read, until its turn-page button has been pressed. The original's one global page is one instance here, made with each open box.
/// </summary>
// orig: ClearStatText_, DisplayStatText_, StatTextFormatMsg_, PopQuStatTxtMsg_ (pcsttext.c)
// orig: QueueStatTextMsg_, CheckTextQuStatTxt_, InitStatText_ (pcsttext.c)
// tests: StatTextTests
public sealed class StatText(FontMetrics font)
{
    /// <summary>How many lines are kept, how many are shown, and the width a line is cut to (pixels, font 8).</summary>
    public const int Kept = 32, Shown = 12, Width = 376;

    /// <summary>How long the turn button stays down before the page goes (ms).</summary>
    public const int PressMs = 300;

    private const int NotLaidOut = -1, LaidOut = 0;
    private readonly string[] _lines = new string[Kept];
    private string? _queued;
    private int _status = NotLaidOut;
    private int _next;
    private int _press;

    /// <summary>Whether the page is shown (the original's stattextFlag).</summary>
    public bool Active { get; private set; }

    /// <summary>Whether a message is queued (its page is shown from the pass that lays it out until the turn button's press runs out).</summary>
    public bool Queued => _queued is not null;

    /// <summary>Whether the turn button is down.</summary>
    public bool Pressed => _press != 0;

    /// <summary>The lines shown, in order (empty ones are blank rows that are not drawn).</summary>
    // orig: DisplayStatText_ (pcsttext.c)
    public IReadOnlyList<string> Lines => Active ? [.. _lines.Take(Shown).Select(l => l ?? "")] : [];

    /// <summary>Queues message text in place of the one queued (the lines of the old one go).</summary>
    // orig: QueueStatTextMsg_ (pcsttext.c); the colour is always 15 (the one caller's)
    public void Queue(string text)
    {
        if (_queued is not null)
        {
            Pop();
            Clear();
        }
        _queued = text;
        _status = NotLaidOut;
    }

    /// <summary>The turn button was pressed: the page goes after <see cref="PressMs"/>.</summary>
    // orig: PCItemBox_ (pcinvent.c); gParchPress = 300 on a positive click of the button's field
    public void Press() => _press = PressMs;

    /// <summary>One pass of the loop's text check; true when the page changed (laid out, or gone).</summary>
    // orig: CheckTextQuStatTxt_ (pcsttext.c)
    public bool Turn(int elapsedMs)
    {
        if (_queued is null)
        {
            return false;
        }
        if (_status == NotLaidOut)
        {
            Format(_queued);
            _status = LaidOut;
            return true;
        }
        if (_press == 0)
        {
            return false;
        }
        if (_press <= elapsedMs)
        {
            Pop();
            Clear();
            Active = false;
            _press = 0;
            return true;
        }
        _press -= elapsedMs;
        return false;
    }

    // orig: PopQuStatTxtMsg_ (pcsttext.c)
    private void Pop()
    {
        _queued = null;
        _status = NotLaidOut;
    }

    // orig: ClearStatText_ (pcsttext.c); the lines go, and the page stays shown while a message is queued
    private void Clear()
    {
        _next = 0;
        Array.Clear(_lines);
        if (_queued is null)
        {
            Active = false;
        }
        _press = 0;
    }

    // orig: StatTextFormatMsg_ (pcsttext.c); lines of the parchment's width broken at a space, '@' and ']' ending a line (and a paragraph)
    private void Format(string text)
    {
        var at = 0;
        while (at < text.Length)
        {
            while (at < text.Length && text[at] == ' ')
            {
                at++;
            }
            var n = font.StrMax(text, at, Width);
            if (n < text.Length - at)
            {
                // back to the end of the last whole word
                while (n > 0 && text[at + n - 1] != ' ')
                {
                    n--;
                }
                if (n == 0)
                {
                    // UNCERTAIN: a word wider than the page stalls the original (the same line again); cut it at the width here
                    n = Math.Max(1, font.StrMax(text, at, Width));
                }
            }
            for (var k = 0; k < n; k++)
            {
                if (text[at + k] is '@' or ']')
                {
                    n = k;
                }
            }
            var spaces = 0;
            while (n > 0 && text[at + n - 1] == ' ')
            {
                n--;
                spaces++;
            }
            Active = true;
            _lines[_next] = text.Substring(at, n);
            _next = Math.Min(_next + 1, Kept - 1);
            at += n + spaces;
            if (at < text.Length && text[at] == '@')
            {
                at++;
            }
            if (at < text.Length && text[at] == ']')
            {
                at++;
            }
        }
    }
}
