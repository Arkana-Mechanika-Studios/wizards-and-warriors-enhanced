using WW.Core.Composition;

namespace WW.Core.Characters;

/// <summary>
/// A member's sheet in the beast shape (shape 1): it trades its race's trait for the beast's (42), gains 1,000 ms of ramp and 100 most hit points, and keeps the
/// share of its hit points (unless turned to stone); leaving the shape undoes it, the most hit points no lower than 1. Other shapes change nothing here.
/// </summary>
// orig: ApplyPolymorph_, ReversePolymorph_ (combat.c); as the original behaves
public static class ShapeSheets
{
    private const int BeastShape = 1, BeastTrait = 42, NoTrait = -1, RampChange = 1000, StoneMark = 3;
    private const short HitPointChange = 100, LeastHitPoints = 1;

    /// <summary>The member takes shape <paramref name="shape"/>.</summary>
    // orig: ApplyPolymorph_ (combat.c); as the original behaves
    public static void Take(PartyMember m, int shape)
    {
        if (shape != BeastShape)
        {
            return;
        }
        var race = Levels.ClanTrait(m);
        if (race != NoTrait)
        {
            Levels.TakeTrait(m, race);
        }
        PartyTraits.Give(m, BeastTrait);
        var share = Share(m);
        m.RampTime += RampChange;
        m.MaxHitPoints = (short)(m.MaxHitPoints + HitPointChange);
        KeepShare(m, share);
    }

    /// <summary>The member leaves shape <paramref name="shape"/>.</summary>
    // orig: ReversePolymorph_ (combat.c); as the original behaves
    public static void Leave(PartyMember m, int shape)
    {
        if (shape != BeastShape)
        {
            return;
        }
        Levels.TakeTrait(m, BeastTrait);
        var race = Levels.ClanTrait(m);
        if (race != NoTrait)
        {
            PartyTraits.Give(m, race);
        }
        var share = Share(m);
        m.RampTime -= RampChange;
        m.MaxHitPoints = (short)(m.MaxHitPoints - HitPointChange);
        if (m.MaxHitPoints < LeastHitPoints)
        {
            m.MaxHitPoints = LeastHitPoints;
        }
        KeepShare(m, share);
    }

    // C: fild, fild, fdivp: the hit points over the most, stored as a float
    private static float Share(PartyMember m) => (float)((double)m.HitPoints / m.MaxHitPoints);

    // C: unless the stone mark is 3 or more, the hit points are the new most times the share, chopped (fistp dword, its low word kept), at least 1
    private static void KeepShare(PartyMember m, float share)
    {
        if (m.Petrified >= StoneMark)
        {
            return;
        }
        m.HitPoints = unchecked((short)X87.Chop((double)m.MaxHitPoints * share));
        if (m.HitPoints < LeastHitPoints)
        {
            m.HitPoints = LeastHitPoints;
        }
    }
}
