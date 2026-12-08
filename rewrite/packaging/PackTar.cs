// new: the Linux release's tarball, packed on Windows with Unix modes (package.ps1); run as a .NET 10 file-based program:
//     dotnet run packaging/PackTar.cs -- <stage folder> <out .tar.gz> [--exec NAME]... [--need NAME]...
// It writes <out> with the stage folder as its one top folder (every file 0644, every folder and each --exec file 0755, owner root), then reads the
// tarball back and checks it, as package.ps1's start check cannot run a Linux program on Windows: each --need file is there, each --exec file is
// executable, each ELF file in it (the program, libSDL3.so.0) is a 64-bit little-endian x86-64 one, and each script starts with "#!" and has no CR.
// Darklands Restoration packs its Linux release with tar on a Linux runner; here the tarball is written by .NET's TarWriter instead (no tar, Python or
// Linux needed), the modes set explicitly rather than taken from a file system that has none. Exit 0: packed and checked; 1: a check failed; 2: usage.
using System.Formats.Tar;
using System.IO.Compression;

if (args.Length < 2)
{
    Console.Error.WriteLine("usage: PackTar.cs <stage folder> <out .tar.gz> [--exec NAME]... [--need NAME]...");
    return 2;
}
var stage = Path.GetFullPath(args[0]);
var output = Path.GetFullPath(args[1]);
var executables = Named(args, "--exec");
var needed = Named(args, "--need").Concat(executables).Distinct().ToList();
var top = Path.GetFileName(Path.TrimEndingDirectorySeparator(stage));
const UnixFileMode Plain = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
const UnixFileMode Runnable = Plain | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

// pack: the folders first, then the files, each in ordinal order of its path (the same stage gives the same entries)
using (var file = File.Create(output))
using (var gzip = new GZipStream(file, CompressionLevel.SmallestSize))
using (var tar = new TarWriter(gzip, TarEntryFormat.Pax))
{
    var folders = Directory.EnumerateDirectories(stage, "*", SearchOption.AllDirectories).Select(Relative).Prepend("").Order(StringComparer.Ordinal);
    foreach (var folder in folders)
    {
        tar.WriteEntry(Owned(new PaxTarEntry(TarEntryType.Directory, Entry(folder) + "/"), Runnable, Directory.GetLastWriteTimeUtc(Path.Combine(stage, folder))));
    }
    foreach (var relative in Directory.EnumerateFiles(stage, "*", SearchOption.AllDirectories).Select(Relative).Order(StringComparer.Ordinal))
    {
        var full = Path.Combine(stage, relative);
        using var data = File.OpenRead(full);
        var entry = Owned(new PaxTarEntry(TarEntryType.RegularFile, Entry(relative)), executables.Contains(Unix(relative)) ? Runnable : Plain, File.GetLastWriteTimeUtc(full));
        entry.DataStream = data;
        tar.WriteEntry(entry);
    }
}

// check: read the tarball back
var problems = new List<string>();
var modes = new Dictionary<string, UnixFileMode>(StringComparer.Ordinal);
var heads = new Dictionary<string, byte[]>(StringComparer.Ordinal);
using (var file = File.OpenRead(output))
using (var gzip = new GZipStream(file, CompressionMode.Decompress))
using (var tar = new TarReader(gzip))
{
    while (tar.GetNextEntry() is { } entry)
    {
        if (entry.EntryType != TarEntryType.RegularFile || !entry.Name.StartsWith(top + "/", StringComparison.Ordinal))
        {
            continue;
        }
        var name = entry.Name[(top.Length + 1)..];
        modes[name] = entry.Mode;
        using var head = new MemoryStream();
        if (entry.DataStream is { } stream)
        {
            var buffer = new byte[4096];
            var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            head.Write(buffer, 0, read);
        }
        heads[name] = head.ToArray();
    }
}
foreach (var name in needed.Where(n => !modes.ContainsKey(n)))
{
    problems.Add($"{name} is not in the tarball");
}
foreach (var name in executables.Where(modes.ContainsKey))
{
    if ((modes[name] & UnixFileMode.UserExecute) == 0 || (modes[name] & UnixFileMode.OtherExecute) == 0)
    {
        problems.Add($"{name} is not executable (mode {Convert.ToString((int)modes[name], 8)})");
    }
    var bytes = heads[name];
    if (bytes.Length >= 2 && bytes[0] == '#' && bytes[1] == '!')
    {
        if (Array.IndexOf(bytes, (byte)'\r') >= 0)
        {
            problems.Add($"{name} is a script with CR line ends (it would not run)");
        }
    }
    else if (!IsElf(bytes))
    {
        problems.Add($"{name} is executable but neither a script nor an ELF program");
    }
}
foreach (var (name, bytes) in heads.Where(h => IsElf(h.Value)))
{
    // ELF header: class 2 = 64-bit (byte 4), data 1 = little endian (byte 5), machine 0x3E = x86-64 (bytes 18-19)
    if (bytes.Length < 20 || bytes[4] != 2 || bytes[5] != 1 || BitConverter.ToUInt16(bytes, 18) != 0x3E)
    {
        problems.Add($"{name} is an ELF file but not 64-bit x86-64");
    }
}
foreach (var problem in problems)
{
    Console.Error.WriteLine("tarball: " + problem);
}
if (problems.Count > 0)
{
    return 1;
}
Console.WriteLine($"tarball: {modes.Count} files; executable: {string.Join(", ", executables)}; ELF x86-64: {string.Join(", ", heads.Where(h => IsElf(h.Value)).Select(h => h.Key))}");
return 0;

// the stage's relative path with '/'
string Relative(string full) => Unix(Path.GetRelativePath(stage, full));

string Unix(string path) => path.Replace('\\', '/');

// an entry's name under the top folder
string Entry(string relative) => relative.Length == 0 ? top : top + "/" + Unix(relative);

static T Owned<T>(T entry, UnixFileMode mode, DateTime written) where T : PosixTarEntry
{
    entry.Mode = mode;
    entry.Uid = 0;
    entry.Gid = 0;
    entry.UserName = "root";
    entry.GroupName = "root";
    entry.ModificationTime = written;
    return entry;
}

static bool IsElf(byte[] bytes) => bytes.Length >= 4 && bytes[0] == 0x7F && bytes[1] == 'E' && bytes[2] == 'L' && bytes[3] == 'F';

static HashSet<string> Named(string[] args, string flag) =>
    [.. args.Select((a, i) => (a, i)).Where(p => p.a == flag && p.i + 1 < args.Length).Select(p => args[p.i + 1].Replace('\\', '/'))];
