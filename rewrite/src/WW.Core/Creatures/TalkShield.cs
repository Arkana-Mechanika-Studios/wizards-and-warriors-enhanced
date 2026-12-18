namespace WW.Core.Creatures;

/// <summary>
/// The members a session's host option protects while they talk with an NPC (D17 of the multiplayer design note, <c>Protect the talker</c>): no creature takes
/// a shielded member as its target, a target on one is dropped, and nothing hurts or afflicts it (blows, missiles, spells, area effects, traps). Set again
/// before every world step by <see cref="Composition.WalkWorld.ShieldTalkers"/>; empty in single play and with the room's option at Original, where every
/// test below reads false and the rules run as the original's.
/// </summary>
// new: D17 (the user, 2026-12-13; v19a): no original counterpart, the original's talk held only the random encounters' creatures (gNpcStopTime)
public sealed class TalkShield
{
    /// <summary>Whether each party slot is shielded this step.</summary>
    public bool[] Members { get; } = new bool[CreatureTable.PartySlots];

    /// <summary>Whether <paramref name="slot"/> is a shielded member (any other slot, a creature or -1, is not).</summary>
    public bool Covers(int slot) => slot is >= 0 and < CreatureTable.PartySlots && Members[slot];

    /// <summary>No member is shielded.</summary>
    public void Clear() => Array.Clear(Members);
}
