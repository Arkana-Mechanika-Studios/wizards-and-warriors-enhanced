using WW.Core.Events;
using WW.Core.Sound;

namespace WW.Core.Creatures;

/// <summary>The two timers a level's start resets.</summary>
// new: the part of Simulation that InitMonsters_ resets
public interface IMonsterTimers
{
    /// <summary>Milliseconds to the next half-second tick (<c>gCrushTimer</c>).</summary>
    int CrushTimer { get; set; }

    /// <summary>Milliseconds to the next minute tick for arrows (<c>gFletchArrowTimer</c>).</summary>
    int FletchTimer { get; set; }
}

/// <summary>What starting and ending the creatures' table asks of the rest of the game.</summary>
// new: the boundary of MonsterTableLifecycle; each member names the original's call it stands for
public interface IMonsterLifecycleSeams : IMonsterRemovalSeams
{
    /// <summary>The ants' animation table is made ready.</summary>
    // orig: InitMonAnt_ (monant.c) seam: the ants
    void InitAnts();

    /// <summary>A creature's slot lets go of its object without freeing it.</summary>
    // orig: _gMonster (monster.c); the record's pointer +4 set to 0
    void ForgetObject(int mon);

    /// <summary>The NPC scripts' tables are given up.</summary>
    // orig: DoneNpc_ (npc.c) seam: the NPC scripts
    void NpcTablesDone();

    /// <summary>The shadow textures are given up.</summary>
    // orig: Free_ShadowTextures_ (mshadow.c) seam: drawing
    void FreeShadowTextures();

    /// <summary>One of the rotated-object trees is freed.</summary>
    // orig: Free_RotObjectBSP_ (bspfile.c) seam: the models
    void FreeRotationTree(uint handle);
}

/// <summary>The creatures' table starts empty at a level's start and is emptied at its end; the models go with it.</summary>
// orig: InitMonsters_, DoneMonsters_, UnloadModels_ (monster.c); as the original behaves; tests: WW.FunctionTests Logic1AdaptersB
// C: the original's table holds 240 slots, the C# 200 (CreatureTable.Slots): the loops stop there
// C: the memory of the monster type records (gMonRec's own arrays) is freed by DoneMonsters_ and held by nothing here; only their count, gMonRecN, is a rule's
public sealed class MonsterTableLifecycle(CreatureTable table, ModelTable models, HoldTriggers holds, IMonsterTimers timers, MoveSounds moveSounds, IMonsterLifecycleSeams seams)
{
    private const int FletchArrowStartMs = 60000;

    /// <summary>The first slot that is not a party member's.</summary>
    private const int FirstCreatureSlot = CreatureTable.PartySlots;

    /// <summary>The ants are made ready, the hold triggers and timers start over, no monster record or NPC is in play, and every creature slot is empty.</summary>
    // orig: InitMonsters_ (monster.c); as the original behaves: the slots from 6 to 239 have their type, object and in-use word cleared
    public void Init()
    {
        seams.InitAnts();
        holds.Count = 0;
        timers.CrushTimer = 0;
        timers.FletchTimer = FletchArrowStartMs;
        models.RecordCount = 0;
        seams.ActiveNpcs.Clear();
        for (var slot = FirstCreatureSlot; slot < CreatureTable.Slots; slot++)
        {
            Empty(slot);
            seams.ForgetObject(slot);
        }
        Array.Clear(models.RotationTrees);
    }

    /// <summary>The models and the rotated-object trees are freed and forgotten (a segment's unload).</summary>
    // orig: UnloadModels_ (monster.c); as the original behaves
    public void UnloadModels()
    {
        for (var slot = 0; slot < ModelTable.Slots; slot++)
        {
            FreeSlot(slot);
        }
        FreeRotationTrees();
    }

    /// <summary>
    /// The movement sounds stop, the NPCs in play are given up, every creature slot is emptied (its object detached from the object list and freed), the monster
    /// records are forgotten, the kinds' models are freed, and the pointer lets go.
    /// </summary>
    // orig: DoneMonsters_ (monster.c); as the original behaves
    public void Done()
    {
        moveSounds.Kill();
        foreach (var npc in seams.ActiveNpcs)
        {
            seams.NpcDone(npc);
        }
        seams.ActiveNpcs.Clear();
        seams.NpcTablesDone();
        models.RecordCount = 0;
        for (var slot = FirstCreatureSlot; slot < CreatureTable.Slots; slot++)
        {
            Empty(slot);
            if (seams.ObjectOf(slot) is { } body)
            {
                seams.FreeAttachments(slot);
                seams.RemoveFromObjectList(body, table[slot].Position);
                seams.FreeObject(slot);
            }
        }
        seams.FreeShadowTextures();
        for (var slot = 0; slot < ModelTable.KindSlots; slot++)
        {
            FreeSlot(slot);
        }
        FreeRotationTrees();
        seams.ClearTarget();
    }

    // the slot's type and in-use word cleared
    private void Empty(int slot)
    {
        var c = table[slot];
        c.InUse = 0;
        c.HasTemplate = false;
        c.Type = null;
    }

    private void FreeSlot(int slot)
    {
        if (models[slot] != 0)
        {
            seams.FreeModel(models[slot]);
        }
        models[slot] = 0;
    }

    // the three trees in the order the original frees them: the first, the third, the second
    private void FreeRotationTrees()
    {
        foreach (var tree in new[] { 0, 2, 1 })
        {
            if (models.RotationTrees[tree] != 0)
            {
                seams.FreeRotationTree(models.RotationTrees[tree]);
                models.RotationTrees[tree] = 0;
            }
        }
    }
}
