using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>What the graveyard's screen holds: the graves' commands.</summary>
// orig: DrawPCGrave_ (pccreate.c)
public enum GraveCommand
{
    /// <summary>A grave (the argument its place in the 3 by 3 grid).</summary>
    Grave = 1,
    /// <summary>The exit ball.</summary>
    Exit = 2,
}

/// <summary>One grave: the dead member's name and the number of its dead portrait.</summary>
/// <param name="Name">The member's name, as the roster holds it.</param>
/// <param name="Portrait">The dead portrait's number (<c>GetDeadPortraitNum_</c>).</param>
// orig: DrawPCGrave_ (pccreate.c); what it reads of the member
public sealed record Grave(string Name, int Portrait);

/// <summary>
/// The temple's graveyard after a party wipe: each dead member's grave (a portrait frame in a 3 by 3 grid, its name above or below), and the exit ball,
/// which any click presses; the town's hub follows.
/// </summary>
// orig: PartyToTempleGraveyard_ (pccreate.c); the loop ends on gProcButtons & 3: sfxHandle[23], the exit ball pressed (gStatBall[4][1])
// orig: DrawPCGrave_ (pccreate.c); the grave n at (69 * (n % 3) + 115, 111 * (2 - n / 3) + 54)
// tests: GraveyardTests
public sealed class Graveyard(IReadOnlyList<Grave> graves, SoundCues? sounds = null)
{
    /// <summary>The size of a grave's portrait frame (the roster picture's).</summary>
    public const int FrameWidth = 60, FrameHeight = 66;

    /// <summary>The exit ball's place and size.</summary>
    public const int ExitX = 67, ExitY = 286, ExitSize = 34;

    private const int Columns = 3, Rows = 3, ColumnStep = 69, RowStep = 111, Left = 115, Top = 54, NameBelow = 68, NameAbove = -13;

    /// <summary>The graves, in the order they are drawn.</summary>
    public IReadOnlyList<Grave> Graves => graves;

    /// <summary>A click pressed the exit ball.</summary>
    public bool Pressed { get; private set; }

    /// <summary>The screen is over: the hub comes next.</summary>
    public bool Done { get; private set; }

    /// <summary>A grave's place (the frame's top left).</summary>
    // orig: DrawPCGrave_ (pccreate.c)
    public static (int X, int Y) Place(int n) => (ColumnStep * (n % Columns) + Left, RowStep * (Rows - 1 - n / Columns) + Top);

    /// <summary>Where a grave's name is written: the middle of the frame, below it for the odd graves and above it for the even.</summary>
    // orig: DrawPCGrave_ (pccreate.c); x + 30 centre, y + 68 when n is odd, else y - 13
    public static (int Middle, int Top) NamePlace(int n)
    {
        var (x, y) = Place(n);
        return (x + (FrameWidth / 2), n % 2 != 0 ? y + NameBelow : y + NameAbove);
    }

    /// <summary>The screen's elements: the graves (the first nine fit the grid), then the exit ball.</summary>
    public ScreenLayout Layout
    {
        get
        {
            var e = new List<ScreenElement>();
            for (var n = 0; n < Math.Min(graves.Count, Columns * Rows); n++)
            {
                var (x, y) = Place(n);
                e.Add(new((int)GraveCommand.Grave, n, ScreenArea.OfPicture(x, y, new ScreenSize(FrameWidth, FrameHeight)), ScreenElementKind.Portrait, graves[n].Name) { Inert = true });
            }
            e.Add(new((int)GraveCommand.Exit, 0, ScreenArea.OfPicture(ExitX, ExitY, new ScreenSize(ExitSize, ExitSize)), ScreenElementKind.Button, "Exit", Pressed) { Inert = true });
            return new ScreenLayout(e);
        }
    }

    /// <summary>One turn: a click of either button presses the exit ball; the turn after it the screen is over.</summary>
    // orig: PartyToTempleGraveyard_ (pccreate.c); nMouseFields is 0: the click is read anywhere
    public void Turn(ScreenPointer pointer)
    {
        if (Pressed)
        {
            Done = true;
            return;
        }
        if (pointer.Clicked || pointer.RightClicked)
        {
            sounds?.Play(InterfaceSounds.Click);
            Pressed = true;
        }
    }
}
