using System.Globalization;
using WW.Runner.Assets;

namespace WW.Recording.Marks;

/// <summary>
/// Runs a report's recording to a glitch mark's frame: the walk is played again as recorded and stops after the frame the mark names, with the game as it was
/// when the player marked it; the combined hash of the walk there must be the mark's. A host that draws (the SDL host's software renderer) then asks what is under
/// each of the mark's points and writes the picture.
/// </summary>
// new: not in the original; the replay of a problem report stops at a mark
public static class MarkReplay
{
    /// <summary>The frame reached, and whether the replay's game is the marked one (the same combined hash).</summary>
    /// <param name="Frame">The replay stopped at the mark's frame; dispose it to release the game's thread.</param>
    /// <param name="Mark">The mark.</param>
    /// <param name="SameGame">The walk's combined hash at the frame is the mark's.</param>
    /// <param name="Message">What happened, in a line.</param>
    // new: not in the original; a report replayed to a mark
    public sealed record Reached(ReachedFrame Frame, GlitchMark Mark, bool SameGame, string Message) : IDisposable
    {
        /// <inheritdoc/>
        public void Dispose() => Frame.Dispose();
    }

    /// <summary>Plays <paramref name="recording"/> to mark number <paramref name="number"/> of <paramref name="marks"/>.</summary>
    public static Reached Run(SessionRecording recording, IReadOnlyList<GlitchMark> marks, IGameFiles files, int number)
    {
        var mark = marks.FirstOrDefault(m => m.Number == number) ?? throw new ArgumentException($"the report holds no mark {number} (it holds {string.Join(", ", marks.Select(m => m.Number))})");
        var reached = ReportReplay.Reach(recording, files, mark.Walk, mark.Frame);
        if (!reached.Reached)
        {
            // a mark made outside a walk (the front end, a movie, the town): the recording holds no frame of it, its screen's name, picture and facts are the record
            return new Reached(reached, mark, false, mark.Walk == 0
                ? $"mark {number} was made outside a walk ({mark.Screen}); the recording holds no frame of it: read its screen, picture and element facts in the report"
                : reached.Result.Message);
        }
        var hash = reached.Result.Hash.ToString("X16", CultureInfo.InvariantCulture);
        var same = hash == mark.Hash;
        return new Reached(reached, mark, same, same
            ? $"mark {number}: frame {mark.Frame} of walk {mark.Walk} reached; the game is the marked one (hash {hash})"
            : $"mark {number}: frame {mark.Frame} of walk {mark.Walk} reached, but its hash {hash} is not the mark's {mark.Hash}");
    }
}
