using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk: a game works on copies of its start's members' records and event tables (part 10's question 2), so two games built from one
/// start run alike, even when the first one's talk writes the party's records (the Traveler's SETPARTYREG) and its events set world states.
/// </summary>
// new: the walk's check of StartCopy
public sealed class WalkStartCopyTests
{
    private const int Traveler = 18;
    private const uint CreatureTag = 0x20000000;

    // the Traveler's talk with an answer, the frames' hashes combined
    private static ulong Run(WalkStart start)
    {
        var game = new WalkGame(start);
        var pick = WalkAttachmentsAndEffectsTests.PickOf(game, CreatureTag | Traveler);
        ulong combined = 0;
        for (uint n = 0; n < 900; n++)
        {
            // the answer is a click on its line (was the answer key)
            var input = n == 700 ? InterfaceClicks.Answer(n, 33, 0) : new FrameInput(n, 33, (ushort)(n == 30 ? WalkButtons.Use : WalkButtons.None), 0, 0, n == 30 ? pick : -1);
            combined = combined * 31 + game.Frame(input).StateHash;
        }
        return combined;
    }

    /// <summary>Two games from one start give the same frames' hashes, and the start's records are as loaded after both.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TwoGamesFromOneStartRunAlike()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } loaded)
        {
            return;
        }
        var start = LevelLoader.Placed(loaded, [242021f, 4000f, 73730f, 512f]);
        var before = start.Game.Members.Select(m => (m.Record.HitPoints, m.Record.Gold, string.Join(",", m.Record.QuestFlags))).ToArray();
        var states = start.Game.Events!.WorldStates.ToArray();
        var first = Run(start);
        Assert.Equal(first, Run(start));
        Assert.Equal(before, start.Game.Members.Select(m => (m.Record.HitPoints, m.Record.Gold, string.Join(",", m.Record.QuestFlags))).ToArray());
        Assert.Equal(states, start.Game.Events.WorldStates);
    }
}
