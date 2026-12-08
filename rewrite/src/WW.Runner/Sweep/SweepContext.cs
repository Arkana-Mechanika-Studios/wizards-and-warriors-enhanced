using System.Reflection;
using WW.Content.Saves;
using WW.Core;
using WW.Runner.Assets;
using WW.Runner.Replay;
using WW.Runner.Walk;

namespace WW.Runner.Sweep;

/// <summary>What every area of the sweep shares: the game's files, the save the party comes from, the log, and the listener of the methods reached.</summary>
// new: the sweep's shared state; no original counterpart
internal sealed class SweepContext(IGameFiles files, byte[] saveBytes, byte[]? roster, SweepLog log, Func<string, string, bool> reached)
{
    private readonly HashSet<string> _standIns = [];

    /// <summary>The game's folder as the runner's files.</summary>
    public IGameFiles Files { get; } = files;

    /// <summary>The town's roster (four members) the buildings are visited with, null where the host has none.</summary>
    public byte[]? Roster { get; } = roster;

    /// <summary>The ground where the party stands on entering the test level, found once.</summary>
    public Vec3? Ground { get; set; }

    /// <summary>The save whose party every level is entered with.</summary>
    public SaveGame Base { get; } = SaveGameReader.Parse(saveBytes);

    /// <summary>The log.</summary>
    public SweepLog Log { get; } = log;

    /// <summary>The ordinary frame's length in milliseconds.</summary>
    public const uint FrameMs = 33;

    /// <summary>Runs one item (false when it threw): an exception is a row (type, message, the top frames), a normal end is "ok"; then the stand-in methods reached for the first time are rows.</summary>
    public bool Guard(string area, string item, Action body)
    {
        var ok = true;
        try
        {
            body();
            Log.Add(area, item, "ok");
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.Add(area, item, "EXCEPTION", Describe(e));
            ok = false;
        }
        ReportStandIns(area, item);
        return ok;
    }

    /// <summary>The stand-in methods the runtime compiled since the last call, as rows (a method is compiled once, so its first item owns it).</summary>
    public void ReportStandIns(string area, string item)
    {
        foreach (var name in StandInCount.Names(reached).Where(_standIns.Add))
        {
            Log.Add(area, item, "STANDIN", name);
        }
    }

    /// <summary>An exception as one line: its type and message and the first four frames of its stack.</summary>
    public static string Describe(Exception e)
    {
        var inner = e is TargetInvocationException or AggregateException && e.InnerException is { } deeper ? deeper : e;
        var frames = (inner.StackTrace ?? "").Split('\n').Take(4).Select(l => l.Trim().Replace("   at ", "")).Select(Short);
        return $"{inner.GetType().Name}: {inner.Message} @ {string.Join(" < ", frames)}";
    }

    private static string Short(string frame) => frame.Split(" in ")[0].Replace("WW.Core.", "").Replace("WW.Runner.", "").Replace("WW.Content.", "");

    /// <summary>The level's starting segment in the game's folder, null where the folder has none (the level is built from its lists).</summary>
    public LevelSegment? SegmentOf(int spoke) => Files.Exists(NewGameWorld.SegmentFile(spoke)) ? SegmentReader.Parse(Files.Read(NewGameWorld.SegmentFile(spoke))) : null;

    /// <summary>The walk start of the base party entering level <paramref name="spoke"/> as from the town.</summary>
    public WalkStart Start(int spoke)
    {
        var save = Base with { Spoke = spoke, Segment = SegmentOf(spoke) };
        var start = LevelLoader.Load(save, Files);
        return start with { Game = start.Game with { Members = [.. start.Game.Members.Select(m => m.FromTown())], RestoredFromSave = false } };
    }
}
