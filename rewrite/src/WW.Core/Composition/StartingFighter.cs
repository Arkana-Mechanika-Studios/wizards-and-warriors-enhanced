using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>
/// The fight's fields of a creature's slot as a started game has them: the scores and resistances its template or character gives (<c>InitMONSToMonster_</c>,
/// <c>InitPCToMonster_</c>), then what the save's man record and fight words put over them (<c>LoadNetManToMan_</c>, <c>SegRead_MonsterData_</c>).
/// </summary>
/// <param name="HitPoints">+0x1FC.</param>
/// <param name="MaxHitPoints">+0x1FE.</param>
/// <param name="Fatigue">+0x200.</param>
/// <param name="Accuracy">+0x202.</param>
/// <param name="Defense">+0x204.</param>
/// <param name="ArmorClass">+0x206.</param>
/// <param name="ShieldValue">+0x208.</param>
/// <param name="ActionTime">+0x20C.</param>
/// <param name="Might">+0x1BC.</param>
/// <param name="Agility">+0x1BE.</param>
/// <param name="ArmorBonus">+0x1C0.</param>
/// <param name="DamageBonus">+0x1C2.</param>
/// <param name="Threat">+0x1C4.</param>
/// <param name="Quickness">+0x1C6.</param>
/// <param name="Status">+0x1C8.</param>
/// <param name="Status2">+0x1C9.</param>
/// <param name="BlowFlags">+0x1CA.</param>
/// <param name="ActionAnimation">+0x10E.</param>
/// <param name="LaterSequences">+0x120, three.</param>
/// <param name="CorpseTurn">+0x6C.</param>
/// <param name="Scores">+0x1CC: eight scores, the template's or the character's abilities (strength first).</param>
/// <param name="Resistances">+0x1DC: sixteen.</param>
/// <param name="Equipment">+0x126: five item kinds, -1 none; a party member's are not read by the fight.</param>
/// <param name="ThrownWord">+0xFC.</param>
/// <param name="Damagers">+0x272.</param>
/// <param name="ExperienceValue">+0x258: the template's, 0 for a member.</param>
// orig: InitMONSToMonster_, InitPCToMonster_ (monster.c), LoadNetManToMan_ (network.c)
// orig: SegRead_MonsterData_ (segwrite.c)
// the fight's fields, as the original behaves
public sealed record StartingFighter(
    short HitPoints, short MaxHitPoints, short Fatigue, short Accuracy, short Defense, short ArmorClass, short ShieldValue, int ActionTime, short Might, short Agility, short ArmorBonus,
    short DamageBonus, short Threat, short Quickness, byte Status, byte Status2, byte BlowFlags, short ActionAnimation, IReadOnlyList<short> LaterSequences, short CorpseTurn,
    IReadOnlyList<short> Scores, IReadOnlyList<short> Resistances, IReadOnlyList<short> Equipment, int ThrownWord, byte Damagers, int ExperienceValue)
{

    /// <summary>The loot it carries (+0x130, four item kinds): what falls when it dies (<c>AddMonTreasure_</c>). Empty for a member or where the save lacks it.</summary>
    public IReadOnlyList<short> Loot { get; init; } = [];

    /// <summary>Writes the fields into the creature's slot.</summary>
    public void Restore(Creature c)
    {
        c.HitPoints = HitPoints;
        c.MaxHitPoints = MaxHitPoints;
        c.Fatigue = Fatigue;
        c.Accuracy = Accuracy;
        c.Defense = Defense;
        c.ArmorClass = ArmorClass;
        c.ShieldValue = ShieldValue;
        c.ActionTime = ActionTime;
        c.ExtraActionTime = 0;
        c.Might = Might;
        c.Agility = Agility;
        c.ArmorBonus = ArmorBonus;
        c.DamageBonus = DamageBonus;
        c.Threat = Threat;
        c.Quickness = Quickness;
        c.Status = Status;
        c.Status2 = Status2;
        c.BlowFlags = BlowFlags;
        c.ActionAnimation = ActionAnimation;
        for (var i = 0; i < c.LaterSequences.Length; i++)
        {
            c.LaterSequences[i] = LaterSequences[i];
        }
        c.CorpseTurn = CorpseTurn;
        for (var n = 0; n < WW.Core.Creatures.CreatureScores.Count; n++)
        {
            WW.Core.Creatures.CreatureScores.Set(c, n, Scores[n]);
        }
        for (var i = 0; i < c.Resistances.Length; i++)
        {
            c.Resistances[i] = Resistances[i];
        }
        for (var i = 0; i < c.Equipment.Length; i++)
        {
            c.Equipment[i] = Equipment[i];
        }
        c.ThrownWord = ThrownWord;
        for (var i = 0; i < c.Loot.Length && i < Loot.Count; i++)
        {
            c.Loot[i] = Loot[i];
        }
        c.Damagers = Damagers;
        c.ExperienceValue = ExperienceValue;
    }
}

/// <summary>A member's fight sheet as the save gives it: the record's fight fields (<see cref="PartyMember"/>) and the sheet's copies on the creature.</summary>
/// <param name="Fighter">The creature's fight fields.</param>
/// <param name="HitPoints">pc +0xF6.</param>
/// <param name="LifeState">pc +0x19C.</param>
/// <param name="Afflictions">pc +0x1A0.</param>
/// <param name="FillRecord">Writes the record's fight fields (items, hands, kills) into the member's <see cref="PartyMember"/>.</param>
// orig: RestoreCurrentGame_ (segwrite.c); the pc record read whole, then
// orig: InitPCToMonster_ (monster.c), LoadNetManToMan_ (network.c)
public sealed record StartingMemberFight(StartingFighter Fighter, short HitPoints, short LifeState, IReadOnlyList<int> Afflictions, Action<PartyMember> FillRecord)
{
    /// <summary>Writes the creature's fields and the sheet's copies the fight keeps on it.</summary>
    public void Restore(Creature c, PartyMember record)
    {
        Fighter.Restore(c);
        c.MemberHitPoints = HitPoints;
        record.Petrified = LifeState;
        for (var i = 0; i < c.MemberAfflictions.Length; i++)
        {
            c.MemberAfflictions[i] = Afflictions[i];
        }
        FillRecord(record);
    }
}
