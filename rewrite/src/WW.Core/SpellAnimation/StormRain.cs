using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// The storms' falling pieces (fire, rock, ice, the blood shower, the lightning storm): new pieces start at random around the sky point and fall along the
/// storm's way; a piece that meets a creature, a model or the level lands its spell where it is (the lightning storm lands its one spell at the target, once)
/// and bursts.
/// </summary>
// new: spelleff.c's storm piece functions, each method citing its function; as the original behaves; tests: WW.FunctionTests SpellsAdapters
public sealed class StormRain(EffectTable effects, GameRandom random, TrigTables trig, IEffectSeams seams)
{
    private const int LightningStorm = 82, Solid = 4, NoOne = -1, NoModel = -2;

    // the explosions' effect kinds and the emitters each storm's piece bursts with
    // orig: StormSpell_HandleBits_ (spelleff.c); its switch on the kind
    private const int FireBurst = 38, RockBurst = 64, IceBurst = 65, BloodBurst = 76, BoltBurst = 83;
    // orig: StormSpell_HandleBits_ (spelleff.c); its jp_CreateEmitter_ arguments
    private static readonly Particles.EmitterStart FireSparks = new(0x16, 0x58), StoneSparks = new(0x17, 2), BloodSparks = new(9), BoltSparks = new(10);
    private const int Turn = 1023;

    /// <summary>New pieces for the time passed: each at a random place within the spread around the sky point (cut where the level is in the way from the target),
    /// with a random speed between the least and the most.</summary>
    // orig: StormSpell_CreateBits_ (spelleff.c); as the original behaves
    // C: fldz, fcomp, jae: no pieces with an interval not above 0 (a NaN interval makes them); the time's sum stays unrounded for the division
    public void Create(StormRecord r)
    {
        var count = PiecesDue(r, effects.FrameSeconds);
        for (var k = 0; k < count; k++)
        {
            if (r.FreePiece(0) is not { } p)
            {
                return;
            }
            var angle = random.Next(Turn);
            var distance = random.Next(X87.Chop(r.Spread));
            var at = VectorMath.Sum(r.Start, VectorMath.Scale(new Vec3(trig.Sine(angle), 0f, trig.Cosine(angle)), distance));
            seams.LevelHit(r.End, ref at);
            p.Position = at;
            p.Previous = at;
            p.Speed = (float)(random.Next(X87.Chop((double)r.Speed - r.LeastSpeed)) + (double)r.LeastSpeed);
            p.Flags = StormPiece.Alive;
            p.Spell = r.Spell;
            p.Owner = r.Owner;
            p.Target = r.Target;
            r.Count++;
        }
    }

    /// <summary>
    /// The pieces new this frame by the record's interval, and the time left over: none with 32 alive or an interval not above 0.
    /// </summary>
    // orig: StormSpell_CreateBits_, FireBreath_CreateBits_, FireCloud_CreateBits_ (spelleff.c); their shared first part
    // C: fst keeps the sum unrounded for fdiv, floor_ and __CHP; the pieces' time comes off the stored float
    public static int PiecesDue(StormRecord r, float seconds)
    {
        if (r.Count >= StormRecord.PieceCount || !X87.Below(0.0, r.Interval))
        {
            return 0;
        }
        var sum = (double)seconds + r.Timer;
        r.Timer = (float)sum;
        var count = X87.Chop(X87.Floor(sum / r.Interval));
        if (count != 0)
        {
            r.Timer = (float)(r.Timer - count * (double)r.Interval);
        }
        return count;
    }

    /// <summary>One frame of the pieces: each falls on, meets what is in its way, lands and bursts; a piece that met something ends. Whether any was alive.</summary>
    // orig: StormSpell_HandleBits_ (spelleff.c); as the original behaves
    public bool Handle(StormRecord r)
    {
        var alive = false;
        foreach (var p in r.Pieces)
        {
            if ((p.Flags & StormPiece.Alive) == 0)
            {
                continue;
            }
            alive = true;
            var landed = (p.Flags & StormPiece.Hit) != 0;
            if (!landed)
            {
                Fall(r, p);
                if ((p.Flags & StormPiece.Hit) != 0)
                {
                    Land(r, p);
                    Burst(r.Kind, p);
                }
            }
            if ((p.Flags & StormPiece.Hit) != 0)
            {
                p.Flags = 0;
                r.Count--;
            }
        }
        return alive;
    }

    // the piece falls along the storm's way at its speed, then meets a creature or model, else the level: inside an interior the line from where it was, outside
    // the ground above it, a wall or tree, or the line
    // orig: StormSpell_HandleBits_ (spelleff.c)
    // C: the step's length is the speed times the frame's seconds stored as a float; the line inside cuts the piece's place where it met
    private void Fall(StormRecord r, StormPiece p)
    {
        p.Previous = p.Position;
        p.Position = VectorMath.Sum(p.Position, VectorMath.Scale(r.Forward, (float)((double)p.Speed * effects.FrameSeconds)));
        var to = p.Position;
        var met = seams.ModelHit(null, p.Previous, ref to, p.Owner, p.Target, 0, out _);
        if (met != NoOne)
        {
            p.Target = met == NoModel ? NoOne : met;
            p.Flags |= StormPiece.Hit;
            return;
        }
        if (seams.Areas.AreaOrBoundsAt(p.Position) != NoOne)
        {
            if ((seams.LevelHit(p.Previous, ref p.Position) & Solid) != 0)
            {
                p.Flags |= StormPiece.Hit;
            }
            return;
        }
        if (X87.Above(seams.TerrainBase(p.Position, force: false).Y, p.Position.Y))
        {
            p.Flags |= StormPiece.Hit;
        }
        if (seams.TreeWall(p.Position) || (seams.LevelHit(p.Previous, ref p.Position) & Solid) != 0)
        {
            p.Flags |= StormPiece.Hit;
        }
    }

    // the piece's spell lands where it is (the machine with the rules only); the lightning storm lands its own spell once, at the target, and no piece's
    // orig: StormSpell_HandleBits_ (spelleff.c)
    private void Land(StormRecord r, StormPiece p)
    {
        if (p.Spell == NoOne)
        {
            return;
        }
        if (effects.Authority)
        {
            if (r.Kind == LightningStorm && r.Spell != NoOne)
            {
                seams.LandSpell(r.Spell, p.Owner, p.Target, r.End);
                r.Spell = NoOne;
            }
            else if (r.Kind != LightningStorm)
            {
                seams.LandSpell(p.Spell, p.Owner, p.Target, p.Position);
            }
        }
        p.Spell = NoOne;
    }

    // the burst where the piece was: an explosion effect and a spray of sparks by the storm's kind
    // orig: StormSpell_HandleBits_ (spelleff.c);: EFX_Init_ with no caster, target or spell, jp_CreateEmitter_
    // C: the blood shower and the lightning storm spray their sparks at the piece's place, first; the others after the effect, where the piece was
    private void Burst(int kind, StormPiece p)
    {
        switch (kind)
        {
            case 61:
                Explode(FireBurst, p.Previous);
                seams.Emit(FireSparks, p.Previous);
                break;
            case 62:
                Explode(RockBurst, p.Previous);
                seams.Emit(StoneSparks, p.Previous);
                break;
            case 63:
                Explode(IceBurst, p.Previous);
                seams.Emit(StoneSparks with { Texture0 = 1 }, p.Previous);
                break;
            case 75:
                seams.Emit(BloodSparks, p.Position);
                Explode(BloodBurst, p.Previous);
                break;
            case LightningStorm:
                seams.Emit(BoltSparks, p.Position);
                Explode(BoltBurst, p.Previous);
                break;
        }
    }

    private void Explode(int kind, Vec3 at) => seams.StartEffect(kind, at, at, NoOne, NoOne, NoOne, 0);
}
