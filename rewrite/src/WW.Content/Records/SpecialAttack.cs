namespace WW.Content.Records;

/// <summary>One special attack effect of an item: type, chance and duration parameters.</summary>
/// <param name="Type">Effect: 1 Sleep, 2 Stun, 3 Knock-Out, 4 Paralyze, 5 Fear, 6 Blind, 7 Poison, 8 Stone, 9 Death Strike, 10 Drain, 11 Insane, 12 Silence, 13 Break, 14 Destroy, 15 Disease; 0 = unused slot.</param>
/// <param name="ChancePercent">Chance in percent per hit.</param>
/// <param name="DurationRandom">Random part of the duration in seconds (also the amount for Poison and Drain).</param>
/// <param name="DurationBase">Fixed part of the duration in seconds.</param>
// orig: SpecialAttacks_ (combat.c), ItemBoxText_ (pcinvent.c)
public readonly record struct SpecialAttack(byte Type, byte ChancePercent, short DurationRandom, int DurationBase);
