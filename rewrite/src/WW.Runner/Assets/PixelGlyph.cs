using WW.Content.Text;

namespace WW.Runner.Assets;

/// <summary>
/// A glyph of a game font as its bytes: <see cref="Width"/> x <see cref="Height"/> of them, row by row from the top, each the byte the font file holds (0
/// nothing; a one-plane font's 1 the letter and 255 its outline; a colour font's the colour's number in its palette). Also a mask of the letter's own pixels
/// (1 set, 0 not) while a glyph is made.
/// </summary>
// new: not in the original; Darklands Restoration's PixelGlyph (its font-pack maker), as this game's glyph bytes
public sealed class PixelGlyph
{
    /// <summary>An empty glyph.</summary>
    public PixelGlyph(int width, int height)
        : this(width, height, new byte[Math.Max(0, width) * Math.Max(0, height)])
    {
    }

    /// <summary>A glyph of the given bytes (width x height of them).</summary>
    public PixelGlyph(int width, int height, byte[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (pixels.Length != width * height)
        {
            throw new ArgumentException($"{pixels.Length} bytes for a glyph of {width} x {height}", nameof(pixels));
        }
        (Width, Height, Pixels) = (width, height, pixels);
    }

    /// <summary>Pixels across.</summary>
    public int Width { get; }

    /// <summary>Rows (the font's line height).</summary>
    public int Height { get; }

    /// <summary>The bytes, row by row.</summary>
    public byte[] Pixels { get; }

    /// <summary>A pixel's byte (0 outside the glyph); setting one outside the glyph does nothing.</summary>
    public byte this[int x, int y]
    {
        get => x >= 0 && x < Width && y >= 0 && y < Height ? Pixels[(y * Width) + x] : (byte)0;
        set
        {
            if (x >= 0 && x < Width && y >= 0 && y < Height)
            {
                Pixels[(y * Width) + x] = value;
            }
        }
    }

    /// <summary>A game font's glyph as bytes.</summary>
    internal static PixelGlyph Of(FontGlyph glyph, int height)
    {
        ArgumentNullException.ThrowIfNull(glyph);
        return new PixelGlyph(glyph.Width, height, glyph.Pixels.Length == glyph.Width * height ? (byte[])glyph.Pixels.Clone() : new byte[glyph.Width * height]);
    }

    /// <summary>The glyph as the font reader hands one on.</summary>
    internal FontGlyph ToFontGlyph() => new(Width, (byte[])Pixels.Clone());

    /// <summary>A copy.</summary>
    public PixelGlyph Copy() => new(Width, Height, (byte[])Pixels.Clone());

    /// <summary>Whether the two glyphs hold the same bytes.</summary>
    public bool Same(PixelGlyph other) => other is not null && other.Width == Width && other.Height == Height && other.Pixels.AsSpan().SequenceEqual(Pixels);

    /// <summary>The first and last rows holding a pixel <paramref name="ink"/> takes (any non-zero byte without one); (-1, -1) for none.</summary>
    public (int Top, int Bottom) InkRows(Func<byte, bool>? ink = null)
    {
        var (top, bottom) = (-1, -1);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                if (ink?.Invoke(this[x, y]) ?? this[x, y] != 0)
                {
                    top = top < 0 ? y : top;
                    bottom = y;
                    break;
                }
            }
        }
        return (top, bottom);
    }

    /// <summary>The first and last columns holding a pixel <paramref name="ink"/> takes (any non-zero byte without one); (-1, -1) for none.</summary>
    public (int Left, int Right) InkColumns(Func<byte, bool>? ink = null)
    {
        var (left, right) = (-1, -1);
        for (var x = 0; x < Width; x++)
        {
            for (var y = 0; y < Height; y++)
            {
                if (ink?.Invoke(this[x, y]) ?? this[x, y] != 0)
                {
                    left = left < 0 ? x : left;
                    right = x;
                    break;
                }
            }
        }
        return (left, right);
    }

    /// <summary>The glyph widened to <paramref name="width"/>, its pixels moved right by <paramref name="shift"/>.</summary>
    public PixelGlyph Widened(int width, int shift)
    {
        var wide = new PixelGlyph(width, Height);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                wide[x + shift, y] = this[x, y];
            }
        }
        return wide;
    }

    /// <summary>The glyph mirrored left to right.</summary>
    public PixelGlyph Mirrored()
    {
        var mirrored = new PixelGlyph(Width, Height);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                mirrored[Width - 1 - x, y] = this[x, y];
            }
        }
        return mirrored;
    }

    /// <summary>The glyph turned half round, its pixels then moved down by <paramref name="shift"/> rows (up when negative).</summary>
    public PixelGlyph Turned(int shift)
    {
        var turned = new PixelGlyph(Width, Height);
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                turned[Width - 1 - x, Height - 1 - y + shift] = this[x, y];
            }
        }
        return turned;
    }

    /// <summary>The glyph's pixels moved down by <paramref name="rows"/> (up when negative); what leaves the glyph is lost.</summary>
    public PixelGlyph Moved(int rows)
    {
        var moved = new PixelGlyph(Width, Height);
        for (var y = 0; y < Height; y++)
        {
            moved.SetRow(y + rows, Row(y));
        }
        return moved;
    }

    /// <summary>A row's bytes.</summary>
    public byte[] Row(int y) => [.. Pixels.AsSpan(y * Width, Width)];

    /// <summary>Sets a row's bytes (as many as fit; a row outside the glyph is not set).</summary>
    public void SetRow(int y, ReadOnlySpan<byte> row)
    {
        for (var x = 0; x < Width && x < row.Length; x++)
        {
            this[x, y] = row[x];
        }
    }
}
