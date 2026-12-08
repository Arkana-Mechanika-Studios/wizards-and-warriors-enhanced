using WW.Core.Automap;
using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>
/// The map book's rules without the game: the zoom's steps and limits, a marker set by a colour and a click then named by the keys typed and Enter, picked
/// and dragged, taken away by the skull; the arrow keys' scroll with its chopping; the window's mapping both ways; the note's cursor blinking.
/// </summary>
// new: unit tests for MapBook (orig: Levelmap_DoMapView_, Levelmap_DoMouseFieldInput_, Levelmap_OnMouseDown_, Levelmap_MapViewHandleKeys_ ...)
public sealed class MapBookTests
{
    private sealed class Party : ISheetParty
    {
        public int Count => 1;

        public int Member(int place) => place;

        public bool InPlay(int member) => true;

        public bool CanShow(int member) => true;

        public PartyMember Record(int member) => new() { NextLevelExperience = 100 };

        public Creature Creature(int member) => new();
    }

    private sealed class Seams : ISheetSeams
    {
        public void LevelUp(int member)
        {
        }

        public void Refuse()
        {
        }
    }

    private static readonly ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;
    private static readonly ScreenPointer Rest = new(450, 400, ScreenButtons.None);

    // a map of one part of 3 x 3 blocks, all seen; the member in its middle (pixel 192, 192); the book opened on it
    private static (MapBook Book, AutomapPart Part) Open(Action? fullWarning = null)
    {
        var part = new AutomapPart(new Vec3(0, -1000, 0), new Vec3(98304, 1000, 98304), -1, 3, 3,
            [.. Enumerable.Range(0, 9).Select(_ => Enumerable.Repeat((byte)0xFF, AutomapPart.MaskBytes).ToArray())]);
        var map = new LevelAutomap(5, [part], FogRays.Game);
        var at = new Vec3(192 * 256 + 10, 0, 98304 - (192 * 256) - 10);
        map.Update(128, at);
        var party = new Party();
        return (new MapBook(0, party, new SheetPanel(party, new Seams()), new ClassicSheetLayout(null, WW.Core.Text.FontMetrics.None), map, at, null, fullWarning), part);
    }

    // a click on (x, y), then the button let go
    private static void ClickAt(MapBook book, int x, int y)
    {
        book.Turn(new ScreenPointer(x, y, Click), 45);
        book.Turn(new ScreenPointer(x, y, ScreenButtons.None), 45);
    }

    [Fact]
    public void TheZoomHalvesAndDoublesWithinItsLimits()
    {
        var (book, _) = Open();
        // the arrow's row is 384 less the chopped scaled distance from the south side: one below the viewer's pixel
        Assert.Equal((1f, 192, 192, (192, 193)), (book.Scale, book.CentreX, book.CentreY, book.PlayerAt));
        for (var i = 0; i < 6; i++)
        {
            ClickAt(book, 378, 184);
        }
        Assert.Equal(0.0625f, book.Scale);
        for (var i = 0; i < 10; i++)
        {
            ClickAt(book, 378, 210);
        }
        Assert.Equal(8f, book.Scale);
        // the zoom button shows pressed for 200 ms of frame time
        ClickAt(book, 378, 210);
        Assert.True(book.ButtonDown[1]);
        for (var i = 0; i < 5; i++)
        {
            book.Turn(Rest, 45);
        }
        Assert.False(book.ButtonDown[1]);
    }

    [Fact]
    public void AMarkerIsSetNamedPickedDraggedAndTakenAway()
    {
        var (book, part) = Open();
        ClickAt(book, 378, 255);
        Assert.Equal((MapMode.PlacingRed, true), (book.Mode, book.ButtonDown[2]));
        // the window's centre (230, 250) is the map's pixel 192 + (230 - 119) - 111, 192 + (250 - 153) - 97
        ClickAt(book, 230, 250);
        Assert.Equal((MapMode.Editing, 0), (book.Mode, book.Selected));
        Assert.Equal(new AutomapMarker(192, 192, 0, ""), part.MarkerSlots[0]);
        book.Keys = new MapKeys(false, false, false, false, "garx\bth"u8.ToArray());
        book.Turn(Rest, 45);
        Assert.Equal("garth", book.Text);
        Assert.Equal("", part.MarkerSlots[0]!.Text);
        book.Keys = new MapKeys(false, false, false, false, [13, (byte)'x']);
        book.Turn(Rest, 45);
        Assert.Equal((MapMode.Normal, "garth"), (book.Mode, part.MarkerSlots[0]!.Text));
        book.Keys = new MapKeys(false, false, false, false, []);
        // another colour drops the selection
        ClickAt(book, 378, 305);
        Assert.Equal((MapMode.PlacingBlue, -1, ""), (book.Mode, book.Selected, book.Text));
        ClickAt(book, 378, 184);
        ClickAt(book, 378, 210);
        // a click within 7 map pixels picks the marker (the map's pixel 197, 196), a drag moves it
        book.Turn(new ScreenPointer(235, 254, Click), 45);
        Assert.Equal((MapMode.Dragging, 0, "garth"), (book.Mode, book.Selected, book.Text));
        book.Turn(new ScreenPointer(240, 260, ScreenButtons.LeftHeld), 45);
        Assert.Equal((202, 202), (part.MarkerSlots[0]!.X, part.MarkerSlots[0]!.Y));
        book.Turn(new ScreenPointer(240, 260, ScreenButtons.None), 45);
        Assert.Equal(MapMode.Normal, book.Mode);
        ClickAt(book, 378, 346);
        Assert.Equal((-1, "", (AutomapMarker?)null), (book.Selected, book.Text, part.MarkerSlots[0]));
    }

    [Fact]
    public void AFullPartGivesTheWarningAndSetsNoMarker()
    {
        var warned = 0;
        var (book, part) = Open(() => warned++);
        for (var i = 0; i < AutomapPart.Markers; i++)
        {
            Assert.True(part.AddMarker(i, i, 0, "") >= 0);
        }
        ClickAt(book, 378, 255);
        Assert.Equal((MapMode.PlacingRed, true), (book.Mode, book.ButtonDown[2]));
        ClickAt(book, 230, 250);
        // the part holds all its markers: the warning is given once, none is selected, the colour button is let go and the mode stays
        Assert.Equal((1, -1, MapMode.PlacingRed, false), (warned, book.Selected, book.Mode, book.ButtonDown[2]));
    }

    [Fact]
    public void TheArrowKeysScrollAndTheStepIsChopped()
    {
        var (book, _) = Open();
        // 45 ms at scale 1: 7.2 map pixels a turn, chopped to 7 after the move
        book.Keys = new MapKeys(false, true, false, true, []);
        book.Turn(Rest, 45);
        Assert.Equal((199, 199), (book.CentreX, book.CentreY));
        // a step under a pixel is lost going right and down, kept going left and up
        book.Keys = new MapKeys(true, false, false, true, []);
        book.Turn(Rest, 5);
        Assert.Equal((199, 198), (book.CentreX, book.CentreY));
        // the pointer held in the window's left quarter scrolls left
        book.Keys = new MapKeys(false, false, false, false, []);
        book.Turn(new ScreenPointer(125, 250, ScreenButtons.RightHeld), 45);
        Assert.Equal(191, book.CentreX);
    }

    [Fact]
    public void TheWindowMapsBothWays()
    {
        var (book, _) = Open();
        Assert.Equal(new ScreenArea(81, 95, 304, 290), book.Source);
        Assert.Equal((192, 192), book.ScreenToMap(230, 250));
        Assert.Equal((230, 250), book.MapToScreen(192, 192, book.Source));
        ClickAt(book, 378, 210);
        Assert.Equal((191, 191), book.ScreenToMap(230, 250));
        Assert.Equal((-30, -2), MapBook.MapPlace(book.Part!, new Vec3(-30, 0, -2)));
    }

    [Fact]
    public void TheNotesCursorBlinksWhileTheTextIsTyped()
    {
        var (book, _) = Open();
        ClickAt(book, 378, 255);
        ClickAt(book, 230, 250);
        var shown = new List<bool>();
        for (var i = 0; i < 10; i++)
        {
            book.Turn(Rest, 100);
            shown.Add(book.CursorShown);
        }
        Assert.Equal([true, false, false, true, true, false, false, true, true, false], shown);
    }
}
