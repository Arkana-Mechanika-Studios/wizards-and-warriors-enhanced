using WW.Core.Creatures;
using WW.Core.Characters;
using WW.Core.Collision;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Walking;

/// <summary>What the target search reads besides the creatures: the party's records and marching places, and the two story flags of the unkillable creatures.</summary>
// orig: _gMarchOrder, _pc (monster.c readers); read once per search; the two story flags are unnamed bytes of the plot table
public sealed class TargetFacts
{
    /// <summary>How far back each member marches (<c>gMarchOrder</c>): the further back, the more easily overlooked.</summary>
    public int[] MarchingPlace { get; } = new int[Party.Size];

    /// <summary>The records the skill and trait tests read, by creature slot. Slot 6 holds what the original finds there, past the six: only a trait test reads it.</summary>
    public PartyMember?[] Members { get; } = new PartyMember?[Party.Size + 1];

    /// <summary>The story flag that lets species 0x49 be attacked (a byte of the plot flags).</summary>
    public bool Species49Allowed { get; set; }

    /// <summary>The story flag that lets species 0x48 be attacked (a byte of the plot flags).</summary>
    public bool Species48Allowed { get; set; }

    /// <summary>The members a session shields while they talk with an NPC (D17): the creature table's, none in single play.</summary>
    // new: D17 (v19a)
    public TalkShield Shield { get; set; } = new();
}

/// <summary>Who a creature goes after: the two target searches, the list of creatures near a place, and the sight test between two creatures.</summary>
// new: holds the functions of monster.c and combat.c cited on each method; the list through +0x100 stays on the creatures, as the original reads it while it searches
public class TargetSearch(ObjectWorld world, IWalkSeams seams, GameRandom random, TargetFacts facts)
{
    private const int MonsterRadius = 10240;
    private const int RearRange = 4096;
    private const int FrontCone = 288;
    private const double ThreatUnit = 1024.0;
    private const int StickyMargin = 256;
    private const float ProbeHeight = 16f;
    private const int InvulnerableKind = 15;
    private const short SpeciesGuarded = 0x48;
    private const short SpeciesProtected = 0x49;
    private const short GuardHitPoints = 1000;
    private const short ClassHunterPacifist = 14;
    private const short ClassSpecialTarget = 12;
    private const short ClassFoolA = 2;
    private const short ClassFoolB = 3;
    private const short ClassNovice = 0;
    private const short ClassOverlookedA = 9;
    private const short ClassOverlookedB = 10;
    private const short ClassOverlookedC = 13;
    private const int ChanceDie = 100;
    private const int UnseenBonus = 5;
    private const int HidingBonus = 50;

    /// <summary>The search of the code that thinks for a creature; <paramref name="likeAMember"/> takes the party's rules, which look within <paramref name="radius"/>.</summary>
    // new: the choice both call places in MonsterUpdateMON_ make
    public virtual void Find(int mon, bool likeAMember, int radius)
    {
        if (likeAMember)
        {
            FindLikeMember(mon, radius);
        }
        else
        {
            FindLikeMonster(mon);
        }
    }

    private Creature Slot(int slot) => world.CreatureObjects[slot].Creature!;

    private Vec3 Center(int slot) => world.CreatureObjects[slot].CollisionBase;

    private bool InUse(int slot) => world.CreatureObjects.TryGetValue(slot, out var o) && o.Creature!.InUse != 0;

    private bool HasCondition(int slot) => world.CreatureObjects.TryGetValue(slot, out var o) && o.Creature!.InUse != 0 && o.Creature.DeathState == 0;

    private static int Heading(Creature c) => X87.Chop(c.Angles.Y);

    // orig: DeltaVec_ (deep6.c); its length, as the searches read it
    private float DistanceBetween(int a, int b) => PartyOrders.Distance(Center(b), Center(a));

    private static int AngleTo(Creature from, Creature to) =>
        CreatureMotion.AngleDifference(Heading(from), CreatureMotion.Heading(X87.Chop(from.Position.X), X87.Chop(from.Position.Z), X87.Chop(to.Position.X), X87.Chop(to.Position.Z)));

    /// <summary>The creatures near a place, by a measure that takes height apart from the ground distance: the head of a list through <see cref="Creature.NextInRadius"/>, or -1.</summary>
    // orig: MonstersInRadius_ (combat.c); as the original behaves; tests: WorldMoveOracleTests
    // C: nine cells, the z row outer, the list head to tail; the newest found becomes the head; the distance is cut to whole units (__CHP) and stored as a float
    public virtual int InRadius(Vec3 at, float radius)
    {
        var (cellX, cellZ) = ObjectGrid.CellOf(at);
        var head = CreatureTable.NoTarget;
        for (var z = cellZ - 1; z <= cellZ + 1; z++)
        {
            if (z is < 0 or >= ObjectGrid.Size)
            {
                continue;
            }
            for (var x = cellX - 1; x <= cellX + 1; x++)
            {
                if (x is < 0 or >= ObjectGrid.Size)
                {
                    continue;
                }
                for (var o = world.Grid.Head(x, z); o is not null; o = o.GridNext)
                {
                    if (!new ObjectRef(o.ObjectTag).IsCreature)
                    {
                        continue;
                    }
                    var slot = new ObjectRef(o.ObjectTag).Index;
                    var c = Slot(slot);
                    var distance = (float)X87.Truncate(MeanRadialDistance(c.Position, c.Height, at, ProbeHeight));
                    if (X87.Below(distance, radius) && c.InUse != 0 && c.DeathState == 0)
                    {
                        c.NextInRadius = (short)head;
                        head = slot;
                        c.RadiusDistance = distance;
                    }
                }
            }
        }
        return head;
    }

    // orig: MeanRadialDist_ (combat.c); as the original behaves; the height of the probe is an argument
    // C: the two vertical gaps are stored as floats and clamped at 0 (fcomp, jbe: a NaN keeps it), the ground distance is measured with the y difference 0, the larger is returned
    /// <summary>How far a creature at <paramref name="pos"/> of the height is from a place probed at the height: the larger of the ground distance and the vertical gap.</summary>
    public static float MeanRadialDistance(Vec3 pos, float height, Vec3 at, float probe)
    {
        var above = (float)(pos.Y - ((double)at.Y + probe));
        if (X87.Above(0.0, above))
        {
            above = 0f;
        }
        var below = (float)(at.Y - ((double)pos.Y + height));
        if (X87.Above(0.0, below))
        {
            below = 0f;
        }
        var vertical = X87.Above(below, above) ? below : above;
        var ground = VectorMath.Magnitude(new Vec3(at.X - pos.X, at.Y - at.Y, at.Z - pos.Z));
        return X87.Above(ground, vertical) ? (float)ground : vertical;
    }

    /// <summary>Whether a creature cannot be chosen: the two story creatures, and one that takes no harm from this kind; a guarded one is healed for the moment.</summary>
    // orig: MonsterInvulnerable_ (combat.c); as the original behaves; tests: WorldMoveOracleTests
    public virtual bool Invulnerable(int slot, int kind)
    {
        var c = Slot(slot);
        if (c.Species == SpeciesProtected && !facts.Species49Allowed)
        {
            return true;
        }
        if (c.Species == SpeciesGuarded)
        {
            if (!facts.Species48Allowed)
            {
                return true;
            }
            if (c.HitPoints < GuardHitPoints)
            {
                c.DeathState = 0;
                c.HitPoints = GuardHitPoints;
            }
        }
        return (c.AiFlags & CreatureFlags.SpecialKind) != 0 && (!c.HasTemplate || c.Type!.Class != ClassSpecialTarget || kind != InvulnerableKind);
    }

    // orig: HasTrait_ (pcskill.c); as the original behaves; a monster or slot 6's record has none, or what lies there in slot 6's case
    private bool HasTrait(int slot, int trait) => slot is >= 0 and <= Party.Size && InUse(slot) && facts.Members[slot]?.HasTrait((Trait)trait) == true;

    // orig: OKHasTrait_ (pcskill.c); as the original behaves; the same test for a creature in play
    private bool OkHasTrait(int slot, int trait) => slot is >= 0 and <= Party.Size && HasCondition(slot) && facts.Members[slot]?.HasTrait((Trait)trait) == true;

    /// <summary>Whether the view between two creatures is free: nothing outdoors, different interiors block, inside one the line is clipped and tested with the drawing's hulls.</summary>
    // orig: BSPTargetOK_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    // C: it reads the centers; with one creature outdoors the line starts at the one inside
    public virtual bool Visible(int mon, int target)
    {
        var monCenter = Center(mon);
        var targetCenter = Center(target);
        var monArea = seams.AreaAt(monCenter);
        var targetArea = seams.AreaAt(targetCenter);
        Vec3 from, to;
        int area;
        if (monArea != -1)
        {
            if (targetArea != -1 && targetArea != monArea)
            {
                return false;
            }
            from = monCenter;
            to = targetCenter;
            area = monArea;
        }
        else
        {
            if (targetArea == -1)
            {
                return true;
            }
            from = targetCenter;
            to = monCenter;
            area = targetArea;
        }
        if (area < seams.MapBuildings && monArea != targetArea)
        {
            to = seams.ClipToBounds(area, from, to);
        }
        return seams.CanSeeOpen(area, from, to);
    }

    private static void DropTarget(Creature c)
    {
        c.Target = CreatureTable.NoTarget;
        c.TargetFlag = 0;
    }

    // orig: MonsterAIFindTarget_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    private void FindLikeMonster(int mon)
    {
        var me = Slot(mon);
        if (me.DeathState != 0 || (me.AiFlags & (CreatureFlags.Gone | CreatureFlags.Fleeing)) != 0 || me.Afflictions[Affliction.Calmed] != 0)
        {
            return;
        }
        if ((me.AiFlags & CreatureFlags.Pacifist) != 0 && (!me.HasTemplate || me.Type!.Class != ClassHunterPacifist))
        {
            DropTarget(me);
            return;
        }
        if (me.Target == mon)
        {
            DropTarget(me);
        }
        if (me.Target != CreatureTable.NoTarget && !InUse(me.Target))
        {
            DropTarget(me);
        }
        KeepSightOfTarget(me);
        var peaceful = false;
        if (me.Species != 0 && me.Npc is { TalkingTo: -1 } npc)
        {
            if (npc.BusyTime > 0)
            {
                return;
            }
            peaceful = true;
        }
        var search = new SearchRun(MonsterRadius, MonsterRadius);
        var c = InRadius(me.Position, MonsterRadius);
        for (; c != CreatureTable.NoTarget; c = Slot(c).NextInRadius)
        {
            ConsiderForMonster(mon, me, c, peaceful, ref search);
        }
        Finish(mon, me, ref search);
    }

    // orig: MonsterAIFindTarget_ (monster.c); as the original behaves
    private void KeepSightOfTarget(Creature me)
    {
        if (me.Target == CreatureTable.NoTarget)
        {
            return;
        }
        var flags = Slot(me.Target).AiFlags;
        if ((flags & CreatureFlags.Unseen) != 0)
        {
            if (random.Next(ChanceDie) > me.Skill + UnseenBonus)
            {
                DropTarget(me);
            }
        }
        else if ((flags & CreatureFlags.Hidden) != 0 && random.Next(ChanceDie) > me.Skill + HidingBonus)
        {
            DropTarget(me);
        }
    }

    // orig: MonsterAIFindTarget_ (monster.c); as the original behaves
    // the candidates' tests in the original's order, each a place where random numbers may be drawn
    private void ConsiderForMonster(int mon, Creature me, int candidate, bool peaceful, ref SearchRun search)
    {
        var c = Slot(candidate);
        if (c.InUse == 0 || c.DeathState != 0 || (c.AiFlags & CreatureFlags.Gone) != 0 || (c.AiFlags & CreatureFlags.Untargetable) != 0 || candidate == mon || Invulnerable(candidate, InvulnerableKind))
        {
            return;
        }
        // DIVERGENCE (D17 of the multiplayer design note, a session's host option): a member shielded in its talk is no candidate of a creature without
        // an NPC's script (an NPC's search greets and faces its talker; harm to the member is refused anyway, BlowLanding.Invulnerable)
        if (me.Mind is null && facts.Shield.Covers(candidate))
        {
            return;
        }
        if ((c.AiFlags & CreatureFlags.Unseen) != 0 && random.Next(ChanceDie) > me.Skill + UnseenBonus)
        {
            return;
        }
        var isMember = candidate < Party.Size;
        if (!isMember && (peaceful || !IsCharmed(c)))
        {
            return;
        }
        var visibility = isMember ? facts.MarchingPlace[candidate] : 0;
        var bonus = c.Level / 3 - 3;
        if (isMember && facts.Members[candidate]!.ClassCode is ClassOverlookedA or ClassOverlookedB or ClassOverlookedC)
        {
            bonus = -bonus;
            if (bonus < 0)
            {
                visibility += -bonus;
            }
        }
        if (bonus > 0)
        {
            visibility -= random.Next(bonus + 1);
        }
        if (isMember)
        {
            visibility -= facts.Members[candidate]!.SkillLevel(Skill.Leadership) / 3;
        }
        if (visibility > 0 && random.Next(visibility) > 0 && search.Front != CreatureTable.NoTarget)
        {
            return;
        }
        var length = DistanceBetween(mon, candidate);
        var distance = X87.Chop(length);
        if (peaceful && candidate == me.Target)
        {
            length = 0f;
        }
        var threat = (int)c.Threat;
        if (HasTrait(candidate, (int)Trait.GraveBind) && me.HasTemplate && me.Type!.Class is ClassFoolA or ClassFoolB)
        {
            threat -= 3;
        }
        if (HasTrait(candidate, (int)Trait.NaturesKeeper) && me.HasTemplate && me.Type!.Class == ClassNovice)
        {
            threat -= 3;
        }
        if (OkHasTrait(candidate, (int)Trait.Sneak))
        {
            threat -= 2;
        }
        if (HidesFrom(me, c, ref threat, in search))
        {
            return;
        }
        Rate(mon, me, candidate, c, distance, length, threat, ref search);
    }

    // orig: MonsterAIFindTarget_ (monster.c), PCAIFindTarget_ (monster.c)
    // the hiding test both make, as the original behaves: a hiding creature counts 3 less, and is passed over once something was found or when the searcher's
    // roll fails
    private bool HidesFrom(Creature me, Creature c, ref int threat, in SearchRun search)
    {
        if ((c.AiFlags & CreatureFlags.Hidden) == 0)
        {
            return false;
        }
        threat -= 3;
        return search.Front != CreatureTable.NoTarget || random.Next(me.Spot) < c.Sneak;
    }

    // orig: MonsterAIFindTarget_ (monster.c), PCAIFindTarget_ (monster.c)
    // the part both share, as the original behaves: the reach, front or rear, the old target's margin, the sight test, and the order of the rolls
    private void Rate(int mon, Creature me, int candidate, Creature c, int distance, float length, int threat, ref SearchRun search)
    {
        var reach = X87.Chop(threat * ThreatUnit);
        if (X87.Below((double)(reach + search.FrontLimit), length))
        {
            return;
        }
        var angle = candidate == me.Target ? 0 : AngleTo(me, c);
        if ((angle < 0 ? -angle : angle) >= FrontCone)
        {
            if (reach + search.RearDistance > distance && Visible(mon, candidate) && threat >= 0)
            {
                search.Rear = candidate;
                search.RearDistance = distance;
            }
            return;
        }
        if (me.Target == CreatureTable.NoTarget)
        {
            if (!Visible(mon, candidate))
            {
                return;
            }
            if (threat > 0)
            {
                c.NextInRadius = -1;
            }
        }
        else
        {
            if (candidate != me.Target && reach + me.WalkDistance - StickyMargin <= distance)
            {
                return;
            }
            if (!Visible(mon, candidate))
            {
                return;
            }
            if (threat > 0 && random.Next(threat) > 0)
            {
                c.NextInRadius = -1;
            }
            if (search.Front != CreatureTable.NoTarget && threat < 0)
            {
                return;
            }
        }
        search.Front = candidate;
        search.FrontLimit = X87.Chop(length);
        search.FrontDistance = distance;
    }

    // orig: MonsterAIFindTarget_ (monster.c), PCAIFindTarget_ (monster.c); their common end, as the original behaves
    private void Finish(int mon, Creature me, ref SearchRun search)
    {
        if (me.TargetFlag != 0)
        {
            if (search.Front == CreatureTable.NoTarget)
            {
                search.Front = me.Target;
                if (search.Front != CreatureTable.NoTarget)
                {
                    var front = Slot(search.Front);
                    // DIVERGENCE (D17): a kept target shielded in its talk is dropped as a gone one
                    if (front.InUse == 0 || front.DeathState != 0 || (front.AiFlags & CreatureFlags.Gone) != 0 || (me.Mind is null && facts.Shield.Covers(search.Front)))
                    {
                        search.Front = CreatureTable.NoTarget;
                        DropTarget(me);
                    }
                    else
                    {
                        search.FrontDistance = X87.Chop(DistanceBetween(mon, search.Front));
                        if (!Visible(mon, search.Front))
                        {
                            me.AiFlags |= CreatureFlags.LostSight;
                        }
                    }
                }
            }
        }
        else
        {
            me.Target = CreatureTable.NoTarget;
        }
        if (search.Front == CreatureTable.NoTarget)
        {
            search.Front = search.Rear;
            search.FrontDistance = search.RearDistance;
        }
        if (search.Front != CreatureTable.NoTarget)
        {
            me.Target = search.Front;
            me.WalkDistance = search.FrontDistance;
        }
    }

    private static bool IsCharmed(Creature c) => c.Afflictions[Affliction.Charmed] is > 0 and <= 6;

    // orig: PCAIFindTarget_ (monster.c); readable, the float steps as in MonsterAIFindTarget_; tests: WorldMoveOracleTests
    private void FindLikeMember(int mon, int radius)
    {
        var me = Slot(mon);
        if (me.DeathState != 0 || (me.AiFlags & CreatureFlags.Gone) != 0)
        {
            return;
        }
        if ((me.AiFlags & (CreatureFlags.Pacifist | CreatureFlags.Fleeing)) != 0 || me.Afflictions[Affliction.Calmed] != 0)
        {
            DropTarget(me);
            return;
        }
        if (me.Target < Party.Size)
        {
            DropTarget(me);
        }
        var search = new SearchRun(radius, radius);
        var c = InRadius(me.Position, radius);
        for (; c != CreatureTable.NoTarget; c = Slot(c).NextInRadius)
        {
            ConsiderForMember(mon, me, c, ref search);
        }
        Finish(mon, me, ref search);
    }

    // orig: PCAIFindTarget_ (monster.c); readable; each test in order
    private void ConsiderForMember(int mon, Creature me, int candidate, ref SearchRun search)
    {
        var c = Slot(candidate);
        if (c.InUse == 0 || (c.AiFlags & CreatureFlags.Gone) != 0 || (c.AiFlags & CreatureFlags.Untargetable) != 0 || candidate < Party.Size || c.DeathState != 0 || candidate == mon)
        {
            return;
        }
        if (c.Npc is { TalkingTo: -1 })
        {
            return;
        }
        if (Invulnerable(candidate, InvulnerableKind) || (c.AiFlags & CreatureFlags.Unseen) != 0 || IsCharmed(c))
        {
            return;
        }
        var length = DistanceBetween(mon, candidate);
        var distance = X87.Chop(length);
        var threat = (int)c.Threat;
        var bonus = c.Level / 3 - 3;
        if (bonus > 0)
        {
            threat += random.Next(bonus);
        }
        if (HidesFrom(me, c, ref threat, in search))
        {
            return;
        }
        Rate(mon, me, candidate, c, distance, length, threat, ref search);
    }

    /// <summary>The state of one search: the best in front and behind so far, and the limit a later candidate must beat.</summary>
    // new: the stack variables both searches share
    private struct SearchRun(int frontDistance, int frontLimit)
    {
        public int Front = CreatureTable.NoTarget;
        public int FrontDistance = frontDistance;
        public int FrontLimit = frontLimit;
        public int Rear = CreatureTable.NoTarget;
        public int RearDistance = RearRange;
    }
}
