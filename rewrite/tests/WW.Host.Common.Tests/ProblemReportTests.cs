using System.IO.Compression;
using WW.Recording;

namespace WW.Host.Common.Tests;

/// <summary>
/// The problem report's host side (rewrite/public/the project's design notes): the run's log, the zip a report is, what it leaves out, and the crash's offer.
/// </summary>
// new: tests of the run log and the report's packing (after Darklands Restoration's report tests)
[Collection("console")]
public sealed class ProblemReportTests
{
    private static string Temp() => Directory.CreateTempSubdirectory("ww-report-").FullName;

    /// <summary>A run's log holds what the program printed and a crash's exception, and only the newest few logs are kept.</summary>
    [Fact]
    public void TheRunLogHoldsTheConsoleAndTheCrashAndKeepsTheNewest()
    {
        var folder = Path.Combine(Temp(), "logs");
        Directory.CreateDirectory(folder);
        foreach (var day in Enumerable.Range(1, 7))
        {
            File.WriteAllText(Path.Combine(folder, $"ww-2026010{day}-120000.log"), "old " + day);
        }
        string path;
        var (output, error) = (Console.Out, Console.Error);
        using (var log = RunLog.Start(folder, "test program")!)
        {
            path = log.Path;
            Console.WriteLine("the program says hello");
            log.Crash(new InvalidOperationException("the crash's words"));
            Assert.True(log.Crashed);
        }
        Assert.Same(output, Console.Out);
        Assert.Same(error, Console.Error);
        var text = File.ReadAllText(path);
        Assert.Contains("test program", text);
        Assert.Contains("the program says hello", text);
        Assert.Contains("CRASH: System.InvalidOperationException: the crash's words", text);
        var kept = RunLog.Logs(folder);
        Assert.Equal(RunLog.Keep, kept.Count);
        Assert.Equal(path, kept[0]);
        Assert.DoesNotContain(kept, f => f.EndsWith("ww-20260101-120000.log", StringComparison.Ordinal));
    }

    /// <summary>The zip holds the report, the logs of the last two runs, the settings, the saved game written last, the picture and the recording; the user's name is not in any text.</summary>
    [Fact]
    public void TheReportHoldsWhatItShouldAndNoUserName()
    {
        var home = Temp();
        var settings = Path.Combine(home, "settings.json");
        // a game folder under the player's own profile folder (built, not written out: the public export refuses profile paths in the sources)
        var profileGames = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Games").Replace(@"\", @"\\");
        File.WriteAllText(settings, $"{{ \"paths\": {{ \"gameFolder\": \"{profileGames}\" }} }}");
        var logs = Path.Combine(home, "logs");
        Directory.CreateDirectory(logs);
        foreach (var name in new[] { "ww-20261101-100000.log", "ww-20261102-100000.log", "ww-20261103-100000.log" })
        {
            File.WriteAllText(Path.Combine(logs, name), $"log of {name} by {Environment.UserName}\nCRASH: System.Exception: boom\n   at somewhere");
        }
        var saves = Path.Combine(home, "saves");
        Directory.CreateDirectory(saves);
        File.WriteAllBytes(Path.Combine(saves, "game01.sav"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(saves, "game02.sav"), [4, 5, 6, 7]);
        File.SetLastWriteTimeUtc(Path.Combine(saves, "game01.sav"), DateTime.UtcNow.AddDays(-1));

        var path = ReportPacker.Pack(new ReportInput(settings, "you asked for it in the game (Ctrl-F12)", [137, 80, 78, 71], [9, 9, 9], "since the program started: 5 frames"));

        Assert.Equal(Path.Combine(home, "reports"), Path.GetDirectoryName(path));
        using var zip = ZipFile.OpenRead(path);
        var names = zip.Entries.Select(e => e.FullName).Order().ToList();
        Assert.Equal(["logs/ww-20261102-100000.log", "logs/ww-20261103-100000.log", "recording/recording.wwrec", "report.txt", "saves/newest/game02.sav", "screenshot.png", "settings/settings.json"], names);
        string Text(string name) => new StreamReader(zip.GetEntry(name)!.Open()).ReadToEnd();
        var report = Text("report.txt");
        Assert.Contains(ProductVersion.Text, report);
        Assert.Contains("you asked for it in the game (Ctrl-F12)", report);
        Assert.Contains("CRASH: System.Exception: boom", report);
        Assert.Contains("recording: since the program started: 5 frames", report);
        Assert.Contains("rules: the newest save Classic; new games Fixed", report);    // the game's rules (a save that is no save: Classic), the settings' for new games
        var other = Path.Combine(Temp(), "settings.json");                              // another home: no report of the same second beside the first
        File.WriteAllText(other, "{}");
        var played = ReportPacker.Pack(new ReportInput(other, "in a game", [], [], "none", Rules: "Classic, with 1.1.18c on"));
        using (var second = ZipFile.OpenRead(played))
        {
            Assert.Contains("rules: this game Classic, with 1.1.18c on; new games Fixed", new StreamReader(second.GetEntry("report.txt")!.Open()).ReadToEnd());
        }
        foreach (var name in names.Where(n => n.EndsWith(".log", StringComparison.Ordinal) || n is "report.txt" or "settings/settings.json"))
        {
            Assert.DoesNotContain(Environment.UserName, Text(name), StringComparison.OrdinalIgnoreCase);
        }
        Assert.Contains("<user>", Text("settings/settings.json"));
    }

    /// <summary>Only the newest ten reports are kept.</summary>
    [Fact]
    public void OnlyTheNewestReportsAreKept()
    {
        var home = Temp();
        var settings = Path.Combine(home, "settings.json");
        Directory.CreateDirectory(Path.Combine(home, "reports"));
        foreach (var day in Enumerable.Range(10, 12))
        {
            File.WriteAllText(Path.Combine(home, "reports", $"ww-report-202601{day}-100000.zip"), "x");
        }
        var path = ReportPacker.Pack(new ReportInput(settings, "test", null, null, "none"));
        var kept = Directory.GetFiles(Path.Combine(home, "reports"), "ww-report-*.zip");
        Assert.Equal(ReportPacker.Keep, kept.Length);
        Assert.Contains(path, kept);
    }

    /// <summary>A name under three letters is not taken out (it would mangle every text); the profile folder goes before the name.</summary>
    [Fact]
    public void TheScrubTakesOutTheNameAndTheProfileFolder()
    {
        // a made-up profile folder (any folder serves: the scrub is given it)
        var text = @"D:\Home\Annabel\AppData\Roaming and D:/Home/Annabel/x by Annabel on BIGBOX; ab is kept";
        var scrubbed = ReportPacker.Scrub.Text(text, "Annabel", @"D:\Home\Annabel", "BIGBOX");
        Assert.Equal(@"<user-profile>\AppData\Roaming and <user-profile>/x by <user> on <machine>; ab is kept", scrubbed);
        Assert.Equal("ab is kept", ReportPacker.Scrub.Text("ab is kept", "ab", "", ""));
    }

    /// <summary>
    /// After a hang (the runner's time limit) the launcher's line says plainly that the game got stuck in a turn and was stopped after the limit's seconds,
    /// that the link makes a report with the recording and that Play starts the program afresh; any other error keeps the crash's line. The fresh start runs
    /// the same program with the same arguments, the launcher's --setup left out, the entry assembly first under the dotnet host.
    /// </summary>
    [Fact]
    public void AfterAHangTheLauncherSaysTheGameGotStuckAndPlayStartsAfresh()
    {
        var hang = MenuHost.CrashProblem(new TimeoutException("the game did not finish frame 414 within 10000 ms"));
        Assert.Equal("The game got stuck in a turn and was stopped after 10 seconds. The link below makes a problem report with the session's recording. "
            + "Play starts the program afresh.", hang);
        Assert.True(MenuHost.IsHang(new TimeoutException()));
        Assert.False(MenuHost.IsHang(new Runner.GameThreadException(new TimeoutException())));
        Assert.DoesNotContain("stuck", MenuHost.CrashProblem(new Runner.GameThreadException(new InvalidOperationException("x"))));
        var exe = MenuHost.Afresh(@"C:\WW\WizardsAndWarriors.exe", @"C:\WW\WizardsAndWarriors.dll", ["--setup", "--game", @"D:\W W"]);
        Assert.Equal(@"C:\WW\WizardsAndWarriors.exe", exe.FileName);
        Assert.Equal(["--game", @"D:\W W"], exe.ArgumentList);
        var hosted = MenuHost.Afresh("/usr/bin/dotnet", "/opt/ww/WizardsAndWarriors.dll", ["--no-sound"]);
        Assert.Equal(["/opt/ww/WizardsAndWarriors.dll", "--no-sound"], hosted.ArgumentList);
    }

    /// <summary>After a crash the launcher comes back with the error named, and the report it makes holds the crash's recording where there is one.</summary>
    [Fact]
    public void AfterACrashTheLauncherReportHoldsTheCrashRecording()
    {
        Assert.Contains("InvalidOperationException: it broke", MenuHost.CrashProblem(new InvalidOperationException("it broke")));
        Assert.Contains("makes a problem report", MenuHost.CrashProblem(new InvalidOperationException("it broke")));
        var home = Temp();
        var settings = Path.Combine(home, "settings.json");
        var crash = ReportMaker.CrashRecordingPath(settings);
        Directory.CreateDirectory(Path.GetDirectoryName(crash)!);
        File.WriteAllBytes(crash, [7, 7, 7]);
        Environment.SetEnvironmentVariable("WW_NO_OPEN", "1");
        var line = ReportMaker.MakeFromLauncher(settings);
        Assert.StartsWith("Report saved: reports", line);
        using var zip = ZipFile.OpenRead(Assert.Single(Directory.GetFiles(Path.Combine(home, "reports"))));
        Assert.NotNull(zip.GetEntry("recording/recording.wwrec"));
        using var reader = new StreamReader(zip.GetEntry("report.txt")!.Open());
        var report = reader.ReadToEnd();
        Assert.StartsWith($"Deep7 {ProductVersion.Text} (commit ", report);
        Assert.Contains("the recording of the last crash", report);
    }
}

/// <summary>The tests that redirect the console run one at a time.</summary>
[CollectionDefinition("console", DisableParallelization = true)]
public sealed class ConsoleCollection;
