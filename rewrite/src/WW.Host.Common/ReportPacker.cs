using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using WW.Runner.Menus;

namespace WW.Host.Common;

/// <summary>What a problem report is made from (the host gives what it has; the rest is read from the program's folder).</summary>
/// <param name="SettingsPath">The settings file (the logs, the reports and the saves are beside it).</param>
/// <param name="Why">What made the report: the player's key, the launcher, a crash.</param>
/// <param name="Screenshot">The last picture as a PNG, or null.</param>
/// <param name="Recording">The input recording (<c>recording.wwrec</c>'s bytes), or null; <paramref name="RecordingNote"/> says what it holds.</param>
/// <param name="RecordingNote">One line about the recording (or why there is none).</param>
/// <param name="Marks">The glitch marks the player made in this run (<c>marks.json</c> and their pictures go in the zip), or null.</param>
/// <param name="Rules">The rules of the game being played ("Fixed", "Classic, with 1.1.18c on"), or null where no game is played (the newest save's are given).</param>
// new: not in the original; a problem report's contents (rewrite/public/the project's design notes)
internal sealed record ReportInput(string SettingsPath, string Why, byte[]? Screenshot, byte[]? Recording, string RecordingNote, WW.Recording.Marks.MarkBook? Marks = null,
    string? Rules = null);

/// <summary>
/// Packs a problem report into one zip beside the program, <c>reports\ww-report-DATE-TIME.zip</c> (the newest <see cref="Keep"/> are kept): the logs of this
/// run and the one before, the settings, the saved game last written, the last picture, the input recording, and a text with the version and the system's
/// basics. The user name and the user-profile folder are replaced by <c>&lt;user&gt;</c> in every text. Nothing is sent: the player attaches the zip to a
/// GitHub issue.
/// </summary>
// new: not in the original; after Darklands Restoration's problem report (the user's own code, GPL-3): rewrite/PROVENANCE.md
internal static class ReportPacker
{
    /// <summary>How many report zips are kept.</summary>
    public const int Keep = 10;

    /// <summary>A file over this size is left out of the zip (and the report says so).</summary>
    public const long FileLimit = 20L * 1024 * 1024;

    /// <summary>Where the issues are reported.</summary>
    public const string IssuesAddress = "https://github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/issues/new";

    /// <summary>The reports' folder beside a settings file.</summary>
    public static string FolderBeside(string settingsPath) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath)) ?? ".", "reports");

    /// <summary>Makes the report; returns the zip's path.</summary>
    public static string Pack(ReportInput input)
    {
        var folder = FolderBeside(input.SettingsPath);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, $"ww-report-{DateTime.Now:yyyyMMdd-HHmmss}.zip");
        var left = new List<string>();
        var names = new List<string>();
        // the zip is packed aside and moved into place whole, so a crash or a kill while packing leaves no torn report to send (original-register.md 8.22)
        var aside = path + SafeFile.TempSuffix;
        File.Delete(aside);
        using (var zip = ZipFile.Open(aside, ZipArchiveMode.Create))
        {
            if (input.Recording is { } recording)
            {
                Add(zip, "recording/" + WW.Recording.SessionRecording.FileName, recording, names);
            }
            if (input.Screenshot is { } picture)
            {
                Add(zip, "screenshot.png", picture, names);
            }
            if (input.Marks is { Count: > 0 } marks)
            {
                // the notes are the player's own words: the user name and profile folder are taken out of them as of every text
                Add(zip, WW.Recording.Marks.GlitchMark.FileName, Encoding.UTF8.GetBytes(Scrub.Text(Encoding.UTF8.GetString(WW.Recording.Marks.GlitchMark.ToJson(marks.Marks)))), names);
                foreach (var (name, markPicture) in marks.Files.OrderBy(f => f.Key, StringComparer.Ordinal))
                {
                    Add(zip, "marks/" + name, markPicture, names);
                }
            }
            foreach (var log in RunLog.Logs(RunLog.FolderBeside(input.SettingsPath)).Take(2))
            {
                AddFile(zip, "logs/" + Path.GetFileName(log), log, names, left, text: true);
            }
            AddFile(zip, "settings/settings.json", input.SettingsPath, names, left, text: true);
            if (NewestSave(input.SettingsPath) is { } save)
            {
                AddFile(zip, "saves/newest/" + Path.GetFileName(save), save, names, left, text: false);
            }
            Add(zip, "report.txt", Encoding.UTF8.GetBytes(Scrub.Text(Describe(input, names, left))), names);
        }
        File.Move(aside, path, overwrite: true);
        Prune(folder, path);
        return path;
    }

    // the report's text: the version, the system's basics, why, the crash's lines, the files, what was left out
    private static string Describe(ReportInput input, List<string> files, List<string> left)
    {
        var text = new StringBuilder();
        text.AppendLine(ProductVersion.Line + " (commit " + ProductVersion.Commit + ")");
        text.AppendLine("made: " + DateTime.UtcNow.ToString("u") + " (UTC), because " + input.Why);
        text.AppendLine($"system: {RuntimeInformation.OSDescription}; {RuntimeInformation.OSArchitecture}; {RuntimeInformation.FrameworkDescription}; {Environment.ProcessorCount} processors; "
            + $"{GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024 * 1024)} MB of memory");
        text.AppendLine("game program: " + GameProgram(input.SettingsPath));
        text.AppendLine("recording: " + input.RecordingNote);
        text.AppendLine("rules: " + RulesLine(input));
        text.AppendLine("glitch marks: " + (input.Marks?.Count ?? 0));
        foreach (var mark in input.Marks?.Marks ?? [])
        {
            text.AppendLine($"  mark {mark.Number}: walk {mark.Walk}, frame {mark.Frame}: {mark.Note}");
        }
        if (CrashLines(input.SettingsPath) is { Length: > 0 } crash)
        {
            text.AppendLine().AppendLine("the last crash in the newest log:").AppendLine(crash);
        }
        text.AppendLine().AppendLine("files in this zip:");
        files.ForEach(f => text.AppendLine("  " + f));
        left.ForEach(f => text.AppendLine("left out: " + f));
        return text.ToString();
    }

    // the game program's size and checksum (which game files the player has), or "not found"
    private static string GameProgram(string settingsPath)
    {
        try
        {
            var settings = SettingsFile.Read(settingsPath);
            var game = WW.Launcher.GameFolders.GameFolderIn(settings.Paths.GameFolder, LauncherHost.Probes);
            var exe = game is null ? null : Path.Combine(game, WW.Launcher.GameFolders.RequiredFiles[0]);
            return exe is not null && File.Exists(exe) ? $"{WW.Launcher.GameFolders.RequiredFiles[0]}, {new FileInfo(exe).Length} bytes, sha256 {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(exe)))}" : "not found";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "not readable";
        }
    }

    // the lines of the newest log from its last "CRASH:" on (at most 40)
    private static string CrashLines(string settingsPath)
    {
        foreach (var log in RunLog.Logs(RunLog.FolderBeside(settingsPath)).Take(1))
        {
            var lines = ReadShared(log).Split('\n');
            var at = Array.FindLastIndex(lines, l => l.StartsWith("CRASH:", StringComparison.Ordinal));
            return at < 0 ? "" : string.Join('\n', lines.Skip(at).Take(40)).TrimEnd();
        }
        return "";
    }

    // the game's rules (the game played, else the newest save's record) and the rules of new games (the settings')
    private static string RulesLine(ReportInput input)
    {
        var game = input.Rules is { } played ? $"this game {played}"
            : NewestSave(input.SettingsPath) is { } save ? $"the newest save {Runner.Walk.WalkGame.RulesOfSave(File.ReadAllBytes(save))}" : "no game";
        return $"{game}; new games {Runner.Menus.SettingRows.PresetName(SettingsFile.Read(input.SettingsPath).Rules)}";
    }

    // the saved game written last in the saves folder (the settings' folder, else the default beside the settings)
    private static string? NewestSave(string settingsPath)
    {
        var saves = SettingsFile.Read(settingsPath).Paths.SaveFolder is { Length: > 0 } own ? own : SettingsFile.DefaultSaveFolder(settingsPath);
        return Directory.Exists(saves) ? Directory.EnumerateFiles(saves, "game*.sav").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() : null;
    }

    private static void AddFile(ZipArchive zip, string name, string path, List<string> names, List<string> left, bool text)
    {
        try
        {
            if (!File.Exists(path))
            {
                return;
            }
            if (new FileInfo(path).Length > FileLimit)
            {
                left.Add($"{name} (over {FileLimit / (1024 * 1024)} MB)");
                return;
            }
            Add(zip, name, text ? Encoding.UTF8.GetBytes(Scrub.Text(ReadShared(path))) : File.ReadAllBytes(path), names);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            left.Add($"{name} (could not be read)");
        }
    }

    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static void Add(ZipArchive zip, string name, byte[] bytes, List<string> names)
    {
        using var stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
        stream.Write(bytes);
        names.Add($"{name} ({bytes.Length} bytes)");
    }

    // the oldest reports go, keeping the newest Keep
    private static void Prune(string folder, string current)
    {
        foreach (var old in Directory.EnumerateFiles(folder, "ww-report-*.zip").Where(f => f != current).OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).Skip(Keep - 1))
        {
            try
            {
                File.Delete(old);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // a report in use stays
            }
        }
    }

    /// <summary>The user's name and profile folder, taken out of a text.</summary>
    // new: not in the original; the report text's privacy scrub
    internal static class Scrub
    {
        /// <summary>The text with the user name and the user-profile folder replaced by <c>&lt;user&gt;</c>.</summary>
        public static string Text(string text) => Text(text, Environment.UserName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.MachineName);

        /// <summary>The text with <paramref name="profile"/> and then <paramref name="user"/> and <paramref name="machine"/> replaced (a name under three letters is left: it would mangle the text).</summary>
        public static string Text(string text, string user, string profile, string machine)
        {
            var result = text;
            foreach (var (secret, instead) in new[] { (profile, "<user-profile>"), (user, "<user>"), (machine, "<machine>") })
            {
                if (secret.Length >= 3)
                {
                    result = result.Replace(secret, instead, StringComparison.OrdinalIgnoreCase).Replace(secret.Replace('\\', '/'), instead, StringComparison.OrdinalIgnoreCase);
                }
            }
            return result;
        }
    }
}
