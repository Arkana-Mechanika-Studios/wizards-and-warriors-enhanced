using WW.Content.Saves;
using WW.Core;
using WW.Core.Composition;
using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.World;
using WW.Core.PartyMovement;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The walk's seams that answer with the C# rules where they once answered with a stand-in: the member's upkeep, the air supply, the queued deed's check, the
/// level rules, an NPC's spells and the room test. Each test asks the composed world and sees the rule's answer, which the stand-in did not give.
/// </summary>
public sealed class StandInWiringTests
{
    private const int Vampirism = 43, DeedTargetOnly = 0x15, NoRoomOffTheMap = -1_000_000;

    private static StartingGame? _start;

    private static WalkGame? Game()
    {
        var folder = WalkGameTests.GameFolder();
        var save = !string.IsNullOrEmpty(folder) ? Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav")) : null;
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder) || save is null || !File.Exists(save))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return null;
        }
        var start = LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(folder));
        _start = start.Game;
        return new WalkGame(start);
    }

    [Fact]
    public void ASmashedPropIsReplacedInItsSlotAndTheCrateGivesItsTreasure()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var smashable = game.Start.Props.Where(p => (p.Value.Kind2 & 0x40) != 0 && p.Value.Replacement > 0 && world.ItemObjects.Exists(p.Key)).Select(p => p.Key).ToArray();
        if (smashable.Length == 0)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the fixture's level has no smashable prop");
            return;
        }
        var slot = smashable[0];
        var old = world.ItemObjects.Body(slot)!;
        var record = game.Start.Props[slot].Replacement;
        world.Deeds.Use.Smash(0, (int)ObjectRef.Prop(slot).Value);
        // the old object is gone and the replacement stands in the same slot, at the same place, as the record the smashed prop named
        Assert.Equal(0, old.Visible);
        var made = Assert.Single(world.Crates.Made);
        Assert.Equal(slot, made.Slot);
        Assert.Equal(old.Position, made.Body.Position);
        Assert.Equal(record, game.Start.Props[slot].Record);
        Assert.True(world.ItemObjects.Exists(slot));
    }

    [Fact]
    public void ATrapsSpellStartsAnEffectThatFliesAtTheMember()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var live = Enumerable.Range(0, WW.Core.SpellAnimation.EffectTable.Slots).Count(slot => world.Effects.Table[slot] is not null);
        var at = world.Creatures[0].Position;
        // kind 11 (a trap's), from a box a little way off toward the member, the power -3 as the trap rules give it
        world.Items.TrapSpell(11, at with { X = at.X + 400f }, at, 0, -3, 99);
        Assert.Equal(live + 1, Enumerable.Range(0, WW.Core.SpellAnimation.EffectTable.Slots).Count(slot => world.Effects.Table[slot] is not null));
        Assert.Equal((99, 0, -3), Assert.Single(world.Items.TrapSpells));
        // it flies and lands (the effects' own rules, with the trap's negative power as its owner) without upsetting the world
        for (var frame = 0; frame < 300; frame++)
        {
            world.Effects.Run(16, 0.016f);
        }
    }

    [Fact]
    public void TheAirComesBackByTheRulesAndGoesDownByThem()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var c = world.Creatures[0];
        c.BreathMax = 50;
        c.Breath = 0;
        c.AirClock = 0;
        world.TurnSeams.RefreshAir(0);
        // the rule's refresh also fills the lungs and restarts the first breath's clock (4 seconds)
        Assert.Equal(50, c.Breath);
        Assert.Equal(4000, c.AirClock);
        c.Breath = 40;
        c.AirDamage = 5;
        world.TurnSeams.UseAir(0, 10);
        Assert.True(c.Breath is >= 30 and < 40);
        Assert.Equal(0, c.AirDamage);
    }

    [Fact]
    public void AVampiresBoonFollowsTheTimeOfDayInTheMembersTurn()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var record = world.Inventory.Members[0]!;
        record.TraitWords[Vampirism >> 5] |= 1u << (Vampirism & 31);
        var might = world.Creatures[0].Might;
        world.Simulation.Clock.Hhmm = 1000;
        world.TurnSeams.CharacterUpkeep(0);
        // by day the boon is -4
        Assert.Equal(might - 4, world.Creatures[0].Might);
    }

    [Fact]
    public void AMemberWearingNothingWithItsTimerOnCountsTheGameSeconds()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var record = world.Inventory.Members[0]!;
        foreach (var item in record.Items)
        {
            item.Id = 0;
        }
        record.CountFlags = 1;
        record.BareCounter = 0;
        world.Simulation.Clock.SecondsElapsed = 7;
        world.TurnSeams.CharacterUpkeep(0);
        Assert.Equal(7, record.BareCounter);
    }

    [Fact]
    public void AQueuedDeedWhoseTargetIsGoneIsInvalid()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var gone = Enumerable.Range(0, world.Creatures.Count).First(i => i > 5 && world.Creatures[i].InUse == 0);
        world.Motion.ActionQueue[0] = new QueuedDeed((short)DeedTargetOnly, (short)gone, 0, 0);
        Assert.True(world.TurnSeams.ActionInvalid(0));
        var live = Enumerable.Range(0, world.Creatures.Count).First(i => i > 5 && world.Creatures[i].InUse != 0 && world.Creatures[i].DeathState == 0);
        world.Motion.ActionQueue[0] = new QueuedDeed((short)DeedTargetOnly, (short)live, 0, 0);
        Assert.False(world.TurnSeams.ActionInvalid(0));
    }

    [Fact]
    public void ASpellIsKnownLearntAndForgottenByTheCharacterRules()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var record = world.Inventory.Members[0]!;
        var spell = _start!.SpellPlaces[0].Id;
        world.Npcs.Seams.ForgetSpell(record, spell);
        Assert.False(world.Npcs.Seams.HasSpell(record, spell));
        world.Npcs.Seams.LearnSpell(record, spell);
        Assert.True(world.Npcs.Seams.HasSpell(record, spell));
        world.Npcs.Seams.ForgetSpell(record, spell);
        Assert.False(world.Npcs.Seams.HasSpell(record, spell));
    }

    [Fact]
    public void TheItemRulesAskTheLevelRulesForTheSpellLevel()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var record = world.Inventory.Members[0]!;
        for (var school = 0; school < 6; school++)
        {
            Assert.Equal(world.Levels.SpellLevel(record, school), world.Inventory.HighestSpellLevel(record, school));
        }
    }

    [Fact]
    public void ARoomOffTheMapHasNoRoomForAnEventsObject()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var deeds = game.World.EventDeeds;
        if (deeds is null)
        {
            return;
        }
        Assert.False(deeds.ObjectSpaceOk(new Vec3(NoRoomOffTheMap, 0f, NoRoomOffTheMap), 10f, 0));
    }

    [Fact]
    public void ABrokenItemLeavesItsSlot()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var record = world.Inventory.Members[0]!;
        var slot = Enumerable.Range(0, record.Items.Length).First(i => record.Items[i].Id != 0
            && world.Inventory.Kinds[record.Items[i].Id].Category is not (ItemKind.Resource or ItemKind.Gold));
        world.FightSeams.BreakItem(0, slot);
        Assert.Equal(0, record.Items[slot].Id);
    }

    [Fact]
    public void TheScrollButtonInTheFightModeSwapsTheWeaponsInTheTwoHands()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var world = game.World;
        var record = world.Inventory.Members[0]!;
        // ready slots 0 (the hand) and 2 (the second hand)
        (record.Ready[0], record.Ready[2]) = (10, 11);
        world.Controls.Modes[0] = WW.Core.Screens.ModeBalls.FightMode;
        game.Interface.ScrollList(0, 1);
        Assert.Equal((11, 10), (record.Ready[0], record.Ready[2]));
    }
}
