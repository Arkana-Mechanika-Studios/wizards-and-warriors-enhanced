namespace WW.Launcher;

// new: the launcher's fonts and art as embedded resources, after Darklands Restoration's Drawing/Assets.cs (the user's own code, GPL-3): rewrite/PROVENANCE.md;
// the fonts are Cinzel for the titles and EB Garamond for the text, the art slots are those of a study tool (each optional: a missing one is drawn in code)
/// <summary>The launcher's built-in fonts and its art (embedded resources).</summary>
internal static class Assets
{
    private const string Prefix = "WW.Launcher.";

    /// <summary>The text font (EB Garamond; also the fallback for characters another font lacks).</summary>
    public static TrueTypeFont Text => LazyText.Value;

    /// <summary>EB Garamond Italic (captions, hints, the message line); the Regular when the file is not embedded.</summary>
    public static TrueTypeFont Italic => LazyItalic.Value;

    /// <summary>EB Garamond SemiBold (row labels, the buttons); the Regular when the file is not embedded.</summary>
    public static TrueTypeFont Strong => LazyStrong.Value;

    /// <summary>
    /// The display face of the title, the page tabs, the headings and the Play button: Cinzel Bold, the free face closest to the carved capitals of the game's
    /// logo, its capitals and small capitals; the letters it lacks (Cyrillic, Greek) in EB Garamond Bold's capitals and small capitals made of them
    /// (<see cref="TrueTypeFont.SmallCapitalsLender"/>); EB Garamond SemiBold when the file is not embedded.
    /// </summary>
    public static TrueTypeFont Display => LazyDisplay.Value;

    /// <summary>EB Garamond Bold (the display face's letters for the scripts Cinzel lacks); the SemiBold when the file is not embedded.</summary>
    public static TrueTypeFont Bold => LazyBold.Value;

    private static readonly Lazy<TrueTypeFont> LazyText = new(() => new TrueTypeFont(Resource("EBGaramond12-Regular.ttf")!));
    private static readonly Lazy<TrueTypeFont> LazyItalic = new(() => FontOrText("EBGaramond-Italic.ttf"));
    private static readonly Lazy<TrueTypeFont> LazyStrong = new(() => FontOrText("EBGaramond-SemiBold.ttf"));
    private static readonly Lazy<TrueTypeFont> LazyBold = new(() => Resource("EBGaramond-Bold.ttf") is { } file ? new TrueTypeFont(file) : Strong);
    private static readonly Lazy<TrueTypeFont> LazyDisplay = new(() => Resource("Cinzel-Bold.ttf") is { } file ? new TrueTypeFont(file) { SmallCapitalsLender = Bold } : Strong);

    /// <summary>The art slots (rewrite/a study tool): each picture is read once, when first asked for.</summary>
    private static readonly IReadOnlyDictionary<string, Lazy<Image?>> Slots = new[]
    {
        "background", "card-settings", "plate-small", "plate-small-hover", "plate-small-pressed", "plate-stone", "plate-red",
        "icon-files", "icon-display", "icon-sound", "icon-gameplay", "icon-interface", "fleuron", "rule-left", "rule-right",
    }.ToDictionary(name => name, name => new Lazy<Image?>(() => ReadArt(name)));

    /// <summary>
    /// A picture of the launcher's art (Resources/art/&lt;name&gt;.png, put there by rewrite/a study tool;
    /// names and sizes in rewrite/a study tool), or null: the launcher then draws its stand-in.
    /// </summary>
    public static Image? Art(string name) => Slots.TryGetValue(name, out var slot) ? slot.Value : ReadArt(name);

    private static Image? ReadArt(string name)
    {
        try
        {
            return Resource("art." + name + ".png") is { } file ? Png.Read(file) : null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>
    /// A sliced picture's borders, in its pixels (Resources/art/&lt;name&gt;.slice.txt: "left top right bottom"): its corners and
    /// ends keep their shape, the rest stretches. Top and bottom 0: a plate in three slices. Null: not sliced.
    /// </summary>
    public static (int Left, int Top, int Right, int Bottom)? Slice(string name)
    {
        if (Resource("art." + name + ".slice.txt") is not { } file)
        {
            return null;
        }
        var parts = System.Text.Encoding.ASCII.GetString(file).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var numbers = new int[4];
        return parts.Length == 4 && parts.Select((p, i) => int.TryParse(p, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out numbers[i])).All(ok => ok)
            ? (numbers[0], numbers[1], numbers[2], numbers[3])
            : null;
    }

    private static TrueTypeFont FontOrText(string name) => Resource(name) is { } file ? new TrueTypeFont(file) : Text;

    private static byte[]? Resource(string name)
    {
        using var stream = typeof(Assets).Assembly.GetManifestResourceStream(Prefix + name);
        if (stream is null)
        {
            return null;
        }
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }
}
