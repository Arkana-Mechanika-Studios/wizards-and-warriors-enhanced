namespace WW.Core.Creatures;

/// <summary>
/// The values of a creature's action word (+0x108, <see cref="Physics.Creature.Action"/>), names from semantics/monster.flags.csv (<c>action</c>) where it
/// names them, else from the deed that sets them.
/// </summary>
// orig: _gMonster (d6glob.c); the word at +0x108
public static class CreatureAction
{
    /// <summary>0: standing ready; it may start an action.</summary>
    public const int Ready = 0;
    /// <summary>1: walking; it may start an action.</summary>
    public const int Walking = 1;
    /// <summary>2: a blow under way (the ramp up); at its end it waits.</summary>
    public const int Attacking = 2;
    /// <summary>3: a spell or special effect under way.</summary>
    public const int Casting = 3;
    /// <summary>4: using an item.</summary>
    public const int Using = 4;
    /// <summary>5: blocking; copies its argument at its end.</summary>
    public const int Blocking = 5;
    /// <summary>6: flinching after a hit.</summary>
    public const int Hurt = 6;
    /// <summary>7: dead: the fall-down animation, then the body put on the floor (a sinking body too).</summary>
    public const int Dead = 7;
    /// <summary>10: stealing.</summary>
    public const int Stealing = 10;
    /// <summary>10: smashing a prop (<c>SmashTheCrate_</c> sets the same value as a theft).</summary>
    public const int Smashing = 10;
    /// <summary>12: waiting after a deed, for the ramp's time; a disabled creature and a hiding one wait in it too.</summary>
    public const int Waiting = 12;
    /// <summary>13: held by a trigger or out of play; the monster update leaves it alone.</summary>
    public const int Held = 13;
    /// <summary>14: resting.</summary>
    public const int Resting = 14;
    /// <summary>16: disarming a trap (<c>SetTrapDisarm_</c>); <c>SetMonsterWait_</c> acts on a member in it.</summary>
    public const int Disarming = 16;
}

/// <summary>The values of a creature's death state word (+0x20A, <see cref="Physics.Creature.DeathState"/>), names from semantics/monster.flags.csv.</summary>
// orig: _gMonster (d6glob.c); the word at +0x20A
public static class DeathStates
{
    /// <summary>0: alive.</summary>
    public const short Alive = 0;
    /// <summary>1: turned to stone; it cannot be hurt.</summary>
    public const short Stone = 1;
    /// <summary>2: a mount with seats; it cannot be hurt (UNCERTAIN).</summary>
    public const short Mount = 2;
    /// <summary>3: dead, a corpse: not a valid target; it can be raised.</summary>
    public const short Dead = 3;
}

/// <summary>The animation sequence numbers more than one rule asks a model for (the model's sequence table, <see cref="Physics.Creature.AnimSeq"/>).</summary>
// orig: Anim_Ready_ (asets.c); the sequence numbers its callers pass
public static class AnimationSequences
{
    /// <summary>0: idle.</summary>
    public const int Idle = 0;
    /// <summary>20: wounded.</summary>
    public const int Wound = 20;
    /// <summary>25: dying.</summary>
    public const int Death = 25;
    /// <summary>26: falling down dead.</summary>
    public const int DeadDown = 26;
    /// <summary>47: ready to fight.</summary>
    public const int Ready = 47;
}
