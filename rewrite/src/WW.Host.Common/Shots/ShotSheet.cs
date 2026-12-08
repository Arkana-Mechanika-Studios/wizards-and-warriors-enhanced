using WW.Fonts;

namespace WW.Host.Common.Shots;

/// <summary>
/// A sheet of the shots' check: one row a spot, a line of text over it (the spot and its scores), then four pictures side by side: the original's,
/// ours, the difference to the original and the difference to our accepted baseline (black: none, or no baseline yet).
/// </summary>
// new: no original counterpart; the shots' check
internal static class ShotSheet
{
    private const int Gap = 4, Scale = 2, Line = (PixelFont.Height * Scale) + 6;

    /// <summary>The headings over the four columns.</summary>
    public static IReadOnlyList<string> Columns { get; } = ["the original", "ours", "ours - original (x4)", "ours - baseline (x4)"];

    /// <summary>A row: its line of text and its pictures (of one size).</summary>
    // new: a row of the sheet
    public sealed record Row(string Text, IReadOnlyList<ShotPicture> Pictures);

    /// <summary>The sheet's picture.</summary>
    public static ShotPicture Compose(IReadOnlyList<Row> rows)
    {
        var width = Math.Max(1, rows.Max(r => r.Pictures.Sum(p => p.Width + Gap) - Gap));
        var height = Line + rows.Sum(r => Line + r.Pictures.Max(p => p.Height) + Gap);
        var sheet = ShotPicture.Filled(width, height, 24, 24, 24);
        var columnWidth = rows[0].Pictures[0].Width + Gap;
        for (var c = 0; c < Columns.Count; c++)
        {
            Text(sheet, Columns[c], (c * columnWidth) + 2, 3, (255, 255, 120));
        }
        var y = Line;
        foreach (var row in rows)
        {
            Text(sheet, row.Text, 2, y + 3, (255, 255, 255));
            y += Line;
            var x = 0;
            foreach (var picture in row.Pictures)
            {
                Paste(sheet, picture, x, y);
                x += picture.Width + Gap;
            }
            y += row.Pictures.Max(p => p.Height) + Gap;
        }
        return sheet;
    }

    private static void Paste(ShotPicture sheet, ShotPicture picture, int x, int y)
    {
        for (var row = 0; row < picture.Height; row++)
        {
            Array.Copy(picture.Rgb, row * picture.Width * 3, sheet.Rgb, (((y + row) * sheet.Width) + x) * 3, picture.Width * 3);
        }
    }

    // the shared pixel font at twice its size, cut at the sheet's right edge
    private static void Text(ShotPicture sheet, string text, int x, int y, (byte R, byte G, byte B) colour)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var glyph = PixelFont.Glyph(text[i]);
            for (var column = 0; column < PixelFont.Width; column++)
            {
                for (var bit = 0; bit < PixelFont.Height; bit++)
                {
                    if ((glyph[column] & (1 << bit)) == 0)
                    {
                        continue;
                    }
                    for (var d = 0; d < Scale * Scale; d++)
                    {
                        var (px, py) = (x + (((i * PixelFont.Advance) + column) * Scale) + (d % Scale), y + (bit * Scale) + (d / Scale));
                        if (px < sheet.Width && py < sheet.Height)
                        {
                            var o = ((py * sheet.Width) + px) * 3;
                            (sheet.Rgb[o], sheet.Rgb[o + 1], sheet.Rgb[o + 2]) = (colour.R, colour.G, colour.B);
                        }
                    }
                }
            }
        }
    }
}
