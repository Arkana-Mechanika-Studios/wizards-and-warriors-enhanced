using WW.Core.Composition;
using WW.Core.Fight;
using WW.HostApi;
using WW.Runner.Walk;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

/// <summary>
/// The game room's host options of round R5b, over the fixture save's party set
/// down next to the awake spider (as <see cref="WalkFightTests"/>): a second seat owns member 2 (the host steers member 0; the spider goes for 0 and 2). D17, Protect the talker: while member 0 is in its talk mode
/// with the NPC that stands by the spider, which greeted it and attends it, the spider never takes it as its target and nothing hurts it, and it cannot move; the talk's end
/// ends it. Original (off): the spider hurts it and its keys move it. D18, Shared time-phase: the time key of each player is an ask, the time-phase runs only
/// while every player in the world asks, a dropped player does not count; the host's pause key holds the world for everyone until the host lifts it; Original:
/// the keys do nothing in a session (D11). Needs the game copy and the fixture save.
/// </summary>
// new: no original counterpart; tests of WalkWorld.HostOptions (Core) and WalkGame.HostOptions
public sealed class HostOptionsTests
{
    private const int Spider = 62, Speaker = 17, Talker = 2;       // the NPC that stands by the spider (species 67, about 2,400 units off)
    private const float SpiderX = 91970f, SpiderZ = 35391f;
    private const short FullHitPoints = 9999;
    private const byte Escape = 0x1B;

    private uint _n;

    // the party next to the spider in a session of two seats, the guest's seat owning member 0; with talking, member 0 is in its talk with the NPC by the spider (its
    // talk mode, the NPC's greeting and its attention, as an NPC's ATTEND leaves them)
    private static (WalkGame Game, WalkSeat Guest)? NextToTheSpider(bool protect, bool talking = true)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return null;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + 909f, 512f])) { ProtectsTalkers = protect };
        if (!game.World.World.Party.Contains(Talker) || game.World.World.Party.Count < 2)
        {
            return null;
        }
        var guest = game.AddSeat([Talker]);
        if (talking)
        {
            Talk(game);
        }
        return (game, guest);
    }

    // member 0 talks with the NPC by the spider: linked by its greeting, attended (the NPC talks to it), the member in its talk mode
    private static void Talk(WalkGame game)
    {
        var npc = game.World.Creatures[Speaker];
        npc.NpcGreeted[Talker] = 1;
        npc.Npc = (npc.Npc ?? default) with { TalkingTo = (sbyte)Talker };
        game.World.Controls.SetReadyMode(Talker, PartyControls.TalkMode, 0, 1);
    }

    private FrameOutput[] Step(WalkGame game, FrameInput? host = null, FrameInput? guest = null)
    {
        var n = _n++;
        return game.Frames([(host ?? Idle(0)) with { FrameNumber = n }, (guest ?? Idle(0)) with { FrameNumber = n }]);
    }

    /// <summary>
    /// D17 on: the talker in its talk with the NPC is shielded every step; the spider fights the party a long while and never takes the talker as its target,
    /// and the talker's hit points stay whole; damage asked straight is refused at its source (the test a blow's, a spell's, an area's and an affliction's pass).
    /// Off (Original), the spider takes the talker as its target and the same damage hurts it.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ACreatureNeitherTargetsNorHurtsAProtectedTalker()
    {
        if (NextToTheSpider(protect: true) is not var (game, _) || NextToTheSpider(protect: false) is not var (open, _))
        {
            return;
        }
        var targeted = false;
        var targets = new HashSet<int>();
        game.World.Creatures[Spider].LockedTarget = Talker;
        for (var i = 0; i < 900; i++)
        {
            Step(game);
            Assert.True(game.World.Creatures.Shield.Covers(Talker), $"the talker was not shielded at frame {i}");
            Assert.NotEqual(Talker, game.World.Creatures[Spider].Target);
            Assert.NotEqual(Talker, game.World.Creatures[Spider].LockedTarget);
            Step(open);
            targeted |= open.World.Creatures[Spider].Target == Talker;
            targets.Add(open.World.Creatures[Spider].Target);
        }
        Assert.Contains(game.World.Log.Reports, r => r.Line == FightLine.Attack && r.Mon == Spider);
        Assert.Equal(FullHitPoints, game.World.Creatures[Talker].HitPoints);
        for (var i = 0; i < 32; i++)
            Assert.NotEqual(Talker, game.World.Events!.FindATarget(Talker));
        Assert.True(targeted, $"with Original the spider never took the talker as its target: [{string.Join(",", targets)}], attacks on [{string.Join(",", open.World.Log.Reports.Where(r => r.Mon == Spider).Select(r => r.Target).Distinct())}]");
        Assert.False(open.World.Creatures.Shield.Covers(Talker));
        Assert.Equal(50, open.World.Fight.Damage.Hurt(Talker, 50, Spider, -1, 0));
        Assert.True(open.World.Creatures[Talker].HitPoints < FullHitPoints, "with Original the talker was not hurt");

        // the sources refuse it too: the spider's damage asked straight (a spell's, an area's and an affliction's pass the same invulnerability test)
        Assert.True(game.World.Fight.Landing.Invulnerable(Talker, 0));
        Assert.Equal(0, game.World.Fight.Damage.Hurt(Talker, 50, Spider, -1, 0));
        Assert.Equal(FullHitPoints, game.World.Creatures[Talker].HitPoints);
    }

    /// <summary>
    /// D17 on: the talker's walking key moves it nowhere while it talks, and its queued deed is dropped; Escape ends the talk, and with it the shield: the same
    /// key then walks it. Off: the key walks it in its talk (the original's talk reads the cursor keys).
    /// </summary>
    [Fact]
    public void AProtectedTalkerCannotMoveUntilItsTalkEnds()
    {
        if (NextToTheSpider(protect: true) is not var (game, _) || NextToTheSpider(protect: false) is not var (open, _))
        {
            return;
        }
        var walk = Idle(0) with { PressedButtons = (ushort)WalkButtons.Forward };
        Step(game);
        Step(open);
        var (at, openAt) = (game.World.Creatures[Talker].Position, open.World.Creatures[Talker].Position);
        game.World.Motion.ActionQueue[Talker] = game.World.Motion.ActionQueue[Talker] with { Action = 21, Target = Spider };
        for (var i = 0; i < 40; i++)
        {
            Step(game, guest: walk);
            Step(open, guest: walk);
        }
        Assert.Equal((at.X, at.Z), (game.World.Creatures[Talker].Position.X, game.World.Creatures[Talker].Position.Z));       // it may fall, not walk
        Assert.Equal(-1, game.World.Motion.ActionQueue[Talker].Action);
        Assert.NotEqual((openAt.X, openAt.Z), (open.World.Creatures[Talker].Position.X, open.World.Creatures[Talker].Position.Z));

        // Escape ends the talk: the shield goes with it, and the member walks
        Step(game, guest: Idle(0) with { Typed = TypedKeys.Of(((char)Escape).ToString()) });
        Step(game);
        Assert.NotEqual(PartyControls.TalkMode, game.World.Controls.Modes[Talker]);
        Assert.False(game.World.Creatures.Shield.Covers(Talker));
        for (var i = 0; i < 40; i++)
        {
            Step(game, guest: walk);
        }
        Assert.NotEqual((at.X, at.Z), (game.World.Creatures[Talker].Position.X, game.World.Creatures[Talker].Position.Z));
    }

    /// <summary>
    /// D17 on, the shield's ends: a member in its talk mode with no NPC linked is not shielded (the talk mode alone protects nothing), nor one whose NPC the
    /// party has fought, nor one that died or left the world (its player's quit or drop); single play never shields.
    /// </summary>
    [Fact]
    public void TheShieldNeedsAnNpcTalkAndEndsWithIt()
    {
        if (NextToTheSpider(protect: true, talking: false) is not var (game, guest))
        {
            return;
        }
        game.World.Controls.SetReadyMode(Talker, PartyControls.TalkMode, 0, 1);
        Step(game);
        Assert.False(game.World.Creatures.Shield.Covers(Talker));          // talk mode, nobody to talk with
        Talk(game);
        Step(game);
        Assert.True(game.World.Creatures.Shield.Covers(Talker));
        var number = game.World.Creatures[Speaker].Species;
        game.World.Npcs.Npc.MindBits[number] |= 0x80000000;                // the party turned on the NPC's kind
        Step(game);
        Assert.False(game.World.Creatures.Shield.Covers(Talker));
        game.World.Npcs.Npc.MindBits[number] &= 0x7FFFFFFF;
        Step(game);
        Assert.True(game.World.Creatures.Shield.Covers(Talker));
        game.World.Creatures[Talker].DeathState = 3;                       // it died (of something else)
        Step(game);
        Assert.False(game.World.Creatures.Shield.Covers(Talker));
        game.World.Creatures[Talker].DeathState = 0;
        Step(game);
        Assert.True(game.World.Creatures.Shield.Covers(Talker));
        game.World.Leave(guest.Front!);                                     // its player left the world (its quit, a drop): its member out of the party
        game.World.ShieldTalkers(true);
        Assert.False(game.World.Creatures.Shield.Covers(Talker));

        // single play: the walk's own frames never shield
        if (WalkAttachmentsAndEffectsTests.Load() is { } start)
        {
            var single = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + 909f, 512f])) { ProtectsTalkers = true };
            Talk(single);
            single.Frame(Idle(0));
            single.Frames([Idle(1)]);
            Assert.False(single.World.Creatures.Shield.Covers(Talker));
        }
    }

    /// <summary>
    /// D18 on: each player's time key asks (every player in the world told who and how many of how many); the time-phase runs only once both ask, stops when
    /// one withdraws, and a player away (dropped) does not count (the host alone asking is every player in the world). Off (Original): the key changes nothing.
    /// </summary>
    [Fact]
    public void TheTimePhaseRunsOnlyWhileEveryPlayerInTheWorldAsks()
    {
        if (NextToTheSpider(protect: false, talking: false) is not var (game, guest) || NextToTheSpider(protect: false, talking: false) is not var (original, _))
        {
            return;
        }
        game.SharedTimePhase = true;
        game.Seats[0].PlayerName = "Gwen";
        guest.PlayerName = "Bo";
        var key = Idle(0) with { PressedButtons = (ushort)WalkButtons.FightClock };
        Step(game);
        Assert.False(game.World.Time.TurnBased);
        Step(game, host: key);
        Step(game);
        Assert.False(game.World.Time.TurnBased);
        Assert.Contains("Gwen asks for time-phase (1 of 2).", game.World.Messages!.Sent);
        Step(game, guest: key);
        Step(game);
        Assert.True(game.World.Time.TurnBased);
        Assert.Contains("Bo asks for time-phase (2 of 2).", game.World.Messages.Sent);
        Assert.Contains(game.World.Messages.Say.PhaseClock(true), game.World.Messages.Sent);
        Step(game, host: key);
        Step(game);
        Assert.False(game.World.Time.TurnBased);
        Assert.Contains("Gwen no longer asks for time-phase (1 of 2).", game.World.Messages.Sent);
        Assert.Equal(game.World.Messages.Say.PhaseClock(false), game.World.Messages.Sent.Last());

        // Bo is away (dropped: the seat's mark a drop sets): the host alone is every player in the world, and its ask runs the time-phase
        guest.Away = true;
        Step(game, host: key);
        Step(game);
        Assert.True(game.World.Time.TurnBased);
        Assert.False(guest.AsksTimePhase);

        // Original: both keys, nothing
        Step(original, host: key, guest: key);
        Step(original);
        Assert.False(original.World.Time.TurnBased);
    }

    /// <summary>
    /// D18 on: the host's pause key pauses the session: both players see the pause card and the world stands still behind it (the spider neither moves nor fights); the
    /// player's own OK closes its card only until the next frame; the host's OK lifts it for both and the world runs on. A player's pause key does nothing;
    /// Original: the host's neither (D11).
    /// </summary>
    [Fact]
    public void TheHostsPauseHoldsTheWorldForEveryoneUntilTheHostLiftsIt()
    {
        if (NextToTheSpider(protect: false, talking: false) is not var (game, guest) || NextToTheSpider(protect: false, talking: false) is not var (original, _))
        {
            return;
        }
        game.SharedTimePhase = true;
        var pause = Idle(0) with { Commands = WalkCommands.Pause };
        Step(game);
        Step(game, guest: pause);
        Assert.False(game.Paused);
        Step(game, host: pause);
        Assert.True(game.Paused);
        var outputs = Step(game);
        Assert.All(outputs, o => Assert.Equal(ScreenKind.Request, o.Screen.Kind));
        var spider = (game.World.Creatures[Spider].Position, game.World.Log.Reports.Count);
        for (var i = 0; i < 60; i++)
        {
            Step(game);
        }
        Assert.Equal(spider, (game.World.Creatures[Spider].Position, game.World.Log.Reports.Count));

        // the player's OK (its button shows pressed for half a second): its card closes and comes back
        var card = guest.Question;
        Step(game, guest: Press(0, Ok(guest)));
        for (var i = 0; i < 20; i++)
        {
            Step(game);
        }
        Assert.NotNull(guest.Question);
        Assert.NotSame(card, guest.Question);
        Assert.True(game.Paused);

        // the host's OK lifts it for both; the world runs on
        Step(game, host: Press(0, Ok(game.Seats[0])));
        for (var i = 0; i < 20; i++)
        {
            Step(game);
        }
        Assert.False(game.Paused);
        outputs = Step(game);
        Assert.All(outputs, o => Assert.NotEqual(ScreenKind.Request, o.Screen.Kind));
        for (var i = 0; i < 300; i++)
        {
            Step(game);
        }
        Assert.True(game.World.Log.Reports.Count > spider.Count, "the spider did not fight on after the pause");
        Assert.Contains("The host has paused the game for everyone.", game.World.Messages!.Sent);
        Assert.Contains("The host has lifted the pause.", game.World.Messages.Sent);

        // Original: the host's pause key does nothing in a session
        Step(original, host: pause);
        Assert.False(original.Paused);
        Assert.All(Step(original), o => Assert.NotEqual(ScreenKind.Request, o.Screen.Kind));
    }

    // a seat's pause card's button (its OK)
    private static Core.Screens.ScreenArea Ok(WalkSeat seat) => seat.Question!.Layout.Elements.First(e => e.Kind == Core.Screens.ScreenElementKind.Button).Area;
}
