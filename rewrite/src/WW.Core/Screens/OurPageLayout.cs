namespace WW.Core.Screens;

/// <summary>
/// The places of the options book's page of ours (<see cref="OptionsBook"/>): columns of rows, each a label and a drop list. In the original-style places
/// (each column 222 pixels on, a label's room 72) while the shown words fit them, as the English always does; else laid out for the shown words: each
/// column's labels given the room its widest needs and each value box as wide as its row's widest choice, the columns moved right as far as the page allows.
/// What still cannot fit the page is narrowed, the widest labels first, then the widest boxes (the drawing narrows a text wider than its box to fit it).
/// </summary>
/// <param name="LabelX">Each column's labels' left.</param>
/// <param name="LabelRoom">Each column's labels' room.</param>
/// <param name="ListX">Each column's drop lists' left.</param>
/// <param name="TextRoom">Each row's room for its choices' texts (its box is 8 wider, the arrow beside it).</param>
// new: not in the original (its book has no page of ours); the places of the original's drop lists (ReCalcDropListSize_) for our rows
public sealed record OurPageLayout(int[] LabelX, int[] LabelRoom, int[] ListX, int[] TextRoom)
{
    /// <summary>The rows a column holds.</summary>
    public const int PerColumn = 7;

    // the original-style places: the first column's label and list, the step to the next column; a list's box is its text and 8, its arrow beside it
    private const int LabelLeft = 108, ListLeft = 186, Column = 222, BoxPad = 8, LabelGap = 6;

    // the page's right end for a list's arrow (the page's picture ends at 540), the room between a column's last arrow and the next column's labels, and the
    // least a label or a box's text keeps when the page cannot hold the words
    private const int PageRight = 532, ColumnGap = 12, LeastLabel = 40, LeastText = 24;

    private static int Columns(int rows) => (rows + PerColumn - 1) / PerColumn;

    private static int ColumnOf(int row) => row / PerColumn;

    /// <summary>
    /// The page's places for its rows' labels and choices: <paramref name="width"/> a text's width in the list font (the original's measure, the drop lists'
    /// boxes as wide as their widest choice); <paramref name="shown"/> a text's width as drawn in the shown words (a language pack's lettering), null: the
    /// original-style places as they are.
    /// </summary>
    public static OurPageLayout Of(IReadOnlyList<OptionsRow> rows, Func<string, int> width, Func<string, int>? shown)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(width);
        var columns = Columns(rows.Count);
        int Widest(IEnumerable<string> texts, Func<string, int> measure) => texts.Select(measure).DefaultIfEmpty(0).Max();
        var text = rows.Select(r => r.Choices.Count == 0 ? 48 : Widest(r.Choices, t => Math.Max(width(t), shown?.Invoke(t) ?? 0))).ToArray();
        var classic = new OurPageLayout([.. Enumerable.Range(0, columns).Select(c => LabelLeft + (Column * c))],
            [.. Enumerable.Repeat(ListLeft - LabelLeft - LabelGap, columns)], [.. Enumerable.Range(0, columns).Select(c => ListLeft + (Column * c))], text);
        if (shown is null)
        {
            return classic;
        }
        // each column's labels' room (no less than the original-style room) and its widest box with its arrow
        var labels = Enumerable.Range(0, columns).Select(c => Math.Max(classic.LabelRoom[c], Widest(RowsOf(rows.Count, c).Select(r => rows[r].Label), shown)))
            .ToArray();
        var texts = Enumerable.Range(0, columns).Select(c => RowsOf(rows.Count, c).Max(r => text[r])).ToArray();
        // the original-style places where the words fit them, else each column right after the one before
        var placed = Flowed(classic, labels, texts, floors: true);
        if (placed.End <= PageRight)
        {
            return placed.Layout;
        }
        // too wide even packed: the widest labels narrowed, then the widest boxes
        var over = Flowed(classic, labels, texts, floors: false).End - PageRight;
        if (over > 0)
        {
            labels = Capped(labels, over, LeastLabel, out over);
        }
        if (over > 0)
        {
            texts = Capped(texts, over, LeastText, out _);
        }
        var packed = Flowed(classic, labels, texts, floors: false);
        // the room left over moves the later columns right (the last column's arrows at the page's end)
        var spare = Math.Max(0, PageRight - packed.End);
        var layout = packed.Layout;
        var shift = Enumerable.Range(0, columns).Select(c => columns == 1 ? 0 : spare * c / (columns - 1)).ToArray();
        return layout with
        {
            LabelX = [.. layout.LabelX.Select((x, c) => x + shift[c])], ListX = [.. layout.ListX.Select((x, c) => x + shift[c])],
            TextRoom = [.. text.Select((t, r) => Math.Min(t, texts[ColumnOf(r)]))],
        };
    }

    // the rows of a column
    private static IEnumerable<int> RowsOf(int rows, int column) => Enumerable.Range(column * PerColumn, Math.Min(PerColumn, rows - (column * PerColumn)));

    // the columns placed one after the other from the page's left: each label room and widest box text given; with floors no column left of its
    // original-style place; the layout (the rows' text rooms as the classic's) and the last arrow's right end
    private static (OurPageLayout Layout, int End) Flowed(OurPageLayout classic, int[] labels, int[] texts, bool floors)
    {
        var columns = labels.Length;
        var (labelX, listX) = (new int[columns], new int[columns]);
        var x = LabelLeft;
        var end = LabelLeft;
        for (var c = 0; c < columns; c++)
        {
            labelX[c] = floors ? Math.Max(classic.LabelX[c], x) : x;
            listX[c] = labelX[c] + labels[c] + LabelGap;
            listX[c] = floors ? Math.Max(classic.ListX[c], listX[c]) : listX[c];
            end = listX[c] + texts[c] + BoxPad + ClassicOptionsBook.Arrow;
            x = end + ColumnGap;
        }
        return (classic with { LabelX = labelX, LabelRoom = labels, ListX = listX }, end);
    }

    // the widths lowered by `over` in all, the widest first (each no lower than `least`); what could not be taken away is left over
    private static int[] Capped(int[] widths, int over, int least, out int left)
    {
        var capped = (int[])widths.Clone();
        var cap = widths.Max();
        while (over > 0 && cap > least)
        {
            cap--;
            for (var i = 0; i < capped.Length && over > 0; i++)
            {
                if (capped[i] > cap)
                {
                    capped[i] = cap;
                    over--;
                }
            }
        }
        left = over;
        return capped;
    }
}
