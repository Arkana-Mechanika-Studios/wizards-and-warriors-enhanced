using WW.Core;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Runner.Walk;
using WW.Content.Bsp;
using WW.Content.Saves;
using WW.TestSupport;

namespace WW.Runner.Tests;

public sealed class WorldDropTests
{
    [Fact]
    public void PurgeUsesTheFallenBodysPositionAtTheDistanceLimit()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        var game = new WalkGame(LevelLoader.Placed(start, [91970f, 2200f, 38391f, 512f]));
        var world = game.World;
        var items = world.Items.World;
        var at = world.Creatures[world.Steered].Position;
        var slot = items.Drop(5, at with { Y = at.Y + 3000f }, 0, null);
        var body = world.ItemObjects.Body(slot)!;
        var initialY = body.Position.Y;
        uint n = 0;
        while (n < 22)
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        Assert.True(body.Position.Y < initialY - 1f);
        var entry = Array.IndexOf(items.List, slot);
        Assert.True(entry >= 0);
        void PurgeAt(float distance)
        {
            foreach (var member in world.World.Party)
                world.Creatures[member].Position = body.Position with { Y = body.Position.Y - distance };
            items.PurgeIndex = entry - 1;
            items.Purge(1, world.Steered);
        }
        PurgeAt(18431f);
        Assert.True(world.ItemObjects.Exists(slot));
        PurgeAt(18432f);
        Assert.False(world.ItemObjects.Exists(slot));
    }

    [Fact]
    public void MidairDropFallsWhileBoxedAndKind196ItemsStayPut()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        var game = new WalkGame(LevelLoader.Placed(start, [91970f, 2200f, 38391f, 512f]));
        var world = game.World;
        var at = world.Creatures[world.Steered].Position;
        at = at with { Y = at.Y + 3000f };
        var drops = world.Items.World;
        var loose = world.ItemObjects.Body(drops.Drop(5, at, 0, null))!;
        var boxed = world.ItemObjects.Body(drops.Box(5, at, default, 0))!;
        var special = world.ItemObjects.Body(drops.Drop(196, at, 0, null))!;
        var initial = (loose.Position.Y, boxed.Position, special.Position);
        Assert.Equal(0x82, loose.ObjectFlags);
        Assert.Equal(0x83, boxed.ObjectFlags);
        Assert.Equal(0x81, special.ObjectFlags);
        uint n = 0;
        while (n < 22)
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        Assert.True(loose.Position.Y < initial.Y);
        Assert.Equal(initial.Item2, boxed.Position);
        Assert.Equal(initial.Item3, special.Position);
    }

    [Theory]
    [InlineData(20f, 128f)]
    [InlineData(200f, 200f)]
    public void OrdinaryDropKeepsAtLeastTheGroundLift(float height, float expected)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        var world = new WalkGame(LevelLoader.Placed(start, [91970f, 2200f, 38391f, 512f])).World;
        var ground = world.Clicks!.Ground.AdjustBase(world.Creatures[world.Steered].Position, 0f);
        Assert.Equal(-1, world.ItemObjects.Areas.AreaAt(ground));
        var slot = world.Items.World.Put(5, ground with { Y = ground.Y + height }, 0f, 0, 2, null);
        Assert.Equal(ground.Y + expected, world.ItemObjects.Body(slot)!.Position.Y, 3);
    }

    [Theory]
    [InlineData(false, 128f)]
    [InlineData(true, 1f)]
    public void AttachmentUsesTheLiftForItsArea(bool indoors, float lift)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        var world = new WalkGame(indoors ? start : LevelLoader.Placed(start, [91970f, 2200f, 38391f, 512f])).World;
        var mon = world.Steered;
        var body = world.ItemObjects.CreatureBody(mon)!;
        const int hand = 13;
        var child = new WorldObject { ObjectTag = CreatureAttachments.HangingTag | 5 };
        body.Attachments!.Hang(body, hand, child);
        var handAt = body.Attachments.PointOf(body, hand);
        var floor = world.Clicks!.Ground.AdjustBase(handAt, 0f);
        body.Position = body.Position with { Y = body.Position.Y + (floor.Y + 0.25f - handAt.Y) };
        Assert.Equal(indoors, world.ItemObjects.Areas.AreaAt(world.Creatures[mon].Position) != -1);
        var slot = world.ItemObjects.DropAttached(mon, hand, 0);
        Assert.Equal(floor.Y + lift, world.ItemObjects.Body(slot)!.Position.Y, 3);
    }

    // a point inside a lava leaf (contents -5, the second liquid) of level 5's interiors, and its area; null without the game's files
    private static (WalkGame Game, int Area, Vec3 At)? MinesLava()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav"));
        if (folder is null || !File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the mines need WW_GAME_DIR and save100-game00.sav");
            return null;
        }
        var start = LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)) with { Spoke = 5, Segment = null }, new FolderGameFiles(folder));
        var game = new WalkGame(start);
        var interiors = start.Level.Interiors.Interiors;
        for (var area = 0; area < interiors.Count; area++)
        {
            var file = Path.Combine(folder, interiors[area].Name + ".bsp");
            if (!File.Exists(file))
            {
                continue;
            }
            foreach (var leaf in BspLevel.Parse(File.ReadAllBytes(file)).Leaves.Where(l => (int)l.Contents == -5))
            {
                var b = leaf.Bounds;
                var o = start.Level.Areas[area].Offset;
                var middle = new Vec3((b.MinX + b.MaxX) * 8f + o.X, (b.MinY + b.MaxY) * 8f + o.Y, (b.MinZ + b.MaxZ) * 8f + o.Z);
                var at = middle;
                if (game.World.ItemObjects.Areas.AreaAt(at) == area && game.World.ItemObjects.FloatsOnLava(area, ref at))
                {
                    return (game, area, middle);
                }
            }
        }
        Assert.Fail("level 5 has a lava leaf whose middle floats an item");
        return null;
    }

    /// <summary>An item put in the mines' lava floats 16 over the liquid and is marked in it (+0x7C bit 0x10), as PutItemInTheWorld_ marks it; a dry one is not.</summary>
    [Fact]
    public void AnItemPutInLavaIsMarkedInTheLiquid()
    {
        if (MinesLava() is not { } lava)
        {
            return;
        }
        var world = lava.Game.World;
        var slot = world.Items.World.Put(5, lava.At, 0f, 2, 2, null);
        var body = world.ItemObjects.Body(slot)!;
        Assert.Equal(PhysicsState.InLiquid, body.State & PhysicsState.InLiquid);
        var steered = world.Creatures[world.Steered].Position;
        var dry = world.ItemObjects.Body(world.Items.World.Put(5, steered with { Y = steered.Y + 100f }, 0f, 2, 2, null))!;
        Assert.Equal(PhysicsState.None, dry.State & PhysicsState.InLiquid);
    }

    /// <summary>An attached item that comes off a creature standing in the lava is marked in the liquid, as AddMonTreasure_ marks it.</summary>
    [Fact]
    public void AnAttachmentDroppedInLavaIsMarkedInTheLiquid()
    {
        if (MinesLava() is not { } lava)
        {
            return;
        }
        var world = lava.Game.World;
        var mon = world.Steered;
        world.Creatures[mon].Position = lava.At;
        var body = world.ItemObjects.CreatureBody(mon)!;
        body.Position = lava.At;
        const int hand = 13;
        var child = new WorldObject { ObjectTag = CreatureAttachments.HangingTag | 5 };
        body.Attachments!.Hang(body, hand, child);
        var slot = world.ItemObjects.DropAttached(mon, hand, 0);
        Assert.Equal(PhysicsState.InLiquid, world.ItemObjects.Body(slot)!.State & PhysicsState.InLiquid);
    }

    /// <summary>
    /// Play test 5's mark 2 (marks 1, 2026-12-04): a dead creature's loot is dropped 256 above its feet plus its model's collision lift (model +0x6A0, half its
    /// height: AddMonTreasure_'s fadd [model + 0x6A0]), not its full height, and falls to the ground (HandleItemPhysics_), 128 over it as items lie.
    /// </summary>
    [Fact]
    public void ADeadCreaturesLootStartsAtItsModelsLiftAndFallsToTheGround()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        const int spider = 62;
        var game = new WalkGame(LevelLoader.Placed(start, [91970f, 2200f, 38391f, 512f]));
        var world = game.World;
        var c = world.Creatures[spider];
        var lift = world.ItemObjects.CreatureBody(spider)!.ModelLift;
        var loot = c.Loot[0];
        Assert.True(loot > 0 && lift > 0f && lift < c.Height, "the save's spider carries loot and its lift is below its height");
        var feet = c.Position;
        world.Fight.Damage.Hurt(spider, 10000, world.Steered, -1, -1);
        Assert.NotEqual(0, c.DeathState);
        var dropped = world.ItemObjects.Made.Single(m => m.Kind == loot).Body;
        var ground = world.Clicks!.Ground.AdjustBase(dropped.Position, 0f).Y;
        Assert.Equal(Math.Max(feet.Y + lift + 256f, ground + 128f), dropped.Position.Y, 1f);
        uint n = 0;
        while (n < 60)
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        Assert.Equal(world.Clicks!.Ground.AdjustBase(dropped.Position, 0f).Y + 128f, dropped.Position.Y, 1f);
    }

    /// <summary>
    /// Polish 5: an item dropped beside a tree lies on the ground, as in the original. The original (the port build,
    /// fixture polish5-katana-game00, the party set down by birch 2692 and pushed out to 219122, 1031, 79722, the katana dropped with its panel's button) let
    /// it fall at 219444, 79397, 925 from the trunk, and it lay at 1241.2 (the ground's 1113.2 plus 128). Ours, made there at the member's lift plus 256, lies
    /// at the same height; one 510 from the trunk too (the tree's box is far taller than the drop, so it never holds the item on its top).
    /// </summary>
    [Theory]
    [InlineData(219444f, 79397f, 1241.2f)]
    [InlineData(219800f, 79500f, float.NaN)]
    public void AnItemDroppedBesideATreeLiesOnTheGround(float x, float z, float original)
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        const int katana = 454, dropped = 2;
        var game = new WalkGame(LevelLoader.Placed(start, [219122f, 1031f, 79722f, 0f]));
        var world = game.World;
        var feet = world.Creatures[0].Position;
        var slot = world.Items.World.Put(katana, new Vec3(x, feet.Y + world.World.CreatureObjects[0].ModelLift, z), 256f, 0, dropped, null);
        var body = world.ItemObjects.Body(slot)!;
        uint n = 0;
        while (n < 90)
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        Assert.Equal(world.Clicks!.Ground.AdjustBase(body.Position, 0f).Y + 128f, body.Position.Y, 1f);
        if (!float.IsNaN(original))
            Assert.Equal(original, body.Position.Y, 1f);
    }
}
