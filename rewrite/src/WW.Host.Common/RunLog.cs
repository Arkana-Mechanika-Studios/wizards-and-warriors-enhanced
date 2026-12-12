using System.Runtime.InteropServices;
using System.Text;

namespace WW.Host.Common;

/// <summary>
/// The log of one run, beside the settings (<c>logs\ww-DATE-TIME.log</c>): everything the program prints to the console and to the error stream, and the
/// exception of a crash; the newest <see cref="Keep"/> logs are kept. A problem report packs the newest two (rewrite/public/the project's design notes).
/// </summary>
// new: not in the original; after Darklands Restoration's RunLog (the user's own code, GPL-3): rewrite/PROVENANCE.md
internal sealed class RunLog : IDisposable
{
    /// <summary>How many logs are kept.</summary>
    public const int Keep = 5;

    private readonly StreamWriter _file;
    private readonly TextWriter _out, _error;
    private readonly Lock _gate = new();

    private RunLog(string path, StreamWriter file)
    {
        Path = path;
        _file = file;
        (_out, _error) = (Console.Out, Console.Error);
        Console.SetOut(new Tee(_out, this));
        Console.SetError(new Tee(_error, this));
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Crash(e.ExceptionObject as Exception ?? new InvalidOperationException(e.ExceptionObject?.ToString()));
    }

    /// <summary>The run's log file.</summary>
    public string Path { get; }

    /// <summary>The end of the name of a log's side file: what still showed English with a language pack (beside <c>ww-DATE-TIME.log</c>).</summary>
    public const string UntranslatedSuffix = ".untranslated.txt";

    /// <summary>This run's side file of what still showed English with a language pack.</summary>
    public string UntranslatedPath => System.IO.Path.ChangeExtension(Path, null) + UntranslatedSuffix;

    /// <summary>The folder of the logs beside a settings file.</summary>
    public static string FolderBeside(string settingsPath) => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(settingsPath)) ?? ".", "logs");

    /// <summary>Starts this run's log in <paramref name="folder"/> and sends the console's output to it too; null where the folder cannot be written (the run goes on without).</summary>
    public static RunLog? Start(string folder, string programLine)
    {
        try
        {
            Directory.CreateDirectory(folder);
            var path = System.IO.Path.Combine(folder, $"ww-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            var file = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite), new UTF8Encoding(false)) { AutoFlush = true };
            Prune(folder, path);
            var log = new RunLog(path, file);
            Console.WriteLine($"{programLine}; {RuntimeInformation.OSDescription}; {RuntimeInformation.FrameworkDescription}");
            return log;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The logs in a folder, newest first.</summary>
    public static IReadOnlyList<string> Logs(string folder) =>
        Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder, "ww-*.log").OrderByDescending(f => System.IO.Path.GetFileName(f), StringComparer.Ordinal)] : [];

    /// <summary>Writes a crash's exception to the log (and the error stream).</summary>
    public void Crash(Exception exception)
    {
        Crashed = true;
        Console.Error.WriteLine("CRASH: " + exception);
    }

    /// <summary>The run stopped with an exception.</summary>
    public bool Crashed { get; private set; }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_gate)
        {
            Console.SetOut(_out);
            Console.SetError(_error);
            _file.Dispose();
        }
    }

    // the oldest logs go, keeping the newest Keep (this run's included)
    private static void Prune(string folder, string current)
    {
        foreach (var old in Logs(folder).Where(f => f != current).Skip(Keep - 1))
        {
            try
            {
                File.Delete(old);
                File.Delete(System.IO.Path.ChangeExtension(old, null) + UntranslatedSuffix);     // its side file goes with it (none: nothing happens)
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // a log in use stays
            }
        }
    }

    private void Line(string text)
    {
        lock (_gate)
        {
            try
            {
                _file.Write(text);
            }
            catch (ObjectDisposedException)
            {
                // the log is closed: the console still shows it
            }
        }
    }

    // a writer that gives everything to the console's own writer and to the log
    // new: not in the original; the console writer that also writes the log
    private sealed class Tee(TextWriter console, RunLog log) : TextWriter
    {
        public override Encoding Encoding => console.Encoding;

        public override void Write(char value)
        {
            console.Write(value);
            log.Line(value.ToString());
        }

        public override void Write(string? value)
        {
            console.Write(value);
            log.Line(value ?? "");
        }

        public override void WriteLine(string? value)
        {
            console.WriteLine(value);
            log.Line((value ?? "") + Environment.NewLine);
        }

        public override void Flush() => console.Flush();
    }
}
