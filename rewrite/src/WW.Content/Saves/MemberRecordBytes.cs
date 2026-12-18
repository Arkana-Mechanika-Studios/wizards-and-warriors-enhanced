using System.Buffers.Binary;
using WW.Core.Characters;

namespace WW.Content.Saves;

/// <summary>
/// A member's whole character record (10,232 bytes) and <see cref="PartyMember"/>, both ways: the roster file holds these records, and party
/// creation builds one. Every field <see cref="PartyMember"/> models is read and written at its offset; the bytes it does not model are left as they are,
/// so that a record read and written again is the same record. The items, the lexicon and the NPCs' words go through their own readers.
/// </summary>
// orig: _pc (d6glob.c), _tempPC (pccreate.c); LoadPC_, SavePC_
// the fields by rewrite/semantics/pc.csv and the rules that read them
// (pccreate.c) read and write the record whole
public static class MemberRecordBytes
{
    /// <summary>A record's size.</summary>
    public const int Size = 10232;

    private const int PlayerAt = 0, RosterSlotAt = 4, NameAt = 8, SexAt = 0x18, RaceAt = 0x1A, ClassAt = 0x1C, AbilitiesAt = 0x1E, BaseResistancesAt = 0x2E,
        ResistancesAt = 0x4E, WillpowerAt = 0xF0, AlignmentAt = 0xF2, SecondAlignmentAt = 0xF4, HitPointsAt = 0xF6, MaxHitPointsAt = 0xF8, CapacityAt = 0xFA,
        BodySizeAt = 0xFE, BodyWeightAt = 0x100, FatigueLimitAt = 0x102, FatigueAt = 0x104, AgeAt = 0x10C, LevelAt = 0x118, LevelMarkAt = 0x11A,
        HitRatingAt = 0x11C, ParryRatingAt = 0x120, ArmorClassAt = 0x122, ShieldRatingAt = 0x124, ArmorClassFineAt = 0x128, RampTimeAt = 0x12C,
        ModelPictureAt = 0x130, PortraitChoiceAt = 0x132, LikenessAt = 0x134, LikenessMarkAt = 0x135, SkillsAt = 0x140, TraitsAt = 0x190, PetrifiedAt = 0x19C,
        AfflictionsAt = 0x1A0, FarManaAt = 0x1E0, MaxManaAt = 0x1E4, SpellsAt = 0x1EC, ReadyAt = 0x1CCC, QuestsAt = 0x1CE6, RoleLockAt = 0x274C,
        RoleLock2At = 0x274E, ModelScaleAt = 0x2750, StaminaAt = 0x2754, GroupAt = 0x2758, FightJumpAt = 0x2759, BlankMarkAt = 0x275A, DeedFlagsAt = 0x275C, SpellDeedFlagsAt = 0x275D, SpecialDeedFlagsAt = 0x2760,
        WisdomTestAt = 0x2762, HomeTownAt = 0x2764, Dword2768At = 0x2768, FinalBlowsAt = 0x2784, NpcKillsAt = 0x2788, MemberKillsAt = 0x278C,
        AssistsAt = 0x2790, GuildRanksAt = 0x2794, RoleLevelsAt = 0x279C, RoleMarksAt = 0x27AB, TrainingsAt = 0x27BC, HallGoldAt = 0x27C0,
        CountFlagsAt = 0x27C4, GuildPurchasesAt = 0x27C8, BareCounterAt = 0x27E8, KillsAt = 0x27EC;
    private const int FarManaSchool = 4;

    /// <summary>The spells known (pc +0x1EC, a word per school and level) of a whole record (the walk's records are filled part by part).</summary>
    public static void ReadSpells(ReadOnlySpan<byte> r, PartyMember m)
    {
        for (var i = 0; i < m.SpellsKnown.Length && SpellsAt + 4 * i + 4 <= r.Length; i++)
        {
            m.SpellsKnown[i] = (uint)I32(r, SpellsAt + 4 * i);
        }
    }

    // Word zero overlaps the last two schools' maximum mana. Spell levels start at one.
    internal static void WriteSpells(PartyMember m, Span<byte> r)
    {
        for (var i = 1; i < m.SpellsKnown.Length; i++)
        {
            Put32(r, SpellsAt + 4 * i, (int)m.SpellsKnown[i]);
        }
    }

    /// <summary>A member read from a whole record.</summary>
    /// <exception cref="ArgumentException">The record is not 10,232 bytes.</exception>
    public static PartyMember Read(ReadOnlySpan<byte> r)
    {
        if (r.Length != Size)
        {
            throw new ArgumentException($"a member record is {Size} bytes, not {r.Length}", nameof(r));
        }
        var m = new PartyMember
        {
            Player = I32(r, PlayerAt), RosterSlot = I32(r, RosterSlotAt), Sex = I16(r, SexAt), Race = I16(r, RaceAt), ClassCode = I16(r, ClassAt),
            Willpower = I16(r, WillpowerAt), Alignment = I16(r, AlignmentAt), SecondAlignment = I16(r, SecondAlignmentAt), HitPoints = I16(r, HitPointsAt),
            MaxHitPoints = I16(r, MaxHitPointsAt), Capacity = I16(r, CapacityAt), BodySize = I16(r, BodySizeAt), BodyWeight = I16(r, BodyWeightAt),
            FatigueLimit = I16(r, FatigueLimitAt), Fatigue = I16(r, FatigueAt), Age = I32(r, AgeAt), Level = I16(r, LevelAt), LevelMark = I16(r, LevelMarkAt),
            HitRating = I16(r, HitRatingAt), ParryRating = I16(r, ParryRatingAt), ArmorClass = I16(r, ArmorClassAt), ShieldRating = I16(r, ShieldRatingAt),
            ArmorClassFine = I32(r, ArmorClassFineAt), RampTime = I32(r, RampTimeAt), ModelPicture = I16(r, ModelPictureAt), PortraitChoice = I16(r, PortraitChoiceAt),
            Likeness = r[LikenessAt], LikenessMark = r[LikenessMarkAt], Petrified = I16(r, PetrifiedAt), RoleLock = I16(r, RoleLockAt), RoleLock2 = I16(r, RoleLock2At),
            ModelScale = I32(r, ModelScaleAt), Stamina = I32(r, StaminaAt), Group = r[GroupAt], FightJumpState = r[FightJumpAt], BlankMark = r[BlankMarkAt],
            DeedFlags = r[DeedFlagsAt], SpellDeedFlags = r[SpellDeedFlagsAt], SpecialDeedFlags = r[SpecialDeedFlagsAt], UseListKind = r[PartyMember.UseListKindOffset], WisdomTest = I16(r, WisdomTestAt), HomeTown = I32(r, HomeTownAt),
            Dword2768 = I32(r, Dword2768At), FinalBlows = I32(r, FinalBlowsAt), NpcKills = I32(r, NpcKillsAt), MemberKills = I32(r, MemberKillsAt),
            Assists = I32(r, AssistsAt), TrainingsTaken = (uint)I32(r, TrainingsAt), HallGold = I32(r, HallGoldAt), CountFlags = r[CountFlagsAt],
            BareCounter = I32(r, BareCounterAt), Kills = I32(r, KillsAt),
            Experience = I32(r, 0x110), NextLevelExperience = I32(r, 0x114),
        };
        r.Slice(NameAt, PartyMember.NameBytes).CopyTo(m.Name);
        Shorts(r, AbilitiesAt, m.Abilities);
        Shorts(r, BaseResistancesAt, m.BaseResistances);
        Shorts(r, ResistancesAt, m.Resistances);
        Shorts(r, SkillsAt, m.SkillPoints);
        Shorts(r, MaxManaAt, m.MaxMana);
        Shorts(r, ReadyAt, m.Ready);
        for (var i = 0; i < m.TraitWords.Length; i++)
        {
            m.TraitWords[i] = (uint)I32(r, TraitsAt + 4 * i);
        }
        ReadSpells(r, m);
        for (var i = 0; i < MemberStatusWords.AfflictionCount; i++)
        {
            m.StatusWords.Afflictions[i] = I32(r, AfflictionsAt + 4 * i);
        }
        for (var s = FarManaSchool; s < MemberStatusWords.ManaCount; s++)
        {
            m.Mana[s] = I16(r, FarManaAt + 2 * (s - FarManaSchool));
        }
        ReadQuestFlags(r, m);
        r.Slice(GuildRanksAt, m.GuildRanks.Length).CopyTo(m.GuildRanks);
        for (var guild = 0; guild < m.GuildPurchases.Length; guild++)
        {
            m.GuildPurchases[guild] = I32(r, GuildPurchasesAt + 4 * guild);
        }
        r.Slice(RoleLevelsAt, m.RoleLevels.Length).CopyTo(m.RoleLevels);
        for (var i = 0; i < m.RoleMarks.Length; i++)
        {
            m.RoleMarks[i] = unchecked((sbyte)r[RoleMarksAt + i]);
        }
        MemberItemBytes.Read(r, m);
        MemberLexiconBytes.Read(r, m);
        MemberNpcBytes.Read(r, m);
        return m;
    }

    /// <summary>Writes every field the member models over a whole record; the rest of the record stays as it is.</summary>
    /// <exception cref="ArgumentException">The record is not 10,232 bytes.</exception>
    public static void Write(PartyMember m, Span<byte> r)
    {
        if (r.Length != Size)
        {
            throw new ArgumentException($"a member record is {Size} bytes, not {r.Length}", nameof(r));
        }
        Put32(r, PlayerAt, m.Player);
        Put32(r, RosterSlotAt, m.RosterSlot);
        m.Name.CopyTo(r[NameAt..]);
        Put16(r, SexAt, m.Sex);
        Put16(r, RaceAt, m.Race);
        Put16(r, ClassAt, m.ClassCode);
        PutShorts(r, AbilitiesAt, m.Abilities);
        PutShorts(r, BaseResistancesAt, m.BaseResistances);
        PutShorts(r, ResistancesAt, m.Resistances);
        Put16(r, WillpowerAt, m.Willpower);
        Put16(r, AlignmentAt, m.Alignment);
        Put16(r, SecondAlignmentAt, m.SecondAlignment);
        Put16(r, HitPointsAt, m.HitPoints);
        Put16(r, MaxHitPointsAt, m.MaxHitPoints);
        Put16(r, CapacityAt, m.Capacity);
        Put16(r, BodySizeAt, m.BodySize);
        Put16(r, BodyWeightAt, m.BodyWeight);
        Put16(r, FatigueLimitAt, m.FatigueLimit);
        Put16(r, FatigueAt, m.Fatigue);
        Put32(r, AgeAt, m.Age);
        Put16(r, LevelAt, m.Level);
        Put16(r, LevelMarkAt, m.LevelMark);
        Put16(r, HitRatingAt, m.HitRating);
        Put16(r, ParryRatingAt, m.ParryRating);
        Put16(r, ArmorClassAt, m.ArmorClass);
        Put16(r, ShieldRatingAt, m.ShieldRating);
        Put32(r, ArmorClassFineAt, m.ArmorClassFine);
        Put32(r, RampTimeAt, m.RampTime);
        Put16(r, ModelPictureAt, m.ModelPicture);
        Put16(r, PortraitChoiceAt, m.PortraitChoice);
        r[LikenessAt] = m.Likeness;
        r[LikenessMarkAt] = m.LikenessMark;
        PutShorts(r, SkillsAt, m.SkillPoints);
        for (var i = 0; i < m.TraitWords.Length; i++)
        {
            Put32(r, TraitsAt + 4 * i, (int)m.TraitWords[i]);
        }
        WriteLifeState(m, r);
        for (var i = 0; i < MemberStatusWords.AfflictionCount; i++)
        {
            Put32(r, AfflictionsAt + 4 * i, m.StatusWords.Afflictions[i]);
        }
        WriteFarMana(m, r);
        PutShorts(r, MaxManaAt, m.MaxMana);
        WriteSpells(m, r);
        MemberItemBytes.Write(m, r);
        PutShorts(r, ReadyAt, m.Ready);
        WriteQuestFlags(m, r);
        MemberNpcBytes.Write(m, r);
        MemberLexiconBytes.Write(m, r);
        Put16(r, RoleLockAt, m.RoleLock);
        Put16(r, RoleLock2At, m.RoleLock2);
        Put32(r, ModelScaleAt, m.ModelScale);
        Put32(r, StaminaAt, m.Stamina);
        r[GroupAt] = m.Group;
        r[FightJumpAt] = m.FightJumpState;
        r[BlankMarkAt] = m.BlankMark;
        WriteDeedFlags(m, r);
        WriteUseList(m, r);
        Put16(r, WisdomTestAt, m.WisdomTest);
        Put32(r, HomeTownAt, m.HomeTown);
        Put32(r, Dword2768At, m.Dword2768);
        MemberExperienceBytes.Write(m, r);
        WriteKillCounts(m, r);
        WriteGuildAndRoles(m, r);
        Put32(r, HallGoldAt, m.HallGold);
        r[CountFlagsAt] = m.CountFlags;
        Put32(r, BareCounterAt, m.BareCounter);
        Put32(r, KillsAt, m.Kills);
    }

    // orig: MarkGuildSpecial_ (townsmit.c); saves the per-guild bits alongside rank and training
    private static void WriteGuildAndRoles(PartyMember m, Span<byte> r)
    {
        m.GuildRanks.CopyTo(r[GuildRanksAt..]);
        for (var guild = 0; guild < m.GuildPurchases.Length; guild++)
        {
            Put32(r, GuildPurchasesAt + 4 * guild, m.GuildPurchases[guild]);
        }
        m.RoleLevels.CopyTo(r[RoleLevelsAt..]);
        for (var i = 0; i < m.RoleMarks.Length; i++)
        {
            r[RoleMarksAt + i] = unchecked((byte)m.RoleMarks[i]);
        }
        Put32(r, TrainingsAt, (int)m.TrainingsTaken);
    }

    /// <summary>The readied slots (the hand, the second hand, the thrown weapon, the ammunition: pc +0x1CCC) written into a record.</summary>
    // orig: ReEquip_ (pccreate.c), PCReQuiver_ (combat.c); their writes of pc +0x1CCC
    public static void WriteReady(PartyMember m, Span<byte> r) => PutShorts(r, ReadyAt, m.Ready);

    /// <summary>The sheet's life mark (pc +0x19C: 3 when a wound kills the member, 1 turned to stone), which the fight writes.</summary>
    // orig: DamageMonster_ (combat.c); its write of pc +0x19C for a member whose hit points run out
    public static void WriteLifeState(PartyMember m, Span<byte> r) => Put16(r, PetrifiedAt, m.Petrified);

    /// <summary>The flag bytes the deeds' messages send (pc +0x275C, +0x275D, +0x2760).</summary>
    // orig: NetMsg_FIGHT_, NetMsg_SPELL_, NetMsg_VBITE_ (network.c): the bytes they read
    public static void WriteDeedFlags(PartyMember m, Span<byte> r) =>
        (r[DeedFlagsAt], r[SpellDeedFlagsAt], r[SpecialDeedFlagsAt]) = (m.DeedFlags, m.SpellDeedFlags, m.SpecialDeedFlags);

    /// <summary>Which use list the use mode steps through (pc +0x275F), which the use mode's repeat buttons set.</summary>
    // orig: MovementLoop_ (d6spoke.c); the repeat group's PCCH(pcn, 10079) = n
    public static void WriteUseList(PartyMember m, Span<byte> r) => r[PartyMember.UseListKindOffset] = m.UseListKind;

    /// <summary>The mana of schools 4 and 5 (pc +0x1E0, the word after the sixteen affliction words, which hold schools 0 to 3), which a cast spends.</summary>
    // orig: OpSpell_ (combat.c); its spend of pc +0x1D8 + 2 * school
    public static void WriteFarMana(PartyMember m, Span<byte> r)
    {
        for (var s = FarManaSchool; s < MemberStatusWords.ManaCount; s++)
        {
            Put16(r, FarManaAt + 2 * (s - FarManaSchool), m.Mana[s]);
        }
    }

    /// <summary>The quest flags (pc +0x1CE6, 256 bytes) of a whole record (the walk's records are filled part by part); none from a shorter one.</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the record read whole, its quest flags with it (the scripts' SETQFLAG and QFLAG read them)
    public static void ReadQuestFlags(ReadOnlySpan<byte> r, PartyMember m)
    {
        if (r.Length >= QuestsAt + m.QuestFlags.Length)
        {
            r.Slice(QuestsAt, m.QuestFlags.Length).CopyTo(m.QuestFlags);
        }
    }

    /// <summary>The quest flags (pc +0x1CE6), which the scripts and the kills set in the walk, written into a record.</summary>
    // orig: SaveCurrentGame_ (segwrite.c); the record written whole, its quest flags with it
    public static void WriteQuestFlags(PartyMember m, Span<byte> r) => m.QuestFlags.CopyTo(r[QuestsAt..]);

    /// <summary>The skills' points (pc +0x140), which a blow raises by use, written into a record.</summary>
    // orig: ExecFight_ (combat.c); its raises of pc +0x140 (C#: BlowLanding)
    public static void WriteSkills(PartyMember m, Span<byte> r) => PutShorts(r, SkillsAt, m.SkillPoints);

    /// <summary>The counters a kill's sharing keeps (the final blows, the NPC kills, the members killed, the assists) written into a record.</summary>
    // orig: DivvyExp_ (combat.c); the counters it adds to, pc +0x2784 to +0x2793
    public static void WriteKillCounts(PartyMember m, Span<byte> r)
    {
        Put32(r, FinalBlowsAt, m.FinalBlows);
        Put32(r, NpcKillsAt, m.NpcKills);
        Put32(r, MemberKillsAt, m.MemberKills);
        Put32(r, AssistsAt, m.Assists);
    }

    /// <summary>The resistances before items (pc +0x2E) and with them (+0x4E) of a whole record (the walk's records are filled part by part); none from a shorter one.</summary>
    // orig: SetClanResist_ (pccreate.c) writes +0x2E, ReEquip_ (pccreate.c) +0x4E; PCStatDisplay_ (pcstats.c) reads +0x4E
    public static void ReadResistances(ReadOnlySpan<byte> r, PartyMember m)
    {
        if (r.Length >= ResistancesAt + 2 * PartyMember.ResistanceCount)
        {
            Shorts(r, BaseResistancesAt, m.BaseResistances);
            Shorts(r, ResistancesAt, m.Resistances);
        }
    }

    /// <summary>
    /// The ratings the statistics page shows (hit +0x11C, parry +0x120, armour +0x122, shield +0x124, fine armour +0x128, ramp time +0x12C) and the body's
    /// weight (+0x100) they are made from, of a whole record; none from a shorter one.
    /// </summary>
    // orig: ReEquip_, SetPCThHc_, SetRampUp_ (pccreate.c) write them; PCStatDisplay_ (pcstats.c) reads them
    public static void ReadRatings(ReadOnlySpan<byte> r, PartyMember m)
    {
        if (r.Length < RampTimeAt + 4)
        {
            return;
        }
        (m.HitRating, m.ParryRating, m.ArmorClass, m.ShieldRating) = (I16(r, HitRatingAt), I16(r, ParryRatingAt), I16(r, ArmorClassAt), I16(r, ShieldRatingAt));
        (m.ArmorClassFine, m.RampTime, m.BodyWeight) = (I32(r, ArmorClassFineAt), I32(r, RampTimeAt), I16(r, BodyWeightAt));
    }

    /// <summary>The ratings and the body's weight (as <see cref="ReadRatings"/>) written into a record: the record a save writes holds them.</summary>
    // orig: SaveCurrentGame_ (segwrite.c) writes the record whole
    public static void WriteRatings(PartyMember m, Span<byte> r)
    {
        Put16(r, HitRatingAt, m.HitRating);
        Put16(r, ParryRatingAt, m.ParryRating);
        Put16(r, ArmorClassAt, m.ArmorClass);
        Put16(r, ShieldRatingAt, m.ShieldRating);
        Put32(r, ArmorClassFineAt, m.ArmorClassFine);
        Put32(r, RampTimeAt, m.RampTime);
        Put16(r, BodyWeightAt, m.BodyWeight);
    }

    /// <summary>The resistances before and with items (pc +0x2E, +0x4E) written into a record: the record a save writes holds them.</summary>
    // orig: SetClanResist_, ReEquip_ (pccreate.c); SaveCurrentGame_ writes the record whole
    public static void WriteResistances(PartyMember m, Span<byte> r)
    {
        PutShorts(r, BaseResistancesAt, m.BaseResistances);
        PutShorts(r, ResistancesAt, m.Resistances);
    }

    /// <summary>A new record of a member: zeros, then every field the member models.</summary>
    public static byte[] Of(PartyMember m)
    {
        var record = new byte[Size];
        Write(m, record);
        return record;
    }

    private static short I16(ReadOnlySpan<byte> r, int at) => BinaryPrimitives.ReadInt16LittleEndian(r[at..]);

    private static int I32(ReadOnlySpan<byte> r, int at) => BinaryPrimitives.ReadInt32LittleEndian(r[at..]);

    private static void Put16(Span<byte> r, int at, short v) => BinaryPrimitives.WriteInt16LittleEndian(r[at..], v);

    private static void Put32(Span<byte> r, int at, int v) => BinaryPrimitives.WriteInt32LittleEndian(r[at..], v);

    private static void Shorts(ReadOnlySpan<byte> r, int at, short[] to)
    {
        for (var i = 0; i < to.Length; i++)
        {
            to[i] = I16(r, at + 2 * i);
        }
    }

    private static void PutShorts(Span<byte> r, int at, short[] from)
    {
        for (var i = 0; i < from.Length; i++)
        {
            Put16(r, at + 2 * i, from[i]);
        }
    }
}
