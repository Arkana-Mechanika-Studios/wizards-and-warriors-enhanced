using WW.Recording;
using WW.Runner.Assets;
using WW.Runner.Mods;

namespace WW.Host.Common.Packs;

/// <summary>What a replay plays over: the game folder with the packs it was given installed, and what it says about them.</summary>
/// <param name="Files">The game folder with the mods of the packs folders installed (<see cref="ModdedGameFiles"/>): each walk plays the mods its save names, as the game does.</param>
/// <param name="Refusal">Why the replay is refused (a recorded mod not found, or another version or content), or null: it plays.</param>
/// <param name="Lines">What the replay says about the packs before it plays.</param>
// new: not in the original; the packs of a replay
public sealed record ReplayFiles(IGameFiles Files, string? Refusal, IReadOnlyList<string> Lines);

/// <summary>
/// The packs of a recording: a recording names the mods its walks played and the language pack it drew in
/// (<see cref="RecordedPack"/>: id, version, a hash of the content and a mod's rules), never their files; a replay is given the packs folders (<c>--packs DIR</c>,
/// laid out as the game's <c>packs/</c>), reads them as the game does (<see cref="PackCatalog"/>, <see cref="ModPacks.Shelf"/>) and plays over
/// <see cref="ModdedGameFiles"/>, so the save of each walk chooses its mods (<see cref="ModsAtLoad"/>).
/// </summary>
// new: not in the original
public static class PackRecords
{
    /// <summary>A pack as a recording names it: its kind (a look mod's its own), id, version, content hash and, for a mod, its rule parameters.</summary>
    public static RecordedPack Describe(Pack pack, InstalledMod? mod) =>
        new(pack.Kind == PackKind.Language ? RecordedPack.LanguageKind : mod is { IsLook: true } ? RecordedPack.LookKind : RecordedPack.ModKind, pack.Manifest!.Id, pack.Manifest.Version,
            PackFiles.Open(pack.Path, out _)?.Sha256() ?? "", mod is null ? [] : mod.RuleLines());

    /// <summary>
    /// The files a replay of a recording of <paramref name="header"/> plays over: <paramref name="game"/> with the mods of <paramref name="packFolders"/> installed,
    /// each recorded mod looked for there by id and compared by version and content hash. A recording made before 1.1.1 names no pack:
    /// <paramref name="modsByHand"/> (<c>--mods ID,...</c>) names its mods, which must be found (any version). A mod not found, refused, or of another version or
    /// content refuses the replay, unless <paramref name="anyPacks"/> (<c>--any-packs</c>). A language pack and a look mod change only what is drawn: the replay
    /// says so and plays without them.
    /// </summary>
    public static ReplayFiles ForReplay(RecordingHeader header, IGameFiles game, IReadOnlyList<string> packFolders, IReadOnlyList<string> modsByHand, bool anyPacks)
    {
        var catalog = PackCatalog.Find(packFolders, ProductVersion.Text);
        var shelf = ModPacks.Shelf(catalog).Checked(game);
        var lines = new List<string>();
        var problems = new List<string>();
        var where = packFolders.Count == 0 ? "not found: no packs folder was given (--packs DIR)" : "not in " + string.Join(", ", packFolders);
        IReadOnlyList<RecordedPack> expected = header.Packs.Count > 0 ? header.Packs : [.. modsByHand.Select(id => new RecordedPack(RecordedPack.ModKind, id, "", "", []))];
        if (header.Packs.Count > 0 && modsByHand.Count > 0)
        {
            lines.Add("packs: --mods is left aside: the recording names its packs");
        }
        foreach (var recorded in expected)
        {
            if (recorded.Kind == RecordedPack.LanguageKind)
            {
                lines.Add($"packs: the session drew its texts in the language pack {recorded}; a replay plays without it (it changes only what is drawn)");
                continue;
            }
            if (recorded.Kind == RecordedPack.LookKind)
            {
                lines.Add($"packs: the session drew the pictures of the look mod {recorded}; a replay plays without it (it changes only what is drawn)");
                continue;
            }
            var pack = catalog.Usable(PackKind.Mod).FirstOrDefault(p => p.Manifest!.Id == recorded.Id);
            if (pack is null || shelf.Find(recorded.Id) is not { } mod)
            {
                problems.Add($"the recording played the mod {recorded}, which is {(shelf.Refused.TryGetValue(recorded.Id, out var why) ? "refused here (" + why + ")" : where)}");
                continue;
            }
            var found = Describe(pack, mod);
            if (recorded.Version.Length > 0 && found.Version != recorded.Version)
            {
                problems.Add($"the recording played the mod {recorded}; {pack.Path} is version {found.Version}");
            }
            else if (recorded.Sha256.Length > 0 && found.Sha256 != recorded.Sha256)
            {
                problems.Add($"the recording played the mod {recorded}; {pack.Path} has other content (SHA-256 {found.Sha256})");
            }
            else
            {
                lines.Add($"packs: the mod {found} ({pack.Path}){(recorded.Sha256.Length > 0 ? ", the recorded one" : ", named by --mods")}");
            }
        }
        var refusal = problems.Count > 0 && !anyPacks ? "replay refused: " + string.Join("; ", problems) + "; --any-packs plays it anyway" : null;
        lines.AddRange(anyPacks ? problems.Select(p => "packs: " + p + " (--any-packs: it plays anyway)") : []);
        return new ReplayFiles(ModdedGameFiles.Over(game, shelf), refusal, lines);
    }
}
