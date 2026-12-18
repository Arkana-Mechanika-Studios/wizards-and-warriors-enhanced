using WW.Core.Collision;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>What decides a creature's next step: which target it keeps, what it does next against it, and how it gets out of another's way. The blow itself is the fight's.</summary>
// new: holds the decision rules of monster.c and combat.c that MonsterUpdateMON_ calls; tests: WorldMoveOracleTests
public sealed class CreatureDecisions(CreatureTable table, ObjectWorld world, GameRandom random, ICreatureTurnSeams seams)
{
    private const int SpeciesGone = 76;
    private const int KindMustRun = 26;
    private const int BumpsBeforeFight = 16;
    private const int NoAct = 0x16, ActSpell = 0x10, ActFight = 0x15, ActSteal = 0x22;
    private const int FirstRealSpell = 1000;
    private const float StealRange = 1536f;
    private const float SpellRange = 8192f;
    private const short FlyingAnim1 = 33, FlyingAnim2 = 31, LandingAnim = 32;
    private const byte FadeModeNoSpells = 3;
    private const int ModelRadiusFloor = 512;

    /// <summary>A creature's target and goal are checked before it does anything: an empty slot is no target, and a kind-26 creature that is running stands still.</summary>
    // orig: Monster_ValidateTarget_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    public void ValidateTarget(int mon)
    {
        var c = table[mon];
        if (c.Target >= 0 && Unavailable(mon, c.Target))
        {
            SetTarget(mon, CreatureTable.NoTarget, 0);
        }
        if (c.LockedTarget >= 0 && Unavailable(mon, c.LockedTarget))
        {
            c.LockedTarget = CreatureTable.NoTarget;
        }
        if (c.Species == SpeciesGone && c.InUse != 0)
        {
            SetTarget(mon, CreatureTable.NoTarget, 0);
            if (c.Npc is { } npc)
            {
                c.Npc = npc with { TalkingTo = -1 };
            }
        }
        if (c.Kind != KindMustRun)
        {
            return;
        }
        if (c.Target != CreatureTable.NoTarget || (c.AiFlags & CreatureFlags.Fleeing) == 0)
        {
            var at = world.CreatureObjects[mon].CollisionBase;
            c.WalkGoal = new Vec3(X87.LoadStore(at.X), X87.LoadStore(at.Y), at.Z);
            c.PathCost = 0;
        }
        SetTarget(mon, CreatureTable.NoTarget, 0);
        c.AiFlags |= CreatureFlags.Fleeing;
    }

    // D17, D67. A monster also releases its facing lock. Players can still target a body for
    // resurrection and a scripted NPC can face its listener during protected dialogue.
    private bool Unavailable(int mon, int target) =>
        table[target].InUse == 0 ||
        (mon >= CreatureTable.PartySlots && table[mon].Mind is null && target < CreatureTable.PartySlots &&
            (table.Shield.Covers(target) || (table.InSession && table[target].DeathState != DeathStates.Alive)));

    /// <summary>Sets a creature's target, and how far off it is; a target gone from play is no target.</summary>
    // orig: Monster_SetTarget_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    // C: asking for no target always clears the flag too (the flag argument is xored with itself)
    public void SetTarget(int mon, int target, int flag)
    {
        var c = table[mon];
        if (target == CreatureTable.NoTarget)
        {
            c.Target = CreatureTable.NoTarget;
            c.TargetFlag = 0;
            return;
        }
        var t = table[target];
        if (Unavailable(mon, target) || (t.AiFlags & CreatureFlags.Gone) != 0)
        {
            c.Target = CreatureTable.NoTarget;
            c.TargetFlag = 0;
            return;
        }
        c.Target = target;
        c.TargetFlag = flag;
        var delta = VectorMath.Delta(world.CreatureObjects[mon].CollisionBase, world.CreatureObjects[target].CollisionBase);
        c.WalkDistance = X87.Chop((float)X87.Sqrt(VectorMath.Dot(delta, delta)));
    }

    /// <summary>Whether a target lies within a range, by the distance between the two places.</summary>
    // orig: InOptionRange_ (trange.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the length is a float (DeltaVec_'s w); setb is true when unordered
    public bool InRange(int mon, int target, float range)
    {
        if (target == CreatureTable.NoTarget)
        {
            return false;
        }
        var delta = VectorMath.Delta(table[mon].Position, table[target].Position);
        return X87.Below((float)X87.Sqrt(VectorMath.Dot(delta, delta)), range);
    }

    /// <summary>Whether a target is within the reach of a monster's weapon, height allowed for.</summary>
    // orig: InWeaponRange_ (trange.c)
    // as the original behaves, the monster's half; the party's half reads its item slots and stays with PCCombatAI_; tests: WorldMoveOracleTests
    // C: the two heights are compared adding a third and a quarter of the reach, as integers divided toward zero, each compare on a whole double; the radii are cut to integers
    public bool InWeaponRange(int mon, int target)
    {
        if (target == CreatureTable.NoTarget)
        {
            return false;
        }
        var me = table[mon];
        var them = table[target];
        var reach = me.WeaponReach;
        if (!X87.AboveOrEqual((double)me.Position.Y + me.Height + reach / 3, them.Position.Y))
        {
            return false;
        }
        if (!X87.AboveOrEqual((double)them.Position.Y + them.Height + reach / 4, me.Position.Y))
        {
            return false;
        }
        var myRadius = AtLeastFloor(X87.Chop(world.CreatureObjects[mon].ModelRadius));
        var theirRadius = AtLeastFloor(X87.Chop(world.CreatureObjects[target].ModelRadius));
        var total = reach + myRadius - ModelRadiusFloor + theirRadius - ModelRadiusFloor;
        var delta = VectorMath.Delta(me.Position, them.Position with { Y = me.Position.Y });
        return X87.Above(total, (float)X87.Sqrt(VectorMath.Dot(delta, delta)));
    }

    private static int AtLeastFloor(int radius) => radius < ModelRadiusFloor ? ModelRadiusFloor : radius;

    /// <summary>The creature's choice of what it does next against its target: steal, cast or fight; the blow itself begins behind a seam.</summary>
    // orig: MonsterCombatAI_ (combat.c); as the original behaves; tests: WorldMoveOracleTests
    // C: each chance is a Random_ (100) that is drawn only if every earlier test let it: the order of the draws is the order of the tests
    public void ChooseAction(int mon)
    {
        var c = table[mon];
        if (c.Type is not { } type)
        {
            return;
        }
        c.CurrentItem = -1;
        c.CurrentSpell = -1;
        c.AiFlags &= ~CreatureFlags.LostSight;
        if (c.Target == CreatureTable.NoTarget)
        {
            c.TargetFlag = 0;
            return;
        }
        var t = table[c.Target];
        if (t.InUse == 0 || t.DeathState != 0 || (t.AiFlags & CreatureFlags.Gone) != 0)
        {
            c.Target = CreatureTable.NoTarget;
            c.TargetFlag = 0;
            return;
        }
        if ((c.AiFlags & CreatureFlags.Pacifist) != 0 || (c.AiFlags & CreatureFlags.Fleeing) != 0 || c.Afflictions[Affliction.Calmed] != 0)
        {
            return;
        }
        var act = NoAct;
        if ((c.AiFlags & CreatureFlags.NoReward) == 0 && random.Next(100) < type.StealChance && InRange(mon, c.Target, type.RangeOverride != 0 ? type.RangeOverride : StealRange))
        {
            act = ActSteal;
        }
        act = TryItemSpell(mon, c, act, type.Item1SpellChance, type.Item1);
        act = TryItemSpell(mon, c, act, type.Item2SpellChance, type.Item2);
        if (act == NoAct && c.Target != CreatureTable.NoTarget && c.FadeMode != FadeModeNoSpells && random.Next(100) < type.CastChance && InRange(mon, c.Target, SpellRange))
        {
            c.CurrentSpell = seams.ChooseSpell(mon);
            if (c.CurrentSpell != -1)
            {
                act = ActSpell;
            }
        }
        if (act == NoAct && c.Target != CreatureTable.NoTarget && type.CanMelee != 0)
        {
            seams.EquipWeapon(mon, c.Target);
            if (InWeaponRange(mon, c.Target))
            {
                act = ActFight;
            }
        }
        c.LockedTarget = c.Target;
        if (act != NoAct && (type.KindFlags & 1) == 0 && (c.AiFlags & CreatureFlags.Mount) == 0 && type.FlyChance != 0)
        {
            if (c.AnimSeq is FlyingAnim1 or FlyingAnim2)
            {
                c.Gait = 0;
                seams.Land(mon);
                return;
            }
            if (c.AnimSeq == LandingAnim)
            {
                return;
            }
        }
        Act(mon, c, act);
    }

    // orig: MonsterCombatAI_ (combat.c); the two item-spell blocks, one rule with its chance and item; as the original behaves
    private int TryItemSpell(int mon, Creature c, int act, byte chance, short item)
    {
        if (act != NoAct || c.Target == CreatureTable.NoTarget || random.Next(100) >= chance)
        {
            return act;
        }
        var range = c.Type!.RangeOverride != 0 ? (float)c.Type.RangeOverride : SpellRange;
        if (!InRange(mon, c.Target, range))
        {
            return act;
        }
        c.CurrentSpell = item;
        if (c.CurrentSpell < FirstRealSpell)
        {
            c.CurrentSpell = seams.ItemSpells.ItemSpell(c.CurrentSpell);
        }
        c.CurrentSpell = seams.TestForSummoning(mon, c.CurrentSpell);
        return c.CurrentSpell != -1 ? ActSpell : act;
    }

    // orig: MonsterCombatAI_ (combat.c); its closing switch, as the original behaves
    private void Act(int mon, Creature c, int act)
    {
        switch (act)
        {
            case ActFight:
                seams.Fight(mon, c.Target);
                break;
            case ActSpell:
                seams.CastSpell(mon, c.Target);
                break;
            case ActSteal:
                seams.Steal(mon, c.Target);
                break;
            default:
                if (!InWeaponRange(mon, c.Target))
                {
                    c.AiFlags |= CreatureFlags.LostSight;
                }
                return;
        }
        c.TargetFlag = 1;
        if (c.Afflictions[Affliction.Insane] != 0)
        {
            c.TargetFlag = 0;
            c.Target = CreatureTable.NoTarget;
        }
    }

    /// <summary>A creature that keeps bumping into another one does something about it: a party member it attacks, a monster it joins or tells the way.</summary>
    // orig: Monster2MonsterCollideAI_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    public void Bumped(int me, int other)
    {
        var a = table[me];
        if (a.LastBump != other)
        {
            a.BumpCount = 0;
            a.LastBump = (short)other;
            return;
        }
        if (a.BumpCount < BumpsBeforeFight)
        {
            a.BumpCount++;
            return;
        }
        var meBusy = Busy(a);
        if (other < CreatureTable.PartySlots)
        {
            if (a.Species != 0 || meBusy)
            {
                return;
            }
            if (other != a.Target)
            {
                a.PathCost = 0;
            }
            SetTarget(me, other, 1);
            return;
        }
        var b = table[other];
        if (meBusy == Busy(b) && a.Target != b.Target)
        {
            if (a.Target == CreatureTable.NoTarget)
            {
                SetTarget(me, b.Target, 1);
                a.PathCost = 0;
            }
            else if (b.Target == CreatureTable.NoTarget)
            {
                SetTarget(other, a.Target, 1);
                b.PathCost = 0;
            }
            else if (a.WalkDistance > b.WalkDistance)
            {
                SetTarget(me, b.Target, 1);
                a.PathCost = 0;
            }
            return;
        }
        ShareGoal(me, other, a, b);
    }

    private static bool Busy(Creature c) => (c.AiFlags & CreatureFlags.Pacifist) != 0 || (c.AiFlags & CreatureFlags.Fleeing) != 0 || c.Afflictions[Affliction.Charmed] != 0 || c.Afflictions[Affliction.Insane] != 0 || c.Afflictions[Affliction.Calmed] != 0;

    // orig: Monster2MonsterCollideAI_ (monster.c);
    // From that address on: two idle walkers with different goals share the lower slot's, and door rows that collide are given up
    private void ShareGoal(int me, int other, Creature a, Creature b)
    {
        if (a.Target != CreatureTable.NoTarget || b.Target != CreatureTable.NoTarget || (a.AiFlags & CreatureFlags.Npc) != 0)
        {
            return;
        }
        var different = !X87.Equal(a.WalkGoal.X, b.WalkGoal.X) || !X87.Equal(a.WalkGoal.Z, b.WalkGoal.Z);
        if (different && me < other)
        {
            // orig: Monster2MonsterCollideAI_ (monster.c): the goal's height plus this creature's lift and less the other's
            // (fld, fadd, fsub, fstp); the other order rounds differently
            var y = (double)b.WalkGoal.Y + world.CreatureObjects[me].ModelLift - world.CreatureObjects[other].ModelLift;
            a.WalkGoal = new Vec3(X87.LoadStore(b.WalkGoal.X), (float)y, b.WalkGoal.Z);
            for (var i = 0; i < 4; i++)
            {
                a.PathState[i] = b.PathState[i];
            }
            seams.PathDropped(me);
        }
        else if (a.PathState[0] != 0 && a.PathState[0] == b.PathState[0])
        {
            a.PathState[0] = 0;
            a.PathState[1] = 0;
            seams.PathDropped(me);
        }
        else if (a.PathState[2] != 0 && a.PathState[2] == b.PathState[2])
        {
            a.PathState[2] = 0;
            a.PathState[3] = 0;
            seams.PathDropped(me);
        }
    }

    /// <summary>The afflictions that wear out with game time; the charm ends when its caster is gone.</summary>
    // orig: UpdateMONAffli_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the time is scaled by phase speed as a float kept in a 32-bit slot; the left-over is unscaled with the same float
    public void WearOffAfflictions(int mon, int gameMs, float phaseMultiplier)
    {
        var c = table[mon];
        var changed = false;
        foreach (var index in TimedAfflictions)
        {
            var left = c.Afflictions[index];
            if (left == 0)
            {
                continue;
            }
            var scale = (float)(phaseMultiplier * (double)Tenth1000);
            var period = X87.Chop((double)(uint)left * scale);
            if (gameMs >= period)
            {
                SetAffliction(mon, index, 0);
                changed = true;
            }
            else
            {
                SetAffliction(mon, index, X87.Chop((double)(period - gameMs) / scale));
            }
        }
        if (c.Afflictions[Affliction.Charmed] != 0)
        {
            var owner = table[c.Afflictions[Affliction.Charmed] - 1];
            if (owner.InUse == 0 || owner.DeathState != 0)
            {
                SetAffliction(mon, (int)Affliction.Charmed, 0);
                changed = true;
            }
        }
        if (changed)
        {
            seams.NetAfflictions(mon);
        }
    }

    /// <summary>Sets one affliction; a party member keeps a copy on its character sheet.</summary>
    // orig: SetAffli_ (combat.c); tests: WorldMoveOracleTests
    public void SetAffliction(int mon, int index, int value)
    {
        var c = table[mon];
        c.Afflictions[index] = value;
        if (mon < CreatureTable.PartySlots)
        {
            c.MemberAfflictions[index] = value;
        }
    }

    private const float Tenth1000 = 1e-4f;
    private static ReadOnlySpan<int> TimedAfflictions => [(int)Affliction.Frightened, (int)Affliction.Silenced, (int)Affliction.Blinded, (int)Affliction.Nauseous, (int)Affliction.Calmed];

    /// <summary>Party members who lead a row and have fallen behind the steered member by more than 3,072 units go to it; the others stand where they are.</summary>
    // orig: PartyFollow_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    // C: "further than 3072" compares the float's bits with the integer 0x45400000
    public void Follow(PartyMotion party, int steered, bool multiPlayer)
    {
        if (multiPlayer)
        {
            return;
        }
        var steeredBody = world.CreatureObjects.GetValueOrDefault(steered);
        foreach (var slot in world.Party)
        {
            var m = table[slot];
            if (m.InUse == 0 || party.OrderType[slot] != 0)
            {
                continue;
            }
            var follow = false;
            var distance = 0f;
            if (slot != steered && slot == party.BannerLeader[m.Group] && (m.PartyFollow != 0 || m.Afflictions[Affliction.Charmed] != 0 || m.Afflictions[Affliction.Insane] != 0))
            {
                var delta = VectorMath.Delta(steeredBody!.CollisionBase, world.CreatureObjects[slot].CollisionBase);
                distance = (float)X87.Sqrt(VectorMath.Dot(delta, delta));
                follow = X87.BitsAbove(distance, FollowDistance);
            }
            if (follow)
            {
                m.WalkDistance = X87.Chop(distance);
                m.WalkGoal = steeredBody!.CollisionBase;
                continue;
            }
            if (m.Target == CreatureTable.NoTarget)
            {
                m.WalkDistance = 0;
            }
            var at = world.CreatureObjects[slot].CollisionBase;
            m.WalkGoal = new Vec3(X87.LoadStore(at.X), X87.LoadStore(at.Y), X87.LoadStore(at.Z));
            m.PathState[0] = 0;
            m.PathState[2] = 0;
        }
    }

    private const float FollowDistance = 3072f;
}
