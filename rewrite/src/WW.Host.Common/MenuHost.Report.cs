using WW.Recording;

namespace WW.Host.Common;

// new: the host's problem report: the input recording of the session and Ctrl-F12 (rewrite/public/the project's design notes)
internal sealed partial class MenuHost
{
    // the session's input recording: every walk's frames, the clock's values and the player's folder's answers since the program started
    private readonly SessionRecorder _recorder = new(ProductVersion.Text, ProductVersion.Commit);

    /// <summary>The settings of the walk now as the recording keeps them: without the folders' places.</summary>
    private string RecordedSettings() => GameSettingsJson.ToJson(GameSettingsJson.WithoutPaths(_settings));

    // the recording begins the walk's run of frames with the settings it plays and notes the packs it plays
    private void WalkBegan(Runner.Walk.WalkGame game)
    {
        _recorder.WalkBegan(RecordedSettings(), game.ShowsLoading);
        NotePacks(game.Files);
    }

    /// <summary>
    /// A scripted run (<c>--report-at N</c>) makes the report after N frames of a walk, as Ctrl-F12 would (no box: nobody is there to close it); <c>tN</c> after N turns
    /// of the host's loop outside the walk.
    /// </summary>
    public (uint At, bool Turns)? ReportAt { get; init; }

    // Ctrl-F12: the report is packed, and the window says where it is (a box: the game waits for it)
    private void MakeReport()
    {
        var picture = Surface()?.Screenshot();
        if (picture is null)
        {
            Say("report: no picture to attach yet (nothing is drawn)");
        }
        NotePacks(_session?.Game.Files);
        var line = ReportMaker.MakeInGame(_settingsPath, _recorder, picture is { } shot ? PngWriter.Encode(shot.Width, shot.Height, shot.Rgba) : null, _run,
            _session?.Game.RulesLine);
        Console.WriteLine("report: " + line);
        if (ReportAt is null)
        {
            _backend.ShowMessage(_window, "Problem report", line);
        }
        _window.ForgetInput();
        _session?.Resumed();
        _turnClock.Restart();
    }

    /// <summary>The run failed: its recording is kept beside the logs, for the report the launcher offers.</summary>
    public void KeepCrashRecording()
    {
        NotePacks(_session?.Game.Files);
        try
        {
            SafeFile.Write(ReportMaker.CrashRecordingPath(_settingsPath), _recorder.Snapshot().ToBytes());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("report: the crash's recording was not kept: " + e.Message);
        }
    }
}
