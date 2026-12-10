using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.SpellAnimation;

/// <summary>
/// How effects move and meet the world: homing on the target, stepping, re-aiming beams from caster to victim, the line and the move against the level and the
/// models, the bounce, finding a new target and the radial spells of clouds. The animate halves share them.
/// </summary>
// new: spelleff.c's movement helpers, each method citing its function; as the original behaves; tests: WW.FunctionTests AiAdaptersE
public sealed class EffectSteering(CreatureTable creatures, ObjectWorld world, EffectTable effects, IEffectSeams seams)
{
    /// <summary>The rules the game plays with: switch 1.1.17d (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;
    /// <summary>The cone a homing effect keeps (the cosine) when the caller passes the default.</summary>
    public const float DefaultCone = 0.9f;

    /// <summary>The argument that asks for <see cref="DefaultCone"/>.</summary>
    public const float UseDefaultCone = -1f;

    // the share of a creature's height the effects aim at: its chest

    // orig: YAngleFromVector_ (spelleff.c); the radians to 1/65,536 of a turn and the 64 of those in a step of 1/1,024
    private const double RadiansToFineSteps = 10430.37835047045;
    private const int FineStepsPerStep = 64, TurnSteps = 1024, QuarterTurn = 256;

    // a target is found within 3,000 units and 2,048 up or down; the vortex keeps its speed's 20 % and adds 80 % times the nearness
    private const float NoDistance = 9999999f, ReachLimit = 3000f;
    private const double HeightLimit = 2048.0;
    private const float NearnessScale = 0.00033333333f, NearnessShare = 0.8f, BaseShare = 0.2f;

    // a beam whose owner is dying stops aiming (word +0x44)
    private const int DyingAim = 1000;

    // a bounce happens off nearly upright planes only; its strength is twice the depth
    private const double UprightLimit = 0.03;
    private const float BounceScale = 2f;

    // the radial spells: a creature counts within 1,200 units, a creature above the centre counts from 1,200 units over it
    private const float RadialReach = 1200f;
    private const int RadialVerticalLimit = 1200;

    /// <summary>
    /// Homing from the graphic object's place: the heading to the target's place replaces the effect's direction while it stays within the cone of the launch
    /// heading; once outside, the effect stops homing for good.
    /// </summary>
    // orig: Spell_Track_Base_ (spelleff.c); as the original behaves
    // C: a cone of exactly -1 (or NaN: fcomp's je) asks for the default
    public void TrackFromBody(Effect effect, float cone)
    {
        if ((effect.Flags & EffectFlags.LostTrack) != 0)
        {
            return;
        }
        if (X87.Equal(cone, UseDefaultCone))
        {
            cone = DefaultCone;
        }
        if (effect.Body is not { } body || effect.Target < 0 || creatures[effect.Target].InUse == 0)
        {
            return;
        }
        Steer(effect, body.Position, creatures[effect.Target].Position, cone);
    }

    /// <summary>Homing from the effect's own place on the target's chest (three quarters of its height up).</summary>
    // orig: Spell_Track_ (spelleff.c); as the original behaves
    public void Track(Effect effect, float cone)
    {
        if ((effect.Flags & EffectFlags.LostTrack) != 0)
        {
            return;
        }
        if (X87.Equal(cone, UseDefaultCone))
        {
            cone = DefaultCone;
        }
        if (effect.Target < 0 || creatures[effect.Target].InUse == 0)
        {
            return;
        }
        var victim = creatures[effect.Target];
        var chest = victim.Position with { Y = (float)(victim.Height * Creature.ChestShare + victim.Position.Y) };
        Steer(effect, effect.Position, chest, cone);
    }

    // orig: Spell_Track_ (spelleff.c), Spell_Track_Base_
    // their shared tail: Vec3_SubVec3Copy_, Vec3_Normalize_, Vec3_DotProduct_ against the launch heading
    private static void Steer(Effect effect, Vec3 from, Vec3 to, float cone)
    {
        var heading = VectorMath.NormalizedByInverse(VectorMath.Delta(from, to));
        if (X87.AboveOrEqual(VectorMath.Dot(effect.LaunchDirection, heading), cone))
        {
            effect.Direction = heading;
        }
        else
        {
            effect.Flags |= EffectFlags.LostTrack;
        }
    }

    /// <summary>A moving effect takes its step: its place and its graphic object's move along the direction by the travel, and the travel is spent.</summary>
    // orig: MobileReCalcEndPoints_ (spelleff.c); as the original behaves
    public static void Step(Effect effect)
    {
        var step = VectorMath.Scale(effect.Direction, effect.Travel);
        effect.Position = VectorMath.Sum(step, effect.Position);
        if (effect.Body is { } body)
        {
            body.Position = VectorMath.Sum(step, body.Position);
        }
        effect.Travel = 0f;
    }

    /// <summary>
    /// A beam is aimed again from its caster to its victim: from the caster's place (raised by the effect's rise, pushed forward by its distance) to the victim's
    /// chest. A caster alone leaves the beam in front of it; a victim alone turns the beam to it.
    /// </summary>
    // orig: ReCalcEndPoints_ (spelleff.c); as the original behaves
    public void Reaim(Effect effect)
    {
        if ((effect.Flags & EffectFlags.NoCollide) != 0)
        {
            return;
        }
        var owner = effect.Owner >= 0 && creatures[effect.Owner].InUse == 0 ? -1 : effect.Owner;
        var target = effect.Target >= 0 && creatures[effect.Target].InUse == 0 ? -1 : effect.Target;
        if (owner >= 0 && target >= 0)
        {
            ReaimBetween(effect, creatures[owner], creatures[target]);
        }
        else if (owner >= 0)
        {
            var caster = creatures[owner].Position;
            caster = caster with { Y = (float)((double)caster.Y + effect.OwnerRise) };
            effect.Position = VectorMath.Sum(caster, VectorMath.Scale(effect.Direction, effect.OwnerDistance));
        }
        else if (target >= 0 && effect.Word40 == -1)
        {
            var victim = creatures[target];
            var chest = victim.Position with { Y = (float)(victim.Height * Creature.ChestShare + victim.Position.Y) };
            effect.Direction = VectorMath.NormalizedByInverse(VectorMath.Delta(effect.Position, chest));
        }
    }

    // orig: ReCalcEndPoints_ (spelleff.c); as the original behaves: the caster and the victim both in play
    // C: the dying caster's mark is written to the record, but the victim read below is the one this call started with
    // C: the horizontal unit vector is kept unrounded (x87) and so is the victim's raised height until its store; the chest's height goes through a double
    private void ReaimBetween(Effect effect, Creature caster, Creature victim)
    {
        if (caster.DeathState == DeathStates.Dead)
        {
            effect.Word44 = DyingAim;
            effect.Target = -1;
        }
        if (effect.Word3C != -1)
        {
            return;
        }
        var from = caster.Position;
        var to = victim.Position;
        var dx = (double)to.X - from.X;
        var dz = (double)to.Z - from.Z;
        var flat = X87.Sqrt(dx * dx + dz * dz);
        var inverse = 1.0 / flat;
        var ux = dx * inverse;
        var uz = dz * inverse;
        var chestY = (float)(victim.Height * Creature.ChestShare + to.Y);
        var start = new Vec3((float)(from.X + ux * effect.OwnerDistance), (float)((double)from.Y + effect.OwnerRise), (float)(from.Z + uz * effect.OwnerDistance));
        effect.Position = start;
        var line = VectorMath.Delta(start, to with { Y = chestY });
        effect.Travel = (float)VectorMath.Magnitude(line);
        effect.Direction = VectorMath.NormalizedByInverse(line);
    }

    /// <summary>
    /// A beam's line against the level (and the water, for the kinds that react to it): the travel is cut where it meets something. The flags of the hit, 0 nothing;
    /// 0x10000000 marks a beam of a liquid kind that ended in a liquid.
    /// </summary>
    // orig: EFX_Line_Collide_ (spelleff.c); as the original behaves
    public int LineHit(Effect effect)
    {
        if ((effect.Flags & EffectFlags.NoCollide) != 0)
        {
            return 0;
        }
        var from = effect.Position;
        var to = VectorMath.Sum(VectorMath.Scale(effect.Direction, effect.Travel), from);
        var wanted = to;
        var hit = seams.LevelHit(from, ref to) != 0 ? 1 : 0;
        var result = hit;
        if (ReactsToLiquid(effect.Kind) && seams.IsLiquid(to))
        {
            result = (hit | (seams.WaterHit(from, ref to) & 4)) != 0 ? 1 | LiquidHit : 0;
        }
        if (result == 0)
        {
            return 0;
        }
        var cut = VectorMath.Delta(wanted, to);
        effect.Travel = (float)(effect.Travel - VectorMath.Magnitude(cut));
        if (!X87.BelowOrEqual(0.0, effect.Travel))
        {
            effect.Travel = 0f;
        }
        return result;
    }

    /// <summary>The mark of a line that ended in a liquid.</summary>
    public const int LiquidHit = 0x10000000;

    /// <summary>
    /// A moving effect's last step (from its place less one frame's travel to its place) against the level, the water and the models. Nonzero when it hit (1 a model or the range, 4 the level); it then
    /// stands where it met the level. Beyond its range from its caster it counts as a hit at once. A model met becomes its target.
    /// </summary>
    // orig: EFX_Move_Collide_ (spelleff.c); as the original behaves
    // C: the original looks up the area of the place (InBSPArea_, InBSPBounds_) and does not use it
    public int MoveHit(Effect effect)
    {
        if ((effect.Flags & EffectFlags.NoCollide) != 0)
        {
            return 0;
        }
        if (BeyondRange(effect))
        {
            return 1;
        }
        var to = effect.Position;
        var stepLength = (float)(effects.FrameMs * MsToSeconds * effect.Speed);
        var from = VectorMath.Delta(VectorMath.Scale(effect.Direction, stepLength), to);
        var hit = (effect.Kind == 0 ? seams.WaterHit(from, ref to) : seams.LevelHit(from, ref to)) & 4;
        if (ReactsToLiquid(effect.Kind) && seams.IsLiquid(to))
        {
            hit |= seams.WaterHit(from, ref to) & 4;
            if (hit != 0)
            {
                seams.Splash(to);
            }
        }
        if (hit != 0)
        {
            Settle(effect, to);
        }
        return HitModel(effect, from, to) ? 1 : hit;
    }

    private const double MsToSeconds = 0.001;

    /// <summary>
    /// A bouncing effect's last step (from <paramref name="previous"/> to its place) against the level; off a nearly upright plane it bounces: its place and direction
    /// are mirrored and it loses its target. A model met becomes its target.
    /// </summary>
    // orig: EFX_Bounce_Collide_ (spelleff.c); as the original behaves
    public int BounceHit(Effect effect, Vec3 previous)
    {
        if ((effect.Flags & EffectFlags.NoCollide) != 0)
        {
            return 0;
        }
        if (BeyondRange(effect))
        {
            return 1;
        }
        var unclipped = effect.Position;
        var to = unclipped;
        var hit = seams.LevelHitWithNormal(previous, ref to, out var normal) & 4;
        if (hit != 0)
        {
            Settle(effect, to);
            if (!X87.AboveOrEqual(X87.Abs(normal.Y), UprightLimit))
            {
                Bounce(effect, unclipped, normal);
            }
        }
        return HitModel(effect, previous, to) ? 1 : hit;
    }

    // orig: EFX_Bounce_Collide_ (spelleff.c); as the original behaves: the mirror off the plane, its dot products grouped (y + x) + z as the x87 adds them
    private static void Bounce(Effect effect, Vec3 unclipped, Vec3 normal)
    {
        var depthBefore = (double)unclipped.Y * normal.Y + (double)unclipped.X * normal.X + (double)unclipped.Z * normal.Z;
        var depthNow = (double)effect.Position.Y * normal.Y + (double)effect.Position.X * normal.X + (double)effect.Position.Z * normal.Z;
        var push = VectorMath.Scale(normal, (float)(-(depthBefore - depthNow) * BounceScale));
        var was = effect.Position;
        var now = new Vec3((float)((double)was.X + push.X), (float)((double)was.Y + push.Y), (float)((double)was.Z + push.Z));
        effect.Position = now;
        effect.Direction = VectorMath.Normalized(new Vec3((float)((double)now.X - was.X), (float)((double)now.Y - was.Y), (float)((double)now.Z - was.Z)));
        effect.Target = -1;
        effect.Aux[3] = 0;
        effect.Size = 0f;
        effect.Aux[2] = 0;
        effect.Aux[1] = 0;
        // the same three words are a vortex's swing (the vortex keeps them as floats)
        effect.VortexSwing = default;
    }

    // orig: EFX_Move_Collide_, EFX_Bounce_Collide_ (spelleff.c); their range test from the caster, raised by the effect's rise
    private bool BeyondRange(Effect effect)
    {
        if (effect.Owner < 0 || creatures[effect.Owner].InUse == 0)
        {
            return false;
        }
        var caster = creatures[effect.Owner].Position;
        caster = caster with { Y = (float)((double)caster.Y + effect.OwnerRise) };
        return X87.Above(VectorMath.Magnitude(VectorMath.Delta(effect.Position, caster)), effect.Range);
    }

    // orig: EFX_Move_Collide_, EFX_Bounce_Collide_ (spelleff.c); the effect stands where the level stopped it
    // BUG: the original works out how far the clip moved it (Vec3_SubVec3Copy_) and then adds the clipped place itself, not that difference, to its graphic object
    private void Settle(Effect effect, Vec3 at)
    {
        var moved = BodyShift(effect.Position, at, GameRules);
        effect.Position = at;
        if (effect.Body is { } body)
        {
            body.Position = VectorMath.Sum(moved, body.Position);
        }
    }

    /// <summary>What a clipped effect's graphic object is moved by: the clipped place itself (the original's slip), or with switch 1.1.17d how far the clip moved it.</summary>
    // orig: EFX_Move_Collide_, EFX_Bounce_Collide_ (spelleff.c); Vec3_SubVec3Copy_ then Vec3_AddVec3_ of the place, not the difference
    public static Vec3 BodyShift(Vec3 unclipped, Vec3 clipped, RuleSets.GameRules rules) =>
        rules.IsOn(RuleSets.RuleSwitches.BounceAtWall) ? VectorMath.Delta(unclipped, clipped) : clipped;

    // orig: EFX_Move_Collide_, EFX_Bounce_Collide_ (spelleff.c); their SM_Model_Collide_ call and its answer
    private bool HitModel(Effect effect, Vec3 from, Vec3 to)
    {
        var met = seams.ModelHit(effect.Body, from, ref to, effect.Owner, effect.Target, (short)effect.Flags, out _);
        if (met >= 0)
        {
            effect.Target = met;
            return true;
        }
        if (met == -2)
        {
            effect.Target = -1;
            return true;
        }
        return false;
    }

    /// <summary>
    /// A new victim for a wandering effect: the nearest creature (not the party, not the present target, in play, not dying, targetable) in the nine grid cells
    /// around it, within 200 steps of its heading and 2,048 units up or down. It turns to it. The victim's slot, or -1.
    /// </summary>
    // orig: EFX_NewTarget_ (spelleff.c); as the original behaves
    // C: the cells are walked z outer, x inner; a nearer creature replaces a farther one, the first of equals stays
    public int NewTarget(Effect effect)
    {
        var present = effect.Target;
        var best = -1;
        var bestDistance = NoDistance;
        foreach (var obj in Around(effect.Position))
        {
            if (!IsCreatureObject(obj, out var slot) || slot == present || slot < CreatureTable.PartySlots)
            {
                continue;
            }
            var c = creatures[slot];
            if (c.InUse == 0 || c.DeathState >= DeathStates.Dead || c.CannotBeTargeted)
            {
                continue;
            }
            var toIt = VectorMath.Delta(effect.Position, c.Position);
            var turn = PartyMovement.CreatureMotion.AngleDifference(Heading(effect.Direction), Heading(toIt));
            if (turn > 200 || turn < -200)
            {
                continue;
            }
            // C: the unrounded length is compared with the best (fst keeps the float, fcomp tests the register)
            var length = VectorMath.Magnitude(toIt);
            var distance = (float)length;
            if (X87.Above(length, bestDistance) || X87.Above(X87.Abs(toIt.Y), HeightLimit))
            {
                continue;
            }
            best = slot;
            bestDistance = distance;
        }
        if (best != -1)
        {
            effect.Direction = VectorMath.Normalized(VectorMath.Delta(effect.Position, creatures[best].Position));
        }
        return best;
    }

    /// <summary>The vortex's speed: its base share, plus more the nearer a creature (within 3,000 units) is; its base alone when none is near.</summary>
    // orig: EFX_ModifyVelocity_ (spelleff.c); as the original behaves
    // C: the effect's own graphic object is skipped; the distance's limit is tested on its bits (a signed compare)
    public void Accelerate(Effect effect)
    {
        var nearest = -1;
        var bestDistance = NoDistance;
        foreach (var obj in Around(effect.Position))
        {
            if (!IsCreatureObject(obj, out var slot) || ReferenceEquals(obj, effect.Body) || slot < CreatureTable.PartySlots)
            {
                continue;
            }
            var c = creatures[slot];
            if (c.InUse == 0 || c.CannotBeTargeted)
            {
                continue;
            }
            var toIt = VectorMath.Delta(effect.Position, c.Position);
            // C: the unrounded length is compared with the best, the stored float's bits with the limit
            var length = VectorMath.Magnitude(toIt);
            var distance = (float)length;
            if (X87.Above(length, bestDistance) || X87.BitsAbove(distance, ReachLimit) || X87.Above(X87.Abs(toIt.Y), HeightLimit))
            {
                continue;
            }
            bestDistance = distance;
            nearest = slot;
        }
        if (nearest == -1)
        {
            effect.Speed = effect.Length;
            return;
        }
        var baseSpeed = (float)((double)effect.Length * BaseShare);
        effect.Speed = (float)((double)bestDistance * NearnessScale * NearnessShare * effect.Length + baseSpeed);
    }

    /// <summary>
    /// A cloud's spell on every creature (in play, not dying) in the nine grid cells around its centre within 1,200 units: one accumulation step each, with the
    /// larger of the horizontal and the vertical distance as the reach. Only the machine with the rules does it; a cloud without a spell does nothing.
    /// </summary>
    // orig: jp_ApplyRadialDamage_ (spelleff.c); as the original behaves. Its record is the caller's: owner +0, spell +8, centre +0x844, strength +0x860
    // C: the horizontal distance is taken as centre minus creature with the height difference set to centre minus centre (0, or NaN)
    public void RadialSpell(int owner, int spell, Vec3 center, float strength, bool authority)
    {
        if (spell == -1 || !authority)
        {
            return;
        }
        foreach (var obj in Around(center))
        {
            if (!IsCreatureObject(obj, out var slot))
            {
                continue;
            }
            var c = creatures[slot];
            if (c.InUse == 0 || c.DeathState >= DeathStates.Dead)
            {
                continue;
            }
            var above = NotBelowZero(X87.Chop(c.Position.Y - ((double)center.Y + RadialFloor)));
            var below = NotBelowZero(X87.Chop(center.Y - ((double)c.Position.Y + c.Height)));
            var vertical = below > above ? below : above;
            var flat = new Vec3((float)((double)center.X - c.Position.X), (float)((double)center.Y - center.Y), (float)((double)center.Z - c.Position.Z));
            var distance = (float)VectorMath.Magnitude(flat);
            if (!X87.BitsBelow(distance, RadialReach) || vertical >= RadialVerticalLimit)
            {
                continue;
            }
            var reach = X87.Above(distance, (float)vertical) ? distance : vertical;
            seams.AccumulateSpell(spell, owner, slot, center, reach, strength);
        }
    }

    private static int NotBelowZero(int v) => v < 0 ? 0 : v;

    // orig: jp_ApplyRadialDamage_ (spelleff.c); the height above the cloud's centre from which a creature counts as above it
    private const double RadialFloor = 1200.0;

    // orig: OListXZ_, OListHeadXZ_, FindOListNext_ (olist.c)
    // the nine cells' walk the effects share: z outer, x inner, cells off the grid skipped
    private List<WorldObject> Around(Vec3 at)
    {
        var found = new List<WorldObject>();
        var (x0, z0) = ObjectGrid.CellOf(at);
        for (var z = z0 - 1; z <= z0 + 1; z++)
        {
            if (z is < 0 or >= ObjectGrid.Size)
            {
                continue;
            }
            for (var x = x0 - 1; x <= x0 + 1; x++)
            {
                if (x is < 0 or >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var obj = world.Grid.Head(x, z); obj is not null; obj = obj.GridNext)
                {
                    found.Add(obj);
                }
            }
        }
        return found;
    }

    // orig: EFX_NewTarget_ (spelleff.c)
    // the test of a grid object the three walks share: a creature's object (tag bit 0x20000000) without a turning object
    private static bool IsCreatureObject(WorldObject obj, out int slot)
    {
        slot = obj.Slot;
        return obj.Kind == ObjectKind.Creature && !obj.HasTurningObject;
    }


    /// <summary>The heading of a vector in steps of 1/1,024 of a turn, 0 for a vertical one.</summary>
    // orig: YAngleFromVector_ (spelleff.c); as the original behaves: atan2 of (z, x), chopped to 1/65,536 of a turn, divided toward zero by 64
    public static int Heading(Vec3 v)
    {
        if (IsZero(v.X) && IsZero(v.Z))
        {
            return 0;
        }
        return (TurnSteps - X87.Chop(X87.Atan2(v.Z, v.X) * RadiansToFineSteps) / FineStepsPerStep + QuarterTurn) & (TurnSteps - 1);
    }

    /// <summary>The heading of a vector in radians (0 to 2π), as the fire wall turns its pieces.</summary>
    // orig: fCalcHeading_ (spelleff.c); as the original behaves: atan(z / x), raised by π (3.14159) for x below 0, by 2π (6.2832) for z below 0
    public static float RadianHeading(Vec3 v)
    {
        if (IsZero(v.X))
        {
            return X87.AboveOrEqual(0.0, v.Z) ? HalfTurnRadians : 0f;
        }
        var a = (float)X87.Atan2(v.Z / (double)v.X, 1.0);
        if (X87.Above(0.0, v.X))
        {
            return (float)(a + 3.14159);
        }
        return X87.Above(0.0, v.Z) ? (float)(a + 6.2832) : a;
    }

    // the half turn the original writes as a float's bits (0x40490FD0)
    private const float HalfTurnRadians = 3.14159f;

    // orig: YAngleFromVector_ (spelleff.c); its test of the bits but the sign
    private static bool IsZero(float f) => f == 0f;

    /// <summary>Whether effects of a kind meet the level's water.</summary>
    // orig: _g_EFXFlags (spelleff.c); bit 0 of each kind's word: the kinds that meet the level's water (kinds 0..96)
    public static bool ReactsToLiquid(int kind) => kind is 0 or 1 or 2 or 4 or 6 or 7 or 8 or 9 or 10 or 11 or 13 or 14 or 20 or 22 or 24 or 25 or 26 or 41 or 46 or 61 or 62 or 63
        or 69 or 73 or 74 or 77 or 89 or 90 or 91 or 92 or 93 or 95;
}
