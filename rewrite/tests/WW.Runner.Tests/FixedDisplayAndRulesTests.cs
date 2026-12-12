using WW.Content.Saves;
using WW.Core;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.Core.SpellAnimation;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The Fixed-only switches of the effects, the creatures and the sheet, on the walk of the fixture save100-game00 played Classic and
/// Fixed: Classic keeps the original's behaviour, Fixed changes it. Each test failed before its switch was read.
/// </summary>
// new: tests EffectMaking (1.1.17a-c), CreatureTurn.BeginFade (1.1.4), EventInstructions.EffectAtCreature (1.1.18a), AllySpellTargets (1.1.16),
// WalkCreatureSeams.Move (1.5.4), MemberForms.SheetModel (1.1.24), JournalValues (8.9) and WeaponChoice.ReQuiver (G40) under both presets
public sealed class FixedDisplayAndRulesTests
{
    private const int LightBeam = 45, Collapse = 48, Lightning = 2;

    // the walk of save100-game00 under the rules given
    internal static WalkGame? Walk(GameRules rules)
    {
        var game = WalkGameTests.GameFolder();
        if (game is null || TestSettings.SaveFile(game) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture save");
            return null;
        }
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)) with { GameRules = rules }, new FolderGameFiles(game)));
    }

    // the walk with the collapse model's first range starting at a frame of its own
    private static WalkGame? WithCollapseFrom(GameRules rules, int first)
    {
        var game = WalkGameTests.GameFolder();
        if (game is null || TestSettings.SaveFile(game) is not { } save)
        {
            return null;
        }
        var start = LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)) with { GameRules = rules }, new FolderGameFiles(game));
        var frames = start.Game.EffectModelFrames.ToDictionary(p => p.Key, p => p.Value);
        frames[EffectModelKind.Collapse] = frames[EffectModelKind.Collapse] with { First = first };
        return new WalkGame(start with { Game = start.Game with { EffectModelFrames = frames } });
    }

    // an effect of a kind from the steered member's place to a place far away: its record
    private static Effect Made(WalkGame walk, int kind, float far = 20000f)
    {
        var start = walk.World.Creatures[walk.World.Steered].Position;
        var slot = walk.World.Effects.Making.Make(kind, start, start with { X = start.X + far }, -1, -1, -1, 0);
        Assert.True(slot >= 0, "no free effect slot");
        return walk.World.Effects.Table[slot]!;
    }

    [Fact]
    public void ALightBeamStopsAtItsReachInFixed()
    {
        if (Walk(GameRules.Classic) is not { } classic || Walk(GameRules.Fixed) is not { } @fixed)
        {
            return;
        }
        Assert.Equal(20000f, Made(classic, LightBeam).Travel);
        Assert.Equal(14336f, Made(@fixed, LightBeam).Travel);
    }

    [Fact]
    public void TheCollapseStartsAtItsOwnFirstFrameInFixed()
    {
        if (Walk(GameRules.Classic) is not { } classic || Walk(GameRules.Fixed) is not { } @fixed)
        {
            return;
        }
        // the game's models all start their first range at frame 0, so the two draw alike; a collapse model of its own first frame shows the switch
        Assert.Equal(classic.World.Effects.Seams.ModelFirstFrame(EffectModelKind.Collapse), classic.World.Effects.Seams.ModelFirstFrame(EffectModelKind.Cylinder));
        (classic, @fixed) = (WithCollapseFrom(GameRules.Classic, 5)!, WithCollapseFrom(GameRules.Fixed, 5)!);
        var seams = classic.World.Effects.Seams;
        var (own, cylinder) = (seams.ModelFirstFrame(EffectModelKind.Collapse), seams.ModelFirstFrame(EffectModelKind.Cylinder));
        Assert.NotEqual(own, cylinder);
        Assert.Equal(cylinder, Made(classic, Collapse).Model!.Frame);
        Assert.Equal(own, Made(@fixed, Collapse).Model!.Frame);
    }

    [Fact]
    public void LightningLeavesTheTrailsMarksInFixed()
    {
        foreach (var (rules, kept) in new[] { (GameRules.Classic, false), (GameRules.Fixed, true) })
        {
            if (Walk(rules) is not { } walk)
            {
                return;
            }
            var trails = walk.World.Effects.Trails;
            foreach (var t in trails.All)
            {
                t.Hit = 1;
            }
            var slot = walk.World.Effects.Making.Make(Lightning, default, new Vec3(1000f, 0f, 0f), -1, -1, -1, 0);
            Assert.InRange(slot, 0, Core.Particles.ParticleTrails.Count - 1);
            Assert.Equal(kept ? 1 : 0, trails.All[slot].Hit);
        }
    }

    [Fact]
    public void AFadeStartOf128OrMoreIsTheMostTranslucentInFixed()
    {
        foreach (var (rules, level) in new[] { (GameRules.Classic, 0), (GameRules.Fixed, 8) })
        {
            if (Walk(rules) is not { } walk)
            {
                return;
            }
            var mon = Enumerable.Range(CreatureTable.PartySlots, CreatureTable.Slots - CreatureTable.PartySlots).First(c => walk.World.World.CreatureObjects.ContainsKey(c));
            walk.World.Load.Fade!(mon, 1, 200, 0, 500);
            Assert.Equal(level, walk.World.World.CreatureObjects[mon].LightFlags >> 4);
        }
    }

    [Fact]
    public void AnEventsEffectAtAMemberLeavesItWhereItStandsInFixed()
    {
        foreach (var (rules, lifted) in new[] { (GameRules.Classic, true), (GameRules.Fixed, false) })
        {
            if (Walk(rules) is not { } walk)
            {
                return;
            }
            var member = walk.World.Creatures[0];
            var before = member.Position.Y;
            walk.World.Events!.Instructions.EffectAtCreature(Lightning, -1, 0, member.Position with { Y = member.Position.Y + 2000f }, 0);
            walk.World.Events.Instructions.EffectAtCreature(Lightning, -1, 0, member.Position with { Y = member.Position.Y + 2000f }, 0);
            Assert.Equal(lifted, member.Position.Y > before + 1f);
        }
    }

    // a creature's search for its Stone to Flesh's target (spell 84, a cure) with every other creature near it turned to stone: whom it chose, or -1
    private static int StoneToFleshTarget(WalkGame walk, int caster)
    {
        var w = walk.World;
        for (var c = CreatureTable.PartySlots; c < CreatureTable.Slots; c++)
        {
            if (c != caster && w.Creatures[c].InUse != 0 && w.Creatures[c].DeathState == 0 && w.Creatures[c].Npc is null)
            {
                w.Creatures[c].DeathState = DeathStates.Stone;
            }
        }
        w.Allies.Choose(caster, 8000, 84, 3);
        return w.Creatures[caster].Target;
    }

    [Fact]
    public void AlliesCastStoneToFleshOnACompanionTurnedToStoneInFixed()
    {
        if (Walk(GameRules.Classic) is not { } classic || Walk(GameRules.Fixed) is not { } @fixed)
        {
            return;
        }
        var casters = Enumerable.Range(CreatureTable.PartySlots, CreatureTable.Slots - CreatureTable.PartySlots)
            .Where(c => @fixed.World.Creatures[c].InUse != 0 && @fixed.World.Creatures[c].DeathState == 0 && @fixed.World.Creatures[c].Npc is null).ToArray();
        var caster = casters.FirstOrDefault(c => StoneToFleshTarget(Walk(GameRules.Fixed)!, c) >= CreatureTable.PartySlots, -1);
        Assert.True(caster >= 0, "no creature of the level finds a companion turned to stone in Fixed");
        Assert.Equal(CreatureTable.NoTarget, StoneToFleshTarget(classic, caster));
    }

    [Fact]
    public void AStandingCreatureTakesNoOtherCreaturesBumpInFixed()
    {
        foreach (var (rules, kept) in new[] { (GameRules.Classic, true), (GameRules.Fixed, false) })
        {
            if (Walk(rules) is not { } walk)
            {
                return;
            }
            var w = walk.World;
            var slots = Enumerable.Range(CreatureTable.PartySlots, CreatureTable.Slots - CreatureTable.PartySlots)
                .Where(c => w.Creatures[c].InUse != 0 && w.Creatures[c].DeathState == 0 && w.World.CreatureObjects.ContainsKey(c) && w.Creatures[c].Type is not null).Take(3).ToArray();
            var (mover, bumped, still) = (w.World.CreatureObjects[slots[0]], w.World.CreatureObjects[slots[1]], w.World.CreatureObjects[slots[2]]);
            // the mover walks through the other's place: its move meets it
            var at = w.Creatures[slots[1]].Position;
            var old = at with { X = at.X - 600f };
            w.Creatures[slots[0]].Position = old;
            mover.SetCollisionBase(old);
            w.Creatures[slots[0]].Position = at with { X = at.X + 600f };
            var first = w.CreatureSeams.Move(new Core.Walking.WalkMove(mover, old, mover.ModelRadius, 0));
            Assert.NotEqual(0, first.HitObject);
            // a stationary creature's move writes no hit: Classic reads the last move's
            w.Creatures[slots[2]].Type = w.Creatures[slots[2]].Type! with { KindFlags = 0x80 };
            var second = w.CreatureSeams.Move(new Core.Walking.WalkMove(still, still.CollisionBase, still.ModelRadius, 0));
            Assert.Equal(kept ? first.HitObject : 0, second.HitObject);
        }
    }

    [Fact]
    public void TheSheetShowsTheShipsFormInFixed()
    {
        var member = new PartyMember { WisdomTest = 3, ModelPicture = 4 };
        Assert.Equal(4, MemberForms.SheetModel(member, GameRules.Classic));
        Assert.Equal(MemberForms.Model(member), MemberForms.SheetModel(member, GameRules.Fixed));
        Assert.NotEqual(4, MemberForms.Model(member));
    }

    [Fact]
    public void TheJournalListsAFourthClassInFixed()
    {
        var member = new PartyMember();
        member.RoleLevels[1] = 5;
        member.RoleLevels[2] = 4;
        member.RoleLevels[3] = 3;
        Assert.Equal([1, 2], JournalClasses.OnPage(member, GameRules.Classic, 0));
        Assert.Equal([1, 2, 3], JournalClasses.OnPage(member, GameRules.Fixed, 0));
        Assert.Equal(1, JournalClasses.Pages(member, GameRules.Fixed));
    }

    [Fact]
    public void TheJournalListsEveryClassInFixedOnFurtherPages()
    {
        // a member of every role but its current one (0): fourteen others, levels 14 down to 1
        var member = new PartyMember();
        for (var r = 1; r < PartyMember.RoleCount; r++)
        {
            member.RoleLevels[r] = (byte)(PartyMember.RoleCount - r);
        }
        Assert.Equal(1, JournalClasses.Pages(member, GameRules.Classic));
        Assert.Equal([1, 2], JournalClasses.Others(member, GameRules.Classic));
        Assert.Equal(2, JournalClasses.Pages(member, GameRules.Fixed));
        Assert.Equal([1, 2, 3], JournalClasses.OnPage(member, GameRules.Fixed, 0));
        Assert.Equal(Enumerable.Range(4, 11), JournalClasses.OnPage(member, GameRules.Fixed, 1));
        // all fifteen roles with a level: the twelve past the first page's three fill the second page
        member.RoleLevels[0] = 1;
        Assert.Equal(2, JournalClasses.Pages(member, GameRules.Fixed));
    }

    [Fact]
    public void ABiteUnderWayKeepsItsHandInFixed()
    {
        foreach (var (rules, slot) in new[] { (GameRules.Classic, (short)-1), (GameRules.Fixed, (short)59) })
        {
            if (Walk(rules) is not { } walk)
            {
                return;
            }
            var pc = walk.World.Inventory.Members[0]!;
            var c = walk.World.Creatures[0];
            foreach (var pouch in new[] { 66, 67, 68, 69, 70 })
            {
                pc.Items[pouch].Id = 0;     // no worn weapon, no bow, nothing to throw
            }
            pc.Ready[2] = -1;
            pc.Ready[3] = 59;
            (c.Action, c.AttackHand) = (CreatureAction.Attacking, 3);
            walk.World.Deeds.Weapons.ReQuiver(0);
            Assert.Equal(slot, pc.Ready[3]);
        }
    }

    [Fact]
    public void AChangeOfRobesKeepsTheBodysAnimationFixUpsInFixed()
    {
        foreach (var (rules, kept) in new[] { (GameRules.Classic, false), (GameRules.Fixed, true) })
        {
            if (Walk(rules) is not { } walk)
            {
                return;
            }
            var body = walk.World.World.CreatureObjects[0];
            var loaded = body.Sequences?.ToArray() ?? [];
            walk.World.Forms.ChangeModel(0);
            Assert.Equal(kept, loaded.SequenceEqual(body.Sequences?.ToArray() ?? []));
        }
    }

    /// <summary>A blow from a hand with no slot (the bite's, cleared before it lands) reads the word before the items, as the original does: no fault (both modes).</summary>
    [Fact]
    public void ABlowFromAnEmptyHandSlotLandsWithoutAFault()
    {
        foreach (var rules in new[] { GameRules.Classic, GameRules.Fixed })
        {
            if (Walk(rules) is not { } walk)
            {
                return;
            }
            var w = walk.World;
            var target = Enumerable.Range(CreatureTable.PartySlots, CreatureTable.Slots - CreatureTable.PartySlots)
                .First(c => w.Creatures[c].InUse != 0 && w.Creatures[c].DeathState == 0 && w.World.CreatureObjects.ContainsKey(c));
            w.Inventory.Members[0]!.Ready[3] = -1;
            (w.Creatures[0].Action, w.Creatures[0].ActionArg, w.Creatures[0].AttackHand) = (CreatureAction.Attacking, (short)CreatureAction.Attacking, 3);
            var landed = Record.Exception(() => w.Fight.Landing.Land(0, target, 0));
            Assert.Null(landed);
        }
    }

    // the loot words of Ice Elementals (kind 342: stat ankhs at 50 %) summoned by the steered member
    private static short[]? SummonedLoot(GameRules rules)
    {
        if (Walk(rules) is not { } walk)
        {
            return null;
        }
        var w = walk.World;
        walk.Frame(new FrameInput(0, 45, 0, 0, 0, -1));
        var at = default(Vec3);
        var came = w.Deeds.Summons!.Summon(w.Steered, 342, 4, ref at, 0, 1);
        Assert.True(came >= 1, "nothing came");
        return [.. w.MadeCreatures.SelectMany(slot => w.Creatures[slot].Loot)];
    }

    [Fact]
    public void SummonedCreaturesCarryNoLootInFixed()
    {
        if (SummonedLoot(GameRules.Classic) is not { } classic || SummonedLoot(GameRules.Fixed) is not { } @fixed)
        {
            return;
        }
        Assert.Contains(classic, l => l != 0);
        Assert.All(@fixed, l => Assert.Equal(0, l));
    }

    [Fact]
    public void TheWarlocksHelpNamesTheMoonAndFiendSchoolsInFixed()
    {
        if (WalkGameTests.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the role help needs WW_GAME_DIR");
            return;
        }
        var strings = WW.Content.Text.TextReaders.ReadStrings(new FolderGameFiles(game).Read(WW.Content.Text.TextReaders.StringFile));
        const int Warlock = 11, Wizard = 1;
        Assert.Contains("all the different varieties", CreationHelp.RoleHelpText(Warlock, strings, GameRules.Classic), StringComparison.Ordinal);
        Assert.Equal(CreationHelp.WarlockHelpFixed, CreationHelp.RoleHelpText(Warlock, strings, GameRules.Fixed));
        Assert.Contains("Moon and Fiend", CreationHelp.WarlockHelpFixed, StringComparison.Ordinal);
        Assert.Equal(strings.Text(5500 + Wizard), CreationHelp.RoleHelpText(Wizard, strings, GameRules.Fixed));
    }
}
