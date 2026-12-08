using System.Text;
using WW.Core.Screens;
using WW.Core.Sound;
using WW.Core.Text;
using Xunit;

namespace WW.Core.Tests;

/// <summary>The options book (ConFig_Display_, ConFig_DoMouseFieldInput_, config.c): pages, sliders, drop lists, presets, the key list, defaults, reset, exit.</summary>
public sealed class OptionsBookTests
{
    private const int TurnMs = 45;
    private static readonly ScreenButtons Press = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;

    // configstr 0 to 47, keyfigstr 0 to 36 and the info line, each "s<id>"
    private static StringTable Strings()
    {
        var file = new List<byte>();
        var entries = new List<StringEntry>();
        foreach (var id in Enumerable.Range(4000, 48).Concat(Enumerable.Range(4300, 37)).Append(8518))
        {
            entries.Add(new StringEntry(id, file.Count));
            file.AddRange(Encoding.Latin1.GetBytes($"s{id}"));
            file.Add(0);
        }
        return new StringTable(entries, [.. file]);
    }

    private static OptionSets Defaults()
    {
        var sets = new OptionSets();
        sets.Keys[0].AddRange(["Keypad 8", "Up"]);
        sets.Keys[1].AddRange(["Keypad 2", "Down"]);
        return sets;
    }

    private static OptionsBook Book(SoundCues? sounds = null, bool canReset = true) =>
        new(Defaults(), Defaults(), [new OptionsRow("Full screen", ["Off", "On"], 0, 0)], Strings(), null, sounds, canReset: canReset);

    private static void Click(OptionsBook book, int x, int y)
    {
        book.Turn(new ScreenPointer(x, y, Press), TurnMs, null);
        book.Turn(new ScreenPointer(x, y, ScreenButtons.None), TurnMs, null);
    }

    private static ScreenElement Element(OptionsBook book, OptionsCommand command, int argument) =>
        book.Layout.Elements.First(e => e.Command == (int)command && e.Argument == argument);

    private static void ClickOn(OptionsBook book, OptionsCommand command, int argument)
    {
        var e = Element(book, command, argument);
        Click(book, (e.Area.Left + e.Area.Right) / 2, (e.Area.Top + e.Area.Bottom) / 2);
    }

    [Fact]
    public void TheBookOpensAtTheGamePageAndTheTabsTurnThePages()
    {
        var sounds = new SoundCues();
        var book = Book(sounds);
        Assert.Equal(ClassicOptionsBook.GamePage, book.Page);
        Click(book, 179, 100);
        Assert.Equal(ClassicOptionsBook.SoundPage, book.Page);
        Click(book, 179, 68);
        Assert.Equal(ClassicOptionsBook.GraphicsPage, book.Page);
        Click(book, 310, 100);
        Assert.Equal(ClassicOptionsBook.KeyboardPage, book.Page);
        Assert.Equal(4, sounds.Take().Count(c => c.Sound == InterfaceSounds.Click) + 1);
        Assert.Equal("s8518", book.Layout.Elements.Last().Text);                    // the info line left by the options ball
    }

    [Fact]
    public void AKnobDraggedSetsItsValueAndItsNumberBox()
    {
        var book = Book();
        Click(book, 179, 100);
        var knob = Element(book, OptionsCommand.Slider, 0);                          // the master volume at 100: 259 + 96
        Assert.Equal(355, knob.Area.Left);
        book.Turn(new ScreenPointer(knob.Area.Left + 5, knob.Area.Top + 5, Press), TurnMs, null);
        book.Turn(new ScreenPointer(knob.Area.Left + 5 - 48, knob.Area.Top + 5, ScreenButtons.LeftHeld), TurnMs, null);
        book.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs, null);
        Assert.Equal(50, book.Sets.Sound[0]);
        Assert.Contains(book.Layout.Elements, e => e.Argument == (int)OptionsText.SliderBox && e.Text == "50");
    }

    [Fact]
    public void ADropListOpensOnItsArrowAndChoosesARow()
    {
        var book = Book();
        ClickOn(book, OptionsCommand.DropArrow, 9);                                  // spawn frequency
        Assert.Equal(3, book.Layout.Elements.Count(e => e.Command == (int)OptionsCommand.DropItem));
        ClickOn(book, OptionsCommand.DropItem, 2);
        Assert.Equal(2, book.Sets.Game[OptionSets.Spawn]);
        Assert.DoesNotContain(book.Layout.Elements, e => e.Command == (int)OptionsCommand.DropItem);
        // the basic setting's Easy sets every game option to the Easy set
        ClickOn(book, OptionsCommand.DropArrow, 8);
        ClickOn(book, OptionsCommand.DropItem, 0);
        Assert.Equal(OptionSets.GameDefaults[0], book.Sets.Game);
    }

    [Fact]
    public void AClickOffTheOpenListOnlyClosesIt()
    {
        var book = Book();
        ClickOn(book, OptionsCommand.DropArrow, 9);
        Click(book, 179, 100);                                                       // the sound tab: not a field while the list is open
        Assert.Equal(ClassicOptionsBook.GamePage, book.Page);
        Assert.DoesNotContain(book.Layout.Elements, e => e.Command == (int)OptionsCommand.DropItem);
    }

    [Fact]
    public void AKeyBoxTakesTheNextKeyFromEveryActionBackspaceClearsEscapeKeeps()
    {
        var book = Book();
        Click(book, 310, 100);
        ClickOn(book, OptionsCommand.KeyBox, 1);
        Assert.Equal(1, book.Binding);
        Assert.Contains(book.Layout.Elements, e => e.Argument == (int)OptionsText.KeyDialog);
        book.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs, "Up");
        Assert.Equal(["Up", "Keypad 2"], book.Sets.Keys[1]);
        Assert.Equal(["Keypad 8"], book.Sets.Keys[0]);
        ClickOn(book, OptionsCommand.KeyBox, 0);
        book.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs, OptionsBook.CancelKey);
        Assert.Equal(["Keypad 8"], book.Sets.Keys[0]);
        ClickOn(book, OptionsCommand.KeyBox, 0);
        book.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs, OptionsBook.ClearKey);
        Assert.Empty(book.Sets.Keys[0]);
        Assert.Equal("s4000", Element(book, OptionsCommand.KeyBox, 0).Text);           // "<empty>"
        ClickOn(book, OptionsCommand.Defaults, 0);
        Assert.Equal(["Keypad 8", "Up"], book.Sets.Keys[0]);
    }

    [Fact]
    public void ThePagesDefaultsAndOurRows()
    {
        var book = Book();
        Click(book, 179, 68);
        ClickOn(book, OptionsCommand.DropArrow, 1);                                  // render quality: High
        ClickOn(book, OptionsCommand.DropItem, 2);
        Assert.Equal(2, book.Sets.Graphics[OptionSets.Level]);
        Assert.Equal(100, book.Sets.Graphics[OptionSets.Distance]);
        Assert.Equal(1, book.Sets.Graphics[OptionSets.MipDetail]);                   // without a 3D driver
        ClickOn(book, OptionsCommand.Defaults, 0);
        Assert.Equal(OptionSets.GraphicsDefaults[1].Select((v, i) => i == OptionSets.TextureDetail ? 2 : v), book.Sets.Graphics);
        Click(book, 462, 100);
        Assert.Equal(ClassicOptionsBook.OurPage, book.Page);
        ClickOn(book, OptionsCommand.DropArrow, 16);
        ClickOn(book, OptionsCommand.DropItem, 1);
        Assert.Equal(1, book.OurRows[0].Choice);
        ClickOn(book, OptionsCommand.Defaults, 0);
        Assert.Equal(0, book.OurRows[0].Choice);
    }

    [Fact]
    public void ResetIsRefusedInTheWorldAndAskedTwiceInTheTown()
    {
        var sounds = new SoundCues();
        var world = Book(sounds, canReset: false);
        ClickOn(world, OptionsCommand.Reset, 1);
        Assert.Contains(sounds.Take(), c => c.Sound == InterfaceSounds.Refuse);
        Assert.Null(world.Request);

        var town = Book();
        ClickOn(town, OptionsCommand.Reset, 0);
        Assert.Equal("s4044", town.Request!.Text);
        AnswerLeft(town);
        Assert.Equal("s4045", town.Request!.Text);
        AnswerLeft(town);
        Assert.Null(town.Request);
        Assert.True(town.ResetAsked);
    }

    // the request's left button, then its press waited
    private static void AnswerLeft(OptionsBook book)
    {
        book.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs, null);
        var left = book.Request!.Layout.Elements.First(e => e.Command == (int)RequestCommand.Left);
        Click(book, left.Area.Left + 5, left.Area.Top + 5);
        for (var t = 0; t < 15; t++)
        {
            book.Turn(new ScreenPointer(0, 0, ScreenButtons.None), TurnMs, null);
        }
    }

    /// <summary>
    /// The keyboard page's mouse fields in the original's order (ConFig_SetMFields_Keyboard_): exit, defaults, the tabs graphics, sound, game, keyboard (ours last),
    /// the next arrow, the key boxes, then the two lists' arrows; screen 1's boxes by entry; an open list's arrow and rows alone.
    /// </summary>
    [Fact]
    public void TheKeyboardPagesFieldsAreInTheOriginalsOrder()
    {
        var book = Book();
        ClickOn(book, OptionsCommand.Tab, ClassicOptionsBook.KeyboardPage);
        static string Name(ScreenElement e) => $"{(OptionsCommand)e.Command}{e.Argument}";
        var screen0 = book.Layout.Fields.Select(Name).ToArray();
        Assert.Equal(["Exit0", "Defaults0", "Tab1", "Tab0", "Tab2", "Tab3", "Tab4", "NextKeys0",
            .. new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12 }.Select(k => $"KeyBox{k}"), "DropArrow14", "DropArrow15"], screen0);
        ClickOn(book, OptionsCommand.NextKeys, 0);
        Assert.Equal(Enumerable.Range(17, 8).Select(k => $"KeyBox{k}"), book.Layout.Fields.Select(Name).Where(n => n.StartsWith("KeyBox", StringComparison.Ordinal)));
        ClickOn(book, OptionsCommand.PreviousKeys, 0);
        ClickOn(book, OptionsCommand.DropArrow, 14);
        var open = book.Layout.Fields.ToArray();
        Assert.Equal("DropArrow14", Name(open[0]));
        Assert.All(open.Skip(1), e => Assert.Equal(OptionsCommand.DropItem, (OptionsCommand)e.Command));
        // the rows' fields span the arrow's column; the last ends 2 rows lower
        var arrow = Element(book, OptionsCommand.DropArrow, 14).Area;
        Assert.All(open.Skip(1), e => Assert.Equal(arrow.Right, e.Area.Right));
        Assert.Equal(open[^1].Area.Top + 14, open[^1].Area.Bottom);
    }

    [Fact]
    public void TheExitBallClosesTheBook()
    {
        var book = Book();
        Click(book, 119, 356);
        Assert.True(book.Closed);
    }
}
