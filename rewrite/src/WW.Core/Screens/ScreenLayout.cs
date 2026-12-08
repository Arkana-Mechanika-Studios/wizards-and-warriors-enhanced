namespace WW.Core.Screens;

/// <summary>A place on the screen: both corners belong to it, as the original's mouse fields have it.</summary>
/// <param name="Left">The first column.</param>
/// <param name="Top">The first row.</param>
/// <param name="Right">The last column.</param>
/// <param name="Bottom">The last row.</param>
// orig: SetMField_ (mouse.c); the four words it stores for a field
public readonly record struct ScreenArea(int Left, int Top, int Right, int Bottom)
{
    /// <summary>The place of a picture of a size at a spot: the original adds the picture's width and height to its corner, so the area is one wider and higher.</summary>
    // orig: MakeARROWButt_ (townsmit.c), SetSHOPOPField_ (shopball.c), SetPCNEXTField_ (d6spoke.c); SetMField_(x, y, x + w, y + h)
    public static ScreenArea OfPicture(int x, int y, ScreenSize size) => new(x, y, x + size.Width, y + size.Height);

    /// <summary>The cursor at (<paramref name="x"/>, <paramref name="y"/>) is on it.</summary>
    // orig: ProcessMouseIO_ (mouse.c); the four compares of its field loop
    public bool Holds(int x, int y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}

/// <summary>A picture's width and height in pixels.</summary>
/// <param name="Width">The width.</param>
/// <param name="Height">The height.</param>
// new: the two numbers of a picture the layout needs (the original reads them from the loaded bitmap's first two dwords)
public readonly record struct ScreenSize(int Width, int Height);

/// <summary>What an element of a screen is to a drawer.</summary>
// new: the kinds of thing a screen shows; the original draws each with its own code
public enum ScreenElementKind
{
    /// <summary>A button: a picture or a ball the player clicks.</summary>
    Button,
    /// <summary>A view: a picture the player points into (the town's panorama).</summary>
    View,
    /// <summary>A member's portrait.</summary>
    Portrait,
    /// <summary>A member's name bar.</summary>
    NameBar,
    /// <summary>Text only: nothing to click.</summary>
    Text,
}

/// <summary>
/// One element of a screen's layout: where it is, what it is, what it says and the named command a click on it gives. The rules never see its place: they get
/// the command. An element without a command (0) is shown and not clicked.
/// </summary>
/// <param name="Command">The screen's command for it (each screen's own enum), 0 none.</param>
/// <param name="Argument">The command's argument: which member, which arrow, which ball (the original's field value).</param>
/// <param name="Area">Where it is.</param>
/// <param name="Kind">What it is.</param>
/// <param name="Text">What it says, or empty.</param>
/// <param name="Pressed">It shows as pressed.</param>
// orig: SetMField_ (mouse.c) with buttX, buttY and buttVal: a mouse field and the value its group gives it
public sealed record ScreenElement(int Command, int Argument, ScreenArea Area, ScreenElementKind Kind, string Text = "", bool Pressed = false)
{
    /// <summary>Which of a screen's groups of the same command it is in (the skill book's skills 0 and traits 1).</summary>
    public int Group { get; init; }

    /// <summary>It is shown but is not a mouse field now (the options book's page under an open drop list, whose fields alone the original registers).</summary>
    public bool Inert { get; init; }

    /// <summary>Which of its looks it shows, -1 the usual one (a talk's keyword not yet heard shows <see cref="SecondLook"/>: font 11, colour 15).</summary>
    public int Variant { get; init; } = -1;

    /// <summary>The look of a text element in its other font (a keyword not yet heard).</summary>
    public const int SecondLook = 1;
}

/// <summary>
/// A screen's layout as data: its elements in the order the original registers its mouse fields. A host draws it; the screen's rules ask it what the pointer is
/// on. Another layout of the same commands can replace it.
/// </summary>
/// <param name="elements">The elements; those with a command are the mouse fields, in order.</param>
// orig: SetMField_ (mouse.c), ProcessMouseIO_ (mouse.c); the field list (nMouseFields, at most 127) and its search
public sealed class ScreenLayout(IReadOnlyList<ScreenElement> elements)
{
    /// <summary>A layout with nothing in it.</summary>
    public static ScreenLayout Empty { get; } = new([]);

    /// <summary>The elements.</summary>
    public IReadOnlyList<ScreenElement> Elements { get; } = elements;

    /// <summary>The mouse fields: the elements with a command that are not inert, in order.</summary>
    public IEnumerable<ScreenElement> Fields => Elements.Where(e => e.Command != 0 && !e.Inert);

    /// <summary>The number of the first field the cursor is on (1 the first), 0 none: the original's field number, whose sign its caller sets by the click.</summary>
    // orig: ProcessMouseIO_ (mouse.c); the field loop of a screen (mode 2: no move arrows, no mouse look)
    public int FieldAt(int x, int y)
    {
        var number = 0;
        foreach (var field in Fields)
        {
            number++;
            if (field.Area.Holds(x, y))
            {
                return number;
            }
        }
        return 0;
    }

    /// <summary>Field <paramref name="number"/> (1 the first), or null for 0.</summary>
    public ScreenElement? Field(int number) => number > 0 ? Fields.ElementAtOrDefault(number - 1) : null;
}
