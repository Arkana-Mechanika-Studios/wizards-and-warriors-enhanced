namespace WW.Core.Creatures;

/// <summary>
/// The bits of a creature's AI flags word (+0xC, <see cref="Physics.Creature.AiFlags"/>), one name per bit. The names are those of semantics/monster.flags.csv
/// where it names the bit; the others are from what the code that sets or tests the bit does. A name marked UNCERTAIN is a reading of its uses, listed
/// in its summary, not a meaning found in the original. Plain constants, not an enum: the word is an <see langword="int"/> the original masks directly and the
/// oracle's field maps read as is.
/// </summary>
// orig: _gMonster (d6glob.c); the word at +0xC, semantics/monster.flags.csv
public static class CreatureFlags
{
    /// <summary>0x1: it starts no fight (only a class-14 creature with it still hunts): harmless kinds and mounts; the decisions treat it as not acting.</summary>
    public const int Pacifist = 0x1;
    /// <summary>0x2: out of play: skipped by everything, no target, not in the world list.</summary>
    public const int Gone = 0x2;
    /// <summary>0x4: set for classes 12 to 15 and some kinds: only magic hurts it, its air stays full, no timed damage, a target search treats it apart (name UNCERTAIN).</summary>
    public const int SpecialKind = 0x4;
    /// <summary>0x8: a rider on its mount (name UNCERTAIN: the kill's bookkeeping and the talk gestures read it).</summary>
    public const int Rider = 0x8;
    /// <summary>0x10: a rider whose mount died: it falls.</summary>
    public const int RiderGone = 0x10;
    /// <summary>0x20: crushed.</summary>
    public const int Crushed = 0x20;
    /// <summary>0x40: vanishing.</summary>
    public const int Vanishing = 0x40;
    /// <summary>0x80: hidden: a perception roll is needed to see it.</summary>
    public const int Hidden = 0x80;
    /// <summary>0x100: unseen, in deep shadow or invisible: noticed only by a skill roll; it cannot be enchanted.</summary>
    public const int Unseen = 0x100;
    /// <summary>0x400: hiding (with <see cref="Hidden"/>, the hiding enchantment's icon; name UNCERTAIN: how the two differ).</summary>
    public const int Hiding = 0x400;
    /// <summary>0x800: a mount that is also a rideable animal; its place follows the floor.</summary>
    public const int RideableAnimal = 0x800;
    /// <summary>0x2000: running away: no target, it goes to its goal; the AI treats it as busy.</summary>
    public const int Fleeing = 0x2000;
    /// <summary>0x4000: an NPC: the path code uses its goal, the wander code leaves it alone, it keeps its goal when it meets another walker.</summary>
    public const int Npc = 0x4000;
    /// <summary>0x8000: when its disabled state ends it goes idle rather than ready; it keeps still.</summary>
    public const int IdleWhenFreed = 0x8000;
    /// <summary>0x10000: it lost sight of its target, or the target is out of its reach: the walking comes closer (a member's turn and orders clear it).</summary>
    public const int LostSight = 0x10000;
    /// <summary>0x20000: the party's jump clock runs (name UNCERTAIN).</summary>
    public const int JumpClock = 0x20000;
    /// <summary>0x40000: an NPC busy with its script.</summary>
    public const int NpcBusy = 0x40000;
    /// <summary>0x80000: an NPC that checks its surroundings (+0xE bit 8).</summary>
    public const int ChecksSurroundings = 0x80000;
    /// <summary>0x100000: a bit the frame alone reads (name UNCERTAIN).</summary>
    public const int FrameOnly = 0x100000;
    /// <summary>0x200000: ghost-like: the object test passes through it; a follower in the marching order; no bubbles, no fade (name UNCERTAIN).</summary>
    public const int GhostLike = 0x200000;
    /// <summary>: its position offset is added to its place: a buried one rises, a shadow eases back.</summary>
    public const int HasPositionOffset = 0x400000;
    /// <summary>: gesturing in a talk.</summary>
    public const int Gesturing = 0x800000;
    /// <summary>0x1000000: it has begun to vanish; a kept fauna creature; cleared last on exit.</summary>
    public const int VanishStarted = 0x1000000;
    /// <summary>0x2000000: no reward: a summoned creature gives no kill credit, experience, treasure or vampire healing, and cannot be stolen from.</summary>
    public const int NoReward = 0x2000000;
    /// <summary>0x4000000: a mount, or a big flier that does not land before attacking (name UNCERTAIN; semantics: the AI waits).</summary>
    public const int Mount = 0x4000000;
    /// <summary>0x8000000: a big flier's second bit (name UNCERTAIN).</summary>
    public const int BigFlier = 0x8000000;
    /// <summary>0x10000000: held still, cleared as a body rises (name UNCERTAIN).</summary>
    public const int HeldStill = 0x10000000;
    /// <summary>0x20000000: it cannot be chosen as a target; other untargetable creatures pass through it; it plays no move animation (held still).</summary>
    public const int Untargetable = 0x20000000;
    /// <summary>0x40000000: its animation mode is set; it hurries (name UNCERTAIN).</summary>
    public const int AnimationModeSet = 0x40000000;
}

/// <summary>The bits of a creature's status byte (+0x1C8, <see cref="Physics.Creature.Status"/>), names from semantics/monster.flags.csv (<c>status_flags</c>).</summary>
// orig: _gMonster (d6glob.c); the byte at +0x1C8
public static class CreatureStatus
{
    /// <summary>0x2: +50 to its resistances (UNCERTAIN).</summary>
    public const int ResistBoost = 0x2;
    /// <summary>0x4: lava and fire floors do not hurt it.</summary>
    public const int FireProof = 0x4;
    /// <summary>0x8: it reflects part of the damage to the attacker.</summary>
    public const int Reflects = 0x8;
    /// <summary>0x20: +2 to its blows' hit and triple the damage it takes (UNCERTAIN).</summary>
    public const int Reckless = 0x20;
    /// <summary>0x80: it survives one lethal blow with 1 hit point; then the bit is cleared.</summary>
    public const int CheatsDeath = 0x80;
}
