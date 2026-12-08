namespace WW.Core.Fight;

/// <summary>A blow's lines in the fight's log, beyond the attack's.</summary>
// new: the lines ExecFight_ (combat.c) builds with sprintf_
public enum BlowLine
{
    /// <summary>No line.</summary>
    None,
    /// <summary>The foe is beyond the weapon's reach.</summary>
    OutOfReach,
    /// <summary>The blow cannot hurt the foe; with <see cref="BlowMessage.Amount"/> the sham damage of a training foe.</summary>
    Unhurt,
    /// <summary>The foe is already dead.</summary>
    AlreadyDead,
    /// <summary>Too close for the weapon.</summary>
    TooClose,
    /// <summary>A miss.</summary>
    Miss,
    /// <summary>The shield stops it.</summary>
    ShieldBlocks,
    /// <summary>A parry stops it.</summary>
    Parried,
    /// <summary>It hits but does no damage.</summary>
    NoDamage,
    /// <summary>It hits for the amount.</summary>
    Hit,
    /// <summary>It hits and the damage is all taken by something (DamageMonster_ answered 0).</summary>
    HitNothing,
    /// <summary>A missile's miss by its hit mode (<c>ExecMissile_</c> with hit mode 1): its own line, combatstr[87] with the attacker's name.</summary>
    MissedByMode,
}

/// <summary>The blow's message: its line, its random wording and the amount.</summary>
/// <param name="Line">The line.</param>
/// <param name="Variant">The random wording the original drew, or -1.</param>
/// <param name="Amount">The damage or the sham amount.</param>
/// <param name="WeaponBroke">The attacker's weapon broke.</param>
// new: what the original's three message buffers held, as rules
public readonly record struct BlowMessage(BlowLine Line, int Variant, int Amount, bool WeaponBroke)
{
    /// <summary>The attacker (ExecFight_'s and ExecMissile_'s eax).</summary>
    public int Attacker { get; init; }
    /// <summary>The defender (their edx).</summary>
    public int Defender { get; init; }
    /// <summary>A member attacker's pack slot of the weapon (its ready slot of the hand the attack chose); 0 for a creature or a missile.</summary>
    public int WeaponSlot { get; init; }
}
