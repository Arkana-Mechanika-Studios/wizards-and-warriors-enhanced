namespace WW.Core.Screens;

/// <summary>
/// A member's portrait dragged along the party panel to another place: the dragged box follows the pointer's height, the place it would land in is marked, and when the
/// button is let go the member takes that place and the others move up or down one.
/// </summary>
// orig: DragPC_ (d6spoke.c), DragLPC_ (deep6.c)
// as the original behaves: gDragY = the pointer's height + (80 * place - its height at the start), held to 0..400;
// gDragBox = (gDragY + 40) * 0.0125 (the constants 40.0 and 0.0125) cut, held to 0..5, and on release to the party's size - 1
// orig: PCPartyBox_ (d6pc.c)
// the outlines: colour 0x25 at (540, gDragBox * 80) and 0xF at (540, gDragY), 100 x 80
// tests: PartyDragTests
public sealed class PartyDrag
{
    /// <summary>The height of a party box, and the lowest the dragged box goes.</summary>
    public const int BoxHeight = 80, LowestY = 400;

    /// <summary>How many boxes the panel has.</summary>
    public const int Boxes = 6;

    private const double Offset = 40.0, PerPixel = 0.0125;

    private int _delta;

    /// <summary>A portrait is held.</summary>
    public bool Active { get; private set; }

    /// <summary>The place it was taken from.</summary>
    public int From { get; private set; }

    /// <summary>The dragged box's top (<c>gDragY</c>).</summary>
    public int Y { get; private set; }

    /// <summary>The place it would land in (<c>gDragBox</c>).</summary>
    public int Box { get; private set; }

    /// <summary>The portrait at <paramref name="place"/> is taken with the pointer at <paramref name="pointerY"/>.</summary>
    public void Begin(int place, int pointerY)
    {
        From = place;
        _delta = BoxHeight * place - pointerY;
        Y = pointerY + _delta;
        Box = place;
        Active = true;
    }

    /// <summary>A turn of the drag: while the button is held the box follows; false once it is let go (the drop is then <see cref="Drop"/>).</summary>
    public bool Move(ScreenPointer pointer)
    {
        if (!pointer.Held)
        {
            Active = false;
            return false;
        }
        Y = int.Clamp(pointer.Y + _delta, 0, LowestY);
        Box = int.Clamp((int)((Y + Offset) * PerPixel), 0, Boxes - 1);
        return true;
    }

    /// <summary>The place the member lands in when the party has <paramref name="count"/> members.</summary>
    public int Drop(int count) => Math.Min(Box, count - 1);

    /// <summary>The member at <paramref name="from"/> moves to <paramref name="to"/>: the members between move one place toward <paramref name="from"/>.</summary>
    public static void Reorder(IList<int> order, int from, int to)
    {
        var member = order[from];
        for (var i = from; i < to; i++)
        {
            order[i] = order[i + 1];
        }
        for (var i = from; i > to; i--)
        {
            order[i] = order[i - 1];
        }
        order[to] = member;
    }
}
