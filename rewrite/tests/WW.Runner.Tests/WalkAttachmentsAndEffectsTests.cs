using WW.TestSupport;
using WW.Core.Creatures;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Missiles;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk on the user's save:
/// - every body has its model's attach points (the filtered set a body model keeps), an arrow hangs in the hand and sticks in the spider, both drawn
///   at their points; a tree between the archer and the spider stops the arrow (the missiles' sweep through the level's objects, ObjectCollider);
/// - the spells' effects (below): a cast makes its effect, which flies frame by frame, lands its spell at the tip and ends, all through the C#.
/// Every check reads the C# state.
/// </summary>
// new: replaces nothing in the original; the walk's check of the parts and the spells' effects
public sealed class WalkAttachmentsAndEffectsTests
{
    private const int FrameMs = 33, Spider = 62, Arrows = 60, ClickEvery = 30, Caster = 4, BurnId = 20;
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, BowRange = 3000f;
    // behind trees 1536 and 1537 as seen from the spider (the arrows' arc meets 1536)
    private const float BehindTreeX = 96697f, BehindTreeZ = 30000f;
    private const uint CreatureTag = 0x20000000, PropTag = 0x08000000, TagKind = 0xFF000000;

    internal static WalkStart? Load()
    {
        var game = WalkGameTests.GameFolder();
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game!)).WithoutSavedReadyModes();
    }

    // a frame of the test's input; with keep, the player keeps the steering on that member through a fight (InterfaceClicks.Keeping)
    internal static void Frame(WalkGame game, ref uint n, WalkButtons buttons = WalkButtons.None, int pick = -1, int keep = -1) =>
        game.Frame(InterfaceClicks.Keeping(game, keep, new FrameInput(n++, FrameMs, (ushort)buttons, 0, 0, pick)));

    internal static int PickOf(WalkGame game, uint tag) => Enumerable.Range(0, 40000).First(p => game.Scene.TagOf(p) == tag);

    /// <summary>
    /// The effects' data the walk starts with: every named effect model's first two animations (from <c>models/efx/</c>), and the cache's set lengths for the 93
    /// named items (all with frames).
    /// </summary>
    [Fact]
    public void TheEffectsModelsAndSetsAreRead()
    {
        if (Load() is not { } start)
        {
            return;
        }
        Assert.Equal(Enum.GetValues<WW.Core.SpellAnimation.EffectModelKind>().Length, start.Game.EffectModelFrames.Count);
        Assert.All(start.Game.EffectModelFrames.Values, f => Assert.True(f.Last >= f.First));
        Assert.Equal(WW.Content.ExeTables.EffectCacheTables.Items, start.Game.EffectSetFrames.Count);
        Assert.Equal(WW.Content.ExeTables.EffectCacheTables.Items - 1, start.Game.EffectSetFrames.Count(n => n > 0));
    }

    /// <summary>
    /// The bodies' attach points come from their models, read as the original's body loaders read them: the filtered set (<c>SetModelReadDefaults_</c>) only. A
    /// member's hands (13 and 14) are there; point 2, which the filter drops, is not.
    /// </summary>
    [Fact]
    public void TheBodiesHaveTheirModelsAttachPoints()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + BowRange, TowardsTheSpider]));
        var member = game.World.World.CreatureObjects[start.Game.Steered];
        Assert.NotNull(member.Attachments);
        Assert.True(member.Attachments!.Has(13) && member.Attachments.Has(14));
        Assert.False(member.Attachments.Has(2));
        Assert.True(member.Parts.Length >= member.Attachments.Count);
        var spider = game.World.World.CreatureObjects[Spider];
        Assert.NotNull(spider.Attachments);
        Assert.Contains(Enumerable.Range(0, spider.Attachments!.Count), spider.Attachments.Has);
    }

    /// <summary>
    /// An arrow in the hand hangs on its attach point (the Hang) and the scene draws it there, as the parent's child; a hit leaves the arrow stuck in the spider
    /// (Missile_Attach_ through the spider's points), drawn on the spider.
    /// </summary>
    [Fact]
    public void AnArrowHangsInTheHandAndSticksInTheSpider()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + BowRange, TowardsTheSpider]));
        var steered = start.Game.Steered;
        game.World.Inventory.ArmWithBow(steered, Arrows);
        uint n = 0;
        game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Fight));
        var pick = PickOf(game, CreatureTag | Spider);
        var spiderBody = game.World.World.CreatureObjects[Spider];
        bool inHand = false, onSpider = false;
        for (var i = 0; i < 4000 && !(inHand && onSpider); i++)
        {
            var click = i % ClickEvery == 0;
            Frame(game, ref n, click ? WalkButtons.Use : WalkButtons.None, click ? pick : -1, steered);
            foreach (var o in game.Scene.Build(0).ObjectSpan)
            {
                if (o.Parent.IsNone)
                {
                    continue;
                }
                var parent = game.Scene.TagOf(o.Parent.Value);
                inHand |= parent == (CreatureTag | (uint)steered) && o.Kind == SceneObjectKind.Item;
                onSpider |= parent == (CreatureTag | Spider) && o.Kind == SceneObjectKind.Item && spiderBody.Parts[o.AttachPoint] is not null;
            }
        }
        Assert.True(inHand, "no arrow was drawn in the member's hand");
        Assert.True(onSpider, "no arrow stuck in the spider");
    }

    /// <summary>
    /// What hangs on a hidden body is hidden with it, as the original's <c>Model_Draw_</c> skips a body whose visible byte is 0 and its attachments' loop with it:
    /// the arrow in the hand of the steered member, the camera man whose body the view hides, is not drawn (an arrow stuck in it would otherwise ride in front
    /// of the view and turn with the pointer's look, the play test's arrow stuck to the pointer); shown again, the member's arrow is drawn.
    /// </summary>
    [Fact]
    public void WhatHangsOnAHiddenMemberIsNotDrawn()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + BowRange, TowardsTheSpider]));
        var steered = start.Game.Steered;
        game.World.Inventory.ArmWithBow(steered, Arrows);
        uint n = 0;
        game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Fight));
        var pick = PickOf(game, CreatureTag | Spider);
        var body = game.World.World.CreatureObjects[steered];
        SceneObject[] Hanging() => [.. game.Scene.Build(0).ObjectSpan.ToArray().Where(o => !o.Parent.IsNone && game.Scene.TagOf(o.Parent.Value) == (CreatureTag | (uint)steered)
            && body.Parts[o.AttachPoint] is not null)];
        for (var i = 0; i < 4000 && Hanging().Length == 0; i++)
        {
            var click = i % ClickEvery == 0;
            Frame(game, ref n, click ? WalkButtons.Use : WalkButtons.None, click ? pick : -1, steered);
        }
        Assert.NotEmpty(Hanging());
        Assert.Equal(0, body.Visible);
        Assert.All(Hanging(), o => Assert.False(o.Visible));
        body.Visible = 1;
        Assert.All(Hanging(), o => Assert.True(o.Visible));
    }

    /// <summary>
    /// From behind a tree, the member shoots at the spider: an arrow's flight ends at a tree, and the missiles' sweep (the LevelObjectSweep over the walk's
    /// ObjectCollider) along the arrow's last step names that prop, while the spider stays unhurt by that arrow.
    /// </summary>
    [Fact]
    public void ATreeStopsAnArrow()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [BehindTreeX, 2200f, BehindTreeZ, 0f]));
        var steered = start.Game.Steered;
        var world = game.World;
        var spider = world.Creatures[Spider];
        var sweep = new LevelObjectSweep(world.Creatures, world.World, world.Collider);
        world.Inventory.ArmWithBow(steered, Arrows);
        uint n = 0;
        game.Frame(InterfaceClicks.Ball(n++, FrameMs, InterfaceClicks.Fight));
        var pick = PickOf(game, CreatureTag | Spider);
        var flight = world.Deeds.Launcher!.Flight;
        var steps = new Dictionary<object, (Vec3 Before, Vec3 Last)>();
        var met = new List<uint>();
        var stopped = false;
        var hitPoints = spider.HitPoints;
        for (var i = 0; i < 3000 && !stopped; i++)
        {
            // the member shoots when the tree stands between it and the spider
            var to = spider.Position;
            var click = i % ClickEvery == 0 && (sweep.Sweep(world.Creatures[steered].Position, ref to, 1f, 1f, false, steered, Spider, 0) & TagKind) == PropTag;
            Frame(game, ref n, click ? WalkButtons.Use : WalkButtons.None, click ? pick : -1, keep: steered);
            var flying = flight.Missiles.Slots.Where(s => s.Active && s.Body is not null).Select(s => s.Body!.Object).ToList();
            foreach (var ended in steps.Keys.Where(k => !flying.Contains(k)).ToList())
            {
                var (before, last) = steps[ended];
                var beyond = new Vec3(last.X + 3 * (last.X - before.X), last.Y + 3 * (last.Y - before.Y), last.Z + 3 * (last.Z - before.Z));
                var tag = (uint)sweep.Sweep(before, ref beyond, 1f, 1f, false, steered, Spider, 0);
                met.Add(tag);
                stopped |= (tag & TagKind) == PropTag && spider.HitPoints == hitPoints;
                hitPoints = spider.HitPoints;
                steps.Remove(ended);
            }
            // a step is kept only where the arrow moved: in a fight's ramp game time stands still while a member waits for its order
            foreach (var b in flying.Where(b => !steps.TryGetValue(b, out var s) || s.Last != b.Position))
            {
                steps[b] = (steps.TryGetValue(b, out var s) ? s.Last : b.Position, b.Position);
            }
        }
        Assert.True(stopped, $"no arrow ended at the tree; the last steps met {string.Join(", ", met.Select(t => t.ToString("X")))}");
    }

    /// <summary>
    /// A cast: member 4 (steered: it has mana for the second school), in the spells ready mode with Burn readied, clicks the spider (NetMsg_SPELL_). Its turn casts
    /// (OpSpell_, CastSpell_), the queue fires the effect (ATQCheck_'s effect half, NetMsg_EFX_, EFX_Init_, Effect_Create_), the frame animates it toward the spider
    /// (HandleSpellEFX_), it meets the spider and lands Burn (SpellCollide_, SpellDamage_: the spider's hit points fall on that frame), ends and frees its slot; the scene draws
    /// it while it lives. The mana is spent.
    /// </summary>
    [Fact]
    public void ACastSpellsEffectFliesLandsAndHarms()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(LevelLoader.Steered(start, Caster), [SpiderX, 2200f, SpiderZ + BowRange, TowardsTheSpider]));
        var world = game.World;
        var burn = start.Game.Spells.Select((s, row) => (s.Id, row)).First(s => s.Id == BurnId).row;
        var school = start.Game.Spells[burn].School;
        // the game's own record (a game works on copies of the start's records)
        var caster = world.Inventory.Members[Caster]!;
        var mana = caster.Mana[school];
        uint n = 0;
        Frame(game, ref n);
        world.ReadyModes[Caster] = WW.Core.Composition.WalkClicks.SpellReadyMode;
        world.ReadyData[Caster] = burn;
        // the spell book readies the row on the creature too (+0xF4), which ProcessAction_ classes the spell by (GoodBadMagic_)
        world.Creatures[Caster].CurrentSpell = burn;
        var spider = world.Creatures[Spider];
        var hitPoints = spider.HitPoints;
        Frame(game, ref n, WalkButtons.Use, PickOf(game, CreatureTag | Spider));
        WW.Core.SpellAnimation.Effect? effect = null;
        var slot = -1;
        var distances = new List<double>();
        var landedAt = -1;
        var hurtAt = -1;
        var drawn = false;
        for (var i = 0; i < 600 && (effect is null || world.Effects.Table[slot] is not null); i++)
        {
            Frame(game, ref n);
            if (effect is null)
            {
                slot = Enumerable.Range(0, WW.Core.SpellAnimation.EffectTable.Slots).FirstOrDefault(s => world.Effects.Table[s] is not null, -1);
                effect = slot < 0 ? null : world.Effects.Table[slot];
            }
            if (effect is null)
            {
                continue;
            }
            if (landedAt < 0)
            {
                distances.Add(Distance(effect.Tip, spider.Position with { Y = spider.Position.Y + spider.Height * 0.75f }));
            }
            landedAt = landedAt < 0 && effect.State >= WW.Core.SpellAnimation.EffectState.Hit ? i : landedAt;
            hurtAt = hurtAt < 0 && spider.HitPoints < hitPoints ? i : hurtAt;
            var scene = game.Scene.Build(0);
            drawn |= scene.ObjectSpan.ToArray().Any(o => o.Kind == SceneObjectKind.Effect) || scene.SpriteSpan.Length > 0;
        }
        Assert.NotNull(effect);
        // until it hits, each frame brings it nearer (the cloud drifts on after its hit, as GasBall_Animate_'s second phase does)
        Assert.True(distances.Count > 3 && distances.Zip(distances.Skip(1)).All(p => p.Second < p.First),
            $"the effect did not close on the spider: {string.Join(", ", distances.Select(d => d.ToString("F0")))}");
        Assert.True(landedAt >= 0, "the effect never hit");
        Assert.Equal(landedAt, hurtAt);
        Assert.True(spider.HitPoints < hitPoints);
        Assert.Null(world.Effects.Table[slot]);
        Assert.True(drawn, "the scene never drew the effect");
        Assert.Equal(mana - start.Game.Spells[burn].ManaCost, caster.Mana[school]);
    }

    /// <summary>
    /// A summoning in the walk: the Summoning (SummonMonsters_), reached here directly because no creature of the save summons in play (the one that can is
    /// held by the level's events) and no member has the mana for a summoning spell. The steered member summons creatures of kind 74 for good: each is made in the
    /// walk from its template (WalkWorld.MakeCreature), stands on the ground near the member, is marked as the member's (allegiance member + 1, summoned), and is
    /// drawn with its template's body model; a few hundred frames of their turns then run.
    /// </summary>
    [Fact]
    public void ASummoningPlacesItsCreaturesInTheWalk()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + BowRange, TowardsTheSpider]));
        var world = game.World;
        var steered = start.Game.Steered;
        uint n = 0;
        Frame(game, ref n);
        var at = default(Vec3);
        var came = world.Deeds.Summons!.Summon(steered, SummonedKind, 3, ref at, 0, SummonForGood);
        Assert.True(came >= 1, "nothing came");
        Assert.Equal(came, world.MadeCreatures.Count);
        var member = world.Creatures[steered];
        foreach (var slot in world.MadeCreatures)
        {
            var c = world.Creatures[slot];
            Assert.Equal(1, c.InUse);
            Assert.Equal(SummonedKind, c.Kind);
            Assert.Equal(steered + 1, c.Afflictions[Affliction.Charmed]);
            Assert.True(Math.Abs(c.Position.X - member.Position.X) + Math.Abs(c.Position.Z - member.Position.Z) < 3 * SummonReach, $"creature {slot} stands at {c.Position}");
            Assert.True(world.World.CreatureObjects.ContainsKey(slot));
        }
        // a made creature's object is put by its creature in the next world frame's drawing (SetMonsterGraphObject_): drawn from then on
        Frame(game, ref n);
        var drawn = game.Scene.Build(0).ObjectSpan.ToArray().Count(o => o.Kind == SceneObjectKind.Creature && world.MadeCreatures.Contains((int)(game.Scene.TagOf(o.Id.Value) & 0xFFFF)));
        Assert.Equal(came, drawn);
        for (var i = 0; i < 300; i++)
        {
            Frame(game, ref n);
        }
        Assert.All(world.MadeCreatures, slot => Assert.Equal(1, world.Creatures[slot].InUse));
    }

    private const int SummonedKind = 74, SummonForGood = 1;
    private const float SummonReach = 4096f;

    private static double Distance(Vec3 a, Vec3 b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) + Math.Pow(a.Z - b.Z, 2));
}
