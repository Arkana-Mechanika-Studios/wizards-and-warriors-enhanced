using WW.Core;
using WW.Core.Composition;
using WW.Core.SpellAnimation;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The storm records in the walk, on the user's save: a fireball (effect kind 0) and a fire storm (kind 61) started by the effect key at the nearest creature are
/// storm records, run by the frame (<c>StormSpell_Handle_</c>'s C#), drawn as markers, and freed when their pieces are gone; the fireball lands its spell on the
/// creature it flies into. Every check reads the C# state.
/// </summary>
// new: replaces nothing in the original; the walk's check of the storm records
public sealed class SpellsStormTests
{
    private const int Fireball = 0, FireStorm = 61, MagicShield = 66, FireballSpell = 24, FireStormSpell = 33, Frames = 4000;
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, Near = 3000f;
    // a place inside the crypt (BSP 0 of D6BOUN00), from its origin: the event tests' bound area B5
    private static readonly Vec3 InsideCrypt = new(-48640f, 2048f, -47616f);

    private static WalkGame ByTheSpider(WalkStart start) => new(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + Near, TowardsTheSpider]));

    // the storm record of a kind in use, or none
    private static StormRecord? RecordOf(WalkGame game, int kind) => game.World.Effects.Table.Storms.FirstOrDefault(r => r.InUse != 0 && r.Kind == kind);

    /// <summary>
    /// The fireball is a storm record, not an effect record: its ball (piece 0) flies along the record's way toward the creature frame by frame, leaving trail
    /// pieces the scene marks; it meets the creature, lands the spell there once, and the record is freed when the ball and its trail are gone.
    /// </summary>
    [Fact]
    public void AFireballFliesLandsItsSpellAndEnds()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var landed = game.World.Effects.Seams.Landed;
        Assert.Equal(-1, game.World.StartEffectAtNearest(Fireball, FireballSpell));
        var ball = RecordOf(game, Fireball);
        Assert.NotNull(ball);
        Assert.Equal(1, game.World.Effects.Table.StormCount);
        var start0 = ball.Pieces[0].Position;
        var marked = false;
        uint n = 0;
        for (var i = 0; i < Frames && ball.InUse != 0; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
            marked |= Walk.EffectPieces.Pieces(game.World.Effects).Any(p => p.Slot >= EffectTable.Slots);
        }
        Assert.Equal(0, ball.InUse);
        Assert.Equal(0, game.World.Effects.Table.StormCount);
        Assert.True(marked, "the scene marked the ball or its trail");
        Assert.NotEqual(start0, ball.Pieces[0].Position);
        Assert.Equal(landed + 1, game.World.Effects.Seams.Landed);
    }

    /// <summary>
    /// The fire storm's sky point is above its target; its pieces fall while it lasts (7 seconds), each piece that meets the ground or a creature bursts; when its
    /// time is up and its last piece is gone, the record is freed.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AFireStormRainsOnItsTargetAndEnds()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        game.World.StartEffectAtNearest(FireStorm, FireStormSpell);
        var storm = RecordOf(game, FireStorm);
        Assert.NotNull(storm);
        Assert.True(storm.Start.Y > storm.End.Y, $"the sky point {storm.Start} is above the target {storm.End}");
        var most = 0;
        uint n = 0;
        for (var i = 0; i < Frames && storm.InUse != 0; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
            most = Math.Max(most, storm.Count);
        }
        Assert.True(most > 0, "pieces fell");
        Assert.Equal(0, storm.InUse);
        Assert.True(storm.Age >= storm.Duration, $"the storm lasted its time: {storm.Age} of {storm.Duration}");
    }

    /// <summary>
    /// The frame's drawing of the effects runs the rules its draw halves hold (<c>DrawSpellEFX_</c>): a magic shield (kind 66) on the nearest creature is marked on
    /// its first frame (phase 1) and lives on; once its creature leaves play it ends at the next frame, long before its 60 seconds.
    /// </summary>
    [Fact]
    public void AShieldEndsWhenItsCreatureLeavesPlay()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        var slot = game.World.StartEffectAtNearest(MagicShield, -1);
        Assert.True(slot >= 0, "the shield was made");
        var shield = game.World.Effects.Table[slot]!;
        uint n = 0;
        WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        Assert.Same(shield, game.World.Effects.Table[slot]);
        Assert.Equal(1, shield.Phase);
        game.World.Creatures[shield.Target].InUse = 0;
        WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        Assert.Null(game.World.Effects.Table[slot]);
    }

    /// <summary>
    /// The effects' level line stops where it meets (spelleff.c calls <c>CameraHit_</c> with ecx 0); only the fire bomb's bounce test slides (ecx 1). A fan of
    /// lines inside the first interior (the crypt, BSP 0, where the event tests stand) into its walls and floor: each effect's line that meets ends on the line
    /// itself, and the bomb's slides on along the walls, off the line.
    /// </summary>
    [Fact]
    public void AnEffectsLineStopsWhereItMeetsAndOnlyTheBombsSlides()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var origin = start.Level.Areas[0].Offset;
        var inside = new Vec3(origin.X + InsideCrypt.X, origin.Y + InsideCrypt.Y, origin.Z + InsideCrypt.Z);
        var seams = new WalkGame(LevelLoader.Placed(start, [inside.X, inside.Y, inside.Z, 0f])).World.Effects.Seams;
        var place = AboveTheFloor(seams, inside);
        int met = 0, slidOff = 0;
        for (var i = 0; i < 16; i++)
        {
            var angle = i * MathF.PI / 8f;
            var to = new Vec3(place.X + 6000f * MathF.Cos(angle), place.Y - 600f, place.Z + 6000f * MathF.Sin(angle));
            var stopped = to;
            var slid = to;
            if ((seams.LevelHit(place, ref stopped) & 4) != 0)
            {
                met++;
                Assert.True(OffTheLine(place, to, stopped) < 1f, $"line {i} stopped on itself: {stopped}");
            }
            seams.LevelHitSliding(place, ref slid);
            if (OffTheLine(place, to, slid) > 1f)
            {
                slidOff++;
            }
        }
        Assert.True(met > 0, $"a line from {place} met the crypt");
        Assert.True(slidOff > 0, $"the bomb's line from {place} slid along a wall");
    }

    // a place in the open, a little above the floor under or over a point: the first height, stepping up, whose line down moves before it meets
    private static Vec3 AboveTheFloor(WalkEffectSeams seams, Vec3 at)
    {
        for (var up = -1024f; up < 4096f; up += 128f)
        {
            var high = at with { Y = at.Y + up };
            var floor = high with { Y = high.Y - 4096f };
            if ((seams.LevelHit(high, ref floor) & 4) != 0 && floor.Y < high.Y - 200f)
            {
                return floor with { Y = floor.Y + 150f };
            }
        }
        return at;
    }

    // how far a point is from the line through two others (the cross product's length over the line's)
    private static float OffTheLine(Vec3 a, Vec3 b, Vec3 p)
    {
        float ux = b.X - a.X, uy = b.Y - a.Y, uz = b.Z - a.Z, vx = p.X - a.X, vy = p.Y - a.Y, vz = p.Z - a.Z;
        float cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
        return MathF.Sqrt((cx * cx + cy * cy + cz * cz) / (ux * ux + uy * uy + uz * uz));
    }
}
