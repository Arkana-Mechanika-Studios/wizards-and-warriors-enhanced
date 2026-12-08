namespace WW.Host.Common.Shots;

/// <summary>
/// A picture of the shots' check: RGB pixels, top row first, three bytes a pixel. Read from a PNG file (the
/// original's stored capture, our drawn picture, the accepted baseline), cut to a spot's frame, written back for the sheet.
/// </summary>
// new: no original counterpart; the shots' check (comparison pictures for every build)
internal sealed class ShotPicture
{
    /// <summary>A picture of <paramref name="width"/> x <paramref name="height"/> from its RGB bytes (width x height x 3).</summary>
    public ShotPicture(int width, int height, byte[] rgb)
    {
        if (width <= 0 || height <= 0 || rgb.Length != width * height * 3)
        {
            throw new ArgumentException($"a {width} x {height} picture needs {width * height * 3} bytes, not {rgb.Length}");
        }
        (Width, Height, Rgb) = (width, height, rgb);
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>The pixels: red, green, blue, row by row from the top.</summary>
    public byte[] Rgb { get; }

    /// <summary>One channel (0 red, 1 green, 2 blue) of a pixel.</summary>
    public byte At(int x, int y, int channel) => Rgb[(((y * Width) + x) * 3) + channel];

    /// <summary>A plain picture of one colour.</summary>
    public static ShotPicture Filled(int width, int height, byte r, byte g, byte b)
    {
        var rgb = new byte[width * height * 3];
        for (var i = 0; i < rgb.Length; i += 3)
        {
            (rgb[i], rgb[i + 1], rgb[i + 2]) = (r, g, b);
        }
        return new ShotPicture(width, height, rgb);
    }

    /// <summary>Reads a PNG file (8-bit RGB, RGBA or palette, as our tools and the reference conversion write them).</summary>
    public static ShotPicture Load(string path) => Read(File.ReadAllBytes(path));

    /// <summary>Reads a PNG file's bytes.</summary>
    public static ShotPicture Read(byte[] png)
    {
        var image = WW.Launcher.Png.Read(png);
        var rgb = new byte[image.Width * image.Height * 3];
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var argb = image.At(x, y);
                var i = ((y * image.Width) + x) * 3;
                (rgb[i], rgb[i + 1], rgb[i + 2]) = ((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
            }
        }
        return new ShotPicture(image.Width, image.Height, rgb);
    }

    /// <summary>The part at (<paramref name="x"/>, <paramref name="y"/>) of <paramref name="width"/> x <paramref name="height"/> (the original's 3D view of its screen).</summary>
    public ShotPicture Crop(int x, int y, int width, int height)
    {
        if (x < 0 || y < 0 || x + width > Width || y + height > Height)
        {
            throw new ArgumentException($"the frame {x},{y} {width} x {height} lies outside the {Width} x {Height} picture");
        }
        var rgb = new byte[width * height * 3];
        for (var row = 0; row < height; row++)
        {
            Array.Copy(Rgb, (((y + row) * Width) + x) * 3, rgb, row * width * 3, width * 3);
        }
        return new ShotPicture(width, height, rgb);
    }

    /// <summary>The PNG file's bytes (<see cref="PngWriter"/>).</summary>
    public byte[] Png()
    {
        var rgba = new byte[Width * Height * 4];
        for (int i = 0, o = 0; i < Rgb.Length; i += 3, o += 4)
        {
            (rgba[o], rgba[o + 1], rgba[o + 2], rgba[o + 3]) = (Rgb[i], Rgb[i + 1], Rgb[i + 2], 255);
        }
        return PngWriter.Encode(Width, Height, rgba);
    }
}
