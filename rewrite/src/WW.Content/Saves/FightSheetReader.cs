using WW.Core.Fight;

namespace WW.Content.Saves;

/// <summary>An item a member carries, as far as the fight reads it (86 bytes in the character record).</summary>
/// <param name="Id">+0: the kind, 0 none.</param>
/// <param name="Condition">+2.</param>
/// <param name="Flags">+4: the flags' low byte.</param>
/// <param name="Charges">+6: charges or the size of a stack.</param>
/// <param name="Damage">+0x22: the damage dice.</param>
/// <param name="Parry">+0x2E.</param>
/// <param name="Heft">+0x42: the enchantment.</param>
/// <param name="HitBonus">+0x44.</param>
/// <param name="Toughness">+0x4C.</param>
// orig: _pc (d6glob.c); the item's fields ExecFight_ and OpFight_ (combat.c) read (rewrite/semantics/item_instance.csv)
public sealed record SavedItem(short Id, short Condition, byte Flags, int Charges, Dice Damage, short Parry, short Heft, short HitBonus, short Toughness);

/// <summary>The fight's half of a member's character record: what the blows, wounds and kills read, and what <c>InitPCToMonster_</c> copies into the member's creature.</summary>
/// <param name="Resistances">pc +78: the sixteen resistances, copied to the creature's +0x1DC.</param>
/// <param name="HitPoints">pc +0xF6: the sheet's hit points.</param>
/// <param name="Willpower">pc +0xF0.</param>
/// <param name="FatigueLimit">pc +0x102.</param>
/// <param name="LifeState">pc +0x19C: 0 alive, 3 dead.</param>
/// <param name="Afflictions">pc +0x1A0: the sheet's sixteen afflictions.</param>
/// <param name="BeforeItems">pc +0x242: the 86 bytes before the pack, which a blow reads as the item at slot -1.</param>
/// <param name="Items">pc +0x298: the 78 items.</param>
/// <param name="Ready">pc +0x1CCC: the item slots in hand and quiver, -1 none.</param>
/// <param name="FinalBlows">pc +0x2784.</param>
/// <param name="NpcKills">pc +0x2788.</param>
/// <param name="MemberKills">pc +0x278C.</param>
/// <param name="Assists">pc +0x2790.</param>
/// <param name="CountFlags">pc +0x27C4.</param>
/// <param name="Kills">pc +0x27EC.</param>
/// <param name="DeedFlags">pc +10076: a fight deed's flags, which <c>NetMsg_FIGHT_</c> queues with it (bit 0: the deed is kept).</param>
// orig: _pc (d6glob.c)
// orig: InitPCToMonster_ (monster.c); reads these fields
// the fields the fight and InitPCToMonster_ read, by their offsets in the function tests' adapters
public sealed record SavedFightSheet(
    IReadOnlyList<short> Resistances, short HitPoints, short Willpower, short FatigueLimit, short LifeState, IReadOnlyList<int> Afflictions, SavedItem BeforeItems, IReadOnlyList<SavedItem> Items,
    IReadOnlyList<short> Ready, int FinalBlows, int NpcKills, int MemberKills, int Assists, byte CountFlags, int Kills, byte DeedFlags)
{
    /// <summary>The record's words <c>InitPCToMonster_</c> copies into a member's creature made afresh (a member from the town).</summary>
    public SavedCreatureWords CreatureWords { get; init; } = new(0, 0, 0, 0, 0, 0, 0);

    /// <summary>pc +0x275D: the byte a spell order carries.</summary>
    public byte SpellDeedFlags { get; init; }

    /// <summary>pc +0x2760: the byte the special and bite deeds carry.</summary>
    public byte SpecialDeedFlags { get; init; }
}

/// <summary>The words of a character record a member's creature starts from.</summary>
/// <param name="HitPoints">pc +0xF6, to +0x1FC.</param>
/// <param name="MaxHitPoints">pc +0xF8, to +0x1FE.</param>
/// <param name="Fatigue">pc +0x104, to +0x200.</param>
/// <param name="Accuracy">pc +0x11C, to +0x202.</param>
/// <param name="Defense">pc +0x120, to +0x204.</param>
/// <param name="ArmorClass">pc +0x122, to +0x206.</param>
/// <param name="ShieldValue">pc +0x124, to +0x208.</param>
// orig: InitPCToMonster_ (monster.c); its copies from pc[n] into gMonster[n]
public sealed record SavedCreatureWords(short HitPoints, short MaxHitPoints, short Fatigue, short Accuracy, short Defense, short ArmorClass, short ShieldValue)
{
    /// <summary>pc +0x12C, to the creature's action time (+0x20C).</summary>
    public int ActionTime { get; init; }
}

/// <summary>Reads the fight's half of a character record (10,232 bytes).</summary>
// new: a reader over the record's layout (rewrite/semantics/pc.csv, the fight's function tests); tests: FightSheetReaderTests
public static class FightSheetReader
{
    private const int ResistancesAt = 78, ResistanceCount = 16, HitPointsAt = 0xF6, WillpowerAt = 0xF0, FatigueLimitAt = 0x102, LifeStateAt = 0x19C;
    private const int AfflictionsAt = 0x1A0, AfflictionCount = 16, BeforeItemsAt = 0x242, ItemsAt = 0x298, ItemBytes = 86, ReadyAt = 0x1CCC;
    private const int FinalBlowsAt = 0x2784, NpcKillsAt = 0x2788, MemberKillsAt = 0x278C, AssistsAt = 0x2790, CountFlagsAt = 0x27C4, KillsAt = 0x27EC, DeedFlagsAt = 10076, SpellDeedFlagsAt = 0x275D, SpecialDeedFlagsAt = 0x2760;

    /// <summary>Parses the fight's fields of one record.</summary>
    public static SavedFightSheet Parse(ReadOnlyMemory<byte> record)
    {
        var r = new ByteReader(record, "character record");
        short Short(int at)
        {
            r.Seek(at);
            return r.ReadInt16();
        }
        byte Byte(int at)
        {
            r.Seek(at);
            return r.ReadByte();
        }
        int Int(int at)
        {
            r.Seek(at);
            return r.ReadInt32();
        }
        SavedItem Item(int at) => new(
            Short(at), Short(at + 2), (byte)Short(at + 4), Int(at + 6), new Dice(Int(at + 0x22), Int(at + 0x26), Int(at + 0x2A)), Short(at + 0x2E), Short(at + 0x42), Short(at + 0x44),
            Short(at + 0x4C));
        return new SavedFightSheet(
            [.. Enumerable.Range(0, ResistanceCount).Select(i => Short(ResistancesAt + 2 * i))], Short(HitPointsAt), Short(WillpowerAt), Short(FatigueLimitAt), Short(LifeStateAt),
            [.. Enumerable.Range(0, AfflictionCount).Select(i => Int(AfflictionsAt + 4 * i))], Item(BeforeItemsAt),
            [.. Enumerable.Range(0, Core.Characters.PartyMember.ItemCount).Select(i => Item(ItemsAt + ItemBytes * i))],
            [.. Enumerable.Range(0, Core.Characters.PartyMember.ReadyCount).Select(i => Short(ReadyAt + 2 * i))],
            Int(FinalBlowsAt), Int(NpcKillsAt), Int(MemberKillsAt), Int(AssistsAt), (byte)Short(CountFlagsAt), Int(KillsAt), (byte)Short(DeedFlagsAt))
        {
            SpellDeedFlags = Byte(SpellDeedFlagsAt),
            SpecialDeedFlags = Byte(SpecialDeedFlagsAt),
            CreatureWords = new SavedCreatureWords(Short(HitPointsAt), Short(MaxHitPointsAt), Short(FatigueAt), Short(AccuracyAt), Short(DefenseAt), Short(ArmorClassAt),
                Short(ShieldValueAt)) { ActionTime = Int(ActionTimeAt) },
        };
    }

    // InitPCToMonster_'s sources (SavedCreatureWords)
    private const int MaxHitPointsAt = 0xF8, FatigueAt = 0x104, AccuracyAt = 0x11C, DefenseAt = 0x120, ArmorClassAt = 0x122, ShieldValueAt = 0x124, ActionTimeAt = 0x12C;
}
