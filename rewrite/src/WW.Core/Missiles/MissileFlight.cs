using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Missiles;

/// <summary>What <c>Missile_Launch_</c> is given: who shoots at whom, the object that flies, how, and what the hit is handed when it lands.</summary>
/// <param name="Shooter">Who shoots or throws.</param>
/// <param name="Target">Whom at.</param>
/// <param name="ObjectKind">The item object's kind, when a new one is made.</param>
/// <param name="Held">The object in the hand that flies, or null to make a new one; its pitch and roll are set here.</param>
/// <param name="Stage">The flight's first stage (0 or 1: placed at the next update).</param>
/// <param name="From">Where it starts.</param>
/// <param name="LaunchWord">The seventh argument, kept and never read.</param>
/// <param name="Speed">World units a second.</param>
/// <param name="Tracking">It may steer toward its target.</param>
/// <param name="Hit">The item, the second item, parry, bonus to hit, heft and dice handed to the hit.</param>
// orig: Missile_Launch_ (missile.c); its arguments: eax, edx, ebx, ecx and thirteen stack words
public readonly record struct MissileLaunch(int Shooter, int Target, int ObjectKind, MissileBody? Held, byte Stage, Vec3 From, short LaunchWord, float Speed, bool Tracking,
    BlowLanding.MissileHit Hit);

/// <summary>
/// The flight of shot and thrown missiles: the launch, each frame's move against the level and the creatures, the steering toward the target, an arrow sticking in
/// its target or dropping, a returning weapon flying back, and a bomb's burst.
/// </summary>
// orig: Missile_Launch_, Missile_ReLaunch_, Missile_Track_, Missile_TargetAttachDest_ (missile.c); as the original behaves
// orig: Missile_Move_, Missile_MoveZ_, Missile_SetOrigin_, Missile_Attach_ (missile.c); as the original behaves
// orig: Missile_Update_, Missile_Update_Normal_, Missile_Update_Return_ (missile.c), ExecMissileBomb_ (combat.c)
// as the original behaves
// tests: WW.FunctionTests MissileAdapters
public sealed class MissileFlight(MissileTable missiles, CreatureTable table, ObjectWorld world, IReadOnlyList<ItemKind> kinds, GameRandom random, TrigTables trig,
    ModelSweep sweep, bool rulesHere, IMissileSeams seams)
{
    private const int StepMask = 0x3FF;
    private const float LaunchPush = 512f;
    private const float FallSpeed = -1024f;
    private const int SteerLimit = 64;
    private const int OffCourse = 65;
    private const float SnapDistance = 2048f;
    private const int DeedHitReaction = 38;
    private const int TerrainHit = 4;
    private const int SolidHit = -2;
    private const short Returns = 0x80;
    private const byte Bomb = 0x20;
    private const byte InWorldFlag = 0x01;
    private const uint AttachedTag = 0x10000000;
    private const int BombResult = 3;

    // orig: _ArrowPnt (missile.c): three attach points for each quarter around the target (front, side, back, side)
    private static ReadOnlySpan<byte> ArrowPoints => [3, 4, 14, 6, 6, 14, 0, 1, 14, 5, 5, 14];

    /// <summary>The missiles.</summary>
    public MissileTable Missiles => missiles;

    /// <summary>
    /// Each missile in flight takes its frame: a returning weapon (its item's flag 0x80) its own way, the rest the plain way. In a network game only the controlling
    /// machine flies them.
    /// </summary>
    // orig: Missile_Update_ (missile.c); as the original behaves
    public void Update(int frameMs)
    {
        if (!rulesHere)
        {
            return;
        }
        foreach (var m in missiles.Slots)
        {
            if (!m.Active)
            {
                continue;
            }
            if (m.Item != 0 && (kinds[m.Item].Flags & Returns) != 0)
            {
                UpdateReturning(m, frameMs);
            }
            else
            {
                UpdatePlain(m, frameMs);
            }
        }
    }

    /// <summary>
    /// A shot or throw starts in the first free slot (with none free it is lost): its aim point drawn, its course set from the start to the aim, the hit's numbers
    /// kept, and a first push of 512 units.
    /// </summary>
    // orig: Missile_Launch_ (missile.c); as the original behaves
    // C: a target lying dying (state 2) is aimed at three quarters of its height and neither tracked nor hurt; the start's and aim's coordinates are cut to integers
    // C: for the heading; the course is set from the object's own position
    public void Launch(in MissileLaunch launch)
    {
        var m = Array.Find(missiles.Slots, s => !s.Active);
        if (m is null)
        {
            return;
        }
        m.AimPoint = (byte)random.Next(2);
        m.Item = launch.Hit.Item;
        m.SpecialItem = launch.Hit.Special;
        m.Parry = launch.Hit.Parry;
        m.AccuracyBonus = launch.Hit.Accuracy;
        m.Heft = launch.Hit.Heft;
        m.Damage = launch.Hit.Damage;
        var end = MissileEnd.Flying;
        var tracking = launch.Tracking;
        var target = table[launch.Target];
        Vec3 aim;
        if (target.DeathState == DeathStates.Mount)
        {
            aim = new Vec3(target.Position.X, (float)((double)target.Height * 0.75 + target.Position.Y), target.Position.Z);
            tracking = false;
            end = MissileEnd.AtBody;
        }
        else
        {
            aim = AimAt(launch.From, launch.Target, m.AimPoint);
        }
        var pitch = -MissileGeometry.Pitch(launch.From, aim) & StepMask;
        var heading = HeadingBetween(launch.From, aim);
        m.LaunchPitch = pitch;
        m.LaunchHeading = heading;
        MissileBody body;
        if (launch.Held is null)
        {
            body = seams.CreateItemObject(launch.ObjectKind, launch.From, new Vec3(pitch, heading, 0f), out var number);
            seams.ItemCreatedTold(number);
        }
        else
        {
            body = launch.Held;
            body.Turn(pitch, heading, 0f, trig);
        }
        m.Body = body;
        m.Orientation = MissileGeometry.Facing(body.Object.Position, aim);
        m.Shooter = (short)launch.Shooter;
        m.Target = (short)launch.Target;
        m.LaunchWord = launch.LaunchWord;
        m.Active = true;
        m.Speed = (float)(launch.Speed * 0.001);
        m.End = end;
        m.Contact = MissileContact.None;
        m.Stage = launch.Stage;
        m.Tracking = launch.Target != -1 && tracking;
        m.LastHit = -1;
        Aim(m, aim);
        seams.MissileTold(body.Number, true);
        PushForward(m, LaunchPush);
        seams.MissileMovedTold(body.Number);
    }

    /// <summary>Which attach point of the target a missile coming from a place strikes: the quarter it comes from around the target's facing picks the row.</summary>
    // orig: Missile_TargetAttachDest_ (missile.c); as the original behaves
    // C: the heading is from the place to the target, cut to integers; the quarter is (heading - the target's heading + 128) cut, in steps of 256
    public int AttachPointToward(Vec3 from, int target, int aimPoint)
    {
        var t = table[target];
        var toTarget = CreatureMotion.Heading(X87.Chop(from.X), X87.Chop(from.Z), X87.Chop(t.Position.X), X87.Chop(t.Position.Z)) & StepMask;
        var quarter = (X87.Chop((double)toTarget - t.Angles.Y + 128.0) & StepMask) >> 8;
        return ArrowPoints[3 * quarter + aimPoint];
    }

    /// <summary>One steering step of a homing missile toward its aim point; one gone too far off its launch course (64 steps) gives up, while a returning weapon circles.</summary>
    // orig: Missile_Track_ (missile.c); as the original behaves
    // C: a returning weapon counts as off course when it faces the thrower within the 0.8 of its dot product, or the thrower lies to its negative side: the test is
    // C: "not above 0.8 and the heading to it not below its own"; its circle is 100 units at the frame time times 0.008, turned by its own matrix
    public void Track(Missile m, int frameMs)
    {
        var pos = m.Body!.Object.Position;
        var aim = AimAt(pos, m.Target, m.AimPoint);
        int pitchError, headingError;
        if (m.Shooter != m.Target)
        {
            var pitch = -MissileGeometry.Pitch(pos, aim) & StepMask;
            var heading = HeadingBetween(pos, aim);
            pitchError = CreatureMotion.AngleDifference(pitch, m.LaunchPitch);
            headingError = CreatureMotion.AngleDifference(heading, m.LaunchHeading);
        }
        else
        {
            var away = VectorMath.Delta(pos, aim) with { Y = 0f };
            var facing = VectorMath.Scale(MissileGeometry.Back(m.Orientation), 32f) with { Y = 0f };
            var facingHeading = CreatureMotion.Heading(0, 0, X87.Chop(facing.X), X87.Chop(facing.Z)) & StepMask;
            var awayHeading = CreatureMotion.Heading(0, 0, X87.Chop(away.X), X87.Chop(away.Z)) & StepMask;
            away = VectorMath.NormalizedByInverse(away);
            facing = VectorMath.NormalizedByInverse(facing);
            var lined = X87.Above((double)away.Z * facing.Z + (double)away.X * facing.X, 0.8) || awayHeading - facingHeading < 0;
            pitchError = headingError = lined ? 0 : OffCourse;
        }
        if (X87.Abs(pitchError) >= SteerLimit || X87.Abs(headingError) >= SteerLimit)
        {
            if (m.Shooter != m.Target)
            {
                m.End = MissileEnd.Over;
                m.Tracking = false;
            }
            else
            {
                var t = frameMs * 0.008;
                var circle = VectorMath.Rotate(new Vec3((float)(X87.Sin(t) * 100.0), 0f, (float)(100.0 * X87.Cos(t))), m.Orientation);
                aim = VectorMath.Sum(m.Body.Object.Position, circle) with { Y = pos.Y };
                m.Orientation = MissileGeometry.Facing(pos, aim);
                m.Tracking = true;
                m.End = MissileEnd.Flying;
            }
        }
        else
        {
            m.Orientation = MissileGeometry.Facing(pos, aim);
            m.End = MissileEnd.Flying;
            m.Tracking = true;
        }
        Aim(m, aim);
    }

    /// <summary>A returning weapon turns to fly back to its thrower: aimed at once when <paramref name="snap"/> is set or the thrower is nearer than 2,048 units.</summary>
    // orig: Missile_ReLaunch_ (missile.c); as the original behaves
    // C: the aim point is taken on the target as it was (the caller has made it the shooter); the object turns to the new course at once, the missile only when near
    public void Relaunch(Missile m, bool snap)
    {
        var body = m.Body!;
        var pos = body.Object.Position;
        m.AimPoint = 2;
        m.End = MissileEnd.Flying;
        var aim = AimAt(pos, m.Target, m.AimPoint);
        var pitch = -MissileGeometry.Pitch(pos, aim) & StepMask;
        var heading = HeadingBetween(pos, aim);
        m.LaunchPitch = pitch;
        m.LaunchHeading = heading;
        body.Turn(pitch, heading, 0f, trig);
        if (snap || X87.Below(VectorMath.Magnitude(VectorMath.Delta(pos, aim)), SnapDistance))
        {
            m.Orientation = MissileGeometry.Facing(body.Object.Position, aim);
        }
        m.Active = true;
        m.Contact = MissileContact.None;
        m.Target = m.Shooter;
        m.Tracking = true;
        Aim(m, aim);
        seams.MissileMovedTold(body.Number);
    }

    /// <summary>
    /// One frame of flight: forward by the speed times the frame time (a falling missile drops instead), stopped by terrain, over once past its aim plane, then swept
    /// against creatures and objects; a homing missile steers after. The creature hit, or -1.
    /// </summary>
    // orig: Missile_Move_ (missile.c); as the original behaves
    // C: the fall replaces the step's height when its bits are not zero; a cut height counts as terrain (a NaN height does not); the aim plane is tested on the old
    // C: position, unrounded; a returning weapon that reaches its target lands on its aim point and does not steer
    public int Move(Missile m, float fall, int frameMs)
    {
        var o = m.Body!.Object;
        seams.Unlist(o);
        var returning = m.Item != 0 && (kinds[m.Item].Flags & Returns) != 0;
        var step = VectorMath.Rotate(new Vec3(0f, 0f, (float)(frameMs * (double)m.Speed)), m.Orientation);
        if (!(fall == 0f))   // the bits less the sign are not 0: any value but +-0, a NaN included
        {
            step = step with { Y = (float)(fall * 0.001 * frameMs) };
        }
        var to = VectorMath.Sum(o.Position, step);
        var heightBefore = to.Y;
        var level = seams.LevelHit(o.Position, ref to);
        m.End = MissileEnd.Flying;
        var mayTrack = true;
        if ((level & TerrainHit) != 0 || !X87.Equal(to.Y, heightBefore))
        {
            m.End = MissileEnd.Over;
            m.Contact = MissileContact.Solid;
            mayTrack = false;
        }
        else if (m.Shooter != m.Target)
        {
            var along = (double)o.Position.X * m.Direction.X + (double)o.Position.Y * m.Direction.Y + (double)o.Position.Z * m.Direction.Z - m.AimPlane;
            if (X87.AboveOrEqual(0.0, along))
            {
                m.Contact = MissileContact.None;
                m.End = MissileEnd.Over;
            }
        }
        var hit = -1;
        if (m.Contact != MissileContact.Solid && m.Active)
        {
            var swept = to;
            var met = sweep.Sweep(o, o.Position, ref swept, m.Shooter, m.Target, 0);
            if (met >= 0)
            {
                hit = met;
                m.Contact = MissileContact.Creature;
                if (returning && m.Target == met)
                {
                    to = AimAt(o.Position, m.Target, m.AimPoint);
                    mayTrack = false;
                }
            }
            else if (met == SolidHit)
            {
                m.End = MissileEnd.Over;
                m.Contact = MissileContact.Solid;
                to = swept;
                mayTrack = false;
            }
            else
            {
                m.Contact = MissileContact.None;
            }
        }
        o.Position = to;
        if (m.Tracking && mayTrack)
        {
            Track(m, frameMs);
        }
        Relist(o);
        seams.MissileMovedTold(m.Body.Number);
        return hit;
    }

    /// <summary>The missile is put at its drawing origin (an attach point, -1 none) in the lists and the registry.</summary>
    // orig: Missile_SetOrigin_ (missile.c); checked against the original
    public void SetOrigin(Missile m, int attach)
    {
        var body = m.Body!;
        seams.Unlist(body.Object);
        seams.SetDrawingOrigin(body, attach);
        Relist(body.Object);
        seams.MissileOriginTold(body.Number, attach);
    }

    /// <summary>
    /// The missile ends in its target: it sticks at the attach point its old position faces when that point is free and the model has it (a creature past dying then
    /// reacts), else it drops into the world.
    /// </summary>
    // orig: Missile_Attach_ (missile.c); as the original behaves
    // C: the object's tag becomes its record number plus 0x10000000; an attach point past the model's parts counts as free (the original reads past its list)
    public void Attach(Missile m, Vec3 oldPosition)
    {
        m.Active = false;
        int target = m.Target;
        if (target == -1)
        {
            return;
        }
        var body = m.Body!;
        var part = AttachPointToward(oldPosition, target, m.AimPoint);
        var number = body.Number;
        var into = world.CreatureObjects[target];
        var taken = part < into.Parts.Length && into.Parts[part] is not null;
        if (!taken && seams.HasAttach(into, part))
        {
            var record = seams.LeaveTerrain(body, number);
            body.Object.ObjectTag = record + AttachedTag;
            world.TerrainObjects.Remove(number);
            seams.Attach(into, part, body.Object);
            seams.MissileAttachedTold(number, target, part);
            if (table[target].DeathState >= DeathStates.Dead)
            {
                seams.QueueEvent(target, seams.DeadDownSequence(target, AnimationSequences.DeadDown), target, DeedHitReaction, part);
            }
        }
        else
        {
            Drop(m);
        }
    }

    /// <summary>
    /// A bomb bursts 512 units back along its flight: its explosion, and the item's spell where the bomb is (a fire bomb's 0x20 and 0x42 spells only show).
    /// Always 3; an item that is no bomb does nothing.
    /// </summary>
    // orig: ExecMissileBomb_ (combat.c); as the original behaves
    // C: the spell is ItemSpell_ of the item's spell id (+0x5C); the switch compares that id as unsigned; the spell lands at the missile's position, not the burst's
    public int Burst(int kind, int owner, int target, Vec3 at, Mat3 course)
    {
        var item = kinds[kind];
        if ((item.StyleB & Bomb) == 0)
        {
            return BombResult;
        }
        var spell = seams.ItemSpells.ItemSpell(item.Spell);
        var burst = VectorMath.Sum(VectorMath.Scale(VectorMath.Negated(MissileGeometry.Back(course)), LaunchPush), at);
        switch ((ushort)item.Spell)
        {
            case 0x42:
                seams.Explode(0x40, burst);
                seams.ExplosionTold(0x44, burst, owner, target, spell);
                break;
            case 0x20:
                seams.Explode(0x26, burst);
                seams.ExplosionTold(0x45, burst, owner, target, spell);
                break;
            default:
                seams.Explode(0x26, burst);
                if (rulesHere)
                {
                    seams.SpellBursts(spell, -1, target, at);
                }
                break;
        }
        return BombResult;
    }

    /// <summary>
    /// A plain missile's frame: placed first, then flown (falling once over). What it meets is resolved once per creature: a bomb bursts, anything else lands on the
    /// target; it is then deleted (a burst), dropped (terrain), stuck in the target (the hit did something) or left to fall.
    /// </summary>
    // orig: Missile_Update_Normal_ (missile.c); as the original behaves
    // C: the hit lands on the aimed target, not on the creature the sweep met; the creature hit last is passed over without the fall's test
    public void UpdatePlain(Missile m, int frameMs)
    {
        if (m.Stage <= 1)
        {
            SetOrigin(m, 0);
            m.Stage = 2;
            return;
        }
        if (m.Stage > 3)
        {
            return;
        }
        var body = m.Body!;
        var old = body.Object.Position;
        var hit = Move(m, m.Stage == 2 ? 0f : FallSpeed, frameMs);
        if (hit >= 0 && m.LastHit == hit)
        {
            return;
        }
        if (m.Contact != MissileContact.None)
        {
            m.LastHit = (short)hit;
            int result;
            if ((kinds[m.SpecialItem].StyleB & Bomb) != 0)
            {
                result = Burst(m.SpecialItem, m.Shooter, m.Target, body.Object.Position, m.Orientation);
            }
            else
            {
                result = Land(m, m.Target);
            }
            if (result == BombResult)
            {
                m.Active = false;
                seams.MissileTold(body.Number, false);
                m.Stage = 3;
                body.Object.ObjectFlags &= unchecked((byte)~InWorldFlag);
                seams.ObjectDeletedTold(body.Number);
            }
            else if (m.Contact == MissileContact.Solid)
            {
                Drop(m);
            }
            else if (result > 1)
            {
                Attach(m, old);
                m.Active = false;
                m.Contact = MissileContact.Stuck;
            }
            else
            {
                body.Turn(0f, body.Object.Heading, body.Roll, trig);
                seams.MissileMovedTold(body.Number);
                m.Tracking = false;
                m.End = MissileEnd.Over;
                m.Stage = 3;
            }
        }
        if (m.End != MissileEnd.Flying)
        {
            m.Stage = 3;
            m.Tracking = false;
        }
    }

    /// <summary>
    /// A returning weapon's frame: placed first, then flown; at the end of the way out it turns back; on the way back, terrain sends it back again if the thrower
    /// can still be reached, else it drops. It is caught when it reaches the thrower, and hits any other creature once on the way.
    /// </summary>
    // orig: Missile_Update_Return_ (missile.c); as the original behaves
    // C: the way out ending on terrain relaunches at once (aimed) and ends the frame; the reach test is the level's line and the sweep from where it is to the
    // C: thrower's aim point; a hit on the creature it flies at turns it back, aimed at once when the hit's result was 2
    public void UpdateReturning(Missile m, int frameMs)
    {
        if (m.Stage <= 1)
        {
            SetOrigin(m, 0);
            m.Stage = 2;
            return;
        }
        if (m.Stage > 3)
        {
            return;
        }
        var body = m.Body!;
        var hit = Move(m, 0f, frameMs);
        if (m.End != MissileEnd.Flying)
        {
            if (m.Shooter != m.Target)
            {
                m.Target = m.Shooter;
                if (m.Contact == MissileContact.Solid)
                {
                    Relaunch(m, true);
                    return;
                }
                Relaunch(m, false);
            }
            else if (m.Contact == MissileContact.Solid)
            {
                var pos = body.Object.Position;
                var aim = AimAt(pos, m.Target, m.AimPoint);
                var blocked = (seams.LevelHit(pos, ref aim) & TerrainHit) != 0
                    || sweep.Sweep(body.Object, pos, ref aim, m.Shooter, m.Target, 0) == SolidHit;
                if (!blocked)
                {
                    m.Target = m.Shooter;
                    Relaunch(m, true);
                    return;
                }
                Drop(m);
            }
        }
        if (hit == -1)
        {
            return;
        }
        if (m.Target == m.Shooter && hit == m.Target)
        {
            m.Active = false;
            seams.MissileTold(body.Number, false);
            body.Object.ObjectFlags &= unchecked((byte)~InWorldFlag);
            seams.MissileMovedTold(body.Number);
            if (rulesHere)
            {
                seams.ReturnItem(m.Shooter, body.Object.ObjectTag);
            }
            return;
        }
        if (m.LastHit == hit)
        {
            return;
        }
        m.LastHit = (short)hit;
        var result = Land(m, hit);
        if (m.Contact != MissileContact.Solid && hit == m.Target)
        {
            m.Target = m.Shooter;
            Relaunch(m, result == 2);
        }
    }

    /// <summary>The missile pushed forward along its own course by a distance; terrain in the way ends the flight.</summary>
    // orig: Missile_MoveZ_ (missile.c); as the original behaves
    public void PushForward(Missile m, float distance)
    {
        var o = m.Body!.Object;
        seams.Unlist(o);
        var step = VectorMath.Rotate(new Vec3(0f, 0f, distance), m.Orientation);
        var to = VectorMath.Sum(o.Position, step);
        if ((seams.LevelHit(o.Position, ref to) & TerrainHit) != 0)
        {
            m.End = MissileEnd.Over;
            m.Contact = MissileContact.Solid;
        }
        o.Position = to;
        Relist(o);
    }

    // the attach point the missile aims at on a creature, or the creature's collision base when its model lacks it
    // orig: Missile_Track_ (missile.c); the sequence the original repeats inline in Launch, Track, Move, ReLaunch and Update_Return
    private Vec3 AimAt(Vec3 from, int target, int aimPoint)
    {
        var part = AttachPointToward(from, target, aimPoint);
        var obj = world.CreatureObjects[target];
        return seams.HasAttach(obj, part) ? seams.AttachPoint(obj, part) : obj.CollisionBase;
    }

    // the heading between two places, each cut to integers
    private static int HeadingBetween(Vec3 from, Vec3 to) =>
        CreatureMotion.Heading(X87.Chop(from.X), X87.Chop(from.Z), X87.Chop(to.X), X87.Chop(to.Z)) & StepMask;

    // the flight's direction and the plane through the aim point square to it
    // C: (y + x) + z, rounded to a float
    private static void Aim(Missile m, Vec3 aim)
    {
        m.Direction = VectorMath.Negated(MissileGeometry.Back(m.Orientation));
        m.AimPlane = (float)((double)aim.Y * m.Direction.Y + (double)aim.X * m.Direction.X + (double)aim.Z * m.Direction.Z);
    }

    // the collision base follows the position, then the registry and the grid
    private void Relist(WorldObject o)
    {
        o.SetCollisionBase(o.Position);
        seams.TerrainFollows(o);
        seams.List(o);
    }

    // the flight ends and the item lies where it is
    internal void Drop(Missile m)
    {
        var body = m.Body!;
        m.Active = false;
        seams.MissileTold(body.Number, false);
        body.Object.ObjectFlags &= unchecked((byte)~InWorldFlag);
        seams.LieInWorld(body.Number);
        seams.MissileMovedTold(body.Number);
    }

    // the missile lands on a creature; a line written is shown
    private int Land(Missile m, int on)
    {
        var result = seams.LandMissile(m.Shooter, on, (int)m.End, new BlowLanding.MissileHit(m.Item, m.SpecialItem, m.Parry, m.AccuracyBonus, m.Heft, m.Damage));
        if (result != 0)
        {
            seams.ShowMessage();
        }
        return result;
    }
}
