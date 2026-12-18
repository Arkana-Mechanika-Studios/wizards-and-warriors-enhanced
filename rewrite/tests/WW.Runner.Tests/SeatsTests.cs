using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;
using ClassicArea = WW.Core.Screens.ScreenArea;

namespace WW.Runner.Tests;

/// <summary>
/// The seats of round R1: one world in one headless host, a front per player. One seat plays exactly as
/// single play; two seats each steer their own member and see their own screen, and one seat's input never reaches the other's screen. Needs the game copy
/// and the fixture save.
/// </summary>
// new: no original counterpart; tests of WalkSeat and WalkGame.Frames
public sealed class SeatsTests
{
    private const uint Frames = 600;
    private const int GuardBall = 5;

    internal static WalkGame? Walk()
    {
        if (WalkGameTests.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: the seats need the game copy and the fixture save");
            return null;
        }
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(folder)));
    }

    // a frame of a seat that holds no key: the pointer at a place, a button's edge
    internal static FrameInput Idle(uint frame, short x = 320, short y = 200, PointerButtons buttons = PointerButtons.None) =>
        new(frame, WalkScript.FrameMs, 0, x, y, -1) { Pointer = buttons };

    internal static FrameInput Press(uint frame, ClassicArea area, PointerButtons button = PointerButtons.LeftPressed | PointerButtons.LeftHeld) =>
        Idle(frame, (short)(area.Left + 1), (short)(area.Top + 1), button);

    internal static int Place(IEnumerable<int> party, int member) => party.ToList().IndexOf(member);

    /// <summary>One seat's frames are single play's: the scripted walk played through <see cref="WalkGame.Frames"/> gives the hashes of <see cref="WalkGame.Frame"/>.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void OneSeatPlaysAsSinglePlay()
    {
        if (Walk() is not { } single || Walk() is not { } seated)
        {
            return;
        }
        Assert.Single(seated.Seats);
        for (uint n = 0; n < Frames; n++)
        {
            var one = single.Frame(WalkScript.For(n));
            var (hash, state) = (FrameHasher.Hash(one), one.StateHash);
            var seat = seated.Frames([WalkScript.For(n)])[0];
            Assert.Equal((hash, state), (FrameHasher.Hash(seat), seat.StateHash));
        }
        Assert.Equal(single.LastOverlay.Lines, seated.LastOverlay.Lines);
    }

    /// <summary>
    /// Two seats: the leader walks its own member (its keys) while the second seat readies its own member to guard and clicks the leader's member's portrait,
    /// which is refused; the host's steered member stays the leader's, the leader's member's mode stays, and the second seat steers its own member (R2: one
    /// member per player, each its own front).
    /// </summary>
    [Fact]
    public void TwoSeatsEachSteerTheirOwnMember()
    {
        if (Walk() is not { } game || game.World.World.Party.Count < 2)
        {
            return;
        }
        var party = game.World.World.Party;
        var (leaderMember, first) = (game.World.Steered, party.First(m => m != game.World.Steered));
        var guest = game.AddSeat([first]);
        Assert.Equal((2, first), (game.Seats.Count, guest.Steered));
        Assert.DoesNotContain(first, game.Seats[0].Members!);
        Assert.Throws<ArgumentException>(() => game.AddSeat([first]));      // a member is one player's
        var (leaderMode, firstMode) = (game.World.ReadyModes[leaderMember], game.World.ReadyModes[first]);
        var start = game.World.World.CreatureObjects[leaderMember].Creature!.Position;

        uint n = 0;
        // the second seat presses its fight ball, then clicks the leader's member's portrait
        foreach (var guestInput in new[] { Press(0, ClassicInterface.ModeBall(GuardBall)), Press(0, ClassicInterface.Portrait(Place(party, leaderMember))) })
        {
            game.Frames([WalkScript.For(n + 100) with { FrameNumber = n }, guestInput with { FrameNumber = n }]);
            n++;
            game.Frames([WalkScript.For(n + 100) with { FrameNumber = n }, Idle(n)]);
            n++;
            if (n == 2)
            {
                Assert.NotEqual(firstMode, game.World.ReadyModes[first]);      // the guard ball: its own member's mode
            }
        }
        for (; n < 60; n++)
        {
            game.Frames([WalkScript.For(n + 100) with { FrameNumber = n }, Idle(n)]);
        }
        Assert.Equal((leaderMember, leaderMode, first), (game.World.Steered, game.World.ReadyModes[leaderMember], guest.Steered));
        Assert.Contains(game.Seats[1].LastOverlay.Members, m => m.Slot == first && m.Steered);
        Assert.Contains(game.Seats[0].LastOverlay.Members, m => m.Slot == leaderMember && m.Steered);
        Assert.NotEqual(start, game.World.World.CreatureObjects[leaderMember].Creature!.Position);   // the leader walked its member
    }

    /// <summary>
    /// The rule "two hosts given the same input give the same frames" for every seat: two games given the same inputs of both seats (the leader walking, the
    /// second seat's mode ball, its sheet opened and closed, its pointer moving) give the same frames, seat by seat.
    /// </summary>
    [Fact]
    public void TheSameInputsOfEverySeatGiveTheSameFrames()
    {
        if (Walk() is not { } one || Walk() is not { } two || one.World.World.Party.Count < 2)
        {
            return;
        }
        var guestMember = one.World.World.Party.First(m => m != one.World.Steered);
        one.AddSeat([guestMember]);
        two.AddSeat([guestMember]);
        var place = Place(one.World.World.Party, guestMember);
        FrameInput Guest(uint n) => n switch
        {
            10 => Press(n, ClassicInterface.ModeBall(GuardBall)),
            40 => Press(n, ClassicInterface.Portrait(place), PointerButtons.RightPressed | PointerButtons.RightHeld),
            _ => Idle(n, (short)(60 + (n * 7 % 400)), (short)(80 + (n * 3 % 250))),
        };
        for (uint n = 0; n < 200; n++)
        {
            var a = one.Frames([WalkScript.For(n), Guest(n)]);
            var b = two.Frames([WalkScript.For(n), Guest(n)]);
            Assert.Equal(a.Select(o => (FrameHasher.Hash(o), o.StateHash, o.Screen.Kind)), b.Select(o => (FrameHasher.Hash(o), o.StateHash, o.Screen.Kind)));
        }
        Assert.Equal(one.Seats[1].LastOverlay.Lines, two.Seats[1].LastOverlay.Lines);
    }

    /// <summary>
    /// Each seat sees its own screen, and one seat's input never reaches the other's: the second seat's sheet (its member's portrait right-clicked) and its
    /// pointer moving over the sheet leave the leader's frames those of a twin session whose second seat stands idle, hash for hash; the leader has no sheet.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void EachSeatSeesItsOwnScreen()
    {
        if (Walk() is not { } twin || Walk() is not { } game || game.World.World.Party.Count < 2)
        {
            return;
        }
        var party = game.World.World.Party;
        var guestMember = party.First(m => m != game.World.Steered);
        game.AddSeat([guestMember]);
        twin.AddSeat([guestMember]);
        for (uint n = 0; n < 300; n++)
        {
            var guestInput = n == 5 ? Press(n, ClassicInterface.Portrait(Place(party, guestMember)), PointerButtons.RightPressed | PointerButtons.RightHeld)
                : Idle(n, (short)(60 + (n * 3 % 400)), (short)(80 + (n % 250)));
            var outputs = game.Frames([WalkScript.For(n), guestInput]);
            var alone = twin.Frames([WalkScript.For(n), Idle(n)])[0];
            Assert.True(FrameHasher.Hash(alone) == FrameHasher.Hash(outputs[0]) && alone.StateHash == outputs[0].StateHash, $"frame {n}: the leader's frame differs from the twin's");
            Assert.Equal(ScreenKind.None, outputs[0].Screen.Kind);
            if (n > 5)
            {
                Assert.Equal(ScreenKind.MemberSheet, outputs[1].Screen.Kind);
                Assert.Equal(guestMember, outputs[1].Screen.Picture);
            }
        }
        Assert.Null(game.Sheet);                       // the leader's seat has no sheet open
    }
}
