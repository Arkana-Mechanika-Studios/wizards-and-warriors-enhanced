namespace WW.Host.Common;

/// <summary>
/// A message box's text broken into lines of at most <see cref="Width"/> characters at spaces (a word longer than that, such as a path or an address, stands whole on its own line), as the
/// system's own box (SDL's on Windows) does not wrap: a long line made a box as wide as the line.
/// </summary>
// new: not in the original; the text of the host's own message boxes (the problem report, the glitch marks' question)
internal static class BoxText
{
    /// <summary>The longest line, in characters.</summary>
    public const int Width = 64;

    /// <summary>The text with each of its lines wrapped; the line breaks it has stay.</summary>
    public static string Wrapped(string text, int width = Width) =>
        string.Join("\n", text.Replace("\r\n", "\n").Split('\n').SelectMany(line => Lines(line, width)));

    // one line's pieces, each at most width characters
    private static IEnumerable<string> Lines(string line, int width)
    {
        var rest = line.TrimEnd();
        if (rest.Length == 0)
        {
            yield return "";
            yield break;
        }
        while (rest.Length > width)
        {
            var space = rest.LastIndexOf(' ', width);
            var cut = space > 0 ? space : rest.IndexOf(' ');
            if (cut < 0)
            {
                break;
            }
            yield return rest[..cut].TrimEnd();
            rest = rest[cut..].TrimStart();
        }
        yield return rest;
    }
}
