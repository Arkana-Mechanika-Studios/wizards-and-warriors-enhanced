using System.Text.Json;

namespace WW.Host.Common.Ui;

/// <summary>
/// How a role of the original's fonts is drawn in HD: its face, its size (a factor of the original font's capital height) and its room (how much wider
/// than the original's own line an HD line may be before it is fitted).
/// </summary>
/// <param name="Face">The face.</param>
/// <param name="Size">The capital height as a factor of the original font's.</param>
/// <param name="Room">The widest an HD line may be, as a factor of the original line's width (never wider than its box either).</param>
// new: no original counterpart; a font set's role
internal sealed record FontRole(TextFace Face, float Size, float Room)
{
    /// <summary>The face that draws a line whose letters <see cref="Face"/> lacks (a language pack's title face without Cyrillic), or null.</summary>
    public TextFace? Fallback { get; init; }

    /// <summary>This role for a line: with its fallback's face when its own face lacks a letter of the line (beyond ASCII) and the fallback has them all.</summary>
    public FontRole For(string text) =>
        Fallback is { } fallback && text.Any(c => c > '~' && !Face.Has(c)) && text.All(c => c <= '~' || fallback.Has(c)) ? this with { Face = fallback } : this;
}

/// <summary>
/// A font set: the TrueType faces that draw the original's fonts in HD, by role (<c>display</c> for the titles, captions and name bars, <c>label</c> for the
/// sheet's and creation's rows, <c>body</c> for the message window, the requests and the notes, <c>bodyStrong</c> for the shop's lists and the outlined
/// labels), which skin font key takes which role, and the OpenType features its texts take. Read from a small JSON (<c>Ui/Text/hd-fonts.json</c>, embedded:
/// set G, EB Garamond); another set (a mod, a "font pack") is another such file. A skin font key the set does not name is drawn with its bitmap font.
/// </summary>
// new: no original counterpart; the project's design notes ("Fonts by role, not by bitmap file")
internal sealed class FontSet
{
    private readonly IReadOnlyDictionary<string, FontRole> _byFont;

    private FontSet(string name, IReadOnlyDictionary<string, FontRole> byFont, IReadOnlyList<TextFace> faces)
    {
        (Name, _byFont, Faces) = (name, byFont, faces);
    }

    /// <summary>The set's name.</summary>
    public string Name { get; }

    /// <summary>Every face of the set.</summary>
    public IReadOnlyList<TextFace> Faces { get; }

    private IReadOnlyDictionary<string, FontRole> _roles = new Dictionary<string, FontRole>();

    /// <summary>A role by its name (<c>display</c>, <c>label</c>, <c>body</c>, <c>bodyStrong</c>), or null.</summary>
    public FontRole? Role(string name) => _roles.GetValueOrDefault(name);

    /// <summary>The role a skin font key is drawn in, or null (the bitmap font draws it).</summary>
    public FontRole? Of(string fontKey) => _byFont.GetValueOrDefault(fontKey);

    /// <summary>The set shipped with the game (set G, EB Garamond), read once.</summary>
    public static FontSet Default => Shipped.Value;

    private static readonly Lazy<FontSet> Shipped = new(() =>
    {
        using var stream = typeof(FontSet).Assembly.GetManifestResourceStream("fonts/hd-fonts.json")
            ?? throw new InvalidOperationException("the HD font set is not embedded");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd(), ShippedFont);
    });

    /// <summary>A font file embedded in WW.Launcher (rewrite/src/WW.Launcher/Resources: the launcher's and the HD text's fonts, their licence beside them).</summary>
    public static byte[] ShippedFont(string file)
    {
        using var stream = typeof(Launcher.SettingNames).Assembly.GetManifestResourceStream("WW.Launcher." + file)
            ?? throw new FileNotFoundException($"the font {file} is not embedded");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>
    /// A font set from its JSON, its font files read by <paramref name="file"/> (each file once, however many roles use it); a role's <c>fallback</c> face
    /// names its <see cref="FontRole.Fallback"/>, else the role of <paramref name="under"/> of the same name gives its face as the fallback.
    /// </summary>
    public static FontSet Parse(string json, Func<string, byte[]> file, FontSet? under = null)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var features = root.TryGetProperty("features", out var f) ? f.EnumerateArray().Select(e => e.GetString()!).ToList() : [];
        var smallCaps = root.TryGetProperty("smallCaps", out var sc) ? sc.GetString() ?? "" : "";
        var faces = new Dictionary<string, TextFace>(StringComparer.OrdinalIgnoreCase);
        var roles = new Dictionary<string, FontRole>(StringComparer.Ordinal);
        foreach (var role in root.GetProperty("roles").EnumerateObject())
        {
            var faceFile = role.Value.GetProperty("face").GetString()!;
            if (!faces.TryGetValue(faceFile, out var face))
            {
                face = new TextFace(faceFile, file(faceFile), features, smallCaps);
                faces[faceFile] = face;
            }
            roles[role.Name] = new FontRole(face, Number(role.Value, "size", 1), Number(role.Value, "room", 1.125f))
            {
                Fallback = role.Value.TryGetProperty("fallback", out var fallback) && fallback.GetString() is { Length: > 0 } fallbackFile
                    ? faces.TryGetValue(fallbackFile, out var known) ? known : faces[fallbackFile] = new TextFace(fallbackFile, file(fallbackFile), features, smallCaps)
                    : under?.Role(role.Name)?.Face,
            };
        }
        var byFont = root.GetProperty("fonts").EnumerateObject()
            .ToDictionary(p => p.Name, p => roles.TryGetValue(p.Value.GetString()!, out var r) ? r : throw new InvalidDataException($"font {p.Name}: no role {p.Value}"));
        return new FontSet(root.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "", byFont, [.. faces.Values]) { _roles = roles };
    }

    private static float Number(JsonElement e, string name, float fallback) => e.TryGetProperty(name, out var v) ? v.GetSingle() : fallback;
}
