using WW.Core.Creatures;
using WW.Core.Encounters;
using WW.Core.Frame;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to a creature's clearing (<see cref="CreatureClearing"/>) and to the purges (<see cref="CreaturePurges"/>): the events' hold triggers, the
/// NPCs' talk, the fight's queue, what hangs on the bodies, the object grid and the registry, the frame's pointer; each is the walk's own C#, set once it is built.
/// </summary>
// new: the composition of ICreatureClearSeams and ICreaturePurgeSeams over the walk
public sealed class WalkClearSeams(ObjectWorld world, TerrainRegistry registry) : ICreatureClearSeams, ICreaturePurgeSeams
{
    private readonly List<int> _noNpcs = [];

    /// <summary>The events' hold triggers; null: the level has no events.</summary>
    public Events.HoldTriggers? Holds { get; set; }

    /// <summary>The NPCs' talk; null: none.</summary>
    public WalkNpcTalk? Npcs { get; set; }

    /// <summary>The fight's attack queue forgets a creature (<c>ClearATQMonster_</c> with 1); null: no fight.</summary>
    public Action<int>? AttackQueue { get; set; }

    /// <summary>What hangs on the creatures' models; null: nothing hangs.</summary>
    public CreatureAttachments? Attachments { get; set; }

    /// <summary>The frame's pointer.</summary>
    public Simulation? Simulation { get; set; }

    /// <summary>The clearing itself, for the purges.</summary>
    public CreatureClearing? Clearing { get; set; }

    /// <summary>A creature's bound items fall (<c>DropMonReqItems_</c>); null: no items.</summary>
    public Action<int>? DropRequiredRule { get; set; }

    /// <summary>A creature starts to vanish (<c>MonsterVanish_</c>).</summary>
    public Action<int>? VanishRule { get; set; }

    /// <inheritdoc/>
    public void DeleteHoldTriggers(int mon) => Holds?.Remove(mon);

    /// <inheritdoc/>
    // orig: NpcDoneNPC_ (npc.c); its PurgeNpcMsgQueue_ with -1 (C#: NpcMessages.Purge)
    // the record and its script are the creature's own, dropped by the caller
    public void NpcDone(int mon) => Npcs?.Messages.Purge(mon, -1);

    /// <inheritdoc/>
    public List<int> ActiveNpcs => Npcs?.ActiveList ?? _noNpcs;

    /// <inheritdoc/>
    public void ClearAttackQueue(int mon) => AttackQueue?.Invoke(mon);

    /// <inheritdoc/>
    public void FreeAttachments(int mon) => Attachments?.Free(mon);

    /// <inheritdoc/>
    public void RemoveFromObjectList(WorldObject body, Vec3 place) => world.Grid.Remove(body, place);

    /// <inheritdoc/>
    public void RemoveFromRegistry(WorldObject body) => registry.Remove(body);

    /// <inheritdoc/>
    public WorldObject? ObjectOf(int mon) => world.CreatureObjects.GetValueOrDefault(mon);

    /// <inheritdoc/>
    public void FreeObject(int mon)
    {
        if (world.CreatureObjects.Remove(mon, out var body))
        {
            world.MonsterTextures.Remove(body);
        }
    }

    /// <inheritdoc/>
    public uint Target => Simulation?.Target ?? 0;

    /// <inheritdoc/>
    public void ClearTarget() => Simulation?.ClearTarget();

    /// <inheritdoc/>
    public void Clear(int mon) => Clearing!.Clear(mon);

    /// <inheritdoc/>
    public void DropRequired(int mon) => DropRequiredRule?.Invoke(mon);

    /// <inheritdoc/>
    public void Vanish(int mon) => VanishRule?.Invoke(mon);
}
