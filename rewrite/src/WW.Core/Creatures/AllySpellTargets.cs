using WW.Core.Collision;
using WW.Core.PartyMovement;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>
/// Whom a creature's friendly spell is for: among its own side within the spell's range, the one that needs it most (most hurt, most afflicted, least protected,
/// or dead for a raising), preferring one in front of it (within 288 steps of its heading) that it can see; else the neediest it can see anywhere.
/// </summary>
// orig: AllySpellAIFindTarget_ (monster.c); as the original behaves; tests: WW.FunctionTests AiAdaptersC
public sealed class AllySpellTargets(CreatureTable creatures, ObjectWorld world, TargetSearch search)
{
    // the targetings of SpellFacts.Targeting this search serves
    private const int Heal = 2, Cure = 3, Protect = 4, Raise = 5;

    // the far choice starts at 4,096 units; the cone in front is 288 steps either side; MonsterInvulnerable_'s harm kind for a spell
    private const int FarStart = 4096, FrontCone = 288, SpellHarm = 15;

    // the spells the cure scores by name: their afflictions (Afflictions indices) and the air spell; spell 84 can never find a target (see Wanted)
    private const int CurePoison = 62, Awaken = 3, CureParalysis = 60, CureAll = 67, Exorcism = 18, WaterBreathing = 69, Restore = 84;   // 84: Stone to Flesh

    /// <summary>
    /// Chooses the target for the creature's spell and sets it (<see cref="Physics.Creature.Target"/>, the walk distance to it), or leaves it with none. A creature that is
    /// dying or gone (its flag 2) does nothing.
    /// </summary>
    /// <param name="mon">The caster.</param>
    /// <param name="range">The spell's range in units.</param>
    /// <param name="spell">The spell's number.</param>
    /// <param name="targeting">The spell's targeting (<see cref="Fight.SpellFacts.Targeting"/>): 2 heal, 3 cure, 4 protect, 5 raise.</param>
    // orig: AllySpellAIFindTarget_ (monster.c); as the original behaves
    // C: a score of NaN passes the test against 0 and fails the one against the best (jae, jbe)
    public void Choose(int mon, int range, int spell, int targeting)
    {
        var c = creatures[mon];
        if (c.DeathState != 0 || (c.AiFlags & CreatureFlags.Gone) != 0)
        {
            return;
        }
        var facing = X87.Chop(c.Angle);
        (int Slot, int Distance, float Score) near = (-1, range, 0f), far = (-1, FarStart, 0f);
        foreach (var s in Candidates(c, range, spell))
        {
            if (!Wanted(mon, s, spell, targeting))
            {
                continue;
            }
            var score = Need(creatures[s], spell, targeting);
            if (X87.AboveOrEqual(0.0, score) || X87.BelowOrEqual(score, near.Score))
            {
                continue;
            }
            var t = creatures[s];
            var d = VectorMath.Delta(world.CreatureObjects[s].CollisionBase, world.CreatureObjects[mon].CollisionBase);
            var distance = X87.Chop((float)X87.Sqrt(VectorMath.Dot(d, d)));
            var heading = CreatureMotion.Heading(X87.Chop(c.Position.X), X87.Chop(c.Position.Z), X87.Chop(t.Position.X), X87.Chop(t.Position.Z));
            var turn = s == c.Target || s == mon ? 0 : CreatureMotion.AngleDifference(facing, heading);
            if (turn is > -FrontCone and < FrontCone)
            {
                if (search.Visible(mon, s))
                {
                    near = (s, distance, score);
                }
            }
            else if (X87.Above(score, far.Score) && search.Visible(mon, s))
            {
                far = (s, distance, score);
            }
        }
        c.Target = -1;
        c.TargetFlag = 0;
        if (near.Slot == -1)
        {
            near = far;
        }
        if (near.Slot != -1)
        {
            c.Target = near.Slot;
            c.WalkDistance = near.Distance;
        }
    }

    // orig: AllySpellAIFindTarget_ (monster.c); its MonsterRadialSearch_ list, which holds living creatures only (death state 0). Fixed (1.1.16):
    // Stone to Flesh looks at the creatures turned to stone within the range instead, the only ones it can help
    private List<int> Candidates(Physics.Creature c, int range, int spell)
    {
        var list = new List<int>();
        if (spell == Restore && GameRules.IsOn(RuleSets.RuleSwitches.AllySpell84Target))
        {
            for (var s = 0; s < CreatureTable.Slots; s++)
            {
                var t = creatures[s];
                if (t.InUse != 0 && t.DeathState == DeathStates.Stone && X87.Below(VectorMath.Magnitude(VectorMath.Delta(t.Position, c.Position)), range))
                {
                    list.Add(s);
                }
            }
            return list;
        }
        for (var s = search.InRadius(c.Position, range); s != -1; s = creatures[s].NextInRadius)
        {
            list.Add(s);
        }
        return list;
    }

    // orig: AllySpellAIFindTarget_ (monster.c); the tests of a creature in the list, in the original's order
    // C: an NPC is a candidate only for a creature (not a party member) and only while it is talking to someone
    // BUG: spell 84 wants a target that is lying down (death state 1) and alive (0) at once, so it never finds one
    private bool Wanted(int mon, int s, int spell, int targeting)
    {
        var t = creatures[s];
        if (t.InUse == 0 || (t.AiFlags & CreatureFlags.Gone) != 0 || t.CannotBeTargeted || search.Invulnerable(s, SpellHarm) || (t.AiFlags & CreatureFlags.Hidden) != 0 || (t.AiFlags & CreatureFlags.Unseen) != 0)
        {
            return false;
        }
        if (mon < CreatureTable.PartySlots != s < CreatureTable.PartySlots)
        {
            return false;
        }
        if (t.Npc is { } npc && (mon < CreatureTable.PartySlots || npc.TalkingTo == -1))
        {
            return false;
        }
        if (targeting == Raise)
        {
            return t.DeathState >= DeathStates.Dead;
        }
        if (spell == Restore && GameRules.IsOn(RuleSets.RuleSwitches.AllySpell84Target))
        {
            return t.DeathState == DeathStates.Stone;   // Fixed (1.1.16): Stone to Flesh is for a companion turned to stone
        }
        return (spell != Restore || t.DeathState == 1) && t.DeathState == 0;
    }

    /// <summary>The rules the game plays with: switch 1.1.16 (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    // orig: AllySpellAIFindTarget_ (monster.c); its jump table by targeting, and the cure's switch by spell
    private static float Need(Physics.Creature t, int spell, int targeting) => targeting switch
    {
        Heal => Shortfall(t.HitPoints, t.MaxHitPoints),
        Cure => spell switch
        {
            CurePoison => (uint)t.Afflictions[Affliction.PoisonStrength],
            Awaken => (uint)t.Afflictions[Affliction.Asleep],
            CureParalysis => (uint)t.Afflictions[Affliction.Paralyzed],
            CureAll => unchecked((uint)(t.Afflictions[Affliction.PoisonStrength] + t.Afflictions[Affliction.Blinded] + t.Afflictions[Affliction.Diseased] + t.Afflictions[Affliction.Nauseous])),
            Exorcism => (uint)t.Afflictions[Affliction.Cursed],
            WaterBreathing => (t.Flags & Physics.MoveFlags.HeadUnder) != 0 ? Shortfall(t.Air, t.AirMax) : 0f,
            Restore => 100f,
            _ => 0f,
        },
        Protect => 100 - t.Might - t.Agility - t.ArmorBonus - t.DamageBonus - t.Quickness,
        Raise => 100f,
        _ => 0f,
    };

    // orig: AllySpellAIFindTarget_ (monster.c)
    // the heal's and the air's score: the whole over the part, plus 100 over the part (an integer division), when 0 < part < whole
    private static float Shortfall(int part, int whole)
    {
        if (part <= 0 || part >= whole)
        {
            return 0f;
        }
        var ratio = (float)((double)whole / part);
        return (float)(100 / part + (double)ratio);
    }
}
