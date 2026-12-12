using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.Sound;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The attack key (<see cref="WalkCommands.Attack"/>) in scripted fights on the fixture save100-game00: a Rogue Leader (kind 178) is called up beside the party
/// and the steered member turns until it stands in front; the key, with the pointer on nothing, strikes it with the readied weapon (the member's target becomes
/// the leader and the leader is hurt), casts a readied harming spell at it (the spell's deed is queued at the leader), and with nothing in reach gives the
/// click's refusal sound and no order. Without the game folder or the fixture the tests report NOT RUN.
/// </summary>
// new: tests AttackKey and WalkGame's attack key (GitHub issue #3)
public sealed class AttackKeyTests
{
    private const uint FrameMs = 33;
    private const int RogueLeader = 178, Approach = 900, Fighting = 1500;
    private const string OnLevel0 = "save100-game00.sav";

    [Fact]
    public void TheKeyStrikesTheFoeInFrontWithTheReadiedWeapon()
    {
        if (Loaded() is not { } game)
        {
            return;
        }
        var (n, member, leader) = LeaderInReach(game, WalkClicks.FightReadyMode);
        var world = game.World;
        var before = world.Messages!.Sent.Count;
        game.Frame(Attack(n++));
        Assert.Equal(leader, world.Creatures[member].Target);
        // the blow: the member's swing at the leader, a line of the fight's (whether it lands is the fight's rules)
        var swing = $"{game.Start.Texts!.MemberNames[member]} swings at a Rogue Leader";
        for (var end = n + Fighting; n < end && !world.Messages.Sent.Skip(before).Contains(swing); n++)
        {
            game.Frame(InterfaceClicks.Keeping(game, member, new FrameInput(n, FrameMs, 0, 0, 0, -1)));
        }
        Assert.Contains(swing, world.Messages.Sent.Skip(before));
    }

    [Fact]
    public void TheKeyCastsAReadiedHarmingSpellAtTheFoeInFront()
    {
        if (Loaded() is not { } game)
        {
            return;
        }
        var world = game.World;
        var (n, member, leader) = LeaderInReach(game, WalkClicks.SpellReadyMode);
        game.Frame(Attack(n));
        var deed = world.Motion.ActionQueue[member];
        Assert.Equal(SpellOrder.DeedSpell, deed.Action);
        Assert.Equal(leader, deed.Target);
        Assert.Equal(world.Controls.Data[member], deed.Argument);
    }

    [Fact]
    public void WithNothingInReachTheKeyIsRefused()
    {
        if (Loaded() is not { } game)
        {
            return;
        }
        var world = game.World;
        game.Frame(new FrameInput(0, FrameMs, 0, 0, 0, -1));
        var member = world.Steered;
        var before = world.Motion.ActionQueue[member];
        var target = world.Creatures[member].Target;
        game.Frame(Attack(1));
        Assert.Contains(game.LastSounds, c => c.Sound == InterfaceSounds.Refuse);
        Assert.Equal(before, world.Motion.ActionQueue[member]);
        Assert.Equal(target, world.Creatures[member].Target);
    }

    [Fact]
    public void TheKeyIsBoundToFAndTheOriginalsMapLeavesItFree()
    {
        Assert.Equal(["F"], Menus.KeySettings.Defaults["Attack"]);
        Assert.DoesNotContain(Menus.KeySettings.Defaults.Where(a => a.Key != "Attack"), a => a.Value.Contains("F", StringComparer.OrdinalIgnoreCase));
        Assert.Equal("FightHotkey", Menus.KeySettings.Actions[Menus.KeySettings.Actions.ToList().IndexOf("Attack") - 1]);
    }

    // a frame with the attack key pressed and the pointer on nothing
    private static FrameInput Attack(uint n) => new FrameInput(n, FrameMs, 0, 0, 0, -1) with { Commands = WalkCommands.Attack };

    // a Rogue Leader called up beside the party, the steered member readied (the fight's mode, or a harming spell of a school it has, its mana full), then
    // turned to the left until the key's choice is the leader: the frame number next, the member and the leader's slot
    private static (uint Frame, int Member, int Leader) LeaderInReach(WalkGame game, int mode)
    {
        var world = game.World;
        game.Frame(new FrameInput(0, FrameMs, 0, 0, 0, -1));
        var party = world.World.Party;
        var member = mode == WalkClicks.SpellReadyMode ? party.First(m => world.Inventory.Members[m]!.MaxMana.Any(x => x > 0)) : party[0];
        uint n = 1;
        game.Frame(InterfaceClicks.Portrait(n++, FrameMs, party.IndexOf(member)));
        Assert.Equal(member, world.Steered);
        if (mode == WalkClicks.FightReadyMode)
        {
            game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Fight));
        }
        else
        {
            var pc = world.Inventory.Members[member]!;
            var school = Enumerable.Range(0, pc.MaxMana.Length).First(s => pc.MaxMana[s] > 0);
            var row = Enumerable.Range(0, game.Start.Spells.Count).First(r => game.Start.Spells[r] is { Targeting: 0, NeedsTarget: 1 } s && s.School == school);
            pc.Mana[school] = pc.MaxMana[school];
            // the spell kept for the magic ball, then the ball clicked: the member readies it as the spell book's choice leaves it
            game.Interface.Modes.KeptSpell[member] = row;
            game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Magic));
            Assert.Equal(WalkClicks.SpellReadyMode, world.Controls.Modes[member]);
        }
        var at = world.World.CreatureObjects[member].CollisionBase;
        var summons = world.Deeds.Summons ?? throw new InvalidOperationException("no summoning in the walk");
        Assert.True(summons.Summon(-1, RogueLeader, 1, ref at, 0, 1) > 0, "no Rogue Leader came");
        var leader = Enumerable.Range(CreatureTable.PartySlots, world.Creatures.Count - CreatureTable.PartySlots).Where(m => world.Creatures[m].Kind == RogueLeader)
            .MinBy(m => game.Interface.Apart(member, m).Distance);
        for (var end = n + Approach; n < end; n++)
        {
            if (AttackKey.Target(world, game.Interface.Apart, member, 0) is var tag and not 0 && (int)(tag & 0xFFFF) == leader)
            {
                return (n, member, leader);
            }
            // the member turns to the leader, then walks to it
            game.Frame(new FrameInput(n, FrameMs, (ushort)(Facing(world, member, leader) > 0.95 ? WalkButtons.Forward : WalkButtons.TurnLeft), 0, 0, -1));
        }
        throw new Xunit.Sdk.XunitException($"the Rogue Leader never stood in reach in front of the member: {game.Interface.Apart(member, leader)} apart");
    }

    // the cosine of the angle between the way the member faces and the way to the creature, on the ground's plane
    private static double Facing(WalkWorld world, int member, int creature)
    {
        var (me, it) = (world.Creatures[member], world.Creatures[creature]);
        var (fx, fz, dx, dz) = ((double)me.Facing.X, (double)me.Facing.Z, (double)(it.Position.X - me.Position.X), (double)(it.Position.Z - me.Position.Z));
        return ((fx * dx) + (fz * dz)) / Math.Max(1e-6, Math.Sqrt(((fx * fx) + (fz * fz)) * ((dx * dx) + (dz * dz))));
    }

    private static WalkGame? Loaded()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", OnLevel0));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: AttackKeyTests needs the game folder and fixtures/{OnLevel0}");
            return null;
        }
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(folder)).WithoutSavedReadyModes());
    }
}
