using System.Globalization;
using System.Text;

namespace WW.Content.Screens;

/// <summary>A mouse pointer's description (<c>.PTR</c>): its picture file, the pointing pixel, and its frames laid side by side in the picture with their times.</summary>
/// <param name="Picture">The picture's file name, in the game folder.</param>
/// <param name="HotX">The pointing pixel's column in a frame.</param>
/// <param name="HotY">Its row.</param>
/// <param name="FrameWidth">A frame's width.</param>
/// <param name="FrameHeight">A frame's height.</param>
/// <param name="Steps">The animation's steps in order: the frame shown and how long, in milliseconds (UNCERTAIN unit: the values 60 to 500 read as ms).</param>
// orig: LoadPointers_ (lmouse.c), CreateMousePointer_ (mousetim.c); the first names the files, the second reads them (a stub in the C:
// C: the layout was read from the 23 files LoadPointers_ opens and their pictures)
public sealed record PointerFile(string Picture, int HotX, int HotY, int FrameWidth, int FrameHeight, IReadOnlyList<(int Frame, int Ms)> Steps);

/// <summary>
/// Reads a pointer's <c>.PTR</c> file: text, one value a line: the picture's file, the pointing pixel's x and y, the frame count, a frame's width and height,
/// the step count, then a line a step "frame milliseconds". The picture is an 8-bit or 24-bit bitmap whose pure green (the colour key of every masked picture
/// of the game, colour 0 of the 8-bit pointers' tables) is see-through.
/// </summary>
// orig: CreateMousePointer_ (mousetim.c); see PointerFile
public static class PointerReader
{
    /// <summary>The colour that is see-through in a pointer's picture.</summary>
    public const int Key = RgbPictureReader.Green;

    /// <summary>Parses a <c>.PTR</c> file.</summary>
    /// <exception cref="ContentFormatException">A value is missing or not a number.</exception>
    public static PointerFile Read(ReadOnlyMemory<byte> file, string what)
    {
        var lines = Encoding.ASCII.GetString(file.Span).Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();
        if (lines.Length < 7)
        {
            throw new ContentFormatException($"{what}: {lines.Length} lines, a pointer has at least 7");
        }
        int Number(string text) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= 0
            ? n : throw new ContentFormatException($"{what}: \"{text}\" is not a number");
        var (frames, width, height, count) = (Number(lines[3]), Number(lines[4]), Number(lines[5]), Number(lines[6]));
        var steps = new List<(int, int)>();
        for (var i = 0; i < count && 7 + i < lines.Length; i++)
        {
            var parts = lines[7 + i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var frame = parts.Length > 0 ? Number(parts[0]) : 0;
            steps.Add((Math.Min(frame, Math.Max(0, frames - 1)), parts.Length > 1 ? Number(parts[1]) : 100));
        }
        if (width == 0 || height == 0)
        {
            throw new ContentFormatException($"{what}: a frame of {width} x {height}");
        }
        return new PointerFile(lines[0], Number(lines[1]), Number(lines[2]), width, height, steps.Count > 0 ? steps : [(0, 100)]);
    }
}
