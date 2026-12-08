using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>A creature turning towards something at its own rate, and the tests of what it faces.</summary>
// new: gathers the small turning rules of monster.c that the walk and the turn both call
public sealed class CreatureTurning(CreatureTable table, ObjectWorld world)
{
    private const int SmallestTurn = 8;
    private const int CloseEnough = 0x80;
    private const int HeadingMask = 0x3FF;
    private const int FacingCone = 0x120;
    private const double SteeredTurnRate = 16.0;
    private const double OtherTurnRate = 48.0;

    /// <summary>The ships' turning, null where no ship turns.</summary>
    public ShipTurning? Ships { get; set; }

    /// <summary>Turns the creature towards a heading: 1 once it faces it, 0 close, -1 still turning.</summary>
    // orig: MonsterRotate_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the steered member turns at 16 steps per update tick, the others at 48; the rate is cut to an integer after the division; the angle is stored as a float from the integer heading
    public int Rotate(int slot, int heading, int frameMs, int updateFrequency, int steeredMember)
    {
        var c = table[slot];
        var angle = X87.Chop(c.Angles.Y);
        var rate = X87.Chop(frameMs * (slot == steeredMember ? SteeredTurnRate : OtherTurnRate) / updateFrequency);
        var difference = CreatureMotion.AngleDifference(angle, heading);
        var turn = Size(difference / 2);
        if (turn > rate)
        {
            turn = rate;
        }
        else if (turn < SmallestTurn)
        {
            turn = SmallestTurn;
        }
        if (difference > 0)
        {
            angle -= turn < difference ? turn : difference;
        }
        else if (difference < 0)
        {
            angle += turn < -difference ? turn : -difference;
        }
        var left = Size(CreatureMotion.AngleDifference(angle, heading));
        int result;
        if (left < turn)
        {
            result = 1;
            angle = heading;
        }
        else
        {
            result = left < CloseEnough ? 0 : -1;
        }
        // a ship's body turns with its turning object (WarshipRotate_)
        if (world.CreatureObjects[slot].Turning is not null)
        {
            Ships?.Rotate(slot, angle & HeadingMask);
        }
        else
        {
            c.Angles = c.Angles with { Y = angle & HeadingMask };
            CreatureMotion.UpdateMatrix(c);
        }
        return result;
    }

    private static int Size(int value) => value < 0 ? -value : value;

    /// <summary>Turns the creature towards its target; 0 when there is nothing to turn to.</summary>
    // orig: FaceMyTarget_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    public int Face(int slot, int target, int frameMs, int updateFrequency, int steeredMember)
    {
        if (target == slot || target == CreatureTable.NoTarget || table[target].InUse == 0 || !world.CreatureObjects.TryGetValue(target, out var them) || (table[target].AiFlags & CreatureFlags.Gone) != 0)
        {
            return 0;
        }
        var me = world.CreatureObjects[slot];
        var heading = CreatureMotion.Heading(X87.Chop(me.CollisionBase.X), X87.Chop(me.CollisionBase.Z), X87.Chop(them.CollisionBase.X), X87.Chop(them.CollisionBase.Z));
        return Rotate(slot, heading, frameMs, updateFrequency, steeredMember);
    }

    /// <summary>Whether a creature's heading is within 0x120 steps of the way to its target.</summary>
    // orig: IAmFacingTarget_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    public bool FacingTarget(int mon, int target)
    {
        var me = table[mon];
        var them = table[target];
        var heading = CreatureMotion.Heading(X87.Chop(me.Position.X), X87.Chop(me.Position.Z), X87.Chop(them.Position.X), X87.Chop(them.Position.Z));
        return Size(CreatureMotion.AngleDifference(X87.Chop(me.Angles.Y), heading)) < FacingCone;
    }
}
