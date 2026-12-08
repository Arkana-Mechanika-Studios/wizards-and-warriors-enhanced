using System.Globalization;
using WW.HostApi;
using WW.Runner.Screens;
using ScreenElement = WW.HostApi.ScreenElement;

namespace WW.Runner.Crawl;

/// <summary>
/// A crawl's input, played on the product's town as the original's script will play it and written to that script as it goes: a click as the project's study files's
/// input.c plays one (the cursor there for 300 ms, the button down for 100 ms), then turns until the building keeper's talk is quiet, plus a margin, and
/// the wait written.
/// </summary>
// new: the crawls' shared input; no original counterpart
public sealed class CrawlPlayer(TownGame town, List<string> script)
{
    private const uint FrameMs = 45;
    private const int SettleMs = 300, PressMs = 100;
    private const int MarginMs = 1200, LeastWaitMs = 1500, QuietTurnsAtMost = 600;

    /// <summary>The new game's start to the village's inn (the November tours' clicks and waits): the product's town starts there.</summary>
    public static List<string> NewGameToInn()
    {
        var lines = new List<string>();
        lines.Add("wait 6000");
        lines.Add("click 318 302          # main menu: START THE GAME -> The Village of Valeia");
        lines.Add("wait 4000");
        lines.Add("click 430 170          # the inn's door");
        lines.Add("wait 4000");
        return lines;
    }

    /// <summary>The roster's places in the inn's list (game pixels), the first four.</summary>
    public static IReadOnlyList<(short X, short Y)> InnRoster { get; } = [(150, 77), (235, 77), (320, 77), (405, 77)];

    /// <summary>The new game's start to the village's inn and the roster's first four members joining.</summary>
    public static List<string> NewGameAtInn()
    {
        var lines = new List<string>();
        foreach (var line in NewGameToInn())
        {
            lines.Add(line);
        }
        foreach (var x in new[] { 150, 235, 320, 405 })
        {
            lines.Add($"click {x} 77           # a roster member joins");
            lines.Add("wait 1500");
        }
        return lines;
    }

    /// <summary>The town played.</summary>
    public TownGame Town => town;

    /// <summary>The script written so far.</summary>
    public List<string> Script => script;

    /// <summary>The frame of the last turn played.</summary>
    public ScreenFrame Frame { get; private set; } = town.Frame();

    /// <summary>Whether the frame shows an element with this command and argument.</summary>
    public bool Has(int command, int argument) => Frame.ElementSpan.ToArray().Any(x => x.Command == command && x.Argument == argument);

    /// <summary>The frame's element with this command and argument, if any.</summary>
    public ScreenElement? Find(int command, int argument) =>
        Frame.ElementSpan.ToArray().Where(x => x.Command == command && x.Argument == argument).Select(x => (ScreenElement?)x).FirstOrDefault();

    /// <summary>A left click (or a right one) on the element's middle, then the wait.</summary>
    public void Press(ScreenElement e, string? note = null, bool right = false) =>
        Click((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2), note ?? $"command {e.Command}, argument {e.Argument}", right);

    /// <summary>A click at a place (game pixels), then the wait.</summary>
    public void Click(short x, short y, string note, bool right = false)
    {
        script.Add(string.Create(CultureInfo.InvariantCulture, $"click {x} {y}{(right ? " right" : "")}          # {note}"));
        var (pressed, held) = right ? (PointerButtons.RightPressed, PointerButtons.RightHeld) : (PointerButtons.LeftPressed, PointerButtons.LeftHeld);
        Hold(x, y, PointerButtons.None, SettleMs);
        Turn(x, y, pressed | held);
        Hold(x, y, held, PressMs - (int)FrameMs);
        Wait(x, y);
    }

    /// <summary>A key pressed (input.c's <c>key</c>: press, 100 ms, release), then the wait.</summary>
    public void Key(string key, byte code)
    {
        script.Add($"key {key}");
        Turn(0, 0, PointerButtons.None, [code]);
        Hold(0, 0, PointerButtons.None, PressMs);
        Wait(0, 0);
    }

    /// <summary>The wait after an input: until the keeper's talk is quiet, plus the margin, at least LeastWaitMs.</summary>
    public void Wait(short x = 0, short y = 0)
    {
        var ms = 0;
        for (var n = 0; n < QuietTurnsAtMost && (ms < LeastWaitMs - MarginMs || Talking()); n++)
        {
            Turn(x, y, PointerButtons.None);
            ms += (int)FrameMs;
        }
        Hold(x, y, PointerButtons.None, MarginMs);
        script.Add(string.Create(CultureInfo.InvariantCulture, $"wait {ms + MarginMs}"));
    }

    private bool Talking() => town.Building is { } b && (b.Talk.Queued || b.Talk.Blocked > 0);

    private void Hold(short x, short y, PointerButtons buttons, int ms)
    {
        for (var t = 0; t < ms; t += (int)FrameMs)
        {
            Turn(x, y, buttons);
        }
    }

    private void Turn(short x, short y, PointerButtons buttons, IReadOnlyList<byte>? typed = null) => Frame = town.Turn(x, y, buttons, FrameMs, typed ?? []);
}
