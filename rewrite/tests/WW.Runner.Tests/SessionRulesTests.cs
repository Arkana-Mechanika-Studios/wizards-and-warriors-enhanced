using WW.Core.Composition;
using WW.Core.Items;
using WW.HostApi;
using WW.Runner.Walk;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

/// <summary>
/// The rules of a session in full (round R6 of the project's design notes's rules), over the world code the host runs and the fixture save:
/// every safeguard level against a blow, a missile, a member's area spell and a peaceful NPC, with and without the Safemode Override key, as section 2's table
/// says (and <c>CreatureClick</c>'s, <c>SpellEffects</c>' code); gives between players (an item and gold, to a member in the world); a treasure's experience shared per player; a talk started and answered by a player who is not
/// the host (D19, D20), and its talker leaving in the middle. Needs the game copy and the fixture save.
/// </summary>
// new: no original counterpart; tests of WalkWorld's rules with seats (R6)
public sealed class SessionRulesTests
{
    private const uint CreatureTag = 0x20000000;
    private const int GiveMode = 31, FireBombEffect = 31, Safe = 3, Protected = 2, Deathmatch = 0;
    private const short FullHitPoints = 9999;

    private uint _n;
    private List<Core.Fight.SpellFacts> _spells = [];

    // the levels and the override: whether a harmful click on another player's member is taken (Safe and Protected never, PC Guard with the key, Deathmatch always)
    public static TheoryData<int, bool, bool> OnAMember => new()
    {
        { Safe, false, false }, { Safe, true, false },
        { Protected, false, false }, { Protected, true, false },
        { WalkWorld.PcGuard, false, false }, { WalkWorld.PcGuard, true, true },
        { Deathmatch, false, true }, { Deathmatch, true, true },
    };

    // the levels and the override: whether a member's area spell hurts another player's member (spared at Safe alone, the key changes nothing)
    public static TheoryData<int, bool, bool> AreaOnAMember => new()
    {
        { Safe, false, false }, { Safe, true, false },
        { Protected, false, true }, { Protected, true, true },
        { WalkWorld.PcGuard, false, true }, { WalkWorld.PcGuard, true, true },
        { Deathmatch, false, true }, { Deathmatch, true, true },
    };

    // the levels and the override: whether a harmful click on a peaceful NPC is taken (only with the key, but at Deathmatch always)
    public static TheoryData<int, bool, bool> OnAPeacefulNpc => new()
    {
        { Safe, false, false }, { Safe, true, true },
        { Protected, false, false }, { Protected, true, true },
        { WalkWorld.PcGuard, false, false }, { WalkWorld.PcGuard, true, true },
        { Deathmatch, false, true }, { Deathmatch, true, true },
    };

    /// <summary>A guest's blow (its fight click) on the host's member, at each level, with and without the override key.</summary>
    [Theory]
    [MemberData(nameof(OnAMember))]
    public void ABlowOnAnotherPlayersMemberFollowsTheSafeguard(int level, bool overrideHeld, bool taken)
    {
        if (Session(level) is not var (game, seat, leader, guest))
        {
            return;
        }
        Assert.Equal(taken, Clicks(game, seat, guest, leader, overrideHeld));
    }

    /// <summary>A guest's bow shot (a missile weapon's fight click: the same gate, its class harmful) on the host's member, at each level and key.</summary>
    [Theory]
    [MemberData(nameof(OnAMember))]
    public void AMissileOnAnotherPlayersMemberFollowsTheSafeguard(int level, bool overrideHeld, bool taken)
    {
        if (Session(level) is not var (game, seat, leader, guest))
        {
            return;
        }
        game.World.Inventory.ArmWithBow(guest, 20);
        Assert.Equal(taken, Clicks(game, seat, guest, leader, overrideHeld));
    }

    /// <summary>A guest's member's area spell (a fire bomb at the host's member's feet): it spares the party at Safe only; the key changes nothing.</summary>
    [Theory]
    [MemberData(nameof(AreaOnAMember))]
    public void AnAreaSpellOnAnotherPlayersMemberFollowsTheSafeguard(int level, bool overrideHeld, bool hurts)
    {
        if (Session(level) is not var (game, seat, leader, guest))
        {
            return;
        }
        var world = game.World;
        var fireBomb = _spells.FindIndex(s => s.Id == FireBombEffect);
        Assert.True(fireBomb >= 0, "the spell table has no fire bomb");
        world.Creatures[leader].HitPoints = FullHitPoints;
        var place = world.World.CreatureObjects[leader].CollisionBase;
        world.AtFront(seat.Front!, () =>
        {
            world.Controls.SafeModeOverride = overrideHeld;
            world.Deeds.SpellHitsAt(fireBomb, guest, leader, place);
        });
        Assert.Equal(hurts, world.Creatures[leader].HitPoints < FullHitPoints);
    }

    /// <summary>A guest's fight click on a peaceful NPC (one the party never turned on, talking to nobody): only with the key, but always at Deathmatch.</summary>
    [Theory]
    [MemberData(nameof(OnAPeacefulNpc))]
    public void AnAttackOnAPeacefulNpcFollowsTheSafeguard(int level, bool overrideHeld, bool taken)
    {
        if (Session(level) is not var (game, seat, _, guest))
        {
            return;
        }
        var world = game.World;
        var npc = Enumerable.Range(Core.Creatures.CreatureTable.PartySlots, world.Creatures.Count - Core.Creatures.CreatureTable.PartySlots)
            .FirstOrDefault(s => world.Creatures[s] is { InUse: not 0, DeathState: 0, Npc: { } n } && n.TalkingTo < 0, -1);
        if (npc < 0)
        {
            return;
        }
        Assert.Equal(taken, Clicks(game, seat, guest, npc, overrideHeld));
    }

    /// <summary>
    /// Gives between players (section 2: an item or gold may be given to another player's member): the host's member gives an item, then gold, to the guest's
    /// member beside it, which receives them in its owner's world (its pack); the guest's member gives an item back to the host's. (A give to a member whose player
    /// left: <see cref="TownSeatTests"/>.)
    /// </summary>
    [Fact]
    public void AnItemAndGoldAreGivenToAnotherPlayersMemberInTheWorld()
    {
        if (Session(WalkWorld.PcGuard) is not var (game, seat, leader, guest))
        {
            return;
        }
        var (members, front0) = (game.World.Inventory.Members, game.Seats[0].Front!);
        var item = ItemSlot(members[leader]!);
        if (item < 0)
        {
            return;
        }
        var kind = members[leader]!.Items[item].Id;
        var before = Count(members[guest]!, kind);
        Assert.True(Give(game, front0, leader, guest, item, () => Count(members[guest]!, kind) > before), "the guest's member received no item");
        Assert.Equal(0, game.World.Items.ItemIn(leader, item));                                     // the giver's slot emptied

        // gold: the leader's gold item handed on whole
        members[leader]!.Items[0].Id = Inventory.GoldKind;
        members[leader]!.Items[0].Charges = 250;
        var gold = Inventory.GoldIn(members[guest]!);
        Assert.True(Give(game, front0, leader, guest, 0, () => Inventory.GoldIn(members[guest]!) > gold), "the guest's member received no gold");
        Assert.Equal(gold + 250, Inventory.GoldIn(members[guest]!));

        // the guest gives an item back to the host's member
        var back = ItemSlot(members[guest]!);
        var backKind = members[guest]!.Items[back].Id;
        var had = Count(members[leader]!, backKind);
        Assert.True(Give(game, seat.Front!, guest, leader, back, () => Count(members[leader]!, backKind) > had), "the host's member received no item");
    }

    [Fact]
    public void AWorldGiveOrderCannotCopyAPouchIntoAnotherPlayersPack()
    {
        if (Session(WalkWorld.PcGuard) is not var (game, _, leader, guest))
        {
            return;
        }
        var inventory = game.World.Inventory;
        var giver = inventory.Members[leader]!;
        var receiver = inventory.Members[guest]!;
        const short pouch = 95;
        var slot = inventory.Inventory.FreeSlot(giver, pouch);
        Assert.True(slot >= 0);
        giver.Items[slot].Id = pouch;
        var count = Count(receiver, pouch);
        Assert.False(Give(game, game.Seats[0].Front!, leader, guest, slot, () => Count(receiver, pouch) > count));
        Assert.Equal(pouch, giver.Items[slot].Id);
        Assert.Equal(count, Count(receiver, pouch));
    }

    /// <summary>
    /// A treasure's experience (section 2): to every living member, or to the finder's player's members alone; each player's members, the host's and the
    /// guest's, counted as their own.
    /// </summary>
    [Fact]
    public void ATreasuresExperienceGoesToEveryoneOrToTheFindersPlayer()
    {
        if (Session(WalkWorld.PcGuard) is not var (game, _, leader, guest))
        {
            return;
        }
        var world = game.World;
        var living = world.World.Party.Where(m => world.Creatures[m].DeathState == 0).ToArray();
        var owed = (int[])world.Fight.Book.ExperienceOwed.Clone();
        world.Items.Experience.Share(300, guest, everyone: false);
        Assert.All(living, m => Assert.Equal(m == guest ? 300 : 0, world.Fight.Book.ExperienceOwed[m] - owed[m]));
        world.Items.Experience.Share(500, leader, everyone: false);
        Assert.All(living.Where(m => m != guest), m => Assert.Equal(500, world.Fight.Book.ExperienceOwed[m] - owed[m]));
        Assert.Equal(300, world.Fight.Book.ExperienceOwed[guest] - owed[guest]);
        world.Items.Experience.Share(700, guest, everyone: true);
        Assert.All(living, m => Assert.Equal((m == guest ? 1000 : 1200), world.Fight.Book.ExperienceOwed[m] - owed[m]));
    }

    /// <summary>
    /// The Traveler greets the guest's member as it steps up (<c>NpcRadiusMove_</c>: a steered member that moves) and links it and its whole group (group 0,
    /// every player's members: D19's <c>SetPCLinks_</c>); its lines go to every member linked to it (<c>NetMsg_NPCMSG_</c>). With the host's members within
    /// its farewell reach the host sees the talk's lines, and the question shows in the talker's window alone (D20): the talk stays the guest's when the
    /// host's window finishes a line first (D48; before, the host's member took the talk over and was asked). With the host's members beyond the farewell
    /// reach, <c>CheckNpcBye_</c> (every member of the party, as the original's) sees them off in the greeting's frame and the Traveler's script takes leave:
    /// the host sees nothing. Near, the guest then drops in the middle of the talk, its question unanswered: the talk ends with it, no wait is left for it,
    /// the host is not asked, nothing fails.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Theory]
    [InlineData(7000f, true)]           // inside the farewell reach (10,240), outside the greeting reach (4,096)
    [InlineData(40000f, false)]         // beyond the farewell reach
    public void AGuestTalksAnswersAndLeavesInTheMiddle(float hostAway, bool hostHears)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        const int Traveler = 18, Guest = 1;
        // the guest's member by the Traveler, every other member (the host's) down the road
        var placed = LevelLoader.Placed(start, [242021f, 4000f, 73730f, 512f]);
        var away = new Core.Vec3(242021f, 4000f, 73730f - hostAway);
        placed = placed with { Game = placed.Game with { Members = [.. placed.Game.Members.Select((m, i) => i == Guest ? m : m with { Position = away, WalkGoal = away })] } };
        var game = new WalkGame(placed);
        var host = game.World.Steered;
        if (host == Guest || !game.World.World.Party.Contains(Guest))
        {
            return;
        }
        var guest = Guest;
        var seat = game.AddSeat([guest]);
        // the guest's talk mode (the NPC's question shows its answers there); the save's Traveler let off the wait of its last talk; then the guest steps by
        // it and it greets the member that moved (NpcRadiusMove_), before it could walk off
        var traveler = game.World.Creatures[Traveler];
        Array.Clear(traveler.NpcWait);
        traveler.Npc = traveler.Npc!.Value with { BusyTime = 0 };
        var (seenByHost, seenByGuest) = (new List<string>(), new List<string>());
        var (asked, hostAsked, hostLinked) = (false, false, false);
        Step(game, Idle(0), InterfaceClicks.Ball(0, 33, InterfaceClicks.Talk));
        if (!hostHears)
        {
            // far off: the greeting links the host's members too (group 0), CheckNpcBye_ sees them off in the same frame, and the Traveler's script takes leave
            // of the whole party (its wait set for the guest's member too): nobody hears a talk, the host least of all
            for (var i = 0; i < 300; i++)
            {
                Step(game, Idle(0), Idle(0) with { PressedButtons = (ushort)(i == 0 ? WalkButtons.Forward : 0) });
                hostLinked |= traveler.NpcGreeted[host] != 0;
                hostAsked |= game.Seats[0].LastOverlay.Answers is { Count: > 0 };
                seenByHost.AddRange(game.Seats[0].LastOverlay.Lines);
            }
            Assert.True(traveler.NpcWait[guest] > 0, "the Traveler neither greeted the guest's member nor took leave of it");
            Assert.False(hostLinked);
            Assert.False(hostAsked);
            Assert.DoesNotContain("Traveler", Plain(seenByHost));
            return;
        }
        for (var i = 0; i < 30 && traveler.NpcGreeted[guest] == 0; i++)
        {
            Step(game, Idle(0), Idle(0) with { PressedButtons = (ushort)(i % 2 == 0 ? WalkButtons.Forward : WalkButtons.Back) });
        }
        Assert.True(traveler.NpcGreeted[guest] != 0, $"the Traveler did not greet the guest's member (greeted {string.Join("", traveler.NpcGreeted)})");
        for (var i = 0; i < 600 && !asked; i++)
        {
            Step(game, Idle(0), Idle(0));
            hostLinked |= traveler.NpcGreeted[host] != 0;          // after the greeting's frame: CheckNpcBye_ has seen off the members beyond the farewell reach
            hostAsked |= game.Seats[0].LastOverlay.Answers is { Count: > 0 };
            seenByHost.AddRange(game.Seats[0].LastOverlay.Lines);
            seenByGuest.AddRange(seat.LastOverlay.Lines);
            asked = seat.LastOverlay.Answers is { Count: > 0 };
        }
        Assert.True(hostLinked);                                          // D19: the greeting linked the guest's group, every player's members
        Assert.Contains("Sssstranger", Plain(seenByGuest));
        Assert.Contains("Sssstranger", Plain(seenByHost));                 // D19: every linked member's player sees the lines
        Assert.False(hostAsked);                                          // D20 (and D48): the question is the talker's alone
        Assert.True(asked, $"the guest was not asked the Traveler's question; talking to {traveler.Npc?.TalkingTo}, greeted {string.Join("", traveler.NpcGreeted)}; guest saw {string.Join(" / ", seenByGuest.Distinct())}");
        Assert.Null(game.Seats[0].LastOverlay.Answers);                  // D20: the talker answers, the host is not asked
        // the talker drops in the middle (its question unanswered): its member out of the world, the talk ended with it, no wait left for it; the host plays on
        game.Drop(seat, "Bo");
        for (var i = 0; i < 120; i++)
        {
            Step(game, Idle(0), Idle(0));
        }
        Assert.DoesNotContain(guest, game.World.World.Party);
        Assert.NotEqual(guest, traveler.Npc?.TalkingTo ?? -1);
        Assert.DoesNotContain(traveler.Mind?.Waits ?? [], w => w.Member == guest);
        Assert.Null(game.Seats[0].LastOverlay.Answers);
        Assert.Empty(game.World.Npcs.Faults);
    }

    // a session of two seats over the fixture at a safeguard level: the guest's seat owns a member beside the host's steered one
    private (WalkGame Game, WalkSeat Seat, int Leader, int Guest)? Session(int level)
    {
        if (WalkGameTests.GameFolder() is not { } folder || WW.TestSupport.TestSettings.SaveFile(folder) is not { } save)
        {
            WW.TestSupport.TestSettings.NotRun("NOT RUN: the session's rules need the game copy and the fixture save");
            return null;
        }
        var start = LevelLoader.Load(Content.Saves.SaveGameReader.Parse(File.ReadAllBytes(save)), new WW.TestSupport.FolderGameFiles(folder));
        _spells = [.. start.Game.Spells];
        var game = new WalkGame(start);
        if (game.World.World.Party.Count < 2)
        {
            return null;
        }
        var leader = game.World.Steered;
        var guest = game.World.World.Party.First(m => m != leader);
        game.StartSession(level);
        var seat = game.AddSeat([guest]);
        Step(game, Idle(0), Idle(0));
        return (game, seat, leader, guest);
    }

    // the guest's member's fight click on a creature with the override key held or not, at its own front: whether it took the creature as its target
    private static bool Clicks(WalkGame game, WalkSeat seat, int member, int target, bool overrideHeld)
    {
        var world = game.World;
        world.Controls.Modes[member] = WalkClicks.FightReadyMode;
        world.Creatures[member].Target = Core.Creatures.CreatureTable.NoTarget;
        world.AtFront(seat.Front!, () =>
        {
            world.Controls.SafeModeOverride = overrideHeld;
            world.Clicks!.Click(member, CreatureTag | (uint)target, 0);
        });
        return world.Creatures[member].Target == target;
    }

    // a member's give order (the give mode, the pack slot as its ready data, a click on the receiver at its player's front), then frames until it is done
    private bool Give(WalkGame game, PlayerFront front, int giver, int receiver, int slot, Func<bool> received)
    {
        var world = game.World;
        world.AtFront(front, () =>
        {
            world.Controls.Modes[giver] = GiveMode;
            world.Controls.Data[giver] = slot;
            world.Clicks!.Click(giver, CreatureTag | (uint)receiver, 0);
        });
        for (var i = 0; i < 300 && !received(); i++)
        {
            Step(game, Idle(0), Idle(0));
        }
        for (var i = 0; i < 300 && world.Creatures[giver].Action != Core.Creatures.CreatureAction.Ready; i++)
        {
            Step(game, Idle(0), Idle(0));                         // the giving sequence played out: the giver ready again
        }
        return received();
    }

    // a pack slot holding an item that is not gold (slot 0 is the gold's), or -1
    private static int ItemSlot(Core.Characters.PartyMember member)
    {
        for (var s = 1; s < member.Items.Length; s++)
        {
            if (member.Items[s].Id is > 0 and not Inventory.GoldKind)
            {
                return s;
            }
        }
        return -1;
    }

    private static int Count(Core.Characters.PartyMember member, int kind) => member.Items.Count(i => i.Id == kind);

    // a keyword said in the talk by a seat (its own inputs; the other seat's idle): the talk ball, the keyword's line, Enter
    private void Says(WalkGame game, WalkSeat seat, int place, string keyword)
    {
        FrameInput[] Inputs(FrameInput own) => place == 0 ? [own, Idle(0)] : [Idle(0), own];
        var steered = seat.Interface!.Screen.Steered;
        if (game.World.ReadyModes[steered] != Core.Screens.ModeBalls.TalkMode)
        {
            Step(game, Inputs(InterfaceClicks.Ball(0, 33, InterfaceClicks.Talk)));
        }
        Step(game, Inputs(new FrameInput(0, 33, 0, 0, 0, -1)));
        var lexicon = game.World.Lexicon;
        var lines = seat.Interface.Screen.Talk!.Lines.Select(w => System.Text.Encoding.Latin1.GetString(lexicon.Text(w))).ToList();
        var index = lines.FindIndex(t => string.Equals(t, keyword, StringComparison.OrdinalIgnoreCase));
        Assert.True(index >= 0, $"no keyword {keyword} in {string.Join(", ", lines)}");
        Step(game, Inputs(InterfaceClicks.Answer(0, 33, index)));
        Step(game, Inputs(new FrameInput(0, 33, 0, 0, 0, -1) { Typed = TypedKeys.Of("\r") }));
    }

    private static string Plain(IEnumerable<string> lines) => new([.. string.Concat(lines).Where(ch => ch > ' ')]);

    private FrameOutput[] Step(WalkGame game, params FrameInput[] inputs)
    {
        var frame = _n++;
        return game.Frames([.. inputs.Select(i => i with { FrameNumber = frame })]);
    }
}
