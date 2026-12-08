using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Missiles;

/// <summary>What a missile's flight leaves for the update that follows.</summary>
// orig: Missile_Move_ (missile.c); the byte at missile +0x35, as the original behaves
public enum MissileEnd : byte
{
    /// <summary>0: it flies on and may still hit.</summary>
    Flying = 0,
    /// <summary>1: the flight is over without connecting (it passed its aim, gave up steering, or met terrain).</summary>
    Over = 1,
    /// <summary>2: its target lies dying (state 2): it is aimed at the body and does nothing on arrival.</summary>
    AtBody = 2,
}

/// <summary>What a missile last met.</summary>
// orig: Missile_Move_ (missile.c), Missile_Update_Normal_ (missile.c); the byte at missile +0x6D, as the original behaves
public enum MissileContact : byte
{
    /// <summary>0: nothing.</summary>
    None = 0,
    /// <summary>1: a creature.</summary>
    Creature = 1,
    /// <summary>2: terrain or a solid object.</summary>
    Solid = 2,
    /// <summary>3: it sticks in its target.</summary>
    Stuck = 3,
}

/// <summary>
/// The graphic object a missile flies as: the world object, with its angles and drawing matrix (the world object's) and the matrix
/// built from them.
/// </summary>
// orig: Missile_Launch_ (missile.c), GraphObj_UpdateMatrix_ (graphobj.c)
// GRAPHOBJ +0x14 angle and +0x2C orientation (semantics/graphobj.csv)
public sealed class MissileBody(WorldObject obj)
{
    /// <summary>The world object.</summary>
    public WorldObject Object { get; } = obj;
    /// <summary><c>angle[0]</c> (+0x14): the pitch, in steps of 1/1024 of a turn; the world object's.</summary>
    public float Pitch { get => Object.Pitch; set => Object.Pitch = value; }
    /// <summary><c>angle[2]</c> (+0x1C): the roll; the world object's.</summary>
    public float Roll { get => Object.Roll; set => Object.Roll = value; }
    /// <summary><c>orientation</c> (+0x2C): built from the three angles; drawing reads it; the world object's.</summary>
    public Mat3 Orientation { get => Object.Orientation; set => Object.Orientation = value; }

    /// <summary>The object's number in the terrain objects (the low word of its tag).</summary>
    public int Number => new ObjectRef(Object.ObjectTag).Index;

    /// <summary>Sets the three angles and rebuilds the matrix from them.</summary>
    // orig: GraphObj_UpdateMatrix_ (graphobj.c)
    // as the original behaves: the identity turned by the heading, then the roll, then the pitch, each cut to whole steps
    public void Turn(float pitch, float heading, float roll, TrigTables trig)
    {
        Pitch = pitch;
        Object.Heading = heading;
        Roll = roll;
        var m = trig.TurnY(Mat3.Identity, X87.Chop(Object.Heading));
        m = trig.TurnZ(m, X87.Chop(Roll));
        Orientation = trig.TurnX(m, X87.Chop(Pitch));
    }
}

/// <summary>One of the 32 missiles in flight: what it flies as, where it heads, and what it hands to the hit when it lands.</summary>
// orig: _gMissile (missile.c); 120 bytes a slot
// orig: Missile_Launch_ (missile.c); fields named from it and the flight's other functions, as the original behaves
public sealed class Missile
{
    /// <summary>Its object (+0), or null while the slot is free.</summary>
    public MissileBody? Body;
    /// <summary>Its own orientation (+4): row 2 points back along the flight.</summary>
    public Mat3 Orientation;
    /// <summary>The speed (+0x28), in world units a millisecond.</summary>
    public float Speed;
    /// <summary>Who shot or threw it (+0x2C).</summary>
    public short Shooter;
    /// <summary>Whom it flies at (+0x2E); the shooter while a returning weapon comes back.</summary>
    public short Target;
    /// <summary>The creature it hit last (+0x30), -1 none: the same one is not hit twice running.</summary>
    public short LastHit;
    /// <summary>The launch's seventh argument (+0x32); none of the flight reads it (meaning UNCERTAIN).</summary>
    public short LaunchWord;
    /// <summary>Which of the target's attach points it aims at (+0x34): 0 or 1, drawn at the launch; 2 on the way back.</summary>
    public byte AimPoint;
    /// <summary>How the flight stands (+0x35).</summary>
    public MissileEnd End;
    /// <summary>The item kind that flies (+0x38), 0 none.</summary>
    public int Item;
    /// <summary>The second item kind (+0x3C): its style flag 0x20 makes it a bomb.</summary>
    public int SpecialItem;
    /// <summary>The parry value (+0x40) handed to the hit.</summary>
    public int Parry;
    /// <summary>The bonus to hit (+0x44).</summary>
    public int AccuracyBonus;
    /// <summary>The heft (+0x48).</summary>
    public int Heft;
    /// <summary>The damage dice (+0x4C).</summary>
    public Fight.Dice Damage;
    /// <summary>The way it flies (+0x58): the negated row 2 of <see cref="Orientation"/>.</summary>
    public Vec3 Direction;
    /// <summary>Where the plane square to the flight through its aim point lies along <see cref="Direction"/> (+0x64).</summary>
    public float AimPlane;
    /// <summary>The slot is in use (+0x6C).</summary>
    public bool Active;
    /// <summary>What it met (+0x6D).</summary>
    public MissileContact Contact;
    /// <summary>The flight's stage (+0x6E): 0 and 1 not yet placed, 2 flying, 3 falling.</summary>
    public byte Stage;
    /// <summary>It steers toward its target each step (+0x6F).</summary>
    public bool Tracking;
    /// <summary>The pitch it was launched at (+0x70), in steps: the reference of the steering's limit.</summary>
    public int LaunchPitch;
    /// <summary>The heading it was launched at (+0x74).</summary>
    public int LaunchHeading;
}

/// <summary>The 32 missile slots.</summary>
// orig: _gMissile (missile.c); Missile_Init_ (missile.c), Missile_Done_ (missile.c), as the original behaves
public sealed class MissileTable
{
    /// <summary>How many missiles can fly at once.</summary>
    public const int Capacity = 32;

    /// <summary>The slots.</summary>
    public Missile[] Slots { get; } = Enumerable.Range(0, Capacity).Select(_ => new Missile()).ToArray();

    /// <summary>Every slot is free: at the level's start and its end.</summary>
    // orig: Missile_Init_ (missile.c), Missile_Done_ (missile.c); the two are the same loop
    public void Clear()
    {
        foreach (var m in Slots)
        {
            m.Active = false;
        }
    }
}
