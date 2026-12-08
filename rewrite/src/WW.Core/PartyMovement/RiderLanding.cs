using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.PartyMovement;

/// <summary>Looks for the first free place beside a mount and moves the rider there.</summary>
// orig: PCSplitLanding_ (combat.c)
public sealed class RiderLanding(CreatureTable creatures, IPartyEntrySeams places, Func<Vec3, Vec3, ClipResult> clip, TrigTables trig)
{
    // orig: _splitlanddirbit (combat.c)
    private static ReadOnlySpan<int> Directions => [2, 6, 1, 7, 3, 5, 4, 0];

    /// <summary>True when every allowed direction is blocked. On success the rider is refiled at its grounded position.</summary>
    // orig: PCSplitLanding_ (combat.c); the room test uses the clipped end, and the rider lands at the original candidate
    public bool Blocked(int mount, int rider, int mask, float distance, float rise)
    {
        var origin = creatures[mount].Position;
        var heading = X87.Chop(creatures[mount].Angles.Y);
        foreach (var direction in Directions)
        {
            if ((mask & (1 << direction)) == 0)
            {
                continue;
            }
            var angle = heading + (direction << 7);
            var at = new Vec3((float)(origin.X + (double)distance * trig.Sine(angle)), origin.Y,
                (float)(origin.Z + (double)distance * trig.Cosine(angle)));
            at = Grounded(at, rise, origin.Y);
            var interior = places.InteriorAt(at);
            var head = at with { Y = (float)((double)at.Y + places.ModelLift(rider)) };
            var hit = clip(creatures[rider].Position, head);
            if ((hit.Returned & 8) != 0 || !places.SpaceFree(hit.End, 512f, interior))
            {
                continue;
            }
            places.Unfile(rider);
            creatures[rider].Position = at;
            creatures[rider].Position = Grounded(at, rise, origin.Y);
            places.Refile(rider);
            return false;
        }
        return true;
    }

    private Vec3 Grounded(Vec3 at, float rise, float mountY)
    {
        at = places.Ground.AdjustBase(at, rise);
        return at.Y >= mountY ? at : at with { Y = mountY };
    }
}
