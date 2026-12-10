using WW.Core.RuleSets;
using WW.Runner.Replay;

namespace WW.Runner.Tests;

/// <summary>
/// The sessions recorded for the rules the first five never met: each scripted session of the original (no user)
/// replays whole from its fixture: every column holds every frame and no creature or object field differs at any of its dumps.
/// </summary>
public sealed partial class RecordedSessionsTests
{
    private static readonly string[] Columns = ["seed", "nmon", "mon", "obj", "pc", "clk", "gs", "rdy", "tgt", "efx", "cam"];

    // the sixth session (no user: the project's study files replayed by the original from the fixture fight-game01, its save beside the village's Giant
    // Tree Spider made in the fight by the project's study files from save100-game00): the load of creatures caught in their ramping, Pixie's Stink Bomb (its
    // mana spent, its gas cloud's particles on the second stream), the thief's theft, Quickmix steered and the members' blows at the spider
    private const string FightSession = "session6-fight-20261127", FightFixture = "fight-game01";
    private const int FightFrames = 1298, FightDumps = 27;

    /// <summary>The sixth measure: a fight (a save made in it, a spell, a theft, blows) replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheFightWithTheSpider() => AssertWhole(FightSession, FightFixture, FightFrames, FightDumps);

    // the seventh session: a short turn, a click on the
    // trapped chest (object 98): the member walks to it and examines it, its armed trap (decided as a Poison Fang) opens the trap screen (SetTrapDisarm_), the
    // disarm button, the time bar run out: the trap goes off (the member poisoned), the member's wait (SetMonsterWait_); the chest clicked again
    private const string TrapSession = "session7-trap-20261127";
    private const int TrapFrames = 810, TrapDumps = 18;

    /// <summary>
    /// The seventh measure: a trapped chest's trap screen (examined, disarmed in vain, set off) replays whole, and the trap's spell is told with the
    /// original's words: <c>ProcMsgEFX_</c>'s registers in the recording's run (D6PLAT_TRACE_AT, frame 485) hold the message's +0x44 power -1
    /// (EFX_Init_'s owner, +0x70), +0x48 member 0 (its target, +0x74) and +0x4C spell row 54 (+0x78), kind 77, flags 0, attach -1.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheTrapScreen()
    {
        if (AssertWhole(TrapSession, RideFixture, TrapFrames, TrapDumps) is { } replay)
        {
            Assert.Equal([(54, 0, -1)], replay.Game.World.Items.TrapSpells);
        }
    }

    // the eighth session (no user: the project's study files replayed by the original from the fixture ride-game01, its save on level 0 beside the Horse
    // of SPOKE00.TOL made by the project's study files from save100-game00): the horse clicked, the member walks to it and mounts it (OpMount_), the party
    // rides forward, turns and rides on (the riders seated on the horse's saddle each move, SetMonsterMount_), a click on the horse's head: the rider gets off
    private const string RideSession = "session8-ride-20261127", RideFixture = "ride-game01";
    private const int RideFrames = 716, RideDumps = 16;

    /// <summary>The eighth measure: a ride (on, forward, a turn, forward, off) replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheRideOnTheHorse() => AssertWhole(RideSession, RideFixture, RideFrames, RideDumps);

    // the ninth session (no user: the project's study files replayed by the original from the fixture door-game01, its save on level 0 in the corridor
    // west of the crypt chamber's double door, made by the project's study files from save100-game00): the party walks into bound area 5 (world state 4),
    // trigger T6 queues OPENDBL for entities 10 and 11, the leaves turn (ProcessEventQueue_, MoveEntity_) and the party walking on meets them
    private const string DoorSession = "session9-door-20261127", DoorFixture = "door-game01";
    private const int DoorFrames = 542, DoorDumps = 12;

    /// <summary>The ninth measure: a double door opened by the party's walk into its trigger's area replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheDoorOpening() => AssertWhole(DoorSession, DoorFixture, DoorFrames, DoorDumps);

    // the tenth session (no user: the project's study files replayed by the original from the fixture raft-game01, its save on level 0 in the water
    // beside the Wooden Raft, made by the project's study files from save100-game00): the raft rocks on the waves as it is drawn (Model_Draw_'s tilt of a
    // ship near the camera), the member swims to its rider place and boards it (OpMount_ on a vessel), the raft turns and moves, runs aground and turns away
    private const string RaftSession = "session10-raft-20261127", RaftFixture = "raft-game01";
    private const int RaftFrames = 585, RaftDumps = 13;

    /// <summary>The tenth measure: a raft boarded, turned and run aground replays whole, its rocking included.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheRaft() => AssertWhole(RaftSession, RaftFixture, RaftFrames, RaftDumps);

    // the eleventh session (no user: the project's study files replayed by the original from the fixture armed-game01, fight-game01 with a katana in
    // the packs of Quickmix and Mix): each is armed by the sheet (the katana picked from the pack and put on the weapon slot; the inventory's member model
    // then draws its idle checks from the game's generator), the party walks into reach of the Giant Tree Spider and fights it in real time until it dies
    // (frame 1,040), sinks and is taken away; the rest heals. Cut at frame 1,637: the next frame's path search of a far creature differs (replay.md, "Voyages 1")
    private const string DeathSession = "session11-death-20261127", DeathFixture = "armed-game01";
    private const int DeathFrames = 1637, DeathDumps = 31, DeathSheetTurns = 247;

    // the twelfth session: the party steered while it swims
    // (forward, a turn each way, back), then out of the water onto the shore
    private const string SwimSession = "session12-swim-20261127", SwimFixture = "raft-game01";
    private const int SwimFrames = 641, SwimDumps = 14;

    /// <summary>The twelfth measure: the steered swim replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheSwim() => AssertWhole(SwimSession, SwimFixture, SwimFrames, SwimDumps);

    // the thirteenth session (no user: the project's study files replayed by the original from the fixture crate-game01, its save in the crypt beside
    // crate 288 made by the project's study files from save100-game00): two short turns, a click on the barrel in the fight mode: the smash order, the
    // walk to it, the trap examined (none), the swing (SmashTheCrate_), the smash at the swing's frame (ExecSmash_: the broken record, "smashes the Barrel!")
    private const string SmashSession = "session13-smash-20261130", SmashFixture = "crate-game01";
    private const int SmashFrames = 550, SmashDumps = 13;

    /// <summary>The thirteenth measure: a barrel clicked and smashed replays whole.</summary>
    [Fact]
    public void TheProductHoldsTheBarrelSmashed() => AssertWhole(SmashSession, SmashFixture, SmashFrames, SmashDumps);

    // the fourteenth session: two short turns, ball 5 (the
    // grab mode), a click on the barrel: held (OpLatchProp_, "Moving the Barrel..."), the party walks back, turns and walks on with it (DragLatchedProp_),
    // ball 0 (the fight mode): the member's turn lets it go
    private const string DragSession = "session14-drag-20261130";
    private const int DragFrames = 599, DragDumps = 13;

    /// <summary>The fourteenth measure: a barrel grabbed, dragged and let go replays whole.</summary>
    [Fact]
    public void TheProductHoldsTheBarrelDragged() => AssertWhole(DragSession, SmashFixture, DragFrames, DragDumps);

    // the fifteenth session: Roahh's book, Stone, Shock
    // cast at the Giant Tree Spider ("takes 6 damage!": its hit points, the effect, the mana); Pixie's book, Spirit, Heal cast on Mix by his portrait with Ctrl
    // held (ProcessRosterAction_)
    private const string SpellsSession = "session15-spells-20261130";
    private const int SpellsFrames = 731, SpellsDumps = 16;

    /// <summary>The fifteenth measure: a damage spell at a creature and a healing spell on a member, in a fight, replay whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheShockAndTheHeal() => AssertWhole(SpellsSession, FightFixture, SpellsFrames, SpellsDumps);

    // the sixteenth session (no user: the project's study files replayed by the original from the fixture weak-game01, fight-game01 with Drago's hit
    // points set to 2): Quickmix steered attacks the spider eight times (out of range), the members swing in turn, the spider rips at Drago: "Drago dies!",
    // and the fight goes on without him
    private const string DeathOfAMemberSession = "session16-death-20261130", WeakFixture = "weak-game01";
    private const int DeathOfAMemberFrames = 1162, DeathOfAMemberDumps = 25;

    /// <summary>The sixteenth measure: a member killed in a fight, and the party after it, replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsAMemberKilled() => AssertWhole(DeathOfAMemberSession, WeakFixture, DeathOfAMemberFrames, DeathOfAMemberDumps);

    // the seventeenth session (no user: the project's study files replayed by the original from the fixture items-game01, crate-game01 with a katana and
    // a Restore Health Potion in Quickmix's pack): the use ball and Ctrl with his portrait: he drinks the potion (the use's acknowledgement gives the fight mode
    // back); the sheet, the katana's panel, its drop button: it falls from the model's height onto a crate; two steps back and a turn; a click on it: the walk
    // to it and "Tomonari Katana taken..."; the sheet again
    private const string ItemsSession = "session17-items-20261130", ItemsFixture = "items-game01";
    private const int ItemsFrames = 924, ItemsDumps = 20;

    /// <summary>The seventeenth measure: a potion drunk and a weapon dropped and picked up again replay whole, the sheet's turns too.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsAnItemUsedDroppedAndTaken() => AssertWhole(ItemsSession, ItemsFixture, ItemsFrames, ItemsDumps);

    // the eighteenth session (no user: the project's study files replayed by the original from the fixture robe-game01, ride-game01 with a worn robe on
    // members 0 and 2): the robed bodies loaded as their robe models (LoadMonsterModel_'s PCInRobes_), the party's walk, Quickmix's robe taken off in the
    // sheet (PCMChangeModel_: his body's model read again without the fix-ups) and put in his pack, the walk again
    private const string RobeSession = "session18-robe-20261202", RobeFixture = "robe-game01";
    private const int RobeFrames = 781, RobeDumps = 17;

    /// <summary>The eighteenth measure: members in robes walk, and a robe taken off in the sheet changes the body's model, replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheRobedWalk() => AssertWhole(RobeSession, RobeFixture, RobeFrames, RobeDumps);

    // the nineteenth session: a click on the raft, the
    // steered member's order walk to its attach point, the swim and the boarding ("Aye-Aye, Captain!"); the view looked down onto the deck; a click on the
    // raft: the member leaves it ("Going ashore...": OpMount_, DismountRider_); the swim forward
    private const string RaftLeftSession = "session19-raft-20261202";
    private const int RaftLeftFrames = 611, RaftLeftDumps = 14;

    /// <summary>The nineteenth measure: the raft boarded from the water and left again replays whole.</summary>
    [Fact]
    public void TheProductHoldsTheRaftBoardedAndLeft() => AssertWhole(RaftLeftSession, RaftFixture, RaftLeftFrames, RaftLeftDumps);
    // the thirtieth session (no user: the project's study files replayed by the original from the fixture sconce-game01, the original's save on level 0
    // in the crypt's entrance chamber beside the sconce 2869, made by the project's study files from segment-game01): the party stands in the sconce's
    // reach (its sound 591 loops, DoPropSFX_), turns about and walks away until it stops (frame 376), turns about again and walks back into reach
    // (frame 421: the loop again); recorded with the sound trace (PropSoundSessionTests compares the starts and stops)
    private const string SconceSession = "session30-sconce-20261202", SconceFixture = "sconce-game01";
    private const int SconceFrames = 579, SconceDumps = 13;

    /// <summary>The thirtieth measure: the party beside a looping prop sound, away from it and back, replays whole.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheWalkBesideTheSconce() => AssertWhole(SconceSession, SconceFixture, SconceFrames, SconceDumps);

    /// <summary>The eleventh measure: an armed party's fight to the spider's death replays whole, the sheet's turns too.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheProductHoldsTheArmedFightToADeath()
    {
        if (AssertWhole(DeathSession, DeathFixture, DeathFrames, DeathDumps) is not { } replay)
        {
            return;
        }
        Assert.Equal(DeathSheetTurns, replay.SheetTurns);
        Assert.All(replay.SheetResults, r => Assert.Equal(DeathSheetTurns, r.Equal));
    }

    // the session replayed from its fixture: the frames, the dumps, every column on every frame, no dumped field different; rules: Classic unless given
    private static SessionReplay? AssertWhole(string session, string fixture, int frames, int dumps, GameRules? rules = null)
    {
        if (SessionReplayTests.Load(session, fixture) is not { } loaded || SessionReplayTests.ScreenTurns(session) is not { } turns)
        {
            return null;
        }
        var (creatureDumps, objectDumps) = (SessionReplayTests.Dumps("mon", session), SessionReplayTests.Dumps("obj", session));
        Assert.Equal(dumps, creatureDumps.Count);
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns, rules: rules)
        {
            Mouse = SessionReplayTests.Mouse(session), CreatureDumps = creatureDumps, ObjectDumps = objectDumps,
        };
        var results = replay.Run(int.MaxValue, stopWhenAllDiffer: false);
        Assert.Equal(frames, replay.Played);
        var failures = results.Where(r => Columns.Contains(r.Column) && r.Held < frames)
            .Select(r => $"{r.Column}: held {r.Held}, at least {frames} expected; first difference at frame {r.FirstDifference}: {r.Diagnosis}").ToList();
        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures) + Environment.NewLine + replay.Summary());
        var fields = replay.DumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, creature {f.Slot}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(fields.Count == 0, $"{fields.Count} creature fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, fields.Take(40))}");
        var objects = replay.ObjectDumpDifferences.SelectMany(d => d.Value
            .Select(f => $"frame {d.Key}, object {f.Index}: {f.Field} original {f.Original:x8}, product {f.Product:x8}")).ToList();
        Assert.True(objects.Count == 0, $"{objects.Count} object fields differ from the original's dumps:{Environment.NewLine}{string.Join(Environment.NewLine, objects.Take(40))}");
        return replay;
    }
}
