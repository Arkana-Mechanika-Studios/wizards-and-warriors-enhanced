using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Events;

/// <summary>
/// The pools and fires a member stands in: each has a period, and when it runs out the pool restores or poisons the member and the fire burns or heals it.
/// MAGICPOOL and MAGICFIRE call them every frame the member stands there.
/// </summary>
// orig: InPool_, InFire_ (events.c); as the original behaves; tests: WW.FunctionTests Scripts2AdaptersE
public sealed class Hazards(EventWorld w, EventDeedState state, Party party, GameRandom random, IEventDeedSeams seams)
{
    private const short PoolRestores = 0, PoolPoisons = 2, PoolRestoresAtACost = 3;
    private const short FireBurns = 0, FireHeals = 1, Lava = 2;
    private const int HealSound = 10, PoisonSound = 0x41, MemberSound = 1;
    private const int BurnSound = 0xD, LavaSound = 0xB, BurnKind = 1;

    /// <summary>Member <paramref name="who"/> stands in pool <paramref name="pool"/> this frame.</summary>
    // orig: InPool_ (events.c); as the original behaves, its jump table (kinds 0 to 3; kind 1 and kinds above 3 only mark the panel)
    // C: a pool restores hit points to the most, the death state, the petrification and the mana; kind 3 first takes up to 2 off the most hit points (above 2)
    public void InPool(int pool, int who)
    {
        if (who is < 0 or >= Party.Size || w.Creatures[who].InUse == 0)
        {
            return;
        }
        w.PoolFlag[who] = 1;
        if (w.PoolTime[who] > w.FrameMs)
        {
            w.PoolTime[who] -= w.FrameMs;
            return;
        }
        var kind = state.Pools[pool];
        w.PoolTime[who] = kind.Period;
        var c = w.Creatures[who];
        var m = Member(who);
        switch (kind.Kind)
        {
            case PoolRestores or PoolRestoresAtACost:
                if (kind.Kind == PoolRestoresAtACost && c.MaxHitPoints > 2)
                {
                    c.MaxHitPoints = (short)(c.MaxHitPoints - random.Next(3));
                    if (c.MaxHitPoints < 1)
                    {
                        c.MaxHitPoints = 1;
                    }
                    m.MaxHitPoints = c.MaxHitPoints;
                }
                c.HitPoints = c.MaxHitPoints;
                m.HitPoints = m.MaxHitPoints;
                c.DeathState = 0;
                m.Petrified = 0;
                for (var school = 0; school < m.MaxMana.Length; school++)
                {
                    m.Mana[school] = m.MaxMana[school];
                }
                seams.SoundAt(HealSound, MemberSound, who, null);
                seams.Line(EventLine.PoolRestores, who, 0);
                break;
            case PoolPoisons:
                seams.Poison(who, kind.A, kind.B);
                seams.SoundAt(PoisonSound, MemberSound, who, null);
                seams.Line(EventLine.PoolPoisons, who, 0);
                break;
        }
        seams.TellMember(who, 0);
        state.PanelDirty[who] = true;
    }

    /// <summary>Member <paramref name="who"/> stands in fire <paramref name="fire"/> this frame.</summary>
    // orig: InFire_ (events.c); as the original behaves
    // C: only lava reaches a dying member (death state 1 or 2), and it does nothing to a dead one; a fire-proof member is told once (gLavaProtFlag) and its panel
    // is not marked; the heal reaches the creature's hit points and the sheet's, cut to the creature's most
    public void InFire(int fire, int who)
    {
        if (who is < 0 or >= Party.Size || w.Creatures[who].InUse == 0)
        {
            return;
        }
        var c = w.Creatures[who];
        w.FireFlag[who] = 1;
        var alive = c.DeathState < DeathStates.Dead;
        var kind = state.Fires[fire];
        if (kind.Kind != Lava && c.DeathState != 0)
        {
            return;
        }
        if (w.FireTime[who] > w.FrameMs)
        {
            w.FireTime[who] -= w.FrameMs;
            return;
        }
        w.FireTime[who] = kind.Period;
        if (kind.Kind == Lava && !alive)
        {
            return;
        }
        switch (kind.Kind)
        {
            case FireBurns:
                if (!Burn(who, c, kind, EventLine.FireBurns, BurnSound))
                {
                    return;
                }
                break;
            case FireHeals:
                if (c.DeathState == 0)
                {
                    c.HitPoints = (short)(c.HitPoints + seams.DiceRoll(kind.A, kind.B, kind.C));
                    if (c.HitPoints > c.MaxHitPoints)
                    {
                        c.HitPoints = c.MaxHitPoints;
                    }
                    Member(who).HitPoints = c.HitPoints;
                    seams.SoundAt(HealSound, MemberSound, who, null);
                    seams.Line(EventLine.FireHeals, who, 0);
                }
                break;
            case Lava:
                if (!Burn(who, c, kind, EventLine.LavaBurns, LavaSound))
                {
                    return;
                }
                break;
        }
        if (alive)
        {
            state.PanelDirty[who] = true;
            seams.TellMember(who, 0);
        }
    }

    // orig: InFire_ (events.c); kinds 0 (L_004DEBF3) and 2 (L_004DED88): a fire-proof member (creature +0x1C8 bit 4) is told once and nothing more
    // happens (false); another takes the dice's damage, then the fire's line, then the damage's own
    private bool Burn(int who, Creature c, HazardKind kind, EventLine line, int sound)
    {
        if ((c.Status & CreatureStatus.FireProof) != 0)
        {
            if (w.LavaProtection == 0)
            {
                seams.Line(EventLine.FireProtected, who, 0);
                w.LavaProtection = 1;
            }
            return false;
        }
        var damage = seams.DiceRoll(kind.A, kind.B, kind.C);
        var hurt = seams.Hurt(who, damage, sound, BurnKind);
        seams.Line(line, who, damage);
        if (hurt.MadeLine)
        {
            seams.Line(EventLine.CalleeLine, who, damage);
        }
        return true;
    }

    private PartyMember Member(int who) => party[who] ?? throw new InvalidOperationException($"no party record in slot {who}");
}
