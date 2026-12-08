using WW.Core;
using WW.Core.SpellAnimation;
using WW.HostApi;
using static WW.Runner.Walk.StormKinds;

namespace WW.Runner.Walk;

/// <summary>
/// The camera-facing sprites of the live storm records, each as <c>StormSpell_Draw_</c> gives it: a breath's or a cloud's flames (a glow that grows, then fades),
/// a fire bomb's ball and its glow trail, a ball's or bird's trail, and an explosion ring's sparks. The models of the storms' pieces are
/// <see cref="EffectPieces"/>'s. Only the picture, the place, the size and the blend come from the original; the renderer draws the square itself.
/// </summary>
// orig: StormSpell_Draw_ (spelleff.c)
// new: the sprite half of the storm records' draw function as data for a host
public static class StormSprites
{
    // orig: StormSpell_Draw_ (spelleff.c)
    // C: the effect cache items of the flames (0 a flame, 1 and 2 the other breaths', 0x5D the spore cloud's), the fire bomb's ball (3) and the fireball's trail (0x58)
    private const int FlameItem = 0, BombItem = 3, FireballTrailItem = 0x58, SporeCloudItem = 0x5D;

    // orig: StormSpell_Draw_ (spelleff.c)
    // C: its float constants, from the EXE: 240.0, 768.0, 2/3, 145.0, 200.0, 100.0 and 300.0
    private const float MostAlpha = 240f, RingGrowth = 768f, TwoThirds = 0.6666667f, FlameAlphaRise = 145f, BombLift = 200f, FlameAlphaBase = 100f, RingBase = 300f;

    // orig: StormSpell_Draw_ (spelleff.c)
    // C: the bomb's ball and every trail piece are drawn with drawSprite_'s half-width 400.0 (0x43C80000)
    private const float TrailHalf = 400f;


    /// <summary>Adds the sprites of every storm record in use to <paramref name="sprites"/>, record by record.</summary>
    // orig: StormSpell_Draw_ (spelleff.c); its loop over the 32 records
    public static void AddTo(List<SceneSprite> sprites, EffectTable table, IEffectSeams seams)
    {
        foreach (var r in table.Storms)
        {
            if (r.InUse == 0)
            {
                continue;
            }
            switch (r.Kind)
            {
                case Breath or SecondBreath or ThirdBreath:
                    Flames(sprites, r, seams, r.Kind == Breath ? 0 : r.Kind == SecondBreath ? 1 : 2, cloud: false);
                    break;
                case Cloud or SecondCloud or SporeCloud:
                    Flames(sprites, r, seams, r.Kind == Cloud ? 0 : r.Kind == SecondCloud ? 2 : SporeCloudItem, cloud: true);
                    break;
                case FireBomb:
                    FireBombSprites(sprites, r, seams);
                    break;
                case Ring:
                    RingSprites(sprites, r, seams);
                    break;
                case Fireball or IceRaven or IceBall or RockBall or Viper:
                    Trail(sprites, r, seams, TrailItem(r.Kind));
                    break;
            }
        }
    }

    // each alive piece: the flame, grown from the record's least size to its spread by how far it has gone (a breath) or how old it is (a cloud), then shrunk and faded once fading
    // orig: StormSpell_Draw_ (spelleff.c), drawSprite_ (spelleff.c)
    // C: fading: t = min(+0x24 * 2/3, 1), alpha 240 (1 - t), half-width spread + t (least - spread); else t = min(+0x24 / +0x3C, 1) for a breath
    // C: or min(+0x3C * 2/3, 1) for a cloud, alpha 100 + 145 t, half-width least + t (spread - least); mode 4
    // C: the original compares t with 1.0 as an integer (a NaN or a big value gives 1)
    private static void Flames(List<SceneSprite> sprites, StormRecord r, IEffectSeams seams, int item, bool cloud)
    {
        foreach (var p in r.Pieces)
        {
            if ((p.Flags & StormPiece.Alive) == 0)
            {
                continue;
            }
            var fading = (p.Flags & StormPiece.Fading) != 0;
            var t = Clamped(fading ? p.Speed * TwoThirds : cloud ? p.Life * TwoThirds : p.Speed / p.Life);
            var half = fading ? (t * (r.LeastSpeed - r.Spread)) + r.Spread : (t * (r.Spread - r.LeastSpeed)) + r.LeastSpeed;
            var alpha = fading ? MostAlpha - (MostAlpha * t) : FlameAlphaBase + (FlameAlphaRise * t);
            Add(sprites, seams, p, p.Position, item, half, SceneSpriteBlend.IndexWeighted, (int)alpha);
        }
    }

    // piece 0 is the ball (item 3, 400 wide half, opaque, 200 above its place); the others are its trail (item 0, 400 half, glow of 240 times the piece's size)
    // orig: StormSpell_Draw_ (spelleff.c); kind 4 (FireBomb_ draws)
    private static void FireBombSprites(List<SceneSprite> sprites, StormRecord r, IEffectSeams seams)
    {
        var ball = r.Pieces[0];
        if ((ball.Flags & StormPiece.Alive) != 0)
        {
            Add(sprites, seams, ball, ball.Position with { Y = ball.Position.Y + BombLift }, BombItem, TrailHalf, SceneSpriteBlend.Opaque, 255);
        }
        Trail(sprites, r, seams, FlameItem);
    }

    // pieces 1 to 31 alive: a glow of the item at the piece's place, alpha 240 times the piece's size (its +0x0C), half-width 400
    // orig: StormSpell_Draw_ (spelleff.c); the trail loops of the fire bomb and of the ball kinds
    private static void Trail(List<SceneSprite> sprites, StormRecord r, IEffectSeams seams, int item)
    {
        for (var k = 1; k < StormRecord.PieceCount; k++)
        {
            var p = r.Pieces[k];
            if ((p.Flags & StormPiece.Alive) != 0)
            {
                Add(sprites, seams, p, p.Position, item, TrailHalf, SceneSpriteBlend.IndexWeighted, (int)(p.Size * MostAlpha));
            }
        }
    }

    // the trail's item by the kind: the fireball's 0x58, the ice raven's and the ice ball's 1, the rock ball's and the viper's 2
    // orig: StormSpell_Draw_ (spelleff.c); the compares
    private static int TrailItem(int kind) => kind switch
    {
        Fireball => FireballTrailItem,
        IceRaven or IceBall => 1,
        _ => 2,
    };

    // every alive spark: item 0, half-width 300 + 768 t, alpha 240 (1 - t), t = the record's age over its duration (at most 1)
    // orig: StormSpell_Draw_ (spelleff.c); kind 0x47 (ExplosionRing_)
    private static void RingSprites(List<SceneSprite> sprites, StormRecord r, IEffectSeams seams)
    {
        var t = Clamped(r.Age / r.Duration);
        var half = RingBase + (RingGrowth * t);
        var alpha = (int)(MostAlpha * (1f - t));
        foreach (var p in r.Pieces)
        {
            if ((p.Flags & StormPiece.Alive) != 0)
            {
                Add(sprites, seams, p, p.Position, FlameItem, half, SceneSpriteBlend.IndexWeighted, alpha);
            }
        }
    }

    // t as the draw function limits it: a value past 1.0 (or not a number) is 1.0
    private static float Clamped(float t) => t > 1f || float.IsNaN(t) ? 1f : t;

    // one sprite: the piece's frame of the item's set (nothing for an item with no frame), the width twice the half-width, the alpha in 0 to 255
    private static void Add(List<SceneSprite> sprites, IEffectSeams seams, StormPiece piece, Vec3 at, int item, float half, SceneSpriteBlend blend, int alpha)
    {
        var frames = seams.FrameCount(item);
        if (frames > 0)
        {
            var frame = ((piece.Frame % frames) + frames) % frames;
            sprites.Add(new SceneSprite(new SceneVec3(at.X, at.Y, at.Z), item, frame, half * 2f, half * 2f, blend, Math.Clamp(alpha, 0, 255) / 255f));
        }
    }
}
