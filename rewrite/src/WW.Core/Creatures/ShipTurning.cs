using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>What turning a ship's body calls outside the creature rules.</summary>
// new: the boundary of ShipTurning
public interface IShipSeams
{
    /// <summary>
    /// The ship's turning object is turned by <paramref name="step"/> (the push list cleared first); false when it could not turn that far, otherwise
    /// <paramref name="angle"/> is the heading it ended with.
    /// </summary>
    // orig: Rotate_RotObj_ (rotobj.c) seam; g_pushlist is cleared before the call
    bool RotateBody(int slot, float step, out float angle);

    /// <summary>What the turn pushed is told to the network (a controller in multiplayer) and its outside effects run.</summary>
    // orig: NetMsg_PUSHPACK_ (network.c), CheckPushyExtObjects_ (objext.c) seams
    void BodyTurned();
}

/// <summary>A creature that is a ship turns towards a heading: its turning object is turned by the whole difference, or by half of it, a quarter, and so on while a step remains.</summary>
// new: holds WarshipRotate_ of monster.c
public sealed class ShipTurning(CreatureTable table, ObjectWorld world, IShipSeams seams)
{
    private const double Halving = 0.5, SmallestStep = 1.0;

    /// <summary>Turns the ship <paramref name="slot"/> towards <paramref name="heading"/> (the step is halved until the turning object accepts it).</summary>
    // orig: WarshipRotate_ (monster.c); as the original behaves
    // C: the heading and the creature's angle are cut to integers (the difference is heading less angle); the step is a float; a turn accepted at the first try ends the loop, any other goes on halving
    public void Rotate(int slot, float heading)
    {
        var c = table[slot];
        var target = X87.Chop(heading);
        var step = (float)CreatureMotion.AngleDifference(target, X87.Chop(c.Angles.Y));
        var firstTry = true;
        do
        {
            if (seams.RotateBody(slot, step, out var angle))
            {
                c.Angles = c.Angles with { Y = angle };
                CreatureMotion.UpdateMatrix(c);
                world.CreatureObjects[slot].Heading = angle;
                seams.BodyTurned();
                if (firstTry)
                {
                    break;
                }
            }
            step = (float)(step * Halving);
            firstTry = false;
        }
        while (X87.BelowOrEqual(SmallestStep, X87.Abs(step)));
    }
}
