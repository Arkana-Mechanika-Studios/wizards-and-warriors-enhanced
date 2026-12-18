using System.Text.Json;
using WW.Runner.Assets;
using WW.Runner.Mods;

namespace WW.Host.Common.Packs;

/// <summary>
/// A mod pack's content: its <c>data/*.json</c> and <c>rules.json</c> read as values (each its file, its path of keys and a whole number or a string) and handed
/// to the runner, which knows the tables, fields and parameters (<see cref="ModShelf.Read"/>). Every problem refuses the mod: a program never guesses at a field
/// it does not know. The mods installed together make the shelf a game chooses from (<see cref="Shelf"/>); two of them that set one field clash.
/// </summary>
// new: not in the original
public static class ModPacks
{
    private const string DataFolder = "data/", RulesFile = "rules.json";

    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>The problems of a mod pack's content (none for a language pack, or a pack whose manifest is refused): each refuses the pack.</summary>
    public static IReadOnlyList<PackProblem> ContentProblems(PackFiles files, PackManifest manifest)
    {
        var problems = new List<string>();
        if (manifest.Kind == PackKind.Mod)
        {
            _ = Read(files, manifest, problems);
        }
        return [.. problems.Select(p => new PackProblem(true, p))];
    }

    /// <summary>The mod of a usable mod pack, or null when its content cannot be read (the reasons in <paramref name="problems"/>).</summary>
    public static InstalledMod? Read(Pack pack, List<string> problems)
    {
        string? unreadable = null;
        if (pack.Manifest is not { Kind: PackKind.Mod } manifest || PackFiles.Open(pack.Path, out unreadable) is not { } files)
        {
            problems.Add(unreadable ?? "it is not a mod");
            return null;
        }
        return Read(files, manifest, problems);
    }

    // the mod of a pack's files: its values read from the files its capabilities name, then compiled by the runner
    private static InstalledMod? Read(PackFiles files, PackManifest manifest, List<string> problems)
    {
        var values = new List<(string File, string Path, object Value)>();
        var before = problems.Count;
        var read = files.Files.Where(f => manifest.Capabilities.Contains("data") && f.StartsWith(DataFolder, StringComparison.OrdinalIgnoreCase)
                && f.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .Concat(manifest.Capabilities.Contains("rules") && files.Has(RulesFile) ? [RulesFile] : []);
        foreach (var file in read)
        {
            try
            {
                using var json = JsonDocument.Parse(files.Read(file), Options);
                Flatten(file, "", json.RootElement, values, problems);
            }
            catch (JsonException e)
            {
                problems.Add($"{file} is not JSON ({e.Message})");
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                problems.Add($"{file} cannot be read ({e.Message})");
            }
        }
        var assets = Assets(files, manifest);
        foreach (var picture in assets.Where(ModShelf.IsPicture))
        {
            // the start reads a picture's head only; the checker reads it whole (AssetProblems)
            if (Bytes(files, picture, ModShelf.PictureHeadBytes, problems) is { } head && ModShelf.PictureHeadProblem(picture, head) is { } problem)
            {
                problems.Add(problem);
            }
        }
        return problems.Count > before ? null : ModShelf.Read(manifest.Id, manifest.Version, manifest.Name, values, problems,
            assets.Select(a => (a, (Func<byte[]>)(() => files.Read(a)))));
    }

    /// <summary>
    /// The pack's pictures (textures/*.png, *.bmp) and models (models/*.mdl), each where its declared capability puts it, one file a picture (a PNG before a
    /// BMP of its name: <see cref="ModShelf.OnePerKey"/>).
    /// </summary>
    public static List<string> Assets(PackFiles files, PackManifest manifest) =>
        [.. ModShelf.OnePerKey(files.Files.Where(f => (manifest.Capabilities.Contains("textures") && ModShelf.IsPicture(f)) || (manifest.Capabilities.Contains("models") && ModShelf.IsModel(f))))];

    // a file's bytes (its first count), or null with why it cannot be read
    private static byte[]? Bytes(PackFiles files, string file, int count, List<string> problems)
    {
        try
        {
            return files.Read(file, count);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problems.Add($"{file} cannot be read ({e.Message})");
            return null;
        }
    }

    /// <summary>
    /// The checker's look at a pack's pictures and models (a mod's, or a language pack's pictures), each read whole (<see cref="ModShelf.AssetChecks"/>,
    /// the project's design notes), with the game folder <paramref name="game"/> when there is one: the problems (refusals and warnings), and
    /// a note when the models could not be checked against the game's.
    /// </summary>
    public static (IReadOnlyList<PackProblem> Problems, IReadOnlyList<string> Notes) AssetProblems(Pack pack, IGameFiles? game)
    {
        if (pack.Manifest is not { } manifest || PackFiles.Open(pack.Path, out _) is not { } files)
        {
            return ([], []);
        }
        var assets = Assets(files, manifest);
        // each read when it is checked (one at a time: an HD pack's pictures are not held together); a file that cannot be read is refused there
        List<PackProblem> problems = [.. ModShelf.AssetChecks([.. assets.Select(a => (a, (Func<byte[]>)(() => files.Read(a))))], game)
            .Select(c => new PackProblem(c.Refuses, c.Text))];
        IReadOnlyList<string> notes = game is null && assets.Any(ModShelf.IsModel)
            ? ["the models were not checked against the game's (no game folder: give one with --game DIR or in the settings)"] : [];
        return (problems, notes);
    }

    // an object's values by their paths of keys; a value is a whole number or a string, anything else a problem
    private static void Flatten(string file, string path, JsonElement element, List<(string, string, object)> values, List<string> problems)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (property.Name.Length == 0 || property.Name.Contains('/'))
                    {
                        problems.Add($"{file}: the key \"{property.Name}\" {(path.Length == 0 ? "" : $"in {path} ")}is empty or holds a '/'");
                        continue;
                    }
                    Flatten(file, path.Length == 0 ? property.Name : $"{path}/{property.Name}", property.Value, values, problems);
                }
                break;
            case JsonValueKind.Number when element.TryGetInt64(out var number):
                values.Add((file, path, number));
                break;
            case JsonValueKind.String:
                values.Add((file, path, element.GetString()!));
                break;
            default:
                problems.Add(path.Length == 0 ? $"{file} is not an object of keys and values"
                    : $"{file}: {path} is {element.GetRawText()}, which is neither a whole number nor a text in quotes");
                break;
        }
    }

    /// <summary>
    /// The shelf of the mods the catalog holds: every usable mod with its content read (a mod pack whose content cannot be read is refused there already, as
    /// <see cref="Pack.Read"/> checks it), and why each other mod pack is not used, by its id.
    /// </summary>
    public static ModShelf Shelf(PackCatalog catalog)
    {
        var mods = new List<InstalledMod>();
        var refused = new Dictionary<string, string>();
        foreach (var pack in catalog.Packs.Where(p => p.Kind == PackKind.Mod))
        {
            var problems = new List<string>();
            if (pack.Usable && Read(pack, problems) is { } mod)
            {
                mods.Add(mod);
            }
            else if (IdOf(pack) is { } id && !refused.ContainsKey(id) && mods.All(m => m.Id != id))
            {
                refused[id] = pack.Problems.FirstOrDefault(p => p.Refuses)?.Text ?? string.Join("; ", problems);
            }
        }
        return new ModShelf(mods, refused);
    }

    /// <summary>
    /// The look mods the settings tick (<see cref="ModShelf.Looks"/>: pictures only), for the tools that draw screens without the menus (the picture tour, the
    /// replays' pictures): of the packs folders <paramref name="packsFolder"/> when named (<c>--packs DIR</c>, as a scripted run; a replay's may list several), else of those installed
    /// beside the program and the settings file. A tool so draws what the player sees, the look mods included.
    /// </summary>
    // new: v14c (issue #1: the picture tour loaded no mod, so it could not show whether a look mod drew)
    public static IReadOnlyList<InstalledMod> Looks(WW.Runner.Menus.PackSettings chosen, string settingsFile, string? packsFolder, IGameFiles? game)
    {
        var roots = packsFolder is not null ? packsFolder.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries) : PackCatalog.Roots(AppContext.BaseDirectory, settingsFile);
        return Shelf(PackCatalog.Find(roots, ProductVersion.Text)).Checked(game).Looks(chosen.Mods);
    }

    /// <summary>
    /// The game folder <paramref name="game"/> with the settings' look mods (<see cref="Looks"/>) played over it, and no other mod on its shelf (a tool's
    /// save then plays none of the mods it names, as over the plain folder); <paramref name="gameExists"/>: the folder holds a game, which the mods' models are
    /// checked against.
    /// </summary>
    public static IGameFiles LookFiles(IGameFiles game, WW.Runner.Menus.PackSettings chosen, string settingsFile, string? packsFolder, bool gameExists) =>
        ModdedGameFiles.Over(game, ModShelf.None).Playing(Looks(chosen, settingsFile, packsFolder, gameExists ? game : null));

    /// <summary>
    /// The game does not start with mods for new games that clash (two of them change one field or parameter): the reason names the mods and the fields
    ///.
    /// </summary>
    /// <exception cref="InvalidOperationException">The settings' mods clash.</exception>
    public static void RefuseClashes(ModShelf mods, WW.Runner.Menus.PackSettings chosen)
    {
        var clashes = new List<string>();
        _ = mods.Choose(chosen.Mods, [], clashes);
        if (clashes.Count > 0)
        {
            throw new InvalidOperationException($"the mods for new games (packs.mods in the settings) cannot be played together: {string.Join("; ", clashes)}.");
        }
    }

    // a mod pack's id: its manifest's, else its folder's or zip's name
    private static string? IdOf(Pack pack) => pack.Manifest?.Id ?? Path.GetFileNameWithoutExtension(pack.Path);

    /// <summary>
    /// The mod pack <paramref name="pack"/> against each mod installed in <paramref name="roots"/> (itself left out): its clashes (fields both set to different
    /// values) as warnings, as they cannot be played together, and its overlaps (fields both set to the same value) as notes, as they combine.
    /// </summary>
    public static (IReadOnlyList<PackProblem> Clashes, IReadOnlyList<string> Overlaps) Against(Pack pack, IEnumerable<string> roots, string programVersion)
    {
        if (pack.Kind != PackKind.Mod || !pack.Usable || Read(pack, []) is not { } mod)
        {
            return ([], []);
        }
        var self = Path.GetFullPath(pack.Path);
        var others = Shelf(new PackCatalog([.. PackCatalog.Find(roots, programVersion).Packs.Where(p => !string.Equals(Path.GetFullPath(p.Path), self, StringComparison.OrdinalIgnoreCase))]));
        return ([.. others.Mods.SelectMany(other => ModShelf.Clashes([mod, other])).Select(clash => new PackProblem(false, $"{clash}: they cannot be played together"))],
            [.. others.Mods.SelectMany(other => ModShelf.Overlaps([mod, other])).Select(overlap => $"{overlap}: they combine")]);
    }
}
