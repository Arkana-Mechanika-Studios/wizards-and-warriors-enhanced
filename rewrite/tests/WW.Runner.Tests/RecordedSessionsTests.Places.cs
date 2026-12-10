using WW.Core.RuleSets;
using WW.Runner.Replay;

namespace WW.Runner.Tests;

/// <summary>
/// The sessions recorded at places players reported: scripted sessions of the original (no user) replayed from their fixtures, so
/// the product does there what the original does.
/// </summary>
public sealed partial class RecordedSessionsTests
{
    // G19 "the Boogre prison sticks do not work" (no user: the project's study files replayed by the original from the fixture made-fix3b-g19s,
    // a save the product's save maker wrote: the party on the Ogre level's pit floor, member 0 carrying two Worm Sticks, item 179): the use ball, the scroll
    // shows the Worm Stick; a click on the stone socket W3 (object 353, tag 0x08000161, switch 3, key 179) at the view's right: the member turns to it and
    // puts the stick in, the switch sets state 6,27 and its double door opens (T74)
    private const string SocketSession = "g19-sockets-20261209", SocketFixture = "made-fix3b-g19s";
    private const int SocketFrames = 546, SocketState = 27;

    // the columns a session from a save the save maker wrote holds: the creature and object hashes differ from the load on (mon at frame 1, obj at frame
    // 25) and the camera on the first two frames; UNCERTAIN why: the made save's records are not the original's own
    private static readonly string[] MadeSaveColumns = ["seed", "nmon", "pc", "clk", "gs", "rdy", "tgt", "efx"];

    // G20 and 8.19b "ships jam beside Talrik's vessel; a ship stranded" (no user: the project's study files replayed by the original from the
    // fixture made-runs4-shipj, the original's own save after it sailed the Ship O' The Sea (slot 19) into the shallows 11,400 from the Marooned Shipwreck
    // (slot 24), member 0 at the wheel): back, a turn left, forward, a turn right, forward; the ship does not move or turn: its footprint already cuts into
    // the wreck's (RotObj_MoveCollide_, RotObj_RotateCollide_ refuse every step and turn), so it is held there for good. The product frees such a ship in
    // both modes (8.19b-ships: a soft lock, the party cannot go ashore either); the recording stays as the original's evidence, replayed whole with that
    // fix turned off, and CaughtShipTests shows Classic and Fixed sailing off
    private const string JammedSession = "g20-ship-jammed-20261209", JammedFixture = "made-runs4-shipj";
    private const int JammedFrames = 987, JammedDumps = 11;

    /// <summary>A Worm Stick put in a Boogre pit socket by the use ball and a click: the pick, the member's order and the switch's state as the original's.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductPutsAWormStickInAPitSocket()
    {
        if (SessionReplayTests.Load(SocketSession, SocketFixture) is not { } loaded || SessionReplayTests.ScreenTurns(SocketSession) is not { } turns)
        {
            return;
        }
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = SessionReplayTests.Mouse(SocketSession) };
        var results = replay.Run(int.MaxValue, stopWhenAllDiffer: false);
        Assert.Equal(SocketFrames, replay.Played);
        var failures = results.Where(r => MadeSaveColumns.Contains(r.Column) && r.Held < SocketFrames).Select(r => $"{r.Column}: held {r.Held}").ToList();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures) + Environment.NewLine + replay.Summary());
        Assert.Equal(1, replay.Game.World.Events!.World.States[SocketState]);
    }

    /// <summary>
    /// The ship caught on the Marooned Shipwreck's footprint stays where it is, as in the original, with the both-modes fix 8.19b-ships turned off (an
    /// intended difference of Classic: with it on, the ship sails off).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsAShipJammedBesideTheWreckWithItsFixOff() =>
        AssertWhole(JammedSession, JammedFixture, JammedFrames, JammedDumps, GameRules.Classic.With(RuleSwitches.CaughtShipsGoFree, false));
}
