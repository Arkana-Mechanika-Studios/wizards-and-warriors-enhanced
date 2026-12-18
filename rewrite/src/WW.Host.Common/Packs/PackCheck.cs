namespace WW.Host.Common.Packs;

/// <summary>
/// The checker command, <c>--check-pack DIR|ZIP</c>: one pack read as the program reads it (<see cref="Pack.Read"/>), every problem printed on a line of its own,
/// then the verdict. Exit code 0: no problem; 1: warnings only (the program uses the pack); 2: refused, or not a pack. It reads nothing else (the installed mods
/// and the game folder's models aside) and changes nothing.
/// <c>--list-packs</c> prints the packs installed beside the program (<see cref="PackCatalog"/>).
/// </summary>
// new: not in the original
public static class PackCheck
{
    /// <summary>The exit code of a pack with no problem.</summary>
    public const int Clean = 0;

    /// <summary>The exit code of a pack the program uses, with warnings.</summary>
    public const int Warnings = 1;

    /// <summary>The exit code of a pack the program refuses (or of a path that is not a pack).</summary>
    public const int Refused = 2;

    /// <summary>
    /// Checks the pack at <paramref name="path"/> and prints what it found to <paramref name="output"/>; the exit code. A mod is also checked against the mods
    /// installed in <paramref name="roots"/>: a clash with one of them is a warning, a field both set to the same value a note. A mod's pictures and models are
    /// read whole, its models checked against the game's in <paramref name="game"/> (the settings' game folder) when there is one.
    /// </summary>
    public static int Run(string path, string programVersion, TextWriter output, IEnumerable<string>? roots = null, Runner.Assets.IGameFiles? game = null)
    {
        var read = Pack.Read(path, programVersion);
        var (clashes, overlaps) = ModPacks.Against(read, roots ?? [], programVersion);
        var (assets, notes) = read.Usable ? ModPacks.AssetProblems(read, game) : ([], []);
        var mediaNotes = new List<string>();
        var media = read.Usable ? Media(read, game, mediaNotes) : [];
        var pack = read with { Problems = [.. read.Problems, .. assets, .. media, .. clashes] };
        output.WriteLine($"Checking {path} with {ProductVersion.Name} {programVersion} (pack format {PackManifest.KnownFormat})");
        if (pack.Manifest is { } m)
        {
            output.WriteLine($"{PackCapabilities.KindName(m.Kind)} \"{m.Name}\"{(m.Author.Length > 0 ? " by " + m.Author : "")}: id {m.Id}, version {m.Version}, made for {m.Game}, uses "
                + (m.Capabilities.Count == 0 ? "nothing" : string.Join(", ", m.Capabilities)) + (m.Language is null ? "" : $", language {m.Language}")
                + (m.Workshop is null ? "" : $", written by Workshop {m.Workshop}"));
        }
        foreach (var problem in pack.Problems)
        {
            output.WriteLine(problem);
        }
        // an overlap with an installed mod is information: it changes nothing of the verdict
        foreach (var overlap in overlaps.Concat(notes).Concat(mediaNotes))
        {
            output.WriteLine("note: " + overlap);
        }
        var refusals = pack.Problems.Count(p => p.Refuses);
        var warnings = pack.Problems.Count - refusals;
        output.WriteLine(refusals > 0 ? $"Refused: the program does not use this pack ({Count(refusals, "problem")}, {Count(warnings, "warning")})."
            : warnings > 0 ? $"Usable, with {Count(warnings, "warning")}."
            : "Usable: no problem found.");
        return refusals > 0 ? Refused : warnings > 0 ? Warnings : Clean;
    }

    /// <summary>Prints every pack installed in <paramref name="roots"/> (<see cref="PackCatalog.Lines"/>); the exit code: 0.</summary>
    public static int List(IEnumerable<string> roots, string programVersion, TextWriter output)
    {
        foreach (var line in PackCatalog.Find(roots, programVersion).Lines())
        {
            output.WriteLine(line);
        }
        return Clean;
    }

    // a language pack's subtitles and movies, as a run would read them and every movie's frames
    private static List<PackProblem> Media(Pack pack, Runner.Assets.IGameFiles? game, List<string> notes)
    {
        if (pack.Manifest is not { Kind: PackKind.Language } manifest || PackFiles.Open(pack.Path, out _) is not { } files)
        {
            return [];
        }
        var fonts = manifest.Capabilities.Contains("fonts") ? Languages.PackFonts.Read(files, _ => { }) ?? Ui.FontSet.Default : Ui.FontSet.Default;
        return Languages.PackMovies.Check(files, manifest, fonts, game, notes);
    }

    private static string Count(int n, string what) => $"{n} {what}{(n == 1 ? "" : "s")}";
}
