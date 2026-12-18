using System.Globalization;
using System.Text;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Recording;

/// <summary>What a replay of a recording found.</summary>
/// <param name="Same">Every checkpoint held: the replay's frames came out as the recorded ones.</param>
/// <param name="Complete">The whole tape was played (not stopped by a difference, a failure or a start it cannot make).</param>
/// <param name="Frames">The frames played, over every walk.</param>
/// <param name="Walks">The walks played.</param>
/// <param name="Hash">The combined hash of the last walk's outputs when the replay ended.</param>
/// <param name="Message">What happened, in a line.</param>
/// <param name="Failure">The game's own exception where it failed during the replay (a crash reproduced), else empty.</param>
// new: not in the original; the result of replaying a problem report's recording
public sealed record ReplayResult(bool Same, bool Complete, long Frames, int Walks, ulong Hash, string Message, string Failure = "");

/// <summary>A replay stopped at a frame (<see cref="ReportReplay.Reach"/>): what it found and, where it got there, the game as that frame left it.</summary>
/// <param name="Result">What the replay found (<see cref="ReplayResult.Complete"/> is false: it stopped at the frame, or earlier).</param>
/// <param name="Game">The walk's game at the frame, or null where the replay did not get there.</param>
/// <param name="Output">The frame's output (its scene is valid until the game plays another frame).</param>
/// <param name="Runner">The game's thread, kept alive for the host to read the game; disposed with this.</param>
// new: not in the original; the state a glitch mark's replay hands to a host that draws it
public sealed record ReachedFrame(ReplayResult Result, WalkGame? Game, WW.HostApi.FrameOutput Output, GameRunner? Runner) : IDisposable
{
    /// <summary>The replay got to the frame asked for.</summary>
    public bool Reached => Game is not null;

    /// <inheritdoc/>
    public void Dispose() => Runner?.Dispose();
}

/// <summary>
/// Plays an input recording again: each walk is made from its start save by the same program flow, over the recorded folder and clock, the settings and
/// the host actions are applied where they were, the frames are given as recorded, and every checkpoint compares the hash of the outputs with the recorded one.
/// A game that fails where it failed in the recording is the finding (the crash reproduced). The headless host runs it (<c>--replay-report</c>).
/// </summary>
// new: not in the original; after Darklands Restoration's GameReplay (the user's own code, GPL-3): rewrite/PROVENANCE.md
public static class ReportReplay
{
    /// <summary>
    /// Plays <paramref name="recording"/> over the game files <paramref name="files"/>; with <paramref name="creatureChecks"/>, every scene of every walk is checked
    /// (<see cref="WalkGame.CreatureDrawProblems"/>) and what is wrong is added to it.
    /// </summary>
    public static ReplayResult Run(SessionRecording recording, IGameFiles files, List<string>? creatureChecks = null)
    {
        using var reached = Go(recording, files, null, creatureChecks);
        return reached.Result;
    }

    /// <summary>
    /// Plays <paramref name="recording"/> to the frame <paramref name="frame"/> of walk <paramref name="walk"/> (both counted from 1, as a glitch mark names them) and
    /// stops there with the game as that frame left it; the result's <c>Message</c> says where it stopped if it did not get there.
    /// </summary>
    public static ReachedFrame Reach(SessionRecording recording, IGameFiles files, int walk, long frame) => Go(recording, files, (walk, frame));

    // the replay, to its end or to a frame; the runner of a walk stopped at stays alive in the result
    private static ReachedFrame Go(SessionRecording recording, IGameFiles files, (int Walk, long Frame)? stopAt, List<string>? creatureChecks = null)
    {
        var entries = TapeReader.Read(TapeWriter.Unpack(recording.Tape)).ToList();
        var clock = new ReplayClock(entries.OfType<ClockEntry>().Select(e => e.Value));
        var nows = entries.OfType<NowEntry>().Select(e => e.Ticks).ToList();
        var folder = new ReplayPlayerFolder(recording.Files, new Queue<long>(nows));
        var flow = new ProgramFlow(files, folder, clock.Next, null);
        var played = new Played { Checks = creatureChecks };
        var kept = false;
        var clocksRecorded = 0;
        try
        {
            foreach (var entry in entries)
            {
                clocksRecorded += entry is ClockEntry ? 1 : 0;
                if (entry is WalkStartEntry { Save.Length: > 0 } start && clock.Pending(clocksRecorded) > 1)
                {
                    // the clock values the host's own screens took before this walk (a new game's town, left for a load) are not the walk's: its start took the last ones
                    clock.Skip(clock.Pending(clocksRecorded) - ClocksAStartTakes(recording, files, nows, start));
                }
                if (Play(entry, recording, flow, played) is { } stop)
                {
                    return new ReachedFrame(stop, null, default, null);
                }
                if (stopAt is { } at && entry is FrameEntry && played.Walks == at.Walk && played.WalkFrames == at.Frame)
                {
                    kept = true;
                    return new ReachedFrame(played.Result(complete: false, same: true, $"stopped at frame {at.Frame} of walk {at.Walk}"), played.Game, played.LastOutput, played.Runner);
                }
            }
        }
        catch (GameThreadException e)
        {
            return new ReachedFrame(played.Result(complete: false, same: true, $"the game failed at frame {played.WalkFrames} of walk {played.Walks}: {e.InnerException?.GetType().Name}: {e.InnerException?.Message}",
                failure: e.InnerException?.ToString() ?? e.ToString()), null, default, null);
        }
        catch (ReplayDivergedException e)
        {
            return new ReachedFrame(played.Result(complete: false, same: false, $"the replay differs from the recording at frame {played.WalkFrames} of walk {played.Walks}: {e.Message}"), null, default, null);
        }
        finally
        {
            if (!kept)
            {
                played.Runner?.Dispose();
            }
        }
        var ended = stopAt is { } missed ? $"the recording ends before frame {missed.Frame} of walk {missed.Walk}" : null;
        return new ReachedFrame(played.Result(complete: stopAt is null, same: stopAt is null, ended ?? (recording.Header.NotReplayable.Length > 0
            ? $"played to the end; the recording also holds a walk a replay cannot start ({recording.Header.NotReplayable})" : "played to the end; every checkpoint held")), null, default, null);
    }

    // one entry; a result when the replay stops here
    private static ReplayResult? Play(TapeEntry entry, SessionRecording recording, ProgramFlow flow, Played played)
    {
        switch (entry)
        {
            case WalkStartEntry start when start.Save.Length == 0:
                return played.Result(complete: false, same: true, "stopped at a walk the replay cannot start: " +
                    (recording.Header.NotReplayable.Length > 0 ? recording.Header.NotReplayable : "no start save"));
            case WalkStartEntry start:
                played.Runner?.Dispose();
                flow.Settings = SettingsOf(recording, start.Settings);
                flow.StartFromSave(recording.Files[start.Save]);
                played.Begin(flow.Walk!, start.ShowsLoading);
                return null;
            case FrameEntry frame:
                played.Frame(frame.Input);
                return null;
            case NoteEntry note:
                Note(note.Text, recording, flow, played);
                return null;
            case CheckpointEntry check when !played.Holds(check):
                return played.Result(complete: false, same: false, string.Create(CultureInfo.InvariantCulture,
                    $"the replay differs from the recording at frame {played.WalkFrames} of walk {played.Walks} (checkpoint at {check.Frames}: recorded {check.Hash:X16}, replayed {played.Combined:X16})"));
            default:
                return null;
        }
    }

    // how many clock values the program flow takes to start the walk from its save (the generator's seed, the town's): a start made aside, on a copy of the
    // recorded folder, with a clock that only counts
    private static int ClocksAStartTakes(SessionRecording recording, IGameFiles files, IReadOnlyList<long> nows, WalkStartEntry start)
    {
        var taken = 0;
        var aside = new ProgramFlow(files, new ReplayPlayerFolder(recording.Files, new Queue<long>(nows)), () => (uint)++taken, null) { Settings = SettingsOf(recording, start.Settings) };
        aside.StartFromSave(recording.Files[start.Save]);
        return taken;
    }

    // a host action between frames, as the host did it
    private static void Note(string text, SessionRecording recording, ProgramFlow flow, Played played)
    {
        var game = played.Game;
        if (text.StartsWith("settings:", StringComparison.Ordinal))
        {
            flow.Settings = SettingsOf(recording, text["settings:".Length..]);
            if (game is not null)
            {
                flow.Settings.ApplyTo(game);
            }
        }
        else if (text.StartsWith("rules:", StringComparison.Ordinal) && WW.Core.RuleSets.RulePresets.Parse(text["rules:".Length..]) is { } preset)
        {
            game?.SwitchRules(preset);                          // the settings' "Rules for this game": the copy, the new slot and the load, as the host did them
        }
        else if (text == "options-closed")
        {
            game?.OptionsClosed();
        }
        else if (text is "save-screen" or "load-screen")
        {
            game?.OpenSaveLoadScreen(restore: text == "load-screen");
        }
        else if (text == "walk-ended")
        {
            played.Runner?.Dispose();
            played.Runner = null;
            flow.WalkEnded();
        }
    }

    private static GameSettings SettingsOf(SessionRecording recording, string file) =>
        GameSettingsJson.FromJson(Encoding.UTF8.GetString(recording.Files[file]), out _);

    // the recorded clock values, given in their order; before a walk's start, those the host's own screens took (not replayed) are skipped
    // new: not in the original; the replay's clock
    private sealed class ReplayClock(IEnumerable<uint> values)
    {
        private readonly Queue<uint> _values = new(values);
        private int _given;

        // the next recorded value
        public uint Next()
        {
            if (_values.Count == 0)
            {
                throw new ReplayDivergedException("the game asked for the clock more often than the recording did");
            }
            _given++;
            return _values.Dequeue();
        }

        // the values recorded so far (of the first recordedSoFar) that no replayed step has taken
        public int Pending(int recordedSoFar) => recordedSoFar - _given;

        // skips the next count values (none when count is not above 0)
        public void Skip(int count)
        {
            for (var i = 0; i < count && _values.Count > 0; i++)
            {
                _ = Next();
            }
        }
    }

    // the walk being played: its game, its runner, the frames so far and the hash of their outputs
    // new: not in the original; the replay's state
    private sealed class Played
    {
        public GameRunner? Runner { get; set; }

        public WW.HostApi.FrameOutput LastOutput { get; private set; }

        public WalkGame? Game { get; private set; }

        // the creature checks' list, given to every walk's game (null: none)
        public List<string>? Checks { get; init; }

        public int Walks { get; private set; }

        public long TotalFrames { get; private set; }

        public long WalkFrames { get; private set; }

        public ulong Combined { get; private set; } = FrameHasher.CombinedStart;

        // the combined hash before the last frame played
        private ulong _combinedBefore = FrameHasher.CombinedStart;

        // the checkpoint holds: its frames and hash are the walk's now, or, for the checkpoint a crash's recording ends with (noted where the walk stood while
        // the frame being played failed, that frame's input already on the tape), the walk's before its last frame
        public bool Holds(CheckpointEntry check) =>
            (check.Frames == WalkFrames && check.Hash == Combined) || (check.Frames == WalkFrames - 1 && check.Hash == _combinedBefore);

        public void Begin(WalkGame game, bool showsLoading)
        {
            game.ShowsLoading = showsLoading;
            game.CreatureDrawProblems = Checks;
            (Game, Runner, Walks, WalkFrames, Combined) = (game, new GameRunner(game.Main), Walks + 1, 0, FrameHasher.CombinedStart);
        }

        public void Frame(WW.HostApi.FrameInput input)
        {
            var output = LastOutput = (Runner ?? throw new ReplayDivergedException("a frame with no walk")).Advance(input);
            _combinedBefore = Combined;
            Combined = FrameHasher.Combine(Combined, FrameHasher.Hash(output));
            (WalkFrames, TotalFrames) = (WalkFrames + 1, TotalFrames + 1);
        }

        public ReplayResult Result(bool complete, bool same, string message, string failure = "") =>
            new(same, complete, TotalFrames, Walks, Combined, message, failure);
    }
}
