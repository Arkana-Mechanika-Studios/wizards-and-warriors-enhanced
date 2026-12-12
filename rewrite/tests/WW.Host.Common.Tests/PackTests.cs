using System.IO.Compression;
using WW.Host.Common.Packs;
using WW.Runner.Menus;

namespace WW.Host.Common.Tests;

/// <summary>
/// The pack loader: a language pack (<c>pack.json</c>) and a mod (<c>mod.json</c>), as a folder or a zip of one, read with every
/// problem found; an unknown format or capability refused with a sentence before anything is misread; the files checked against the capabilities; the catalog
/// beside the program (the wrong folder, two packs of one id), the settings' choice, and the checker command's lines and exit codes.
/// </summary>
// new: tests Pack, PackManifest, PackCapabilities, PackFiles, PackCatalog, PackCheck and PackSettings
public sealed class PackTests : IDisposable
{
    private const string Version = "1.1.0";
    private readonly string _root = Directory.CreateTempSubdirectory("ww-packs-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private const string Russian = """
        {
          // a comment, as players write them
          "format": 1, "id": "russian", "name": "Русский", "author": "Luger", "version": "0.1", "game": "1.1",
          "language": "ru", "capabilities": ["text", "fonts"],
        }
        """;

    private const string Ludmeister = """
        { "format": 1, "id": "ludmeister", "name": "Ludmeister mod", "author": "Jeff Ludwig", "version": "1.1", "game": "1.1", "capabilities": ["data", "rules"] }
        """;

    // a pack folder of these files (path from the top, text) under the root
    private string Folder(string name, params (string File, string Text)[] files)
    {
        var folder = Path.Combine(_root, name);
        foreach (var (file, text) in files)
        {
            var path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
        return folder;
    }

    private static string[] Lines(Pack pack) => [.. pack.Problems.Select(p => p.ToString())];

    [Fact]
    public void ALanguagePackFolderReadsWithItsManifest()
    {
        var pack = Pack.Read(Folder("russian", ("pack.json", Russian), ("text/ru/game.ftl", "str-1000 = Привет"), ("hd-fonts.json", "{}"), ("README.txt", "")), Version);
        Assert.True(pack.Usable);
        Assert.Empty(pack.Problems);
        var m = pack.Manifest!;
        Assert.Equal((PackKind.Language, "russian", "Русский", "Luger", "0.1", "1.1", "ru"), (m.Kind, m.Id, m.Name, m.Author, m.Version, m.Game, m.Language));
        Assert.Equal(["text", "fonts"], m.Capabilities);
    }

    /// <summary>A zip of the folder, or of its files at its root, reads as the folder.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AZipOfAPackReadsAsItsFolder(bool withFolder)
    {
        var folder = Folder("ludmeister", ("mod.json", Ludmeister), ("data/items.json", "{}"), ("rules.json", "{}"));
        var zip = Path.Combine(_root, "ludmeister.zip");
        ZipFile.CreateFromDirectory(folder, zip, CompressionLevel.Fastest, includeBaseDirectory: withFolder);
        var pack = Pack.Read(zip, Version);
        Assert.True(pack.Usable, string.Join("; ", Lines(pack)));
        Assert.Equal((PackKind.Mod, "ludmeister"), (pack.Manifest!.Kind, pack.Manifest.Id));
        Assert.Equal(["data/items.json", "mod.json", "rules.json"], PackFiles.Open(zip, out _)!.Files);
    }

    /// <summary>A newer format is refused before any other key is read: nothing of it is misread.</summary>
    [Fact]
    public void ANewerFormatIsRefusedWithASentence()
    {
        var pack = Pack.Read(Folder("future", ("mod.json", """{ "format": 2, "id": "Not An Id", "whatever": [] }""")), Version);
        Assert.False(pack.Usable);
        Assert.Equal(["refused: made for pack format 2; this version reads format 1: a newer version of the program is needed"], Lines(pack));
    }

    /// <summary>A capability this version does not know (scripts, reserved for later) is refused; so is one of the other kind's.</summary>
    [Fact]
    public void AnUnknownCapabilityIsRefused()
    {
        var scripts = Pack.Read(Folder("scripted", ("mod.json", Ludmeister.Replace("\"rules\"", "\"scripts\"")), ("data/items.json", "{}")), Version);
        Assert.Equal(["refused: it uses scripts, which this version does not have (a mod may use text, data, rules, textures, models)"], Lines(scripts));
        var fonts = Pack.Read(Folder("fonted", ("mod.json", Ludmeister.Replace("\"rules\"", "\"fonts\"")), ("data/items.json", "{}")), Version);
        Assert.Equal(["refused: a mod cannot use fonts (it may use text, data, rules, textures, models)"], Lines(fonts));
    }

    /// <summary>Every problem of a manifest is reported at once: missing and malformed keys refuse, unknown keys warn.</summary>
    [Fact]
    public void EveryProblemOfAManifestIsReported()
    {
        var pack = Pack.Read(Folder("bad", ("pack.json", """
            { "format": 1, "id": "Bad Id", "name": "", "version": "1.0", "game": "one", "capabilites": ["text"], "description": 5 }
            """)), Version);
        Assert.Equal([
            "warning: unknown key \"capabilites\" in pack.json: it is ignored",
            "refused: \"id\" in pack.json is \"Bad Id\", which is not 1 to 64 of a-z, 0-9, '.', '_' and '-', starting with a letter or a digit",
            "refused: pack.json has no \"name\" (a text)",
            "refused: pack.json has no \"author\" (a text)",
            "refused: \"game\" in pack.json is \"one\", which is not a version such as \"1.1\"",
            "refused: pack.json has no \"language\" (a text: a language tag such as \"ru\" or \"pt-BR\")",
            "warning: \"description\" in pack.json is not a text: it is ignored",
            "refused: pack.json has no \"capabilities\" (a list of names such as [\"text\"])",
        ], Lines(pack));
        Assert.StartsWith("refused: pack.json is not JSON (", Lines(Pack.Read(Folder("broken", ("pack.json", """{ "format": 1 }}""")), Version)).Single());
    }

    /// <summary>The files are checked against the capabilities: a declared one with no file is refused, files of an undeclared one and stray files warn.</summary>
    [Fact]
    public void TheFilesAreCheckedAgainstTheCapabilities()
    {
        var pack = Pack.Read(Folder("files", ("mod.json", Ludmeister), ("data/items.json", "{}"), ("textures/stone.png", ""), ("data/notes.doc", ""),
            ("cheat.exe", ""), ("LICENSE", "")), Version);
        Assert.Equal([
            "warning: data/notes.doc is not a .json file: it is ignored",
            "refused: it uses rules, but holds no rules.json",
            "warning: textures/ is there, but the manifest does not list textures: it is ignored",
            "warning: cheat.exe is not a pack file: it is ignored",
        ], Lines(pack));
        Assert.False(pack.Usable);
    }

    [Fact]
    public void AFolderWithoutAManifestOrWithBothIsNotAPack()
    {
        Assert.Equal(["refused: it holds no pack.json (a language pack) or mod.json (a mod) at its top: it is not a pack"],
            Lines(Pack.Read(Folder("empty", ("text/a.ftl", "")), Version)));
        Assert.Equal(["refused: it holds both pack.json and mod.json: a pack is a language pack or a mod, not both"],
            Lines(Pack.Read(Folder("both", ("pack.json", Russian), ("mod.json", Ludmeister)), Version)));
        Assert.StartsWith("refused: ", Lines(Pack.Read(Path.Combine(_root, "nothing.zip"), Version)).Single());
    }

    [Fact]
    public void APackForANewerGameWarns()
    {
        var pack = Pack.Read(Folder("later", ("mod.json", Ludmeister.Replace("\"game\": \"1.1\"", "\"game\": \"1.2\"")), ("data/a.json", "{}"), ("rules.json", "{}")), Version);
        Assert.True(pack.Usable);
        Assert.Equal(["warning: made for version 1.2 of the program; this is 1.1.0: some of it may not apply"], Lines(pack));
        Assert.False(PackManifest.Newer("1.1", "1.1.3"));
        Assert.True(PackManifest.Newer("2.0", "1.9.9-beta"));
        Assert.False(PackManifest.Newer("99999999999999999999.0", "1.0"));
    }

    /// <summary>
    /// The catalog: the packs of both folders in order; a pack in the other kind's folder and a second pack of one id are refused; the settings choose a language
    /// and mods among the usable ones, and say why one is not used.
    /// </summary>
    [Fact]
    public void TheCatalogFindsListsAndChooses()
    {
        var packs = Path.Combine(_root, PackCatalog.FolderName);
        Folder(Path.Combine(PackCatalog.FolderName, "languages", "russian"), ("pack.json", Russian), ("text/ru/a.ftl", ""), ("hd-fonts.json", ""));
        Folder(Path.Combine(PackCatalog.FolderName, "languages", "russian-copy"), ("pack.json", Russian), ("text/ru/a.ftl", ""), ("hd-fonts.json", ""));
        Folder(Path.Combine(PackCatalog.FolderName, "languages", "ludmeister"), ("mod.json", Ludmeister), ("data/a.json", "{}"), ("rules.json", "{}"));
        Folder(Path.Combine(PackCatalog.FolderName, "mods", "broken"), ("mod.json", "{"));
        var catalog = PackCatalog.Find([packs, Path.Combine(_root, "elsewhere")], Version);
        Assert.Equal(4, catalog.Packs.Count);
        Assert.Equal(["russian"], catalog.Usable(PackKind.Language).Select(p => p.Manifest!.Id));
        Assert.Empty(catalog.Usable(PackKind.Mod));
        Assert.Contains(catalog.Packs, p => p.Problems.Any(q => q.Text.StartsWith("another language pack has the id \"russian\"")));
        Assert.Contains(catalog.Packs, p => p.Problems.Any(q => q.Text == "it is a mod in the languages folder: move it to packs/mods"));

        Assert.Equal("russian", catalog.Language("russian", out var none)!.Manifest!.Id);
        Assert.Null(none);
        Assert.Null(catalog.Language("", out _));
        Assert.Null(catalog.Language("polski", out var missing));
        Assert.Equal("no language pack \"polski\" is in packs/languages: the English is used", missing);
        var problems = new List<string>();
        Assert.Empty(catalog.Mods(["ludmeister", "broken"], problems));
        Assert.Equal("the mod \"ludmeister\" is not used (it is a mod in the languages folder: move it to packs/mods): new games play without it", problems[0]);
        Assert.StartsWith("the mod \"broken\" is not used (mod.json is not JSON", problems[1]);
        Assert.Equal(["packs: none"], PackCatalog.Find([Path.Combine(_root, "elsewhere")], Version).Lines());
    }

    [Fact]
    public void TheRootsAreBesideTheProgramThenBesideTheSettings()
    {
        Assert.Equal([Path.GetFullPath(Path.Combine(_root, "packs"))], PackCatalog.Roots(_root, Path.Combine(_root, "settings.json")));
        Assert.Equal([Path.GetFullPath(Path.Combine(_root, "packs")), Path.GetFullPath(Path.Combine(_root, "appdata", "packs"))],
            PackCatalog.Roots(_root, Path.Combine(_root, "appdata", "settings.json")));
    }

    /// <summary>The checker prints the pack, every problem and the verdict; its exit code says 0 clean, 1 warnings, 2 refused.</summary>
    [Fact]
    public void TheCheckerPrintsEveryProblemAndItsExitCodeGivesTheVerdict()
    {
        var clean = Folder("clean", ("mod.json", Ludmeister), ("data/items.json", "{}"), ("rules.json", "{}"));
        var output = new StringWriter();
        Assert.Equal(PackCheck.Clean, PackCheck.Run(clean, Version, output));
        Assert.Equal([
            $"Checking {clean} with Wizards & Warriors Enhanced 1.1.0 (pack format 1)",
            "mod \"Ludmeister mod\" by Jeff Ludwig: id ludmeister, version 1.1, made for 1.1, uses data, rules",
            "Usable: no problem found.",
        ], output.ToString().TrimEnd().Split(Environment.NewLine));

        var warned = Folder("warned", ("mod.json", Ludmeister), ("data/items.json", "{}"), ("rules.json", "{}"), ("notes.doc", ""));
        output = new StringWriter();
        Assert.Equal(PackCheck.Warnings, PackCheck.Run(warned, Version, output));
        Assert.EndsWith("warning: notes.doc is not a pack file: it is ignored" + Environment.NewLine + "Usable, with 1 warning." + Environment.NewLine, output.ToString());

        output = new StringWriter();
        Assert.Equal(PackCheck.Refused, PackCheck.Run(Path.Combine(_root, "none"), Version, output));
        Assert.EndsWith("Refused: the program does not use this pack (1 problem, 0 warnings)." + Environment.NewLine, output.ToString());
    }

    /// <summary>The settings' packs: the language pack's id and the mods' ids; a value that is not an id is left out and named.</summary>
    [Fact]
    public void TheSettingsChooseThePacksByIdAndLeaveOutWhatIsNotOne()
    {
        var settings = new GameSettings { Packs = new PackSettings { Language = "Russian!", Mods = ["ludmeister", "ludmeister", "no id"] } }.Validated(out var problems);
        Assert.Equal("", settings.Packs.Language);
        Assert.Equal(["ludmeister"], settings.Packs.Mods);
        Assert.Equal(2, problems.Count);
        Assert.Empty(new GameSettings().ForScriptedRun().Packs.Mods);
        var json = WW.Recording.GameSettingsJson.ToJson(new GameSettings { Packs = new PackSettings { Language = "russian", Mods = ["ludmeister"] } });
        Assert.Contains("\"packs\"", json);
        var back = WW.Recording.GameSettingsJson.FromJson(json, out var none);
        Assert.Empty(none);
        Assert.Equal(("russian", "ludmeister"), (back.Packs.Language, back.Packs.Mods.Single()));
    }
}

/// <summary>
/// A mod pack's content (<see cref="ModPacks"/>): its data and rules files read as values and compiled; a value the program does not know refuses the pack
/// with its sentence; two installed mods that set one field clash, which the checker warns of and the start refuses; the Ludmeister converter writes a pack
/// that reads back usable (NOT RUN without the game's and the mod's files).
/// </summary>
// new: tests ModPacks, PackCheck's clash warnings, ModPacks.RefuseClashes and LudmeisterPack
public sealed class ModPackTests : IDisposable
{
    private const string Version = "1.1.0";
    private readonly string _root = Directory.CreateTempSubdirectory("ww-mods-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static string Manifest(string id) => $$"""
        { "format": 1, "id": "{{id}}", "name": "{{id}} mod", "author": "Tester", "version": "1.0", "game": "1.1", "capabilities": ["data", "rules"] }
        """;

    // a mod pack in packs/mods/ID of these files
    private string Mod(string id, params (string File, string Text)[] files)
    {
        var folder = Path.Combine(_root, PackCatalog.FolderName, "mods", id);
        foreach (var (file, text) in files.Prepend(("mod.json", Manifest(id))))
        {
            var path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text);
        }
        return folder;
    }

    [Fact]
    public void AModsDataAndRulesAreReadAsValuesAndCompiled()
    {
        var pack = Pack.Read(Mod("gems",
            ("data/items.json", """{ "items": { "164": { "name": "Topaz Gem", "price": 200, }, }, } // comments and trailing commas"""),
            ("rules.json", """{ "skillPicks": "intelligence-and-level", "experience": { "4": { "firstLevel": 1500 } } }""")), Version);
        Assert.True(pack.Usable, string.Join("; ", pack.Problems));
        var mod = ModPacks.Read(pack, [])!;
        Assert.Equal(("gems", "1.0", "gems mod"), (mod.Mod.Id, mod.Mod.Version, mod.Mod.Name));
        Assert.Equal(["items/164/name", "items/164/price", "experience/4/firstLevel", "skillPicks"], mod.Content.Keys);
        Assert.Equal((Core.RuleSets.SkillPicksRule?)Core.RuleSets.SkillPicksRule.IntelligenceAndLevel, mod.Mod.Rules.SkillPicks);
    }

    [Fact]
    public void AValueTheProgramDoesNotKnowRefusesTheModWithItsSentence()
    {
        var pack = Pack.Read(Mod("bad",
            ("data/items.json", """{ "items": { "164": { "colour": 3, "price": [1] } }, "": 1 }"""), ("data/broken.json", "{"),
            ("rules.json", """{ "scripts": "run.lua" }""")), Version);
        Assert.False(pack.Usable);
        var lines = pack.Problems.Select(p => p.ToString()).ToList();
        Assert.Contains("refused: data/items.json: items/164/price is [1], which is neither a whole number nor a text in quotes", lines);
        Assert.Contains("refused: data/items.json: the key \"\" is empty or holds a '/'", lines);
        Assert.Contains(lines, l => l.StartsWith("refused: data/broken.json is not JSON", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, l => l.Contains("colour", StringComparison.Ordinal));   // a file with a problem is not compiled
        var unknown = Pack.Read(Mod("unknown", ("data/items.json", """{ "items": { "164": { "colour": 3 } } }"""), ("rules.json", """{ "scripts": "run.lua" }""")), Version);
        var unknownLines = unknown.Problems.Select(p => p.ToString()).ToList();
        Assert.Equal(2, unknownLines.Count);
        Assert.StartsWith("refused: data/items.json: items/164/colour names no field of items", unknownLines[0]);
        Assert.StartsWith("refused: rules.json: scripts is not a rule parameter", unknownLines[1]);
    }

    [Fact]
    public void TwoModsSettingOneFieldClashForTheCheckerAndTheStart()
    {
        var a = Mod("gems", ("data/items.json", """{ "items": { "164": { "name": "Topaz Gem" } } }"""), ("rules.json", "{}"));
        Mod("yellow", ("data/items.json", """{ "items": { "164": { "name": "Yellow Gem" }, "165": { "price": 1 } } }"""), ("rules.json", "{}"));
        Mod("other", ("data/items.json", """{ "items": { "200": { "name": "Other" } } }"""), ("rules.json", "{}"));
        var roots = new[] { Path.Combine(_root, PackCatalog.FolderName) };
        var output = new StringWriter();
        Assert.Equal(PackCheck.Warnings, PackCheck.Run(a, Version, output, roots));
        Assert.Contains("warning: gems mod and yellow mod both change items 164 name: they cannot be played together", output.ToString());
        Assert.Equal(PackCheck.Clean, PackCheck.Run(a, Version, new StringWriter()));
        // a mod that sets the field to the same value combines: the checker notes it, and the verdict stays clean
        var same = Mod("same", ("data/items.json", """{ "items": { "164": { "name": "Topaz Gem" } } }"""), ("rules.json", "{}"));
        Directory.Delete(Path.Combine(_root, PackCatalog.FolderName, "mods", "yellow"), recursive: true);
        output = new StringWriter();
        Assert.Equal(PackCheck.Clean, PackCheck.Run(same, Version, output, roots));
        Assert.Contains("note: same mod and gems mod both set items 164 name to the same value: they combine", output.ToString());
        Assert.EndsWith("Usable: no problem found." + Environment.NewLine, output.ToString());
        Mod("yellow", ("data/items.json", """{ "items": { "164": { "name": "Yellow Gem" }, "165": { "price": 1 } } }"""), ("rules.json", "{}"));

        var shelf = ModPacks.Shelf(PackCatalog.Find(roots, Version));
        Assert.Equal(["gems", "other", "same", "yellow"], shelf.Mods.Select(m => m.Mod.Id).Order());
        ModPacks.RefuseClashes(shelf, new PackSettings { Mods = ["gems", "other"] });
        var refused = Assert.Throws<InvalidOperationException>(() => ModPacks.RefuseClashes(shelf, new PackSettings { Mods = ["gems", "yellow"] }));
        Assert.Equal("the mods for new games (packs.mods in the settings) cannot be played together: gems mod and yellow mod both change items 164 name.", refused.Message);
    }

    [Fact]
    public void TheConverterWritesAPackThatReadsBackUsable()
    {
        var game = WW.TestSupport.TestSettings.ExistingGameFolder();
        if (WW.TestSupport.TestSettings.LudmeisterModFolder(game) is not { } mod)
        {
            Console.WriteLine("NOT RUN: TheConverterWritesAPackThatReadsBackUsable needs the game folder and Ludmeister's mod");
            return;
        }
        var into = Path.Combine(_root, "ludmeister");
        var output = new StringWriter();
        Assert.Equal(LudmeisterPack.Written, LudmeisterPack.Run(mod, game!, into, output));
        Assert.Contains("Written: ", output.ToString());
        var pack = Pack.Read(into, Version);
        Assert.True(pack.Usable, string.Join("; ", pack.Problems));
        var installed = ModPacks.Read(pack, [])!;
        Assert.Equal(("ludmeister", "1.1", 15), (installed.Mod.Id, installed.Mod.Version, installed.Mod.Rules.QuickLearnerBonus));
        Assert.True(File.Exists(Path.Combine(into, "README.txt")));
        // again over its own pack: written; over a folder of other files: refused, nothing written
        Assert.Equal(LudmeisterPack.Written, LudmeisterPack.Run(mod, game!, into, new StringWriter()));
        var other = Path.Combine(_root, "other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "keep.txt"), "mine");
        output = new StringWriter();
        Assert.Equal(LudmeisterPack.Failed, LudmeisterPack.Run(mod, game!, other, output));
        Assert.Contains("holds other files", output.ToString());
        Assert.Equal(["keep.txt"], Directory.EnumerateFiles(other).Select(Path.GetFileName));
        // the game folder is not the mod
        Assert.Equal(LudmeisterPack.Failed, LudmeisterPack.Run(game!, game!, Path.Combine(_root, "none"), new StringWriter()));
        Assert.False(Directory.Exists(Path.Combine(_root, "none")));
    }

    // a mod of pictures and models in packs/mods/ID of these files' bytes
    private string AssetMod(string id, params (string File, byte[] Bytes)[] files)
    {
        var folder = Mod(id);
        var capabilities = string.Join(", ", new[] { ("textures", "textures/"), ("models", "models/") }
            .Where(c => files.Any(f => f.File.StartsWith(c.Item2, StringComparison.Ordinal))).Select(c => $"\"{c.Item1}\""));
        File.WriteAllText(Path.Combine(folder, "mod.json"),
            $$"""{ "format": 1, "id": "{{id}}", "name": "{{id}} mod", "author": "Tester", "version": "1.0", "game": "1.1", "capabilities": [{{capabilities}}] }""");
        foreach (var (file, bytes) in files)
        {
            var path = Path.Combine(folder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, bytes);
        }
        return folder;
    }

    /// <summary>A picture that is not a PNG is refused at the start by its head; the checker reads each asset whole and, with the game folder, names those that
    /// replace nothing; without it, it says the models were not checked against the game's.</summary>
    [Fact]
    public void TheCheckerLooksAtAModsPicturesAndModels()
    {
        var png = WW.TestSupport.TestPng.Rgba(1, 1, [1, 2, 3, 255]);
        var bmp = AssetMod("bmp", ("textures/itemicon/i_2hand.png", "BM not a png, a bitmap.........................."u8.ToArray()));
        var refused = Pack.Read(bmp, Version);
        Assert.False(refused.Usable);
        Assert.Equal(["refused: textures/itemicon/i_2hand.png: it is not a PNG file"], refused.Problems.Select(p => p.ToString()));

        var folder = Path.Combine(_root, "game");
        Directory.CreateDirectory(Path.Combine(folder, "itemicon"));
        File.WriteAllBytes(Path.Combine(folder, "itemicon", "I_2HAND.BMP"), [0]);
        var hd = AssetMod("hd", ("textures/itemicon/i_2hand.png", png), ("textures/nowhere.png", png), ("models/monster/viper.mdl", [1, 2, 3]));
        Assert.True(Pack.Read(hd, Version).Usable);
        var output = new StringWriter();
        Assert.Equal(PackCheck.Refused, PackCheck.Run(hd, Version, output, game: new WW.TestSupport.FolderGameFiles(folder)));
        var text = output.ToString();
        Assert.Contains("warning: textures/nowhere.png: the game has no picture named nowhere: nothing shows it", text);
        Assert.DoesNotContain("i_2hand.png:", text);
        Assert.Contains("refused: models/monster/viper.mdl is not a model the game reads", text);
        Assert.Contains("warning: models/monster/viper.mdl: the game has no model of that path: nothing reads it", text);
        output = new StringWriter();
        PackCheck.Run(hd, Version, output);
        Assert.Contains("note: the models were not checked against the game's (no game folder: give one with --game DIR or in the settings)", output.ToString());
        Assert.DoesNotContain("nowhere", output.ToString());
    }

    /// <summary>
    /// A mod of the game's own BMPs (issue #1's portraits): usable, and the checker reads each BMP whole against the game folder as it reads a PNG; a BMP the
    /// game cannot read is refused with why; a PNG and a BMP of one picture: a warning, the PNG used.
    /// </summary>
    [Fact]
    public void AModOfTheGamesBmpsIsUsableAndChecked()
    {
        var folder = Path.Combine(_root, "game");
        Directory.CreateDirectory(Path.Combine(folder, "portrait"));
        File.WriteAllBytes(Path.Combine(folder, "portrait", "PCHEAD00.BMP"), [0]);
        var bmp = WW.TestSupport.TestBmp.Rgb(2, 2, new byte[12]);
        var portraits = AssetMod("portraits", ("textures/portrait/PCHEAD00.BMP", bmp), ("textures/portrait/PCHEAD99.BMP", bmp));
        var pack = Pack.Read(portraits, Version);
        Assert.True(pack.Usable, string.Join("; ", pack.Problems));
        var mod = ModPacks.Read(pack, [])!;
        Assert.Equal(["textures/portrait/pchead00.png", "textures/portrait/pchead99.png"], mod.Content.Assets.Keys.Order());
        var output = new StringWriter();
        Assert.Equal(PackCheck.Warnings, PackCheck.Run(portraits, Version, output, game: new WW.TestSupport.FolderGameFiles(folder)));
        Assert.Contains("warning: textures/portrait/PCHEAD99.BMP: the game has no picture named portrait/pchead99: nothing shows it", output.ToString());
        Assert.DoesNotContain("PCHEAD00", output.ToString());

        var deep = AssetMod("deep", ("textures/portrait/pchead00.bmp", WW.TestSupport.TestBmp.Rgb(2, 2, new byte[12], bits: 16)));
        Assert.Equal(["refused: textures/portrait/pchead00.bmp: it is a BMP of 16 bits a pixel: the game reads uncompressed BMPs of 24 or 8 bits (save it so, or as a PNG)"],
            Pack.Read(deep, Version).Problems.Select(p => p.ToString()));
        var cut = AssetMod("cut", ("textures/portrait/pchead00.bmp", bmp[..60]));
        Assert.True(Pack.Read(cut, Version).Usable);    // the start reads the head only
        output = new StringWriter();
        Assert.Equal(PackCheck.Refused, PackCheck.Run(cut, Version, output));
        Assert.Contains("refused: textures/portrait/pchead00.bmp: the BMP: the pixels run past the file's end", output.ToString());

        var both = AssetMod("both", ("textures/portrait/pchead00.bmp", bmp), ("textures/portrait/pchead00.png", WW.TestSupport.TestPng.Rgba(1, 1, [1, 2, 3, 255])));
        var read = Pack.Read(both, Version);
        Assert.True(read.Usable);
        Assert.Equal(["warning: textures/portrait/pchead00.bmp and textures/portrait/pchead00.png are one picture: the PNG is used, the BMP ignored"],
            read.Problems.Select(p => p.ToString()));
        Assert.Equal(WW.TestSupport.TestPng.Rgba(1, 1, [1, 2, 3, 255]), ModPacks.Read(read, [])!.Content.Assets["textures/portrait/pchead00.png"]());
    }

    /// <summary>Two mods bringing one picture clash for the checker unless the files are the same.</summary>
    [Fact]
    public void TwoModsBringingOnePictureClash()
    {
        var a = AssetMod("a", ("textures/sky.png", WW.TestSupport.TestPng.Rgba(1, 1, [1, 2, 3, 255])));
        AssetMod("b", ("textures/sky.png", WW.TestSupport.TestPng.Rgba(1, 1, [9, 9, 9, 255])));
        var output = new StringWriter();
        Assert.Equal(PackCheck.Warnings, PackCheck.Run(a, Version, output, [Path.Combine(_root, PackCatalog.FolderName)]));
        Assert.Contains("warning: a mod and b mod both change textures/sky.png: they cannot be played together", output.ToString());
    }
}
