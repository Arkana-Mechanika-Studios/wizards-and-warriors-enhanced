using WW.Core.Creatures;
using WW.Core.Screens;
using WW.Runner.Walk;
using WW.HostApi;

namespace WW.Runner.Tests;

/// <summary>A test's clicks on the world screen's interface: the mode balls, the use list's next entry, an answer line, at the classic layout's places.</summary>
// new: the tests' player of the interface that replaced the walk's stand-in keys (the fight key, the item key, the answer keys)
internal static class InterfaceClicks
{
    /// <summary>The balls by mode: the fight's, the magic's, the use's, the talk's.</summary>
    public const int Fight = 0, Magic = 1, Use = 3, Talk = 4, Guard = 5;

    /// <summary>A frame whose left click falls on a mode ball.</summary>
    public static FrameInput Ball(uint frame, uint ms, int mode)
    {
        var place = Enumerable.Range(0, ClassicInterface.ModeBalls.Count).First(i => ClassicInterface.ModeBalls[i].Mode == mode);
        return Click(new FrameInput(frame, ms, 0, 0, 0, -1), ClassicInterface.ModeBall(place));
    }

    /// <summary>A frame whose left click falls on the dialog window's lower scroll button: the use list's next entry.</summary>
    public static FrameInput NextInList(uint frame, uint ms) => Click(new FrameInput(frame, ms, 0, 0, 0, -1), ClassicInterface.Scroll(1));

    /// <summary>A frame whose left click falls on an answer line (0 the first).</summary>
    public static FrameInput Answer(uint frame, uint ms, int index) => Click(new FrameInput(frame, ms, 0, 0, 0, -1), ClassicInterface.Answer(index, 2));

    /// <summary>A frame whose left click falls on the portrait at a place in the party: the player steers that member.</summary>
    public static FrameInput Portrait(uint frame, uint ms, int place) => Click(new FrameInput(frame, ms, 0, 0, 0, -1), ClassicInterface.Portrait(place));

    /// <summary>
    /// The input of a test that fights with one member (-1 none): in a fight the steering passes to the next member once the steered one has acted
    /// (MovementLoop_'s NextPCAOPNextOrder_), so the player takes it back with a click on the member's portrait once its wait is over, and gives no other input
    /// meanwhile (the frame's own would go to the member steered then).
    /// </summary>
    public static FrameInput Keeping(WalkGame game, int member, FrameInput input)
    {
        if (member < 0 || game.World.Steered == member)
        {
            return input;
        }
        var c = game.World.Creatures[member];
        return c.Action == CreatureAction.Waiting || c.DeathState != 0 ? new FrameInput(input.FrameNumber, input.ElapsedMilliseconds, 0, 0, 0, -1)
            : Portrait(input.FrameNumber, input.ElapsedMilliseconds, game.World.World.Party.IndexOf(member));
    }

    /// <summary>The input with a left click one pixel inside an element's top left corner.</summary>
    public static FrameInput Click(FrameInput input, ScreenArea area) =>
        input with { MouseX = (short)(area.Left + 1), MouseY = (short)(area.Top + 1), Pointer = input.Pointer | PointerButtons.LeftPressed | PointerButtons.LeftHeld };
}
