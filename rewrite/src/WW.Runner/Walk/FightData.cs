using WW.Content.Models;
using WW.Content.Records;
using WW.Content.Saves;
using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Composition;

namespace WW.Runner.Walk;

/// <summary>
/// The fight's data of a started walk, from the readers: a creature's fight fields from its template and its saved man record, a member's from its character record,
/// the type record's fight fields, and a model's animation sequences. What is not read is said where it is left out.
/// </summary>
// new: the fight's half of the walk's load; each field cites the original that fills it
public static class FightData
{
    // orig: InitPCToMonster_ (monster.c), RestoreCurrentGame_ (segwrite.c)
    // a member's creature keeps no hands: its record is cleared and neither writes +0x126 (five zero words in the original's record at a save's first frame); the
    // fight reads a member's own record instead
    private static IReadOnlyList<short> EmptyHands() => [0, 0, 0, 0, 0];

    /// <summary>A model's 256 animation ranges as the fight's sequences; none without a model.</summary>
    // orig: MonsterAnimate_ (monster.c); the model's table at +0x82, six bytes a sequence (first, last, action frame)
    public static IReadOnlyList<AnimationSequence> Sequences(Model? model) =>
        model is null ? [] : [.. model.Animations.Select(a => new AnimationSequence(a.First, a.Last, a.ActionFrame))];

    /// <summary>A level creature's fight fields: the template's scores, resistances and experience, then the saved man record and fight words over them; null where the save lacks them.</summary>
    // orig: InitMONSToMonster_ (monster.c), LoadNetManToMan_ (network.c), SegRead_MonsterData_ (segwrite.c)
    // in that order, the last two over the first
    // the experience is the template's here; the level load scales it by the game's difficulty (CreatureEntry.ScaleRestoredExperience)
    public static StartingFighter? Creature(SegmentCreature saved, MonsterRecord template)
    {
        if (saved.Man.Fight is not { } fight || saved.FightWords is not { } words)
        {
            return null;
        }
        return Fighter(saved.Man, fight, MonsterFightFields.Scores(template), MonsterFightFields.Resistances(template), words.Equipment, words.ThrownWord, words.Damagers,
            MonsterFightFields.Experience(template)) with { Loot = words.Inventory };
    }

    /// <summary>A member's fight sheet: the character's abilities and resistances, then its saved man record; null where the save lacks them.</summary>
    // orig: InitPCToMonster_ (monster.c), LoadNetManToMan_ (network.c)
    // the first copies pc +30 to +0x1CC and pc +78 to +0x1DC and sets +0x258 to 0, the second goes over it
    public static StartingMemberFight? Member(SavedMember m)
    {
        if (m.Sheet is not { } sheet)
        {
            return null;
        }
        var fighter = m.Man is { Fight: { } fight } man
            ? Fighter(man, fight, m.Character.Abilities, sheet.Resistances, EmptyHands(), m.ThrownWord, m.Damagers, 0)
            : FromRecord(m.Character.Abilities, sheet);
        return new StartingMemberFight(fighter, sheet.HitPoints, sheet.LifeState, sheet.Afflictions, record => FillRecord(record, sheet, m.Character.Gender, m));
    }

    private const int DeadState = 3, DeadSequence = 26;

    // a member from the town has no man record (PCMonsterEntry_ makes its creature afresh): the creature's fight fields as InitPCToMonster_
    // copies them from the record: the hit points and their most, the fatigue, the four ratings, the action time; the scores and resistances; the rest 0, a dead
    // member on its lying sequence (the town walks had no fighter there: the member entered with 0 hit points and an empty pack)
    // orig: InitPCToMonster_ (monster.c); +0x1BC .. +0x1C8 and +0x258 set 0, +0x10E 26 when pc +0x19C is 3 or more (SavedCreatureWords for the copies)
    private static StartingFighter FromRecord(IReadOnlyList<short> abilities, SavedFightSheet sheet)
    {
        var w = sheet.CreatureWords;
        var animation = (short)(sheet.LifeState >= DeadState ? DeadSequence : 0);
        return new StartingFighter(w.HitPoints, w.MaxHitPoints, w.Fatigue, w.Accuracy, w.Defense, w.ArmorClass, w.ShieldValue, w.ActionTime,
            0, 0, 0, 0, 0, 0, 0, 0, 0, animation, [0, 0, 0], 0, abilities, sheet.Resistances, EmptyHands(), 0, 0, 0);
    }

    // the man record's values over what the template or the character gave
    private static StartingFighter Fighter(SavedManRecord man, SavedManFight f, IReadOnlyList<short> scores, IReadOnlyList<short> resistances, IReadOnlyList<short> equipment, int thrown,
        byte damagers, int experience) =>
        new(man.HitPoints, man.MaxHitPoints, f.Fatigue, f.Accuracy, f.Defense, f.ArmorClass, f.ShieldValue, f.ActionTime, f.Might, f.Agility, f.ArmorBonus, f.DamageBonus, f.Threat,
            f.Quickness, f.Status, f.Status2, f.BlowFlags, f.ActionAnimation, f.LaterSequences, f.CorpseTurn, scores, resistances, equipment, thrown, damagers, experience);

    // the record's fight fields: the items, the hands, the counters
    private static void FillRecord(PartyMember p, SavedFightSheet s, short sex, SavedMember m)
    {
        // the mana a cast spends (pc +0x1D8) and the most of it (+0x1E4)
        for (var i = 0; i < m.Mana.Count && i < p.Mana.Length; i++)
        {
            p.Mana[i] = m.Mana[i];
            p.MaxMana[i] = m.MaxMana[i];
        }
        // the spells known (pc +0x1EC): the sheet's spell book lists them
        WW.Content.Saves.MemberRecordBytes.ReadSpells(m.Record.ToArray(), p);
        // the resistances (pc +0x2E, +0x4E): the statistics page shows them, wearing an item starts again from the first
        WW.Content.Saves.MemberRecordBytes.ReadResistances(m.Record.ToArray(), p);
        // the ratings, the ramp time and the body's weight (pc +0x100 to +0x12F): the statistics page shows them, wearing starts from the weight
        WW.Content.Saves.MemberRecordBytes.ReadRatings(m.Record.ToArray(), p);
        // the quest flags (pc +0x1CE6): the scripts and the kills read and set them in the walk; the save lays them back (OriginalColumns.LayMember)
        WW.Content.Saves.MemberRecordBytes.ReadQuestFlags(m.Record.ToArray(), p);
        p.Sex = sex;
        p.Willpower = s.Willpower;
        p.FatigueLimit = s.FatigueLimit;
        Fill(p.BeforeItems, s.BeforeItems);
        for (var i = 0; i < PartyMember.ItemCount; i++)
        {
            Fill(p.Items[i], s.Items[i]);
        }
        // the gold word (pc +0x108) as the gold items' sum (CountPCGold_'s C#), which the rules that move gold keep it equal to; the trade reads it
        p.Gold = WW.Core.Items.Inventory.GoldIn(p);
        // the items whole (the names and the rest of their 86 bytes), the gold word and the load (pc +0xFC) from the saved record, where it is kept
        if (WW.Content.Saves.MemberItemBytes.Holds(m.Record.Count))
        {
            WW.Content.Saves.MemberItemBytes.Read(m.Record.ToArray(), p);
        }
        // the lexicon's words and the marching row from the saved record
        if (WW.Content.Saves.MemberLexiconBytes.Holds(m.Record.Count))
        {
            WW.Content.Saves.MemberLexiconBytes.Read(m.Record.ToArray(), p);
        }
        // the NPCs' attitudes and script registers from the saved record
        if (WW.Content.Saves.MemberNpcBytes.Holds(m.Record.Count))
        {
            WW.Content.Saves.MemberNpcBytes.Read(m.Record.ToArray(), p);
        }
        for (var i = 0; i < PartyMember.ReadyCount; i++)
        {
            p.Ready[i] = s.Ready[i];
        }
        p.FinalBlows = s.FinalBlows;
        p.NpcKills = s.NpcKills;
        p.MemberKills = s.MemberKills;
        p.Assists = s.Assists;
        p.CountFlags = s.CountFlags;
        p.Kills = s.Kills;
        p.DeedFlags = s.DeedFlags;
        p.SpellDeedFlags = s.SpellDeedFlags;
        p.SpecialDeedFlags = s.SpecialDeedFlags;
    }

    private static void Fill(InventoryItem to, SavedItem from)
    {
        to.Id = from.Id;
        to.Condition = from.Condition;
        to.Flags = from.Flags;
        to.Charges = from.Charges;
        to.Damage = from.Damage;
        to.Parry = from.Parry;
        to.Heft = from.Heft;
        to.HitBonus = from.HitBonus;
        to.Toughness = from.Toughness;
    }
}
