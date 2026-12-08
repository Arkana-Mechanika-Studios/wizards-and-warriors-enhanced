using System.Globalization;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Crawl;

/// <summary>
/// The world crawl's input, played on the product's walk as the original's script will play it and written to that script as it goes: a click as
/// the project's study files's input.c plays one (the cursor there for 300 ms, the button down for 100 ms), a key, a held button, then a wait of game time. Each turn is a
/// world frame (or a screen's turn) of 45 ms, the oracle build's.
/// </summary>
// new: the world crawl's input; no original counterpart
public sealed class WorldPlayer(WalkGame game, List<string> script)
{
    private const uint FrameMs = 45;
    private const int SettleMs = 300, PressMs = 100;
    private uint _frame;
    private FrameOutput _last;

    /// <summary>The walk played.</summary>
    public WalkGame Game => game;

    /// <summary>The script written so far.</summary>
    public List<string> Script => script;

    /// <summary>The kind of the screen in front after the last turn (<see cref="ScreenKind.None"/> for the world).</summary>
    public ScreenKind Screen => _last.Screen.Kind;

    /// <summary>The elements the screen in front shows: the 2D screen's, else the world screen's interface.</summary>
    public IReadOnlyList<Spot> Elements() => _last.Screen.Kind != ScreenKind.None
        ? [.. _last.Screen.ElementSpan.ToArray().Where(e => e.Command != 0).Select(e => new Spot(e.Command, e.Argument, e.Left, e.Top, e.Right, e.Bottom))]
        : [.. game.Interface.Screen.Layout.Elements.Where(e => e.Command != 0)
            .Select(e => new Spot(e.Command, e.Argument, e.Area.Left, e.Area.Top, e.Area.Right, e.Area.Bottom))];

    /// <summary>The element with this command and argument, if the screen shows it.</summary>
    public Spot? Find(int command, int argument) => Elements().Where(e => e.Command == command && e.Argument == argument).Select(e => (Spot?)e).FirstOrDefault();

    /// <summary>A click on the element's middle (a left one, or a right one), then the wait.</summary>
    public void Press(Spot e, string note, int waitMs, bool right = false) => Click((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2), note, waitMs, right);

    /// <summary>A click at a place (game pixels), then the wait.</summary>
    public void Click(short x, short y, string note, int waitMs, bool right = false)
    {
        script.Add(string.Create(CultureInfo.InvariantCulture, $"click {x} {y}{(right ? " right" : "")}          # {note}"));
        var (pressed, held) = right ? (PointerButtons.RightPressed, PointerButtons.RightHeld) : (PointerButtons.LeftPressed, PointerButtons.LeftHeld);
        Hold(x, y, PointerButtons.None, SettleMs);
        Turn(x, y, pressed | held);
        Hold(x, y, held, PressMs - (int)FrameMs);
        Wait(waitMs, x, y);
    }

    /// <summary>The left button held at a place for a time (input.c's <c>move</c>, <c>down left</c>, <c>up left</c>), then the wait.</summary>
    public void HoldAt(short x, short y, int heldMs, string note, int waitMs)
    {
        script.Add(string.Create(CultureInfo.InvariantCulture, $"move {x} {y}          # {note}"));
        script.Add("wait 300");
        Hold(x, y, PointerButtons.None, SettleMs);
        script.Add("down left");
        script.Add(string.Create(CultureInfo.InvariantCulture, $"wait {heldMs}"));
        Turn(x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld);
        Hold(x, y, PointerButtons.LeftHeld, heldMs - (int)FrameMs);
        script.Add("up left");
        Wait(waitMs, x, y);
    }

    /// <summary>A key pressed (input.c's <c>key</c>: press, 100 ms, release), then the wait.</summary>
    public void Key(string key, byte code, int waitMs)
    {
        script.Add($"key {key}");
        Turn(0, 0, PointerButtons.None, TypedKeys.Of(((char)code).ToString()));
        Hold(0, 0, PointerButtons.None, PressMs);
        Wait(waitMs, 0, 0);
    }

    /// <summary>
    /// A key bound to a world command pressed (input.c's <c>key</c>), as the replay's input gives it (<c>SessionInput</c>): a once-only command
    /// (<paramref name="pressed"/>: the fight clock, the pass, the centre view) or a mode hot key, on the frame it goes down; then the wait.
    /// </summary>
    public void KeyCommand(string key, WalkButtons pressed, WalkHotKey hotKey, int waitMs)
    {
        script.Add($"key {key}");
        _last = game.Frame(new FrameInput(++_frame, FrameMs, (ushort)pressed, 0, 0, -1) { HotKey = hotKey });
        Hold(0, 0, PointerButtons.None, PressMs - (int)FrameMs);
        Wait(waitMs, 0, 0);
    }

    /// <summary>
    /// The left button pressed at one place, the cursor moved to another in steps while it is held (each step a <c>move</c> and a wait, so the original's
    /// cursor arrives), the button released there (input.c's <c>move</c>, <c>down left</c>, <c>up left</c>), then the wait.
    /// </summary>
    public void Drag(short fromX, short fromY, short toX, short toY, int steps, string note, int waitMs)
    {
        const int StepMs = 270;
        script.Add(string.Create(CultureInfo.InvariantCulture, $"move {fromX} {fromY}          # {note}"));
        script.Add("wait 300");
        Hold(fromX, fromY, PointerButtons.None, SettleMs);
        script.Add("down left");
        Turn(fromX, fromY, PointerButtons.LeftPressed | PointerButtons.LeftHeld);
        var (x, y) = (fromX, fromY);
        for (var i = 1; i <= steps; i++)
        {
            script.Add(string.Create(CultureInfo.InvariantCulture, $"wait {StepMs}"));
            Hold(x, y, PointerButtons.LeftHeld, StepMs - (i == 1 ? (int)FrameMs : 0));
            (x, y) = ((short)(fromX + (toX - fromX) * i / steps), (short)(fromY + (toY - fromY) * i / steps));
            script.Add(string.Create(CultureInfo.InvariantCulture, $"move {x} {y}"));
        }
        script.Add(string.Create(CultureInfo.InvariantCulture, $"wait {StepMs}"));
        Hold(x, y, PointerButtons.LeftHeld, StepMs);
        script.Add("up left");
        Wait(waitMs, x, y);
    }

    /// <summary>Turns for a time with the cursor still, the wait written.</summary>
    public void Wait(int ms, short x = 0, short y = 0)
    {
        Hold(x, y, PointerButtons.None, ms);
        script.Add(string.Create(CultureInfo.InvariantCulture, $"wait {ms}"));
    }

    private void Hold(short x, short y, PointerButtons buttons, int ms)
    {
        for (var t = 0; t < ms; t += (int)FrameMs)
        {
            Turn(x, y, buttons);
        }
    }

    private void Turn(short x, short y, PointerButtons buttons, TypedKeys typed = default) =>
        _last = game.Frame(new FrameInput(++_frame, FrameMs, 0, x, y, 0) { Pointer = buttons, Typed = typed });
}

/// <summary>An element of a screen the crawl may click: its command, argument and box (game pixels).</summary>
/// <param name="Command">The screen's command.</param>
/// <param name="Argument">Its argument.</param>
/// <param name="Left">The first column.</param>
/// <param name="Top">The first row.</param>
/// <param name="Right">The last column.</param>
/// <param name="Bottom">The last row.</param>
// new: the world crawl's element; no original counterpart
public readonly record struct Spot(int Command, int Argument, int Left, int Top, int Right, int Bottom);
