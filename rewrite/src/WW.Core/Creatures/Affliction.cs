namespace WW.Core.Creatures;

/// <summary>
/// The affliction slots: the sixteen words at a creature's +0x214 (<see cref="Physics.Creature.Afflictions"/>) and a member's record +0x1A0
/// (<see cref="Physics.Creature.MemberAfflictions"/>), one value each (milliseconds left, a strength or a side). The names are the game's own: the line
/// <c>MonsterAffli_</c> writes when it sets a slot and the one <c>CureMonster_</c> writes when it clears it (combatstr, D6STRING.DAT from 0xD48), and the
/// words <c>DrawTargetName_</c> shows for slots 0 and 3. Slot 11 has no line: its name is from what reads it and is UNCERTAIN.
/// </summary>
// orig: MonsterAffli_ (combat.c); its switch on the slot picks the line: 0 combatstr 20, 3 21, 1 22, 2 23, 4 24, 5 25, 9 196, 10 197, 12 152
// orig: CureMonster_ (combat.c); the cure's slot and line: 4 122, 5 124, 6 17, 9 128, 10 129, 2 132, 1 133, 13 149, 12 151
// orig: DrawTargetName_ (d6spoke.c); +0x220 (slot 3) shows spokestr 10, +0x214 (slot 0) spokestr 11
public enum Affliction
{
    /// <summary>0: asleep, it cannot act ("falls Asleep!", "awakens!"; the target's name shows ASLEEP); also disables it and holds a flier's height.</summary>
    Asleep = 0,
    /// <summary>1: frightened ("is Frightned!", "regains poise!"); a blow's and a spell's rules read it.</summary>
    Frightened = 1,
    /// <summary>2: silenced, it cannot cast ("is Silenced!", "is unsilenced!").</summary>
    Silenced = 2,
    /// <summary>3: paralysed, it cannot act ("is Paralyzed!", "is released!"; the target's name shows PARALYZED); also holds a flier's height.</summary>
    Paralyzed = 3,
    /// <summary>4: blinded ("is Blinded!", "can see again!").</summary>
    Blinded = 4,
    /// <summary>5: insane, it picks friend or foe alike and a member drops its target ("goes Insane!", "regains sanity!").</summary>
    Insane = 5,
    /// <summary>6: the poison's strength, the hit points each tick takes ("is unpoisoned!" clears 6, 7 and 8).</summary>
    PoisonStrength = 6,
    /// <summary>7: the poison's period in milliseconds: each tick reloads <see cref="PoisonClock"/> from it (the semantics table's "time left" reading is not what the tick does).</summary>
    PoisonPeriod = 7,
    /// <summary>8: milliseconds to the poison's next tick.</summary>
    PoisonClock = 8,
    /// <summary>9: nauseous, gagging ("feels nauseous and gags!", "is made well!"); the gag test reads it with 12.</summary>
    Nauseous = 9,
    /// <summary>10: diseased ("is diseased!", "eradicated of disease!"): raised to the new value, never added to; healing and the temple read it.</summary>
    Diseased = 10,
    /// <summary>11: the AI does nothing while it is not 0 (no line names it; name UNCERTAIN).</summary>
    Calmed = 11,
    /// <summary>12: cursed ("is hexed by an Evil Curse!", "freed from the Evil Curse!"): raised to the new value, never added to; the gag test reads it with 9.</summary>
    Cursed = 12,
    /// <summary>
    /// 13: who controls it, plus one ("possessed by Twisted Master!", "is charmed!", "freed from Twisted Master!"): 1 to 6 a member's side, 7 and up
    /// hostile; a summoned creature's summoner plus one.
    /// </summary>
    Charmed = 13,
    /// <summary>14: on a member, its mana words of schools 0 and 1 (pc +0x1D8); on a creature, the same two words of its own mana.</summary>
    ManaLow = 14,
    /// <summary>15: on a member, its mana words of schools 2 and 3 (pc +0x1DC); on a creature, the same two words of its own mana.</summary>
    ManaHigh = 15,
}
