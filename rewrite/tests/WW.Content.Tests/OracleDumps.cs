namespace WW.Content.Tests;

/// <summary>
/// Finds the oracle dumps: memory of the running original, written by a study tool into a folder named by
/// WW_ORACLE_DIR or local/rewrite-oracle-dir.txt (scratch only, never committed). Tests that need a dump say
/// "NOT RUN" when it is missing, and fail with WW_REQUIRE_GAME=1.
/// </summary>
// new: replaces nothing in the original; test support (study section 3.1, oracle tests)
internal static class OracleDumps
{
    /// <summary>The bytes of the dump called <paramref name="label"/>, or null (after reporting NOT RUN) when there is none.</summary>
    public static byte[]? Read(string label, string test)
    {
        var path = Path(label);
        if (path is null)
        {
            GameFiles.ReportNotRun(test, $"oracle dump {label}.bin (run a study tool)");
            return null;
        }
        return File.ReadAllBytes(path);
    }

    /// <summary>Path of the .json beside the dump <paramref name="label"/>.</summary>
    public static string? JsonPath(string label) => Path(label) is { } p ? System.IO.Path.ChangeExtension(p, ".json") : null;

    /// <summary>
    /// The folder <paramref name="name"/> under the oracle dumps (a set of files another tool wrote: <paramref name="madeBy"/>), or null (after
    /// reporting NOT RUN) when it is missing.
    /// </summary>
    public static string? Folder(string name, string madeBy, string test)
    {
        var path = Root() is { } root ? System.IO.Path.Combine(root, name) : null;
        if (path is null || !Directory.Exists(path))
        {
            GameFiles.ReportNotRun(test, $"oracle folder {name} ({madeBy})");
            return null;
        }
        return path;
    }

    private static string? Path(string label)
    {
        var path = Root() is { } root ? System.IO.Path.Combine(root, label + ".bin") : null;
        return path is not null && File.Exists(path) ? path : null;
    }

    private static string? Root()
    {
        var dir = Environment.GetEnvironmentVariable("WW_ORACLE_DIR");
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); string.IsNullOrWhiteSpace(dir) && d is not null; d = d.Parent)
        {
            var cfg = System.IO.Path.Combine(d.FullName, "local", "rewrite-oracle-dir.txt");
            dir = File.Exists(cfg) ? File.ReadAllText(cfg).Trim() : null;
        }
        return string.IsNullOrWhiteSpace(dir) ? null : dir;
    }
}

/// <summary>
/// A "chase" dump of dump_game_tables.py: blocks read behind the pointers of an earlier dump, with the pointer of each block
/// (the heap addresses of that one run; only used to follow links between dumps, never compared).
/// </summary>
// new: replaces nothing in the original; test support (study section 3.1, oracle tests)
internal sealed class OracleBlocks
{
    private readonly byte[] _bytes;
    private readonly List<(uint Pointer, int Start, int Length)> _blocks = [];

    private OracleBlocks(byte[] bytes, System.Text.Json.JsonElement json)
    {
        _bytes = bytes;
        var pointers = json.GetProperty("pointers").EnumerateArray().Select(p => Convert.ToUInt32(p.GetString(), 16)).ToList();
        var sizes = json.GetProperty("block_sizes").EnumerateArray().Select(s => s.GetInt32()).ToList();
        var start = 0;
        for (var i = 0; i < pointers.Count; i++)
        {
            _blocks.Add((pointers[i], start, sizes[i]));
            start += sizes[i];
        }
    }

    /// <summary>The chase dump <paramref name="label"/>, or null (after reporting NOT RUN) when it is missing.</summary>
    public static OracleBlocks? Read(string label, string test)
    {
        var bytes = OracleDumps.Read(label, test);
        if (bytes is null)
        {
            return null;
        }
        var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(OracleDumps.JsonPath(label)!)).RootElement.Clone();
        return new OracleBlocks(bytes, json);
    }

    /// <summary>Number of blocks.</summary>
    public int Count => _blocks.Count;

    /// <summary>The block that was read behind <paramref name="pointer"/>, or null when no block belongs to it.</summary>
    public byte[]? Behind(uint pointer)
    {
        foreach (var (p, start, length) in _blocks)
        {
            if (p == pointer)
            {
                return _bytes.AsSpan(start, length).ToArray();
            }
        }
        return null;
    }

    /// <summary>The pointers in dump order.</summary>
    public IEnumerable<uint> Pointers => _blocks.Select(b => b.Pointer);
}
