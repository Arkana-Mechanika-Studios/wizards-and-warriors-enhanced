using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Sweep;

/// <summary>The sweep's player of the world screen: idle frames and clicks on the classic layout's answer lines and mode balls.</summary>
// new: the headless host's sweep; mirrors the tests' InterfaceClicks (no original counterpart)
internal sealed class SweepInput(WalkGame game)
{
    /// <summary>The classic layout's mode balls by their Mode: the fight's, the use's, the talk's.</summary>
    public const int FightBall = 0, UseBall = 3, TalkBall = 4;

    private uint _n;

    /// <summary>The game being played.</summary>
    public WalkGame Game => game;

    /// <summary>Plays <paramref name="count"/> frames with <paramref name="buttons"/> held.</summary>
    public void Frames(int count, WalkButtons buttons = WalkButtons.None)
    {
        for (var i = 0; i < count; i++)
        {
            game.Frame(new FrameInput(_n++, SweepContext.FrameMs, (ushort)buttons, 0, 0, -1));
        }
    }

    /// <summary>One frame with a click on a layout element.</summary>
    public void Click(ScreenArea area) => game.Frame(Clicked(area));

    /// <summary>One frame whose left click falls on answer line <paramref name="index"/>.</summary>
    public void Answer(int index) => Click(ClassicInterface.Answer(index, 2));

    /// <summary>One frame whose left click falls on a mode ball (FightBall, UseBall, TalkBall).</summary>
    public void Ball(int ball) => Click(ClassicInterface.ModeBall(Enumerable.Range(0, ClassicInterface.ModeBalls.Count).First(i => ClassicInterface.ModeBalls[i].Mode == ball)));

    /// <summary>One frame with the use button pressed over a pick (a click on a thing in the world).</summary>
    public void Use(int pick) => game.Frame(new FrameInput(_n++, SweepContext.FrameMs, (ushort)WalkButtons.Use, 0, 0, pick));

    /// <summary>One frame with a typed line and Enter.</summary>
    public void Type(string text) => game.Frame(new FrameInput(_n++, SweepContext.FrameMs, 0, 0, 0, -1) { Typed = TypedKeys.Of(text + "\r") });

    private FrameInput Clicked(ScreenArea area) =>
        new FrameInput(_n++, SweepContext.FrameMs, 0, 0, 0, -1) with
        {
            MouseX = (short)(area.Left + 1), MouseY = (short)(area.Top + 1), Pointer = PointerButtons.LeftPressed | PointerButtons.LeftHeld,
        };
}
