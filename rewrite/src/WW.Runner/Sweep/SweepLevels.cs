using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Sweep;

/// <summary>
/// The levels' sweep: every level the game ships (spokes 0 to 12), each entry the gate table has, the party set down there, idle frames and then a walk
/// forward; exceptions, the game's own fault list and the stand-in methods reached are the rows.
/// </summary>
// new: the headless host's sweep; no original counterpart. The entries are TownGates.Place's
internal static class SweepLevels
{
    private const int Spokes = 13, IdleFrames = 90, WalkFrames = 150;

    /// <summary>The entries a level has: 0 to 2 for level 0, 0 and 1 for level 3, one for the rest.</summary>
    public static IEnumerable<(int Spoke, int Entry)> Entries() =>
        Enumerable.Range(0, Spokes).SelectMany(s => EntriesOf(s).Select(e => (s, e)));

    private static int[] EntriesOf(int spoke) => spoke switch { 0 => new[] { 0, 1, 2 }, 3 => new[] { 0, 1 }, _ => new[] { 0 } };

    /// <summary>Sweeps every level and entry.</summary>
    public static void Run(SweepContext sweep)
    {
        foreach (var (spoke, entry) in Entries())
        {
            var item = $"level {spoke} entry {entry}";
            sweep.Guard("level", item, () => Visit(sweep, spoke, entry));
            GC.Collect();
        }
    }

    // loads the level, enters at the entry, idles, walks; the game's fault lists are read at the end
    private static void Visit(SweepContext sweep, int spoke, int entry)
    {
        var start = sweep.Start(spoke);
        var place = TownGates.Place(spoke, entry, new EntryPlace(0, 0, 0, 0));
        var game = new WalkGame(start, place);
        if (game.TownAsked.Count > 0)
        {
            sweep.Log.Add("level", $"level {spoke} entry {entry}", "NOTE", string.Join("; ", game.TownAsked));
        }
        uint n = 0;
        for (var i = 0; i < IdleFrames; i++)
        {
            game.Frame(new FrameInput(n++, SweepContext.FrameMs, 0, 0, 0, -1));
        }
        for (var i = 0; i < WalkFrames; i++)
        {
            game.Frame(new FrameInput(n++, SweepContext.FrameMs, (ushort)(WalkButtons.Forward | (i % 40 < 8 ? WalkButtons.TurnRight : 0)), 0, 0, -1));
        }
        foreach (var fault in game.World.Npcs.Faults)
        {
            sweep.Log.Add("level", $"level {spoke} entry {entry}", "FAULT", $"npc {fault.Npc}: {fault.Fault}");
        }
    }
}
