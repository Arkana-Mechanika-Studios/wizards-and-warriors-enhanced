using System.Diagnostics;

namespace WW.Host.Tests;

/// <summary>Starts a host program built next to the tests and returns its last output line (the combined hash line).</summary>
// new: replaces nothing in the original; shared by the host tests (moved out of SameHashOnBothHostsTests)
internal static class HostProcess
{
    /// <summary>Runs <paramref name="host"/> (a dll in the test's folder) with SDL's dummy video driver if asked; fails the test on a non-zero exit or after <see cref="TimeLimit"/>.</summary>
    public static string Run(string host, bool dummyVideo, params string[] arguments) => Output(host, dummyVideo, arguments).Split('\n')[^1];

    /// <summary>
    /// As <see cref="Run"/>, but the whole output (the walk's report lines). A start that Windows failed before the program ran (exit
    /// <see cref="DllInitFailed"/> with no output: seen under memory pressure in full gates) is logged and started once more; any other exit is the test's.
    /// </summary>
    public static string Output(string host, bool dummyVideo, params string[] arguments)
    {
        var (code, output, error) = Start(host, dummyVideo, arguments);
        if (code == DllInitFailed && output.Length == 0)
        {
            // new: Tools 2: STATUS_DLL_INIT_FAILED comes from the loader (a DLL's start under low memory or desktop heap), before any line of ours ran
            // xunit does not show a test's console: the line is also kept in host-retries.log beside the tests (the build folder)
            var line = $"HostProcess: {host} exited with 0xC0000142 (STATUS_DLL_INIT_FAILED) before it ran; started once more ({DateTime.Now:yyyy-MM-dd HH:mm:ss})";
            Console.WriteLine(line);
            lock (RetryLog)
            {
                File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "host-retries.log"), line + Environment.NewLine);
            }
            Thread.Sleep(RetryPause);
            (code, output, error) = Start(host, dummyVideo, arguments);
        }
        Assert.True(code == 0, $"{host} exited with {code}: {error}");
        return output;
    }

    /// <summary>As <see cref="Output"/>, but any exit is the caller's: its code and the whole output (a replay that refuses or differs exits 3).</summary>
    public static (int Code, string Output) Exited(string host, bool dummyVideo, params string[] arguments)
    {
        var (code, output, _) = Start(host, dummyVideo, arguments);
        return (code, output);
    }

    // one start of the host: its exit code and its output (trimmed) and error streams
    private static (int Code, string Output, string Error) Start(string host, bool dummyVideo, string[] arguments)
    {
        var info = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = AppContext.BaseDirectory };
        info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, host));
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }
        if (dummyVideo)
        {
            info.Environment["SDL_VIDEODRIVER"] = "dummy";
        }
        using var process = Process.Start(info)!;
        var error = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(TimeLimit))
        {
            process.Kill(entireProcessTree: true); // our own child: started just above
            Assert.Fail($"{host} did not finish within {TimeLimit.TotalSeconds} s");
        }
        process.WaitForExit(); // the output streams are complete only after this
        return (process.ExitCode, output.Result.Trim(), error.Result);
    }

    /// <summary>The exit code of a process whose DLL failed to start (NTSTATUS 0xC0000142, STATUS_DLL_INIT_FAILED).</summary>
    public const int DllInitFailed = unchecked((int)0xC0000142);

    /// <summary>Longest run of one host program.</summary>
    private static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(3);

    // the wait before the one new start: the pressure that failed the first start a moment to ease
    private static readonly TimeSpan RetryPause = TimeSpan.FromSeconds(2);

    // one writer at a time to host-retries.log (the host tests run side by side)
    private static readonly object RetryLog = new();
}
