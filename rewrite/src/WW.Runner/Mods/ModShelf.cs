using WW.Content;
using WW.Content.Mods;
using WW.Core.RuleSets;
using WW.Runner.Assets;

namespace WW.Runner.Mods;

/// <summary>One mod installed and usable: the mod as the rules see it (id, version, name, rule parameters) and its content (data changes, the keys it sets).</summary>
/// <param name="Mod">The mod as a game plays it.</param>
/// <param name="Content">Its data changes and rule parameters, compiled from its files.</param>
// new: not in the original
public sealed record InstalledMod(GameMod Mod, ModContent Content)
{
    /// <summary>The mod's id, as packs and saves name it.</summary>
    public string Id => Mod.Id;

    /// <summary>The mod's name, as the player reads it.</summary>
    public string Name => Mod.Name;

    /// <summary>The mod's version.</summary>
    public string Version => Mod.Version;

    /// <summary>The mod's mark as a save names it: its id and version ("ludmeister 1.1").</summary>
    public string Mark => WW.Content.Saves.ModMark.Of(Mod).ToString();

    /// <summary>
    /// Whether it is a look mod: it brings pictures and nothing else (no data change, no rule parameter, no model: a
    /// model's animations and attachment points are read by the rules), so it changes nothing a game keeps. The settings' look mods play over every game, new
    /// or loaded, and no save names one (<see cref="ModsAtLoad"/>).
    /// </summary>
    public bool IsLook => Content.Keys.Count == 0 && Content.Changes.Count == 0 && !Content.Assets.Keys.Any(ModAssets.IsModel);

    /// <summary>The rule parameters the mod sets, each "key=value" ("quickLearnerBonus=15"), its data changes left out (a recording names them so).</summary>
    public IReadOnlyList<string> RuleLines()
    {
        var changes = Content.Changes.Select(c => c.Key).ToHashSet(StringComparer.Ordinal);
        return [.. Content.Keys.Where(k => !changes.Contains(k)).Select(k => $"{k}={Convert.ToString(Content.ValueOf(k), System.Globalization.CultureInfo.InvariantCulture)}")];
    }
}

/// <summary>
/// The mods installed beside the program that a game may play (the usable mod packs, their content read), and why each other one the catalog found is not
/// used. A new game plays the settings' mods (<see cref="Choose"/>); a loaded game the mods its save names, found here by id. The host reads the packs
/// (their JSON) and hands each mod's values in (<see cref="Read"/>): the runner does no I/O.
/// </summary>
/// <param name="Mods">The usable mods, by id.</param>
/// <param name="Refused">Why each mod pack found but not usable is not used, by its id.</param>
// new: not in the original
public sealed record ModShelf(IReadOnlyList<InstalledMod> Mods, IReadOnlyDictionary<string, string> Refused)
{
    /// <summary>No mod installed.</summary>
    public static ModShelf None { get; } = new([], new Dictionary<string, string>());

    /// <summary>The installed mod of an id, or null.</summary>
    public InstalledMod? Find(string id) => Mods.FirstOrDefault(m => m.Mod.Id == id);

    /// <summary>Why the mod of an id cannot be played: refused (the reason), or not installed.</summary>
    public TextReason Missing(string id) => Refused.TryGetValue(id, out var why) ? new("notice.modNotUsed", why) : new("notice.modNotInstalled");

    /// <summary>
    /// The installed mods of <paramref name="ids"/> (the settings' for new games), in that order; each one missing is left out with a sentence, and a clash
    /// between the others is a sentence too (the game does not start with it).
    /// </summary>
    public IReadOnlyList<InstalledMod> Choose(IEnumerable<string> ids, List<string> missing, List<string> clashes)
    {
        var chosen = new List<InstalledMod>();
        foreach (var id in ids.Distinct())
        {
            if (Find(id) is { } mod)
            {
                chosen.Add(mod);
            }
            else
            {
                missing.Add($"the mod \"{id}\" {Menus.MenuTexts.English.Say(Missing(id))}: new games play without it");
            }
        }
        clashes.AddRange(Clashes(chosen));
        return chosen;
    }

    /// <summary>
    /// The look mods among <paramref name="ids"/> (the settings' ticked mods; <see cref="InstalledMod.IsLook"/>: pictures only), in that order: they draw on every
    /// screen, from the main menu on, whether or not a game exists; one missing is left out. Pictures change no rule, so they never wait for a game.
    /// </summary>
    // new: v14c: the looks the menus, creation, the inn and every game draw with
    public IReadOnlyList<InstalledMod> Looks(IEnumerable<string> ids) => [.. Choose(ids, [], []).Where(m => m.IsLook)];

    /// <summary>The clashes of mods played together: a sentence for each pair that sets one field or parameter (<see cref="ModContent.Clashes"/>).</summary>
    public static IReadOnlyList<string> Clashes(IReadOnlyList<InstalledMod> mods) => ModContent.Clashes([.. mods.Select(m => (m.Mod.Name, m.Content))]);

    /// <summary>The fields and parameters mods played together set to the same value: they combine (<see cref="ModContent.Overlaps"/>).</summary>
    public static IReadOnlyList<string> Overlaps(IReadOnlyList<InstalledMod> mods) => ModContent.Overlaps([.. mods.Select(m => (m.Mod.Name, m.Content))]);

    /// <summary>
    /// A mod pack's content: its manifest's id, version and name with the values its <c>data/*.json</c> and <c>rules.json</c> set (each its file, its path of
    /// keys joined by '/', and a whole number or a string, as the host read them) and its pictures and models (each its file in the pack and how to read it,
    /// <see cref="ModAssets"/>); null with the problems when anything in them is not what this version knows.
    /// </summary>
    public static InstalledMod? Read(string id, string version, string name, IEnumerable<(string File, string Path, object Value)> values, List<string> problems,
        IEnumerable<(string File, Func<byte[]> Read)>? assets = null)
    {
        var before = problems.Count;
        var content = ModContent.Compile(values.Select(v => new ModSetting(v.File, v.Path, v.Value)), problems) with
        {
            Assets = ModAssets.OnePerKey(assets ?? [], a => a.File).ToDictionary(a => ModAssets.AssetKey(a.File), a => a.Read, StringComparer.Ordinal),
        };
        return problems.Count > before ? null : new InstalledMod(new GameMod(id, version, name, content.Rules), content);
    }

    /// <summary>
    /// The shelf with each mod's models checked against the game's models they replace (<see cref="ModAssets.ModelProblems"/>, the game folder
    /// <paramref name="folder"/>): a mod whose model lacks a table the rules read of the game's is refused, with why. A model of a path the game has not is
    /// used as it is (nothing reads it).
    /// </summary>
    public ModShelf Checked(IGameFiles? folder)
    {
        var refused = new Dictionary<string, string>(Refused);
        var kept = new List<InstalledMod>();
        foreach (var mod in Mods)
        {
            if (ModelProblems(mod, folder).FirstOrDefault() is { } why)
            {
                refused[mod.Id] = why;
            }
            else
            {
                kept.Add(mod);
            }
        }
        return kept.Count == Mods.Count ? this : new ModShelf(kept, refused);
    }

    /// <summary>The problems of a mod's models against the game's models of their paths in <paramref name="folder"/> (none when it brings no model).</summary>
    public static IReadOnlyList<string> ModelProblems(InstalledMod mod, IGameFiles? folder) =>
        [.. mod.Content.Assets.Where(a => ModAssets.IsModel(a.Key))
            .SelectMany(a => ModAssets.ModelProblems(a.Key, a.Value(), folder is not null && folder.Exists(a.Key) ? ModAssetChecks.Model(folder, a.Key) : null))];

    /// <summary>Whether a pack's file is a mod's picture (<c>textures/NAME.png</c> or <c>.bmp</c>, <see cref="ModAssets"/>).</summary>
    public static bool IsPicture(string file) => ModAssets.PictureName(file) is not null;

    /// <summary>The name of the picture a pack's <c>textures/NAME.png</c> (or <c>.bmp</c>) replaces (<c>config/cfg_gfx</c>), or null when the file is not one.</summary>
    public static string? PictureName(string file) => ModAssets.PictureName(file);

    /// <summary>A picture's key by its name (the pack's file, <c>textures/NAME.png</c>), as <see cref="IGameFiles.Picture"/>'s layers find it.</summary>
    public static string PictureKey(string name) => ModAssets.PictureKey(name);

    /// <summary>The name of the picture a game file makes (<c>config/CFG_GFX.BMP</c> is <c>config/cfg_gfx</c>).</summary>
    public static string PictureNameOfFile(string path) => ModAssets.FileName(path);

    /// <summary>The BMPs of a pack's files a PNG of the same picture shadows (<see cref="ModAssets.Shadowed"/>): the PNG is used.</summary>
    public static IReadOnlyList<(string Bmp, string Png)> ShadowedPictures(IEnumerable<string> files) => ModAssets.Shadowed(files);

    /// <summary>A pack's files of pictures and models with one a key (<see cref="ModAssets.OnePerKey"/>: a PNG before a BMP of its name).</summary>
    public static IEnumerable<string> OnePerKey(IEnumerable<string> files) => ModAssets.OnePerKey(files, f => f);

    /// <summary>The key of a pack's picture or model (<see cref="ModAssets.AssetKey"/>).</summary>
    public static string AssetKey(string file) => ModAssets.AssetKey(file);

    /// <summary>Whether a pack's file is a mod's model (<c>models/PATH.mdl</c>).</summary>
    public static bool IsModel(string file) => ModAssets.IsModel(file);

    /// <summary>The bytes of a picture's head, which the start reads of each (<see cref="PictureHeadProblem"/>).</summary>
    public const int PictureHeadBytes = ModAssets.HeadBytes;

    /// <summary>What refuses a mod's picture from its head (not a PNG, interlaced, too large; not a BMP the game reads), or null.</summary>
    public static string? PictureHeadProblem(string file, byte[] head) => ModAssets.HeadProblem(file, head);

    /// <summary>
    /// The checker's look at a mod's pictures and models, each read whole, against the game folder <paramref name="game"/> when there is one: each problem,
    /// a refusal or a warning.
    /// </summary>
    public static IReadOnlyList<(bool Refuses, string Text)> AssetChecks(IReadOnlyList<(string File, Func<byte[]> Read)> assets, IGameFiles? game) =>
        ModAssetChecks.Of(assets, game);

    /// <summary>The id, version and name of Ludmeister's mod's pack (<see cref="LudmeisterConversion"/>): what 1.0's saves of the mod name.</summary>
    public static (string Id, string Version, string Name) Ludmeister => (LudmeisterConversion.Id, LudmeisterConversion.Version, LudmeisterConversion.Name);

    /// <summary>
    /// Ludmeister's mod v1.1 converted from the player's copy (<paramref name="mod"/>) over the player's game (<paramref name="game"/>), each a file's bytes by
    /// name (null when missing): the pack's values (file, path, value) to write, or null with the problems (<see cref="LudmeisterConversion"/>).
    /// </summary>
    public static IReadOnlyList<(string File, string Path, object Value)>? ConvertLudmeister(Func<string, byte[]?> game, Func<string, byte[]?> mod, List<string> problems) =>
        LudmeisterConversion.Convert(game, mod, problems)?.Select(s => (s.File, s.Path, s.Value)).ToList();
}
