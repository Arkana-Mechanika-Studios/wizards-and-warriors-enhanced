using System.IO.Compression;

namespace WW.Host.Common.Packs;

/// <summary>
/// A pack's files, from a folder or a zip of one: their paths from the pack's top (with '/'), and their bytes. A zip holds the pack's files at its root, or
/// one folder that holds them (a zip of the folder). Read whole when opened: a manifest and a list of names; the content is read by name when it is used.
/// </summary>
// new: not in the original
public sealed class PackFiles
{
    private readonly string _path;
    private readonly string _top;           // a zip's folder that holds the pack ("name/"), or ""

    private PackFiles(string path, string top, IReadOnlyList<string> files)
    {
        _path = path;
        _top = top;
        Files = files;
    }

    /// <summary>The pack's files, paths from its top with '/', in order.</summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>Whether the pack is a zip.</summary>
    public bool IsZip => File.Exists(_path);

    /// <summary>
    /// The files of the pack at <paramref name="path"/> (a folder or a <c>.zip</c>); null with the reason when it is neither, or the zip cannot be read.
    /// </summary>
    public static PackFiles? Open(string path, out string? problem)
    {
        problem = null;
        try
        {
            if (Directory.Exists(path))
            {
                var files = Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                    .Select(f => Path.GetRelativePath(path, f).Replace('\\', '/')).Order(StringComparer.OrdinalIgnoreCase).ToList();
                return new PackFiles(path, "", files);
            }
            if (File.Exists(path) && path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var zip = ZipFile.OpenRead(path);
                var names = zip.Entries.Where(e => e.Name.Length > 0).Select(e => e.FullName.Replace('\\', '/')).ToList();
                var top = Top(names);
                return new PackFiles(path, top, [.. names.Select(n => n[top.Length..]).Order(StringComparer.OrdinalIgnoreCase)]);
            }
            problem = $"{path} is neither a folder nor a .zip";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            problem = $"{path} cannot be read ({e.Message})";
        }
        return null;
    }

    // the one folder a zip's files are all in when no manifest is at its root ("name/"), else ""
    private static string Top(IReadOnlyList<string> names)
    {
        bool AtRoot(string n) => !n.Contains('/');
        if (names.Count == 0 || names.Any(AtRoot))
        {
            return "";
        }
        var first = names[0][..(names[0].IndexOf('/') + 1)];
        return names.All(n => n.StartsWith(first, StringComparison.Ordinal)) ? first : "";
    }

    /// <summary>Whether the pack holds a file (its path from the top, case ignored).</summary>
    public bool Has(string file) => Files.Any(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase));

    /// <summary>The bytes of a file of the pack (its path from the top).</summary>
    public byte[] Read(string file) => Read(file, int.MaxValue);

    /// <summary>The first <paramref name="count"/> bytes of a file of the pack (fewer when it is shorter): a picture's head, read without the rest.</summary>
    public byte[] Read(string file, int count)
    {
        var name = Files.First(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase));
        if (!IsZip)
        {
            if (count == int.MaxValue)
            {
                return File.ReadAllBytes(Path.Combine(_path, name));
            }
            using var head = File.OpenRead(Path.Combine(_path, name));
            return Start(head, count);
        }
        using var zip = ZipFile.OpenRead(_path);
        using var stream = zip.Entries.First(e => e.FullName.Replace('\\', '/') == _top + name).Open();
        return Start(stream, count);
    }

    /// <summary>
    /// A file of the pack as a stream that seeks (a movie, read a frame at a time): a folder pack's file read as it is used; a zip's entry, which cannot seek,
    /// read whole into memory, freed when the stream is closed.
    /// </summary>
    public Stream OpenRead(string file) => IsZip ? new MemoryStream(Read(file), writable: false)
        : File.OpenRead(Path.Combine(_path, Files.First(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase))));

    /// <summary>
    /// The SHA-256 of the pack's content, lower-case hex: each file's path from the top, its length and its bytes, in the paths' ordinal order. The same pack
    /// as a folder or a zip (of its files or of its folder) has the same hash; a recording names its packs by it.
    /// </summary>
    public string Sha256()
    {
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        using var zip = IsZip ? ZipFile.OpenRead(_path) : null;
        var buffer = new byte[81920];
        foreach (var name in Files.Order(StringComparer.Ordinal))
        {
            var entry = zip?.Entries.First(e => e.FullName.Replace('\\', '/') == _top + name);
            using var stream = entry is null ? File.OpenRead(Path.Combine(_path, name)) : entry.Open();
            hash.AppendData(System.Text.Encoding.UTF8.GetBytes($"{name}\0{entry?.Length ?? stream.Length}\0"));
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                hash.AppendData(buffer, 0, read);
            }
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    // a stream's first bytes, at most count
    private static byte[] Start(Stream stream, int count)
    {
        using var bytes = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while (bytes.Length < count && (read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, count - bytes.Length))) > 0)
        {
            bytes.Write(buffer, 0, read);
        }
        return bytes.ToArray();
    }
}
