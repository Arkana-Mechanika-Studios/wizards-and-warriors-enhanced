namespace WW.Core.Items;

/// <summary>The size of an item's icon on the pack's grid, in cells.</summary>
/// <param name="Width">Columns.</param>
/// <param name="Height">Rows.</param>
// orig: _icondata (d6glob.c); the bytes at +4 and +5 of each 8-byte row
public readonly record struct IconSize(byte Width, byte Height);

/// <summary>
/// The pack's grid: 8 columns of 7 rows; each cell holds the pack slot whose icon covers it, or -1. Pack slot <c>s</c> sits at column <c>s % 8</c>, row
/// <c>s / 8</c>, and its icon covers as many cells to the right and down as its size. The original keeps one grid for the whole game and builds it again
/// for whichever member it looks at; so does this.
/// </summary>
// orig: ClearInventoryGrid_, FillInventoryGrid_, CheckInventoryGrid_ (pcinvent.c)
// the global grid (column-major, 7 words a column)
public sealed class PackGrid
{
    /// <summary>The columns.</summary>
    public const int Columns = 8;
    /// <summary>The rows.</summary>
    public const int Rows = 7;
    /// <summary>The cells.</summary>
    public const int Cells = Columns * Rows;
    /// <summary>A cell no icon covers.</summary>
    public const short Free = -1;

    internal readonly short[] _cells = new short[Cells];

    /// <summary>The cell at a column and row, column-major as the original keeps it: a row past the last is the next column's first.</summary>
    public short this[int column, int row] => _cells[column * Rows + row];

    /// <summary>The cells, column-major (for a test that stores them where the original keeps them).</summary>
    public ReadOnlySpan<short> Raw => _cells;

    /// <summary>Frees every cell.</summary>
    // orig: ClearInventoryGrid_ (pcinvent.c); as the original behaves
    public void Clear() => Array.Fill(_cells, Free);

    /// <summary>
    /// Marks the cells an icon at pack slot <paramref name="slot"/> covers with the slot. As the original, nothing is checked: a row past the last runs
    /// into the next column.
    /// </summary>
    // orig: FillInventoryGrid_ (pcinvent.c); as the original behaves; C: the division and remainder by 8 are signed
    // BUG: an icon past the last column writes past the grid in the original (into the globals after it); here such cells are not written
    public void Fill(int slot, int width, int height)
    {
        var column = slot % Columns;
        var row = slot / Columns;
        for (var r = row; r < row + height; r++)
        {
            for (var c = column; c < column + width; c++)
            {
                var cell = c * Rows + r;
                if (cell is >= 0 and < Cells)
                {
                    _cells[cell] = (short)slot;
                }
            }
        }
    }

    /// <summary>Whether an icon of the given size fits at pack slot <paramref name="slot"/>: inside the grid and on free cells only.</summary>
    // orig: CheckInventoryGrid_ (pcinvent.c); as the original behaves: 0 fits, -1 not; C: the column is tested before the row, and a height of 0 always fits
    public bool Fits(int slot, int width, int height)
    {
        var column = slot % Columns;
        var row = slot / Columns;
        for (var r = row; r < row + height; r++)
        {
            for (var c = column; c < column + width; c++)
            {
                if (c >= Columns || r >= Rows || _cells[c * Rows + r] != Free)
                {
                    return false;
                }
            }
        }
        return true;
    }
}
