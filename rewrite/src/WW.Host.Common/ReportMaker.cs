using System.Diagnostics;
using WW.Recording;

namespace WW.Host.Common;

/// <summary>
/// A problem report made and shown: <see cref="ReportPacker"/> packs the zip, the folder is opened, and the line for the player says where the zip is and what
/// to do with it. Nothing is sent: the player attaches the zip to a GitHub issue (rewrite/public/the project's design notes).
/// </summary>
// new: not in the original; after Darklands Restoration's report action (the user's own code, GPL-3): rewrite/PROVENANCE.md
internal static class ReportMaker
{
    /// <summary>Where a crash's recording is kept for the report the launcher makes after it (beside the logs).</summary>
    public static string CrashRecordingPath(string settingsPath) => Path.Combine(RunLog.FolderBeside(settingsPath), "session", "last-crash-" + SessionRecording.FileName);

    /// <summary>
    /// Makes the report of the running program (Ctrl-F12): its recording as it is now and the last picture; returns the line to show the player.
    /// </summary>
    /// <param name="settingsPath">The settings file (the reports and the pending marks are beside it).</param>
    /// <param name="recorder">The run's recording.</param>
    /// <param name="screenshot">The last picture as a PNG, or null.</param>
    /// <param name="run">The run's name (<see cref="PendingMarks.NewRun"/>): the pending marks of other runs are told by it in their notes.</param>
    /// <param name="rules">The rules of the game being played, or null where none is.</param>
    public static string MakeInGame(string settingsPath, SessionRecorder recorder, byte[]? screenshot, string run, string? rules) =>
        Make(new ReportInput(settingsPath, "you asked for it in the game (Ctrl-F12)", screenshot, recorder.Snapshot().ToBytes(), recorder.Describe(), Rules: rules), run);

    /// <summary>
    /// The launcher's report: the logs of the last runs and the settings, with the recording of the last crash if there was one; the glitch marks waiting on disk are
    /// in it (those of the crashed run among them).
    /// </summary>
    public static string MakeFromLauncher(string settingsPath)
    {
        var crash = CrashRecordingPath(settingsPath);
        var recording = File.Exists(crash) ? File.ReadAllBytes(crash) : null;
        return Make(new ReportInput(settingsPath, "you asked for it on the launcher", null, recording,
            recording is null ? "none (made on the launcher: no game was played in this run)" : "the recording of the last crash"));
    }

    /// <summary>
    /// Packs the report, opens its folder, and says where it is; a failure is said too (never thrown: the program goes on). The glitch marks waiting on disk
    /// (<see cref="PendingMarks"/>) go in it, and are removed once the zip is written; <paramref name="run"/> names the run whose recording the report holds (null: all).
    /// </summary>
    public static string Make(ReportInput input, string? run = null)
    {
        try
        {
            var pending = input.Marks is null ? PendingMarks.Collect(input.SettingsPath, run) : null;
            input = input with { Marks = input.Marks ?? pending?.Book };
            var path = ReportPacker.Pack(input);
            pending?.Remove();
            Console.WriteLine($"report: {path}");
            Show(path);
            return $"Report saved: {Path.GetRelativePath(Path.GetDirectoryName(Path.GetFullPath(input.SettingsPath)) ?? ".", path)} (beside the program). "
                + $"It holds {input.Marks?.Count ?? 0} glitch mark(s). Nothing is sent. Review the zip before sharing. Report problems at github.com/Arkana-Mechanika-Studios/wizards-and-warriors-enhanced/issues.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine("report: not made: " + e.Message);
            return "The report could not be made: " + e.Message;
        }
    }

    // the zip shown in its folder (Windows' explorer); not where a script or a dummy video driver runs
    private static void Show(string zip)
    {
        if (!OperatingSystem.IsWindows() || Environment.GetEnvironmentVariable("WW_NO_OPEN") is { Length: > 0 } || LauncherHost.NoLauncher(_ => null, []))
        {
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{zip}\"") { UseShellExecute = true });
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Console.WriteLine("report: the folder could not be opened: " + e.Message);
        }
    }
}
