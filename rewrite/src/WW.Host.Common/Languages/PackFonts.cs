using System.Text;
using WW.Host.Common.Packs;
using WW.Host.Common.Ui;

namespace WW.Host.Common.Languages;

/// <summary>
/// A language pack's own HD fonts: its <c>hd-fonts.json</c>, the same shape as the shipped set's
/// (<c>Ui/Text/hd-fonts.json</c>: roles with a face, a size and a room; which skin font takes which role), its faces read from the pack's <c>fonts/</c>
/// folder (else the shipped faces of that name). A role may name a <c>fallback</c> face, which draws a line whose letters its face lacks (a title face
/// without Cyrillic); a role without one falls back to the shipped set's face of the same role. A set that cannot be read is reported and the shipped
/// set draws.
/// </summary>
// new: not in the original; Darklands Restoration's font packs, as this game's HD font sets
internal static class PackFonts
{
    /// <summary>The font set's file in a pack.</summary>
    public const string FileName = "hd-fonts.json";

    /// <summary>The folder of a pack's font files.</summary>
    public const string Folder = "fonts/";

    /// <summary>The pack's font set, or null (with the reason reported) when it cannot be read.</summary>
    public static FontSet? Read(PackFiles files, Action<string> report)
    {
        try
        {
            var json = Encoding.UTF8.GetString(files.Read(FileName));
            return FontSet.Parse(json, name => files.Has(Folder + name) ? files.Read(Folder + name) : files.Has(name) ? files.Read(name) : FontSet.ShippedFont(name),
                FontSet.Default);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException
            or UnauthorizedAccessException)
        {
            report($"text: the language pack's {FileName} cannot be read ({e.Message}): the shipped HD fonts draw");
            return null;
        }
    }
}
