using System.Text.RegularExpressions;

namespace WW.Architecture.Tests;

/// <summary>
/// The repository holds no game data (study section 8.2 "No game bytes"): no file of a game format, no big or binary file,
/// no byte-array dumps or encoded blobs in source, and fixtures only as small text. Tests compute from the player's own files.
/// </summary>
// new: replaces nothing in the original; Darklands had only a names test, Dark Sun fixtures with hashes
public sealed partial class NoGameBytesTests
{
    private const int MaxFileBytes = 256 * 1024;
    private const int MaxFixtureBytes = 64 * 1024;
    /// <summary>The ledger's table, written by <c>a study tool</c>: one text line per original function (4,982), so it outgrows <see cref="MaxFileBytes"/>.</summary>
    private const string LedgerTable = "docs/ledger.csv";
    private const int MaxLedgerTableBytes = 1024 * 1024;
    private const int MaxLineChars = 4000;
    private const int MaxByteLiteralRun = 32;

    /// <summary>Extensions of the game's own formats and of binaries; none may be committed under rewrite.</summary>
    private static readonly HashSet<string> Forbidden = new(StringComparer.OrdinalIgnoreCase)
    {
        ".bsp", ".twd", ".mdl", ".dat", ".bol", ".tmr", ".tol", ".fol", ".nav", ".lit", ".lf", ".ls", ".lfs", ".lss", ".lgt", ".rgb",
        ".nvs", ".l2n", ".wav", ".mp3", ".bik", ".avi", ".bmp", ".pal", ".p16", ".mip", ".fnt", ".ant", ".alf", ".gam", ".sav",
        ".pak", ".cod", ".dcl", ".exe", ".dll", ".bin", ".zip", ".7z", ".lm", ".ptr", ".png", ".jpg", ".jpeg", ".gif",
    };

    /// <summary>
    /// The one place pictures may be committed: the README's screenshots of the product (PNG or JPG, each under <see cref="MaxScreenshotBytes"/>), as Darklands
    /// Restoration's README has. The user's decision of 2026-11-28; the export copies this folder to the public tree's <c>docs/screenshots</c>.
    /// </summary>
    private const string ScreenshotFolder = "public/docs/screenshots/";
    private const int MaxScreenshotBytes = 1024 * 1024;

    /// <summary>
    /// The program's icon: PNG and ICO files under <c>packaging/icon/</c>, each under <see cref="MaxIconBytes"/>. It is the user's own art (decision of 2026-12-07:
    /// the icon is the user's own art, not the original game's, so it may be in the repository and the public release); packaging/MakeIcons.cs makes the files from it and
    /// the export copies the folder as it is.
    /// </summary>
    private const string IconFolder = "packaging/icon/";
    private const int MaxIconBytes = 1024 * 1024;

    /// <summary>
    /// The launcher's own resources: its fonts (TrueType files under the SIL Open Font Licence, each under <see cref="MaxFontBytes"/>, with their licence texts beside
    /// them) and its art (PNG files the project's artist paints, under <c>art/</c>, each under <see cref="MaxArtBytes"/>; none is in the repository until the user
    /// adds it). They are neither the game's pictures nor its formats; the user's decision of 2026-11-28.
    /// </summary>
    private const string LauncherResourceFolder = "src/WW.Launcher/Resources/";
    private const int MaxFontBytes = 1024 * 1024;
    private const int MaxArtBytes = 8 * 1024 * 1024;

    /// <summary>
    /// The W&amp;W Workshop's UI font: Inter's TrueType files (SIL Open Font Licence, each under <see cref="MaxFontBytes"/>) and their licence text, as Darklands
    /// Restoration's Workshop bundles them. Not the game's, and not one of its formats.
    /// </summary>
    private const string WorkshopFontFolder = "src/WW.Workshop/Assets/Fonts/";

    [GeneratedRegex(@"(0x[0-9A-Fa-f]{2}\s*,\s*){32}")]
    private static partial Regex ByteLiteralRun();

    [Fact]
    public void NoFileOfAGameFormatOrABinary()
    {
        var bad = Files().Where(f => Forbidden.Contains(Path.GetExtension(f)) && !IsScreenshot(f) && !IsLauncherResource(f) && !IsIcon(f) && !IsWorkshopFont(f)).Select(Relative).ToList();
        Assert.True(bad.Count == 0, "game-format or binary files:\n" + string.Join("\n", bad));
    }

    [Fact]
    public void NoBigFileAndNoNulBytes()
    {
        var bad = new List<string>();
        foreach (var file in Files())
        {
            if (IsScreenshot(file) || IsLauncherResource(file) || IsIcon(file) || IsWorkshopFont(file))
            {
                continue; // a picture, a font or the icon: checked in AScreenshotIsAPictureUnderOneMegabyte, TheLauncherResourcesAreFontsAndArtOnly, TheWorkshopFontsAreFontsOnly and TheIconFilesArePngAndIcoUnderOneMegabyte; they hold NUL bytes by nature
            }
            var limit = Relative(file).Replace('\\', '/') == LedgerTable ? MaxLedgerTableBytes : MaxFileBytes;
            if (new FileInfo(file).Length > limit)
            {
                bad.Add(Relative(file) + ": larger than " + limit + " bytes");
                continue;
            }
            if (File.ReadAllBytes(file).AsSpan().IndexOf((byte)0) >= 0)
            {
                bad.Add(Relative(file) + ": contains NUL bytes (binary)");
            }
        }
        Assert.True(bad.Count == 0, "big or binary files:\n" + string.Join("\n", bad));
    }

    [Fact]
    public void NoEncodedBlobsOrByteDumpsInText()
    {
        var bad = new List<string>();
        foreach (var file in Files().Where(f => Path.GetExtension(f) is ".cs" or ".json" or ".txt" or ".csv" or ".md"))
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length > MaxLineChars)
                {
                    bad.Add($"{Relative(file)}:{i + 1}: line longer than {MaxLineChars} characters");
                }
                else if (ByteLiteralRun().IsMatch(lines[i]))
                {
                    bad.Add($"{Relative(file)}:{i + 1}: run of {MaxByteLiteralRun}+ byte literals");
                }
            }
        }
        Assert.True(bad.Count == 0, "possible game bytes in text:\n" + string.Join("\n", bad));
    }

    /// <summary>Fixtures are small text (json, csv, txt): hashes, offsets and numbers, never data files.</summary>
    [Fact]
    public void FixturesAreSmallText()
    {
        var bad = new List<string>();
        foreach (var file in Files().Where(f => f.Contains("fixtures", StringComparison.OrdinalIgnoreCase)))
        {
            if (Path.GetExtension(file) is not (".json" or ".csv" or ".txt" or ".md") || new FileInfo(file).Length > MaxFixtureBytes)
            {
                bad.Add(Relative(file));
            }
        }
        Assert.True(bad.Count == 0, "fixtures that are not small text:\n" + string.Join("\n", bad));
    }

    /// <summary>A screenshot is a PNG or JPG under the screenshot folder, each under 1 MB, and really a picture (its first bytes are those of its format).</summary>
    [Fact]
    public void AScreenshotIsAPictureUnderOneMegabyte()
    {
        var bad = new List<string>();
        foreach (var file in Files().Where(IsScreenshot))
        {
            var head = File.ReadAllBytes(file).Take(4).ToArray();
            var isPng = head.SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 });
            var isJpg = head.Take(3).SequenceEqual(new byte[] { 0xFF, 0xD8, 0xFF });
            if (new FileInfo(file).Length > MaxScreenshotBytes || !(isPng || isJpg))
            {
                bad.Add(Relative(file));
            }
        }
        Assert.True(bad.Count == 0, "screenshots over 1 MB or not PNG/JPG:\n" + string.Join("\n", bad));
    }

    /// <summary>The icon folder holds only PNG and ICO files, each under 1 MB and really what its extension says (the PNG signature; the ICO's reserved 0, type 1).</summary>
    [Fact]
    public void TheIconFilesArePngAndIcoUnderOneMegabyte()
    {
        var bad = new List<string>();
        foreach (var file in Files().Where(IsIcon))
        {
            var head = File.ReadAllBytes(file).Take(4).ToArray();
            var ok = Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".png" => head.SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47 }),
                ".ico" => head.SequenceEqual(new byte[] { 0, 0, 1, 0 }),
                _ => false,
            };
            if (!ok || new FileInfo(file).Length > MaxIconBytes)
            {
                bad.Add(Relative(file));
            }
        }
        Assert.True(bad.Count == 0, "icon files over 1 MB or not PNG/ICO:\n" + string.Join("\n", bad));
    }

    /// <summary>The launcher's resources are fonts, their licence texts and the art slots' PNG files and slice lists, each really what its extension says and within its limit.</summary>
    [Fact]
    public void TheLauncherResourcesAreFontsAndArtOnly()
    {
        var bad = new List<string>();
        foreach (var file in Files().Where(f => Relative(f).Replace('\\', '/').StartsWith(LauncherResourceFolder, StringComparison.Ordinal)))
        {
            var relative = Relative(file).Replace('\\', '/')[LauncherResourceFolder.Length..];
            var bytes = File.ReadAllBytes(file);
            var ok = (Path.GetExtension(file).ToLowerInvariant(), relative.StartsWith("art/", StringComparison.Ordinal)) switch
            {
                (".ttf", false) => bytes.Length <= MaxFontBytes && bytes.AsSpan().StartsWith(new byte[] { 0, 1, 0, 0 }),
                (".txt", false) => relative.StartsWith("OFL-", StringComparison.Ordinal) && bytes.AsSpan().IndexOf((byte)0) < 0,
                (".png", true) => bytes.Length <= MaxArtBytes && bytes.AsSpan().StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47 }),
                (".txt", true) => relative.EndsWith(".slice.txt", StringComparison.Ordinal) && bytes.Length < 100 && bytes.AsSpan().IndexOf((byte)0) < 0,
                _ => false,
            };
            if (!ok)
            {
                bad.Add(Relative(file));
            }
        }
        Assert.True(bad.Count == 0, "launcher resources that are not a font (.ttf, with an OFL-*.txt beside), a licence text, a PNG in art/ or a .slice.txt:\n" + string.Join("\n", bad));
    }

    /// <summary>The Workshop's fonts folder holds TrueType fonts under 1 MB and their OFL licence texts only.</summary>
    [Fact]
    public void TheWorkshopFontsAreFontsOnly()
    {
        var bad = new List<string>();
        foreach (var file in Files().Where(IsWorkshopFont))
        {
            var bytes = File.ReadAllBytes(file);
            var ok = Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".ttf" => bytes.Length <= MaxFontBytes && bytes.AsSpan().StartsWith(new byte[] { 0, 1, 0, 0 }),
                ".txt" => Path.GetFileName(file).StartsWith("OFL-", StringComparison.Ordinal) && bytes.AsSpan().IndexOf((byte)0) < 0,
                _ => false,
            };
            if (!ok)
            {
                bad.Add(Relative(file));
            }
        }
        Assert.True(bad.Count == 0, "Workshop font files that are not a TrueType font under 1 MB or an OFL-*.txt licence:\n" + string.Join("\n", bad));
    }

    private static bool IsWorkshopFont(string file) =>
        Relative(file).Replace('\\', '/').StartsWith(WorkshopFontFolder, StringComparison.Ordinal);

    private static bool IsLauncherResource(string file) =>
        Relative(file).Replace('\\', '/').StartsWith(LauncherResourceFolder, StringComparison.Ordinal);

    /// <summary>Any file of the icon folder (the test above rejects what is not PNG or ICO).</summary>
    private static bool IsIcon(string file) =>
        Relative(file).Replace('\\', '/').StartsWith(IconFolder, StringComparison.Ordinal);

    /// <summary>A file of the screenshot folder with a picture extension (PNG or JPG only).</summary>
    private static bool IsScreenshot(string file) =>
        Relative(file).Replace('\\', '/').StartsWith(ScreenshotFolder, StringComparison.Ordinal)
        && Path.GetExtension(file).ToLowerInvariant() is ".png" or ".jpg";

    /// <summary>All files under rewrite, without build output (which lives outside the tree anyway).</summary>
    private static IEnumerable<string> Files() =>
        Directory.EnumerateFiles(RepoPaths.RewriteRoot, "*", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                        && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)
                        && !f.Contains(Path.DirectorySeparatorChar + ".vs" + Path.DirectorySeparatorChar));

    private static string Relative(string file) => Path.GetRelativePath(RepoPaths.RewriteRoot, file);
}
