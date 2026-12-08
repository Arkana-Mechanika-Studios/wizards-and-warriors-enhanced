using WW.Core.Screens;
using WW.HostApi;
using ClassicArea = WW.Core.Screens.ScreenArea;

namespace WW.Runner.Walk;

/// <summary>A fixed input for the headless walk: forward, a turn, forward again, a run, a jump, a step to the side and a stop, at a fixed frame time. The same script gives the same frames.</summary>
// new: no original counterpart; the scripted player of the walk's headless host and tests
public static class WalkScript
{
    /// <summary>The frame time of a scripted run, in milliseconds.</summary>
    public const uint FrameMs = 33;

    private static readonly IReadOnlyList<(uint Until, WalkButtons Held)> Phases =
    [
        (30, WalkButtons.None),
        (120, WalkButtons.Forward),
        (160, WalkButtons.TurnRight),
        (240, WalkButtons.Forward),
        (300, WalkButtons.Forward | WalkButtons.Run),
        (310, WalkButtons.Forward | WalkButtons.Jump),
        (370, WalkButtons.Forward),
        (420, WalkButtons.StepRight),
        (460, WalkButtons.TurnLeft),
        (uint.MaxValue, WalkButtons.None),
    ];

    /// <summary>The input of a frame.</summary>
    public static FrameInput For(uint frame)
    {
        var held = Phases.First(p => frame < p.Until).Held;
        return new FrameInput(frame, FrameMs, (ushort)held, 0, 0, -1);
    }

    /// <summary>The input of a frame, with a scripted click: at its frame the left button goes down with its pick under the cursor.</summary>
    public static FrameInput For(uint frame, ScriptedClick? click) => For(frame, click is { } c ? [c] : [], null);

    /// <summary>
    /// The input of a frame with scripted clicks, the fight key pressed at a frame, the item key at frames and the forward key held from
    /// <paramref name="forward"/>'s first frame up to its last, the disarming key at frames and the look-down key held over <paramref name="lookDown"/>'s frames,
    /// the answer keys of <paramref name="answers"/> (their pick is the answer's number, 1 the first), and the fight clock's key at
    /// frames.
    /// </summary>
    public static FrameInput For(uint frame, IReadOnlyList<ScriptedClick> clicks, uint? fightAt, bool idle = false, IReadOnlyList<uint>? itemAt = null, (uint From, uint To)? forward = null,
        IReadOnlyList<uint>? disarmAt = null, (uint From, uint To)? lookDown = null, IReadOnlyList<ScriptedClick>? answers = null, IReadOnlyList<uint>? fightClockAt = null)
    {
        var input = idle ? new FrameInput(frame, FrameMs, 0, 0, 0, -1) : For(frame);
        if (forward is { } hold && frame >= hold.From && frame < hold.To)
        {
            input = input with { PressedButtons = (ushort)(input.PressedButtons | (ushort)WalkButtons.Forward) };
        }
        // the fight and the item are the interface's: a click on the fight's mode ball; the first item a click on the use ball, the next ones on the
        // dialog window's lower scroll button (the use list's next entry)
        if (fightAt == frame)
        {
            input = Click(input, ClassicInterface.ModeBall(FightBall));
        }
        if (itemAt is not null && itemAt.ToList().IndexOf(frame) is var item and >= 0)
        {
            input = Click(input, item == 0 ? ClassicInterface.ModeBall(UseBall) : ClassicInterface.Scroll(1));
        }
        if (lookDown is { } look && frame >= look.From && frame < look.To)
        {
            input = input with { PressedButtons = (ushort)(input.PressedButtons | (ushort)WalkButtons.LookDown) };
        }
        if (disarmAt?.Contains(frame) == true)
        {
            input = input with { PressedButtons = (ushort)(input.PressedButtons | (ushort)WalkButtons.Disarm) };
        }
        if (fightClockAt?.Contains(frame) == true)
        {
            input = input with { PressedButtons = (ushort)(input.PressedButtons | (ushort)WalkButtons.FightClock) };
        }
        foreach (var c in clicks)
        {
            if (c.Frame == frame)
            {
                input = input with { PressedButtons = (ushort)(input.PressedButtons | (ushort)WalkButtons.Use), PickedObjectId = c.Pick };
            }
        }
        // an answer at its frame (its number, 1 the first): a click on its line in the dialog window
        foreach (var a in answers ?? [])
        {
            if (a.Frame == frame)
            {
                input = Click(input, ClassicInterface.Answer(a.Pick - 1, 2));
            }
        }
        return input;
    }

    // the places of the fight's and the use's mode balls in ClassicInterface.ModeBalls (modes 0 and 3)
    private const int FightBall = 0, UseBall = 4;

    // a left click inside an element of the classic layout (one pixel in from its top left corner)
    private static FrameInput Click(FrameInput input, ClassicArea area) =>
        input with { MouseX = (short)(area.Left + 1), MouseY = (short)(area.Top + 1), Pointer = input.Pointer | PointerButtons.LeftPressed | PointerButtons.LeftHeld };

    /// <summary>"FROM-TO": the frames a key is held (forward; look down), or null for no text.</summary>
    public static (uint From, uint To)? ParseHold(string? text) => text?.Split('-') is [var from, var to] ? (uint.Parse(from), uint.Parse(to)) : null;

    /// <summary>"FRAME,FRAME,...": the frames a key goes down (the item key; the disarming key), or none for no text.</summary>
    public static IReadOnlyList<uint> ParseFrames(string? text) => text is null ? [] : [.. text.Split(',').Select(uint.Parse)];

    /// <summary>Effects to start, <c>KIND@FRAME[:SPELL]</c> comma-separated (<c>--effect</c>; the spell is -1 when left out); empty for none.</summary>
    public static IReadOnlyList<(uint Frame, int Kind, int Spell)> ParseEffects(string? text) => text is null ? [] : [.. text.Split(',').Select(t =>
    {
        var kindAndRest = t.Split('@');
        var frameAndSpell = kindAndRest[1].Split(':');
        return (uint.Parse(frameAndSpell[0]), int.Parse(kindAndRest[0]), frameAndSpell.Length > 1 ? int.Parse(frameAndSpell[1]) : -1);
    })];

    /// <summary>The input that ends the game.</summary>
    public static FrameInput Close(uint frame) => new(frame, FrameMs, (ushort)WalkButtons.CloseWindow, 0, 0, -1);
}

/// <summary>A click in a scripted walk: at frame <paramref name="Frame"/> the left button goes down with <paramref name="Pick"/> (a <see cref="ScenePick"/> code) under the cursor.</summary>
/// <param name="Frame">The frame.</param>
/// <param name="Pick">What is under the cursor.</param>
// new: no original counterpart; the scripted player's mouse
public readonly record struct ScriptedClick(uint Frame, int Pick)
{
    /// <summary>"FRAME:PICK", or null for no text.</summary>
    public static ScriptedClick? Parse(string? text) => text?.Split(':') is [var frame, var pick] ? new ScriptedClick(uint.Parse(frame), int.Parse(pick)) : null;

    /// <summary>"FRAME:PICK,FRAME:PICK,...", or none for no text.</summary>
    public static IReadOnlyList<ScriptedClick> ParseAll(string? text) => text is null ? [] : [.. text.Split(',').Select(t => Parse(t)!.Value)];
}
