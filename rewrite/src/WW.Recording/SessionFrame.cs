using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Replay;
using WW.Runner.Walk;

namespace WW.Recording;

/// <summary>A recorded session's replay (<see cref="SessionReplay"/>) played from its fixture to a frame: the game there and that frame's output.</summary>
// new: no original counterpart; a viewing aid's half (the host draws the frame: WW.Host.Common ReplayPictures)
public static class SessionFrame
{
    /// <summary>Plays the session in <paramref name="folder"/> from <paramref name="save"/> to <paramref name="frame"/>.</summary>
    public static (WalkGame Game, FrameOutput Output, int Played) Play(string folder, byte[] save, IGameFiles files, int frame)
    {
        bool Has(string name) => File.Exists(Path.Combine(folder, name));
        string[] Lines(string name) => File.ReadAllLines(Path.Combine(folder, name));
        var session = RecordedSession.Parse(Lines(RecordedSession.TraceFileIn(Has)), Lines(RecordedSession.ScriptFile), Lines(RecordedSession.LogFileIn(Has)));
        var screens = RecordedScreens.Load(name => Has(name) ? Lines(name) : null);
        var replay = SessionReplay.FromSave(session, save, files, null, screens, new MemorySaveFolder(new Dictionary<int, byte[]> { [0] = save }, DateTime.Now));
        replay.Mouse = RecordedMouse.Parse(Has(RecordedMouse.File) ? Lines(RecordedMouse.File) : null);
        replay.Run(frame, stopWhenAllDiffer: false);
        return (replay.Game, replay.LastOutput, replay.Played);
    }
}
