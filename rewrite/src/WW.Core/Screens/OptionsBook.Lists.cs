using static WW.Core.Screens.ClassicOptionsBook;

namespace WW.Core.Screens;

// orig: ReCalcDropListSize_ (config.c); the drop lists' boxes and arrows, widened for a language pack's words (ours)
public sealed partial class OptionsBook
{
    // a list's box and arrow: the box as wide as its widest item (48 for a list without items; a row of ours its room, OurPageLayout) and 8 more, the arrow
    // beside it; with a language pack's measure (ShownWidth) an original list is as wide as its widest item in the shown words, as far as the page has room
    // (DropListEnds: what comes next on its row, kept a gap away); without one (English) exactly the original's
    // orig: ReCalcDropListSize_ (config.c)
    private (ScreenArea Box, ScreenArea Arrow) Places(int list)
    {
        var (x, y) = list < ListCount ? (DropLists[list].X, DropLists[list].Y) : OurPlace(list - ListCount);
        var text = list >= ListCount ? OurPlaces.TextRoom[list - ListCount] : _items[list].Length == 0 ? 48 : _items[list].Max(t => _width(t));
        if (list < ListCount && ShownWidth is { } shown && _items[list].Length > 0)
        {
            var room = DropListEnds[list] - ListGap - x - 8 - Arrow;
            text = Math.Max(text, Math.Min(room, _items[list].Max(t => shown(t))));
        }
        return (ClassicOptionsBook.Box(x, y, text + 8, Arrow), ClassicOptionsBook.Box(x + text + 8, y, Arrow, Arrow));
    }

    // the room a widened list keeps from what comes next on its row
    private const int ListGap = 6;

    /// <summary>
    /// The widest the book can make the box of a text of its drop lists or of our page's labels, whatever its words' width: an original list's box as far as
    /// its row has room (<see cref="ClassicOptionsBook.DropListEnds"/>), our page's label or value box laid out with that text as wide as the page allows and the
    /// others as shown (<see cref="OurPageLayout"/>); null for a text that is neither. For the language tools' text boxes: a pack's text narrower than this is
    /// not narrowed.
    /// </summary>
    public int? LargestBox(string text)
    {
        var measure = ShownWidth ?? _width;
        int Wider(string t) => t == text ? Unbounded : measure(t);
        var rooms = new List<int>();
        for (var list = 0; list < ListCount; list++)
        {
            if (_items[list].Contains(text))
            {
                var room = DropListEnds[list] - ListGap - DropLists[list].X - 8 - Arrow;
                rooms.Add(Math.Max(room, _items[list].Max(t => _width(t))) + 8);
            }
        }
        var rows = OurRows;
        if (rows.Any(r => r.Label == text || r.Choices.Contains(text)))
        {
            var layout = OurPageLayout.Of(rows, _width, Wider);
            for (var r = 0; r < rows.Count; r++)
            {
                if (rows[r].Label == text)
                {
                    rooms.Add(layout.LabelRoom[r / OurPageLayout.PerColumn]);
                }
                if (rows[r].Choices.Contains(text))
                {
                    rooms.Add(layout.TextRoom[r] + 8);
                }
            }
        }
        return rooms.Count == 0 ? null : rooms.Min();
    }

    // a text's width that no page can hold (OurPageLayout then gives it the most the page has)
    private const int Unbounded = 4000;
}
