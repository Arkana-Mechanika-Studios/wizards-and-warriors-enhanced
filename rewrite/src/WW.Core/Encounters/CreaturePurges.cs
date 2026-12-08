using WW.Core.Collision;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Encounters;

/// <summary>What the encounters' and the summons' purges ask of the rest of the game.</summary>
// orig: PurgeGenEncSlots_, PurgeConjureSlots_ (genenc.c); their callees
public interface ICreaturePurgeSeams
{
    /// <summary>The creature's slot is cleared.</summary>
    // orig: MonsterClear_ (monster.c); C# (CreatureClearing)
    void Clear(int mon);

    /// <summary>The creature's bound items fall where it stands.</summary>
    // orig: DropMonReqItems_ (treasure.c); C# (WorldItems.DropRequired)
    void DropRequired(int mon);

    /// <summary>The creature starts to vanish.</summary>
    // orig: MonsterVanish_ (monster.c); C# (CreatureTurn.Vanish)
    void Vanish(int mon);
}

/// <summary>
/// The purges that run at each world frame's end. The encounters': a window of slots moves on; every slot's creature that is in play is cleared when it is
/// gone, and within the window when it is not leaving, its type does not keep it and no member is within 28,672 units (its bound items fall first). The summons':
/// a gone one is cleared; a dead or timed-out one drops its bound items and starts to vanish; one that stays for good is let go once no member is within 18,432
/// units; a timed one counts its stay and its turns down, and now and then forgets its hold.
/// </summary>
// orig: PurgeGenEncSlots_, PurgeConjureSlots_ (genenc.c); as the original behaves; tests: WW.FunctionTests Replay11Adapters
public sealed class CreaturePurges(CreatureTable creatures, IReadOnlyList<int> party, EncounterState encounters, ConjureState conjured, GameRandom random, ICreaturePurgeSeams seams)
{
    private const float EncounterFar = 28672f;              // the float whose bits are 0x46E00000
    private const float ConjuredFar = 18432f;               // the float whose bits are 0x46900000
    private const int TypeKeepsItBit = 0x40;                // the type's byte +0x132
    private const int ForGood = -1, NoTarget = -1;
    private const int LetGoRange = 16, ForgetRange = 10, ForgetRoll = 7;
    private const int TurnTime = 10000;

    /// <summary>The encounters' purge over a window of <paramref name="count"/> slots, after the summons' purge.</summary>
    // orig: PurgeGenEncSlots_ (genenc.c)
    // C: the window's start is a signed remainder (idiv); the distance is DeltaVec_'s length compared as the float's bits (signed int)
    public void PurgeEncounters(int count, int frameMs)
    {
        encounters.PurgeIndex = (encounters.PurgeIndex + count) % EncounterState.Slots;
        PurgeConjured(frameMs);
        for (var slot = 0; slot < EncounterState.Slots; slot++)
        {
            int mon = encounters.Creature[slot];
            if (mon == -1 || creatures[mon].InUse == 0)
            {
                continue;
            }
            var c = creatures[mon];
            if ((c.AiFlags & CreatureFlags.Gone) != 0)
            {
                seams.Clear(mon);
                continue;
            }
            if ((c.AiFlags & CreatureFlags.VanishStarted) != 0 || slot < encounters.PurgeIndex || encounters.PurgeIndex + count <= slot
                || (c.Type!.KindFlags2 & TypeKeepsItBit) != 0 || !EveryMemberBeyond(c.Position, EncounterFar))
            {
                continue;
            }
            seams.DropRequired(mon);
            seams.Clear(mon);
        }
    }

    /// <summary>The summons' purge.</summary>
    // orig: PurgeConjureSlots_ (genenc.c)
    // C: the charm (affliction 13, the word at +0x248) is what a timed one forgets, one turn in ten while it has no target
    public void PurgeConjured(int frameMs)
    {
        for (var slot = 0; slot < ConjureState.Slots; slot++)
        {
            int mon = conjured.Creature[slot];
            if (mon == -1 || creatures[mon].InUse == 0)
            {
                continue;
            }
            var c = creatures[mon];
            if ((c.AiFlags & CreatureFlags.Gone) != 0)
            {
                seams.Clear(mon);
                continue;
            }
            if ((c.AiFlags & CreatureFlags.VanishStarted) != 0)
            {
                continue;
            }
            if (c.DeathState != 0)
            {
                Leave(mon, c);
                continue;
            }
            var stay = conjured.Time[slot];
            if (stay == ForGood)
            {
                if (EveryMemberBeyond(c.Position, ConjuredFar) && (c.Target == NoTarget || random.Next(LetGoRange) == 0))
                {
                    conjured.Time[slot] = 0;
                }
                continue;
            }
            if (stay <= frameMs)
            {
                Leave(mon, c);
                continue;
            }
            conjured.Time[slot] = stay - frameMs;
            if (conjured.Turn[slot] > frameMs)
            {
                conjured.Turn[slot] -= frameMs;
                continue;
            }
            conjured.Turn[slot] = TurnTime;
            if (c.Target == NoTarget && random.Next(ForgetRange) == ForgetRoll)
            {
                c.Afflictions[Affliction.Charmed] = 0;
            }
        }
    }

    // its bound items fall, it starts to vanish and is marked as leaving
    private void Leave(int mon, Creature c)
    {
        seams.DropRequired(mon);
        seams.Vanish(mon);
        c.AiFlags |= CreatureFlags.VanishStarted;
    }

    // whether no member is nearer than a distance: DeltaVec_ from each member to the place, in the party's order, stopping at the first near one; the length's
    // bits are compared as a signed integer
    private bool EveryMemberBeyond(Vec3 place, float far)
    {
        foreach (var member in party)
        {
            var d = VectorMath.Delta(creatures[member].Position, place);
            var length = (float)X87.Sqrt(VectorMath.Dot(d, d));
            if (X87.BitsBelow(length, far))
            {
                return false;
            }
        }
        return true;
    }
}
