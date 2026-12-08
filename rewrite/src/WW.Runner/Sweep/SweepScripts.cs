using WW.Core.Screens;
using WW.Core.Events;

namespace WW.Runner.Sweep;

/// <summary>
/// The event scripts' sweep: in each level every trigger with code is armed and its watched world state changed the way its mode fires on, then frames run so
/// the event chain executes its routine; exceptions and the instructions the chain could not do (<c>WalkEvents.NotDone</c>) are the rows.
/// </summary>
// new: the headless host's sweep; the entry points are the triggers' routines (ExecuteEventCode_ runs them from ProcessEventQueue_)
internal static class SweepScripts
{
    private const int Frames = 25;

    /// <summary>Sweeps every level's triggers.</summary>
    public static void Run(SweepContext sweep)
    {
        foreach (var (spoke, entry) in SweepLevels.Entries())
        {
            if (entry != 0)
            {
                continue;
            }
            var s = spoke;
            sweep.Guard("script", $"level {s}", () => Level(sweep, s));
            GC.Collect();
        }
    }

    // fires each trigger (or just those of <only>) in turn in one game; a trigger that throws is a row and the level starts again from the next one (the chain's state after a throw is not trusted)
    internal static void Level(SweepContext sweep, int spoke, IReadOnlyList<int>? only = null)
    {
        var first = 1;
        var (fired, total, skipped) = (0, 0, 0);
        while (true)
        {
            var game = new Runner.Walk.WalkGame(sweep.Start(spoke), TownGates.Place(spoke, 0, default));
            var play = new SweepInput(game);
            play.Frames(10);
            if (game.World.Events is not { } events)
            {
                sweep.Log.Add("script", $"level {spoke}", "NOTE", "the level has no event data");
                return;
            }
            var triggers = events.World.Triggers;
            total = triggers.Length - 1;
            var stopped = false;
            for (var i = first; i < triggers.Length && !stopped; i++)
            {
                var trigger = triggers[i];
                if (only is not null && !only.Contains(i))
                {
                    continue;
                }
                if (trigger.Code == 0 || trigger.Data.All(d => d == 0))
                {
                    skipped += trigger.Code == 0 ? 0 : 1;   // a routine with no parameters at all is an empty declaration: its text and object numbers are 0
                    continue;
                }
                var seen = events.NotDone.Count;
                try
                {
                    var wanted = (byte)(trigger.Mode == 2 ? 0 : 1);
                    trigger.Armed = 0x3F;
                    trigger.LastSeen = (byte)(1 - wanted);
                    events.World.States[trigger.WatchedState] = wanted;
                    play.Frames(Frames);
                    fired++;
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    sweep.Log.Add("script", $"level {spoke} trigger {i}", "EXCEPTION",
                        $"{SweepContext.Describe(e)} [code {trigger.Code} watches state {trigger.WatchedState} mode {trigger.Mode} armed before: data {string.Join(",", trigger.Data.Take(6))}]");
                    first = i + 1;
                    stopped = true;
                }
                foreach (var undone in events.NotDone.Skip(seen))
                {
                    sweep.Log.Add("script", $"level {spoke} trigger {i}", "UNDONE", $"opcode {undone.Opcode} operands {string.Join(",", undone.Operands)}");
                }
            }
            if (!stopped)
            {
                break;
            }
            GC.Collect();
        }
        sweep.Log.Add("script", $"level {spoke}", "NOTE", $"{fired} of {total} triggers fired without a throw; {skipped} with no parameters skipped");
    }
}
