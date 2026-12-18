using WW.Core.Composition;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

/// <summary>
/// The multiplayer session of round R2 in one headless host: each seat walks its own member with its
/// own view and dialog window; a kill's experience is shared per player as the original's DivvyExp_; the safeguard keeps harm off another player's member
/// (PC Guard's override lets it through); one seat's wipe sends that seat alone to the graves; an NPC talks to its talker's group (every player, D19) while another seat
/// fights, the talker alone answering (D20);
/// time-phase, pause and saves are refused. Needs the game copy and the fixture save.
/// </summary>
// new: no original counterpart; tests of WalkWorld.Players (the fronts) and WalkGame.Seats
public sealed class SessionTests
{
    private const uint CreatureTag = 0x20000000;

    // one frame of every seat, the frame number given to each input
    private static FrameOutput[] Step(WalkGame game, ref uint n, params FrameInput[] inputs)
    {
        var frame = n++;
        return game.Frames([.. inputs.Select(i => i with { FrameNumber = frame })]);
    }

    private static FrameInput Held(WalkButtons buttons) => Idle(0) with { PressedButtons = (ushort)buttons };

    private static string Plain(IEnumerable<string> lines) => new([.. string.Concat(lines).Where(ch => ch > ' ')]);

    private static System.Numerics.Vector3 At(WalkGame game, int member)
    {
        var p = game.World.World.CreatureObjects[member].Creature!.Position;
        return new(p.X, p.Y, p.Z);
    }

    /// <summary>
    /// Two and three seats: one seat walks its member forward, another turns its view; the leader's member stands (no following, D5), each seat's view is its
    /// own (a camera of its own), each overlay marks its own member steered, and a line said at one seat's front shows in that seat's window only while a line
    /// of the world's step shows in every window.
    /// </summary>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void EachSeatWalksItsOwnMember(int seats)
    {
        if (SeatsTests.Walk() is not { } game || game.World.World.Party.Count < seats)
        {
            return;
        }
        var leaderMember = game.World.Steered;
        var guests = game.World.World.Party.Where(m => m != leaderMember).Take(seats - 1).ToArray();
        var added = guests.Select(m => game.AddSeat([m])).ToArray();
        Assert.True(game.World.InSession);
        Assert.Equal(seats, game.World.Fronts.Count);
        var before = game.World.World.Party.ToDictionary(m => m, m => At(game, m));
        var turnerAngle = added.Length > 1 ? added[1].Front!.Camera.Angles.Y : 0f;
        uint n = 0;
        FrameOutput[] outputs = [];
        for (var i = 0; i < 90; i++)
        {
            outputs = Step(game, ref n, [Idle(0), Held(WalkButtons.Forward), .. Enumerable.Repeat(Held(WalkButtons.TurnLeft), seats - 2)]);
        }
        Assert.NotEqual(before[guests[0]], At(game, guests[0]));            // the first guest walked its own member
        Assert.Equal(before[leaderMember], At(game, leaderMember));         // the leader's member stood: no following
        if (seats > 2)
        {
            Assert.Equal(before[guests[1]], At(game, guests[1]));           // the second guest turned on the spot
            Assert.NotEqual(turnerAngle, added[1].Front!.Camera.Angles.Y);
        }
        for (var s = 1; s < seats; s++)
        {
            Assert.NotEqual(outputs[0].Scene.Camera, outputs[s].Scene.Camera);      // each seat's own view
            Assert.Contains(game.Seats[s].LastOverlay.Members, m => m.Slot == guests[s - 1] && m.Steered);
            Assert.Equal(guests[s - 1], game.World.Fronts[s].Steered);
        }
        Assert.Contains(game.Seats[0].LastOverlay.Members, m => m.Slot == leaderMember && m.Steered);

        // a line at the first guest's front (its machine's own) and one of the world's step (COMBMSG to every player)
        game.World.AtFront(added[0].Front!, () => game.World.Messages!.Send(["OnlyTheFirstGuest"]));
        game.World.Messages!.Send(["EveryoneHearsThis"]);
        for (var i = 0; i < 60; i++)
        {
            Step(game, ref n, [.. Enumerable.Repeat(Idle(0), seats)]);
        }
        Assert.Contains("OnlyTheFirstGuest", Plain(game.Seats[1].LastOverlay.Lines));
        Assert.DoesNotContain("OnlyTheFirstGuest", Plain(game.Seats[0].LastOverlay.Lines));
        Assert.All(game.Seats, s => Assert.Contains("EveryoneHearsThis", Plain(s.LastOverlay.Lines)));
    }

    /// <summary>
    /// A creature hurt by the leader's member and by a guest's, then killed: its experience is shared between the two players, then among each player's living
    /// members (DivvyExp_'s two loops), where single play gives every living member an equal part; each award line shows in its owner's window only.
    /// </summary>
    [Fact]
    public void AKillsExperienceIsSharedPerPlayer()
    {
        if (SeatsTests.Walk() is not { } game || SeatsTests.Walk() is not { } single || game.World.World.Party.Count < 2)
        {
            return;
        }
        const int Value = 1200;
        var leaderMember = game.World.Steered;
        var guest = game.World.World.Party.First(m => m != leaderMember);
        var seat = game.AddSeat([guest]);
        uint n = 0;
        Step(game, ref n, Idle(0), Idle(0));
        var owedInSession = Kill(game, leaderMember, guest, Value);
        var owedAlone = Kill(single, leaderMember, guest, Value);
        var living = game.World.World.Party.Where(m => game.World.Creatures[m].DeathState == 0).ToArray();
        var hostLiving = living.Count(m => m != guest);
        Assert.All(living, m => Assert.Equal(Value / living.Length, owedAlone[m]));
        Assert.Equal(Value / 2, owedInSession[guest]);
        Assert.All(living.Where(m => m != guest), m => Assert.Equal(Value / 2 / hostLiving, owedInSession[m]));

        // the award lines: the guest's in the guest's window, the leader's member's in the leader's
        var (guestLine, leaderLine) = (game.World.Messages!.Say.Award(guest, Value / 2), game.World.Messages.Say.Award(leaderMember, Value / 2 / hostLiving));
        var (seenByLeader, seenByGuest) = (new List<string>(), new List<string>());
        for (var i = 0; i < 120; i++)
        {
            Step(game, ref n, Idle(0), Idle(0));
            seenByLeader.AddRange(game.Seats[0].LastOverlay.Lines);
            seenByGuest.AddRange(seat.LastOverlay.Lines);
        }
        Assert.Contains(Plain([guestLine]), Plain(seenByGuest));
        Assert.DoesNotContain(Plain([guestLine]), Plain(seenByLeader));
        Assert.Contains(Plain([leaderLine]), Plain(seenByLeader));
        Assert.DoesNotContain(Plain([leaderLine]), Plain(seenByGuest));
    }

    // a creature of the level hurt by the first member, killed by the second: the experience each member is owed by it (traits cleared: no learner's tenth)
    private static int[] Kill(WalkGame game, int first, int second, int value)
    {
        var world = game.World;
        foreach (var m in world.World.Party)
        {
            Array.Clear(world.Inventory.Members[m]!.TraitWords);
        }
        var victim = Enumerable.Range(Core.Creatures.CreatureTable.PartySlots, world.Creatures.Count - Core.Creatures.CreatureTable.PartySlots)
            .First(s => world.Creatures[s] is { InUse: not 0, DeathState: 0, Mind: null, Species: 0 } c && c.Type is not null && c.HitPoints > 1);
        var owed = (int[])world.Fight.Book.ExperienceOwed.Clone();
        world.Creatures[victim].ExperienceValue = value;
        world.Fight.Damage.Hurt(victim, 1, first, -1, -1);
        world.Fight.Damage.Hurt(victim, 30000, second, -1, -1);
        Assert.NotEqual(0, world.Creatures[victim].DeathState);
        return [.. world.Fight.Book.ExperienceOwed.Select((o, m) => o - owed[m])];
    }

    /// <summary>
    /// The safeguard: at PC Guard a guest's fight click on the leader's member is refused, and with its Ctrl override held it is taken; at Protected the
    /// override does not help; at Deathmatch it is taken.
    /// </summary>
    [Theory]
    [InlineData(WalkWorld.PcGuard, false, false)]
    [InlineData(WalkWorld.PcGuard, true, true)]
    [InlineData(2, true, false)]
    [InlineData(0, false, true)]
    public void TheSafeguardKeepsHarmOffAnotherPlayersMember(int safeMode, bool overrideHeld, bool taken)
    {
        if (SeatsTests.Walk() is not { } game || game.World.World.Party.Count < 2)
        {
            return;
        }
        var leaderMember = game.World.Steered;
        var guest = game.World.World.Party.First(m => m != leaderMember);
        game.StartSession(safeMode);
        var seat = game.AddSeat([guest]);
        uint n = 0;
        Step(game, ref n, Idle(0), Idle(0));
        var world = game.World;
        world.Controls.Modes[guest] = WalkClicks.FightReadyMode;
        world.Creatures[guest].Target = Core.Creatures.CreatureTable.NoTarget;
        world.AtFront(seat.Front!, () =>
        {
            world.Controls.SafeModeOverride = overrideHeld;
            world.Clicks!.Click(guest, CreatureTag | (uint)leaderMember, 0);
        });
        Assert.Equal(taken, world.Creatures[guest].Target == leaderMember);
    }

    /// <summary>
    /// A guest's member wiped out: that seat alone gets the warning (string 5114), then its graves, its member out of the world; the leader goes on walking
    /// with no question, and the game stays in the level.
    /// </summary>
    [Fact]
    public void OneSeatsWipeSendsItAloneToTheGraves()
    {
        if (SeatsTests.Walk() is not { } game || game.World.World.Party.Count < 2)
        {
            return;
        }
        var leaderMember = game.World.Steered;
        var guest = game.World.World.Party.First(m => m != leaderMember);
        var seat = game.AddSeat([guest]);
        uint n = 0;
        Step(game, ref n, Idle(0), Idle(0));
        game.World.Fight.Damage.Hurt(guest, 30000, -1, -1, -1);
        FrameOutput[] outputs = [];
        for (var i = 0; i < 600 && seat.Question is null; i++)
        {
            outputs = Step(game, ref n, Held(WalkButtons.Forward), Idle(0));
        }
        Assert.NotNull(seat.Question);
        Assert.Null(game.Question);
        Assert.Equal(ScreenKind.None, outputs[0].Screen.Kind);
        outputs = Step(game, ref n, Held(WalkButtons.Forward), Idle(0));          // the warning's first turn lays it out
        Assert.Equal(ScreenKind.Request, outputs[1].Screen.Kind);
        // the warning's button pressed: the graves
        var button = seat.Question!.Layout.Elements.First(e => e.Kind == WW.Core.Screens.ScreenElementKind.Button).Area;
        Step(game, ref n, Held(WalkButtons.Forward), Press(0, button));
        var start = At(game, leaderMember);
        for (var i = 0; i < 60; i++)
        {
            outputs = Step(game, ref n, Held(WalkButtons.Forward), Idle(0));
        }
        Assert.Null(seat.Question);
        Assert.True(seat.Front!.LeftTheWorld);
        Assert.Equal(ScreenKind.Graveyard, outputs[1].Screen.Kind);
        Assert.Equal(ScreenKind.None, outputs[0].Screen.Kind);
        Assert.NotEqual(start, At(game, leaderMember));                    // the leader plays on
        Assert.False(game.AtHome);
        Assert.False(game.World.FrontInPlace!.LeftTheWorld);
        // the graves' exit: the seat waits in its town (R3)
        Step(game, ref n, Idle(0), Press(0, new ScreenArea(Graveyard.ExitX, Graveyard.ExitY, Graveyard.ExitX + Graveyard.ExitSize, Graveyard.ExitY + Graveyard.ExitSize)));
        for (var i = 0; i < 30; i++)
        {
            Step(game, ref n, Idle(0), Idle(0));
        }
        Assert.True(seat.InTown);
    }

    /// <summary>
    /// The Traveler talks to the host's member while a guest walks: an NPC goes to the banner leader of the talker's group, and every member is in group 0
    /// (as in the original, D19), so its lines show in every player's window; its question's answers show in the talker's alone (D20). The world runs on
    /// (the guest's member moves), and the talk holds the encounter creatures (the NPC's stop time). A fight near any member would hold the talk: every
    /// member is linked to the NPC, and NpcOKToTalk_ waits while a creature acts against one of them.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ATalkShowsToEveryPlayerWhileAnotherWalks()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        const int Traveler = 18;
        var game = new WalkGame(LevelLoader.Placed(start, [242021f, 4000f, 73730f, 512f]));
        var talker = game.World.Steered;
        if (game.World.World.Party.FirstOrDefault(m => m != talker, -1) is not (>= 0 and var guest))
        {
            return;
        }
        var seat = game.AddSeat([guest]);
        uint n = 0;
        var walking = Held(WalkButtons.Forward);
        for (var i = 0; i < 30; i++)
        {
            Step(game, ref n, Idle(0), walking);
        }
        var traveler = game.World.Creatures[Traveler];
        Assert.Equal(1, traveler.NpcGreeted[talker]);
        Assert.Equal(1, traveler.NpcGreeted[guest]);                    // the talker's group is linked: every member
        Step(game, ref n, Idle(0) with { PressedButtons = (ushort)WalkButtons.Use, PickedObjectId = WalkAttachmentsAndEffectsTests.PickOf(game, CreatureTag | Traveler) },
            walking);
        HostSays(game, ref n, "Hail", walking);
        var walkedFrom = At(game, guest);
        var (seenByHost, seenByGuest) = (new List<string>(), new List<string>());
        var held = false;
        for (var i = 0; i < 600; i++)
        {
            Step(game, ref n, Idle(0), walking);
            seenByHost.AddRange(game.Seats[0].LastOverlay.Lines);
            seenByGuest.AddRange(seat.LastOverlay.Lines);
            held |= game.World.Npcs.Npc.StopTime != 0 || traveler.Npc?.TalkingTo == talker;
        }
        Assert.Contains("Sssstranger", Plain(seenByHost));
        Assert.Contains("Sssstranger", Plain(seenByGuest));
        Assert.Contains("Yes", game.Seats[0].LastOverlay.Answers ?? []);
        Assert.Null(seat.LastOverlay.Answers);
        Assert.NotEqual(walkedFrom, At(game, guest));
        Assert.True(held);
        Assert.Empty(game.World.Npcs.Faults);
    }

    // a keyword said by the host's seat in the talk (WalkNpcTalkTests.SayKeyword, the host's inputs; the guest's given)
    private static void HostSays(WalkGame game, ref uint n, string keyword, FrameInput guest)
    {
        if (game.World.ReadyModes[game.World.Steered] != ModeBalls.TalkMode)
        {
            Step(game, ref n, InterfaceClicks.Ball(0, 33, InterfaceClicks.Talk), guest);
        }
        Step(game, ref n, new FrameInput(0, 33, 0, 0, 0, -1), guest);
        var lexicon = game.World.Lexicon;
        var lines = game.Interface.Screen.Talk!.Lines.Select(w => System.Text.Encoding.Latin1.GetString(lexicon.Text(w))).ToList();
        var index = lines.FindIndex(t => string.Equals(t, keyword, StringComparison.OrdinalIgnoreCase));
        Assert.True(index >= 0, $"no keyword {keyword} in {string.Join(", ", lines)}");
        Step(game, ref n, InterfaceClicks.Answer(0, 33, index), guest);
        Step(game, ref n, new FrameInput(0, 33, 0, 0, 0, -1) { Typed = TypedKeys.Of("\r") }, guest);
    }

    /// <summary>
    /// A session has no time-phase, no pause and no save (D9, D11): the fight clock key leaves real time on, the pause key asks nothing, and the save is
    /// refused; single play's fight clock key turns time-phase on.
    /// </summary>
    [Fact]
    public void TimePhasePauseAndSavesAreRefusedInASession()
    {
        if (SeatsTests.Walk() is not { } game || SeatsTests.Walk() is not { } single || game.World.World.Party.Count < 2)
        {
            return;
        }
        var seat = game.AddSeat([game.World.World.Party.First(m => m != game.World.Steered)]);
        uint n = 0;
        Step(game, ref n, Idle(0), Idle(0));
        Assert.Equal(Core.Frame.GameTime.RealTimeClock, game.World.Time.PhaseClock);
        Step(game, ref n, Held(WalkButtons.FightClock), Held(WalkButtons.FightClock));
        Step(game, ref n, Idle(0) with { Commands = WalkCommands.Pause }, Idle(0) with { Commands = WalkCommands.Pause });
        Step(game, ref n, Idle(0), Idle(0));
        Assert.False(game.World.Time.TurnBased);
        Assert.Equal(Core.Frame.GameTime.RealTimeClock, game.World.Time.PhaseClock);
        Assert.Null(game.Question);
        Assert.Null(seat.Question);
        Assert.False(game.CanSave);

        single.Frame(Idle(0));
        single.Frame(Held(WalkButtons.FightClock) with { FrameNumber = 1 });
        single.Frame(Idle(2));
        Assert.True(single.World.Time.TurnBased);
    }
}
