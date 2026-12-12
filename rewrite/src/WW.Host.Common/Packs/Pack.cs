namespace WW.Host.Common.Packs;

/// <summary>
/// One pack as the program reads it (<see cref="Read"/>): where it is, its kind and manifest, its files and every problem found. A pack with a refusal is never
/// used (<see cref="Usable"/>).
/// </summary>
/// <param name="Path">Its folder or zip.</param>
/// <param name="Kind">Its kind (its manifest's file), or null when it has no manifest.</param>
/// <param name="Manifest">Its manifest, or null when it is refused.</param>
/// <param name="Problems">Every problem found, refusals and warnings.</param>
// new: not in the original
public sealed record Pack(string Path, PackKind? Kind, PackManifest? Manifest, IReadOnlyList<PackProblem> Problems)
{
    private static readonly IReadOnlyList<string> Notes = ["readme", "license", "licence", "copying", "changelog"];

    /// <summary>Why a folder or zip holding neither manifest is refused.</summary>
    public const string NoManifest = "it holds no pack.json (a language pack) or mod.json (a mod) at its top: it is not a pack";

    /// <summary>Whether the pack is refused for holding no manifest (a folder of pictures dropped in without a <c>mod.json</c>).</summary>
    public bool HasNoManifest => Kind is null && Problems.Any(p => p.Refuses && p.Text == NoManifest);

    /// <summary>Whether the program uses the pack: it has a manifest and nothing refuses it.</summary>
    public bool Usable => Manifest is not null && !Problems.Any(p => p.Refuses);

    /// <summary>The pack in a line for a list: "mod ludmeister 1.1 "Ludmeister mod" (path)", and its refusal.</summary>
    public override string ToString()
    {
        var what = Manifest is { } m ? $"{PackCapabilities.KindName(m.Kind)} {m.Id} {m.Version} \"{m.Name}\"" : "not a pack";
        var refusal = Problems.FirstOrDefault(p => p.Refuses);
        return $"{what} ({Path}){(refusal is null ? "" : ": not used, " + refusal.Text)}";
    }

    /// <summary>The pack read with this refusal added (another pack found first has its id, it lies in the other kind's folder).</summary>
    public Pack Refused(string why) => this with { Problems = [.. Problems, new PackProblem(true, why)] };

    /// <summary>
    /// The pack at <paramref name="path"/> (a folder or a zip) read as the program would: its manifest (<see cref="PackManifest.Read"/>), then its files against its
    /// capabilities: a declared capability with none of its files at its place is refused (a misnamed folder), files at an undeclared one's place are a warning, and
    /// so is a file outside every place (notes for people at the top excepted).
    /// </summary>
    public static Pack Read(string path, string programVersion)
    {
        var problems = new List<PackProblem>();
        if (PackFiles.Open(path, out var unreadable) is not { } files)
        {
            return new Pack(path, null, null, [new PackProblem(true, unreadable!)]);
        }
        var kinds = Enum.GetValues<PackKind>().Where(k => files.Has(PackManifest.FileOf(k))).ToList();
        if (kinds.Count != 1)
        {
            var text = kinds.Count == 0 ? NoManifest
                : "it holds both pack.json and mod.json: a pack is a language pack or a mod, not both";
            return new Pack(path, null, null, [new PackProblem(true, text)]);
        }
        var kind = kinds[0];
        string json;
        try
        {
            json = System.Text.Encoding.UTF8.GetString(files.Read(PackManifest.FileOf(kind))).TrimStart('\uFEFF');   // a byte order mark (Notepad's) is no fault
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new Pack(path, kind, null, [new PackProblem(true, $"{PackManifest.FileOf(kind)} cannot be read ({e.Message})")]);
        }
        var manifest = PackManifest.Read(json, kind, programVersion, problems, path, files.Files);
        if (manifest is not null)
        {
            CheckFiles(files, manifest, problems);
            if (manifest.Capabilities.Contains("pixel-fonts") && !problems.Any(p => p.Refuses))
            {
                problems.AddRange(Languages.PixelFonts.PixelFontFile.Problems(files));   // a language pack's pixel fonts, as a game would read them
            }
            if (!problems.Any(p => p.Refuses))
            {
                problems.AddRange(ModPacks.ContentProblems(files, manifest));   // a mod's data and rules, as a game would read them
            }
        }
        return new Pack(path, kind, problems.Any(p => p.Refuses) ? null : manifest, problems);
    }

    // the files against the capabilities
    private static void CheckFiles(PackFiles files, PackManifest manifest, List<PackProblem> problems)
    {
        foreach (var capability in PackCapabilities.Known)
        {
            var declared = manifest.Capabilities.Contains(capability.Name);
            var held = files.Files.Where(capability.Holds).ToList();
            if (declared && held.Count == 0)
            {
                problems.Add(new(true, capability.Ending is null ? $"it uses {capability.Name}, but holds no {capability.Place}"
                    : $"it uses {capability.Name}, but holds no {capability.EndingsText} file under {capability.Place}"));
            }
            else if (!declared && files.Files.Any(capability.Covers))
            {
                problems.Add(new(false, $"{capability.Place} is there, but the manifest does not list {capability.Name}: it is ignored"));
            }
            else if (declared)
            {
                problems.AddRange(files.Files.Where(f => capability.Covers(f) && !capability.IsBeside(f)).Except(held).Select(other => new PackProblem(false, $"{other} is not a {capability.EndingsText} file: it is ignored")));
            }
        }
        if (manifest.Capabilities.Contains("textures"))
        {
            problems.AddRange(Runner.Mods.ModShelf.ShadowedPictures(files.Files).Select(s => new PackProblem(false, $"{s.Bmp} and {s.Png} are one picture: the PNG is used, the BMP ignored")));
        }
        var manifestFile = PackManifest.FileOf(manifest.Kind);
        foreach (var file in files.Files.Where(f => !string.Equals(f, manifestFile, StringComparison.OrdinalIgnoreCase) && !PackCapabilities.Known.Any(c => c.Covers(f)) && !IsNote(f)
            && !IsWorkshops(f)))
        {
            problems.Add(new(false, $"{file} is not a pack file: it is ignored"));
        }
    }

    // the Workshop's own files in a language pack it edits (its glossary, review marks, the saves of its play-tests): the program never reads them
    private static bool IsWorkshops(string file) =>
        file.Equals("glossary.tsv", StringComparison.OrdinalIgnoreCase) || file.Equals("workshop.json", StringComparison.OrdinalIgnoreCase)
        || file.StartsWith(".workshop/", StringComparison.OrdinalIgnoreCase);

    // a note for people at the pack's top: README, LICENSE, ... or any .txt or .md
    private static bool IsNote(string file) =>
        !file.Contains('/') && (Notes.Any(n => file.StartsWith(n, StringComparison.OrdinalIgnoreCase))
            || file.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".md", StringComparison.OrdinalIgnoreCase));
}
