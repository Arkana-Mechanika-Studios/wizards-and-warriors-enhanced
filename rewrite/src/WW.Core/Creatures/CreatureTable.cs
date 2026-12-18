using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>
/// The creatures by slot: the only copy of what the frame's loops and a creature's turn read and write (<c>gMonster</c>, <c>gCreaturesN</c>). Slots 0 to 5 are the party's.
/// A slot appears and goes away in code that is not ported yet (the level load, scripts and encounters, <c>MonsterVanishRemove_</c>): those write into this table through their seams.
/// </summary>
// orig: _gMonster (d6glob.c), _gCreaturesN (d6glob.c); tests: WorldMoveOracleTests
public sealed class CreatureTable
{
    /// <summary>The table's size in the original (<c>gMonster[200]</c>).</summary>
    public const int Slots = 200;

    /// <summary>The party's slots come first.</summary>
    public const int PartySlots = 6;

    /// <summary>A slot argument that names no creature (a target, an attacker, a caster): -1.</summary>
    public const int NoTarget = -1;

    private readonly Creature[] _slots = new Creature[Slots];

    /// <summary>Creates the table with an empty creature in every slot.</summary>
    public CreatureTable()
    {
        for (var i = 0; i < Slots; i++)
        {
            _slots[i] = new Creature();
        }
    }

    /// <summary>How many slots are in play (<c>gCreaturesN</c>), read again at every turn of a loop, as the original reads it.</summary>
    public int Count { get; set; }

    /// <summary>A slot's creature.</summary>
    public Creature this[int slot] => _slots[slot];

    // A fallen player stays in the world for the other players to revive.
    internal bool InSession { get; set; }

    /// <summary>The members shielded while they talk with an NPC (a session's host option, D17); none in single play.</summary>
    // new: D17 (v19a); the original's table has no such field
    public TalkShield Shield { get; } = new();
}
