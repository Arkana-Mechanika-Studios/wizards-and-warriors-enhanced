using System.Text;
using System.Text.Json;
using WW.Runner.Mods;

namespace WW.Host.Common.Packs;

/// <summary>
/// The command <c>--convert-ludmeister DIR</c>: the player's own copy of Ludmeister's mod v1.1 (its folder: deep6.exe, D6ITEM.dat, D6MONS.DAT, D6TRLIST.DAT)
/// compared with the player's game folder and written as a mod pack (<c>mod.json</c>, <c>data/*.json</c>, <c>rules.json</c>, a README), then read back as the
/// program reads a pack. The pack holds only what the mod changes; the mod's own files are not copied. A folder already there is replaced only when it is
/// this converter's pack.
/// </summary>
// new: not in the original (the comparison: WW.Content's LudmeisterConversion)
public static class LudmeisterPack
{
    /// <summary>The exit code of a pack written and read back usable.</summary>
    public const int Written = 0;

    /// <summary>The exit code of a conversion that wrote nothing (or a pack the program refuses).</summary>
    public const int Failed = 2;

    private const string Game = "1.1";

    /// <summary>Converts the mod in <paramref name="modFolder"/> over the game in <paramref name="gameFolder"/> into <paramref name="outFolder"/>; the exit code.</summary>
    public static int Run(string modFolder, string gameFolder, string outFolder, TextWriter output)
    {
        output.WriteLine($"Converting Ludmeister's mod v1.1 in {modFolder} over the game in {gameFolder} into {outFolder}");
        var problems = new List<string>();
        var values = ModShelf.ConvertLudmeister(Reader(gameFolder), Reader(modFolder), problems);
        if (values is null)
        {
            problems.ForEach(p => output.WriteLine("refused: " + p));
            output.WriteLine("Not converted: nothing was written.");
            return Failed;
        }
        if (Directory.Exists(outFolder) && Directory.EnumerateFileSystemEntries(outFolder).Any() && !IsOurs(outFolder))
        {
            output.WriteLine($"refused: {outFolder} holds other files; name another folder with --out");
            return Failed;
        }
        try
        {
            if (Directory.Exists(outFolder))
            {
                Directory.Delete(outFolder, recursive: true);
            }
            Write(outFolder, values);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            output.WriteLine($"refused: {outFolder} cannot be written ({e.Message})");
            return Failed;
        }
        var pack = Pack.Read(outFolder, ProductVersion.Text);
        foreach (var problem in pack.Problems)
        {
            output.WriteLine(problem);
        }
        var counts = values.GroupBy(v => v.File).Select(g => $"{g.Key} {g.Count()}");
        output.WriteLine(pack.Usable ? $"Written: {values.Count} values ({string.Join(", ", counts)}). Choose it with \"packs\": {{ \"mods\": [\"{ModShelf.Ludmeister.Id}\"] }} in the settings."
            : "Written, but the program refuses it (above).");
        return pack.Usable ? Written : Failed;
    }

    // a folder's files by name, whatever their case (D6ITEM.dat, D6ITEM.DAT); null when missing
    private static Func<string, byte[]?> Reader(string folder) => name =>
        CaseInsensitivePaths.Disk.FindFile(Path.Combine(folder, name)) is { } file ? File.ReadAllBytes(file) : null;

    // a folder this converter wrote: its mod.json names the mod's id
    private static bool IsOurs(string folder)
    {
        var manifest = Path.Combine(folder, PackManifest.FileOf(PackKind.Mod));
        return File.Exists(manifest) && File.ReadAllText(manifest).Contains($"\"id\": \"{ModShelf.Ludmeister.Id}\"", StringComparison.Ordinal);
    }

    // the pack's files: the manifest, each values file as nested objects in the order of the values, and a README
    private static void Write(string folder, IReadOnlyList<(string File, string Path, object Value)> values)
    {
        Directory.CreateDirectory(folder);
        var files = values.Select(v => v.File).Distinct().ToList();
        var capabilities = new[] { "data", "rules" }.Where(c => files.Any(f => c == "data" ? f.StartsWith("data/", StringComparison.Ordinal) : f == "rules.json"));
        var manifest = new Dictionary<string, object>
        {
            ["format"] = 1, ["id"] = ModShelf.Ludmeister.Id, ["name"] = ModShelf.Ludmeister.Name, ["author"] = "Jeff Ludwig (Ludmeister)",
            ["version"] = ModShelf.Ludmeister.Version, ["game"] = Game, ["capabilities"] = capabilities.ToArray(),
            ["description"] = "Converted from the player's own copy of the mod: its item, monster and treasure changes, class tables and formulas",
        };
        File.WriteAllText(Path.Combine(folder, PackManifest.FileOf(PackKind.Mod)), JsonSerializer.Serialize(manifest, Indented) + "\n");
        foreach (var file in files)
        {
            var target = Path.Combine(folder, file.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, Json(values.Where(v => v.File == file)) + "\n", new UTF8Encoding(false));
        }
        File.WriteAllText(Path.Combine(folder, "README.txt"),
            "Ludmeister's mod v1.1 (2012, by Jeff Ludwig) as a Wizards & Warriors Enhanced mod pack, converted from the player's own copy of the mod\n"
            + "by --convert-ludmeister. It holds only the fields the mod changes, compared with the player's game. Do not share it unless the mod's author allows.\n");
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    // values as nested objects by their paths, in the values' order
    private static string Json(IEnumerable<(string File, string Path, object Value)> values)
    {
        var root = new Node();
        foreach (var (_, path, value) in values)
        {
            var keys = path.Split('/');
            var node = root;
            foreach (var key in keys[..^1])
            {
                node = node.Child(key);
            }
            node.Values.Add((keys[^1], value));
        }
        using var bytes = new MemoryStream();
        using (var writer = new Utf8JsonWriter(bytes, new JsonWriterOptions { Indented = true }))
        {
            root.Write(writer);
        }
        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    // an object of the JSON being written: its keys in the order first given, each a value or an object
    // new: not in the original; the nested objects of a values file
    private sealed class Node
    {
        public List<(string Key, object Value)> Values { get; } = [];

        public Node Child(string key)
        {
            if (Values.FirstOrDefault(v => v.Key == key).Value is Node node)
            {
                return node;
            }
            var child = new Node();
            Values.Add((key, child));
            return child;
        }

        public void Write(Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            foreach (var (key, value) in Values)
            {
                writer.WritePropertyName(key);
                switch (value)
                {
                    case Node node:
                        node.Write(writer);
                        break;
                    case long number:
                        writer.WriteNumberValue(number);
                        break;
                    default:
                        writer.WriteStringValue((string)value);
                        break;
                }
            }
            writer.WriteEndObject();
        }
    }
}
