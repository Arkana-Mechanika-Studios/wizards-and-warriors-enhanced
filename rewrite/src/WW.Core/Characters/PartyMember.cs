namespace WW.Core.Characters;

/// <summary>The eight ability scores of a party member, in the record's order; only those the ported rules read are named.</summary>
// new: names the order of the record's ability words (semantics/pc.csv, abilities at +30)
public enum Ability
{
    /// <summary>The first score: wall climbing adds 20 units of reach per point.</summary>
    Strength = 0,
}

/// <summary>
/// A party member's character record, as far as the ported rules read it: the race word, the ability scores, the body size, the skill points and the
/// trait words. The arrays have the record's sizes, so that the fight can fill more of them later; what is not read yet is not modelled.
/// </summary>
// orig: _pc (d6glob.c); the record's fields that CanClimbWall_ (wcoll.c) and SkillLevel_ (pccreate.c) read
public sealed class PartyMember
{
    /// <summary>How many ability scores the record holds.</summary>
    public const int AbilityCount = 8;
    /// <summary>How many skills the record holds points for.</summary>
    public const int SkillCount = 33;
    /// <summary>How many 32-bit trait words the record holds.</summary>
    public const int TraitWordCount = 3;

    private const int FirstLevelPoints = 100;
    private const int SkillBonusLevels = 2;

    /// <summary>The race word (pc +26, semantics/pc.csv <c>clan</c>): 0 to 9.</summary>
    public short Race;
    /// <summary>The sex word (pc +0x18): 1 picks the first of two cries (the drowning member's).</summary>
    public short Sex;
    /// <summary>The class code (pc +0x1C): 9, 10 and 13 are overlooked differently by a monster's target search.</summary>
    public short ClassCode;
    /// <summary>The body size (pc +254): 125 to 175 is the usual band.</summary>
    public short BodySize;
    /// <summary>A state byte (pc +0x2759, semantics/pc.csv <c>unknown_2759</c>; meaning UNCERTAIN): 3 keeps the member out of the fight clock's jump.</summary>
    public byte FightJumpState;

    /// <summary>The portrait's number the panels show (<c>portrait/PCHEADnn.BMP</c>), as MyPCPortrait_ chooses it from the record; read-only for the rules.</summary>
    // orig: MyPCPortrait_ (monster.c); filled by the walk's loader (LevelLoader)
    public short Portrait;
    /// <summary>The ability scores (pc +30), by <see cref="Ability"/>.</summary>
    public short[] Abilities { get; } = new short[AbilityCount];
    /// <summary>The skill points (pc +320), by <see cref="Skill"/>; 100 make the first level.</summary>
    public short[] SkillPoints { get; } = new short[SkillCount];
    /// <summary>The trait words (pc +400), one bit per <see cref="Trait"/>.</summary>
    public uint[] TraitWords { get; } = new uint[TraitWordCount];

    /// <summary>How many items the record holds: 0 to 55 the pack, 60 to 77 worn.</summary>
    public const int ItemCount = 78;
    /// <summary>How many hand and quiver slots the record names.</summary>
    public const int ReadyCount = 5;

    /// <summary>The items (pc +0x298, 86 bytes each).</summary>
    public Fight.InventoryItem[] Items { get; } = Enumerable.Range(0, ItemCount).Select(_ => new Fight.InventoryItem()).ToArray();
    /// <summary>The item slots in hand and quiver (pc +0x1CCC): 0 the weapon hand, 1 the other, 4 the ammunition; -1 none.</summary>
    public short[] Ready { get; } = new short[ReadyCount];

    /// <summary>The member's willpower (pc +0xF0): a tenth of it is drawn against afflictions (meaning UNCERTAIN).</summary>
    public short Willpower;
    /// <summary>The tiredness the member can bear (pc +0x102).</summary>
    public short FatigueLimit;
    /// <summary>The record's affliction and mana words (pc +0x1A0 to +0x1E3), one store: its creature's <see cref="Physics.Creature.MemberAfflictions"/> share it.</summary>
    public MemberStatusWords StatusWords { get; } = new();
    /// <summary>The mana of each school (pc +472, six words): schools 0 to 3 are affliction words 14 and 15 (<see cref="MemberStatusWords"/>).</summary>
    public ManaWords Mana => StatusWords.Mana;
    /// <summary>The most mana of each school (pc +0x1E4): a mana food fills a school to it, a school with none is passed over.</summary>
    public short[] MaxMana { get; } = new short[6];
    /// <summary>1 when the member is in its other shape (pc +0x2762, the polymorph spells set it): its spells are then tested against its wisdom.</summary>
    public short WisdomTest;
    /// <summary>The sheet's mark of a member turned to stone (pc +0x19C).</summary>
    public short Petrified;
    /// <summary>The member's tiredness as the sheet shows it (pc +0x104), copied from its creature's.</summary>
    public short Fatigue;
    /// <summary>Kills that were the member's own blow (pc +0x2784).</summary>
    public int FinalBlows;
    /// <summary>NPCs the member helped to kill (pc +0x2788; meaning UNCERTAIN).</summary>
    public int NpcKills;
    /// <summary>Party members the member helped to kill (pc +0x278C; meaning UNCERTAIN).</summary>
    public int MemberKills;
    /// <summary>Kills the member helped with, not its own blow (pc +0x2790).</summary>
    public int Assists;
    /// <summary>The record's flag byte at pc +0x27C4: 1 runs the bare counter's timer, 2 counts the member's kills.</summary>
    public byte CountFlags;
    /// <summary>The member's kills (pc +0x27EC), counted with the flag.</summary>
    public int Kills;
    /// <summary>A fight deed's flags (pc +10076), queued with the deed by <c>NetMsg_FIGHT_</c>: bit 0 keeps the deed after it begins (meaning UNCERTAIN: fighting on).</summary>
    public byte DeedFlags;
    /// <summary>The flags byte <c>NetMsg_SPELL_</c> sends with a spell order (pc +0x275D); nothing in the game writes it, the save's value is kept.</summary>
    // orig: NetMsg_SPELL_ (network.c): its fifth word is the byte at pc +10077
    public byte SpellDeedFlags;
    /// <summary>The flags byte the special and bite deeds' messages send (pc +0x2760); nothing in the game writes it, the save's value is kept.</summary>
    // orig: NetMsg_VBITE_ (network.c): its fourth word is the low byte of the dword at pc +10080
    public byte SpecialDeedFlags;

    /// <summary>The member's own level (pc +0x118).</summary>
    public short Level;
    /// <summary>How many roles a member can have levels in.</summary>
    public const int RoleCount = 15;
    /// <summary>The level reached in each role (pc +0x279C), unsigned bytes.</summary>
    public byte[] RoleLevels { get; } = new byte[RoleCount];
    /// <summary>The quest flags (pc +7398), one byte per quest: 0, 1 begun, 2 its creature killed, or small counters.</summary>
    public byte[] QuestFlags { get; } = new byte[256];
    /// <summary>The weight the member can carry without a burden (pc +0xFA): <c>EncumberClass_</c> burdens a load above it.</summary>
    // orig: EncumberClass_ (pcinvent.c) reads +0xFA as the capacity
    // items part 2 renamed it (it was Load: the two names were swapped, the offsets right)
    public short Capacity;
    /// <summary>The weight carried (pc +0xFC): what <c>CarryLoad_</c> sums, written after every change of the items.</summary>
    // orig: CarryLoad_ (pccreate.c); its callers store the sum at +0xFC; items part 2 renamed it (it was LoadLimit)
    public short Carried;

    /// <summary>The player the member belongs to (pc +0): in a single-player game every record's is the local player's.</summary>
    public int Player;

    /// <summary>The most keywords a member's lexicon holds (pc +0x21AC, 720 words).</summary>
    public const int MostWords = 720;
    /// <summary>
    /// The member's lexicon: the keywords it has heard, by number in the lexicon (pc +0x21A8 the count, +0x21AC the words). A word below 0 is new:
    /// the talk shows it bold until the member picks it.
    /// </summary>
    // orig: _pc (d6glob.c); LocalAddKeysToPC_ (npc.c) adds to it, MarkLexiWord_ (d6spoke.c) marks a word seen
    public List<short> Words { get; } = [];
    /// <summary>The experience points (pc +0x110).</summary>
    public int Experience;
    /// <summary>The experience the next level takes (pc +0x114), stored by <c>CurrentPCLevel_</c>.</summary>
    public int NextLevelExperience;
    /// <summary>The ramp time (pc +0x12C), at least 500: how long a deed takes the member (<c>SetRampUp_</c>).</summary>
    public int RampTime;
    /// <summary>The dword at pc +0x2754: a level-up's sum of abilities and climbing practice (meaning UNCERTAIN: a stamina or movement rating).</summary>
    public int Stamina;
    /// <summary>The trainings taken at the guild since the last level, a bit per offer (pc +0x27BC); a new level clears them.</summary>
    public uint TrainingsTaken;
    /// <summary>
    /// Each guild's rank for the member (pc +0x2794: smith, mage, temple, pawn, dojo, then three bytes no shop reads, which the guildmasters' scripts and
    /// a new member's reset still reach), 0 not a member.
    /// </summary>
    // C: GMEvalExpr_'s GUILDRANK and GMExecuteCode_'s SETGUILDRANK take guilds 0 to 7; MakePCRecord_ clears all eight (memset 10132, 8)
    public byte[] GuildRanks { get; } = new byte[GuildRankBytes];
    /// <summary>The guild rank bytes the record keeps (pc +0x2794 to +0x279B).</summary>
    public const int GuildRankBytes = 8;
    /// <summary>The guilds with a shop (smith, mage, temple, pawn, dojo): the first five rank bytes.</summary>
    public const int ShopGuilds = 5;
    /// <summary>Already purchased guild specials at pc +0x27C8, one 32-bit mask per guild.</summary>
    public int[] GuildPurchases { get; } = new int[5];
    /// <summary>A signed byte per role (pc +0x27AB): below 0 the role is closed to change (meaning UNCERTAIN); its value scales the role's price.</summary>
    public sbyte[] RoleMarks { get; } = new sbyte[RoleCount];
    /// <summary>The word at pc +0x274C: below 0 no new role may be bought (meaning UNCERTAIN).</summary>
    public short RoleLock;

    /// <summary>The kinds of harm a resistance is kept for.</summary>
    public const int ResistanceCount = Fight.InventoryItem.ResistanceCount;
    /// <summary>The words of the spells known per school: one per spell level.</summary>
    public const int SpellWordsPerSchool = 7;
    /// <summary>The words of the spells known, +0x1EC to +0x297: level L of school s is word 7 * s + L (L from 1 to 7), so 6 schools of 7 and one more.</summary>
    // orig: SpellCount_ (pccreate.c) reads school 5's level 7 at word 42 (+0x294; items part 2's function test found the first port held 42 words)
    public const int SpellWords = 6 * SpellWordsPerSchool + 1;

    /// <summary>The gold carried (pc +0x108), kept equal to the gold items' sum by the rules that move gold.</summary>
    public int Gold;
    /// <summary>The alignment (pc +0xF2), 0 to 100: a third of the range per band of the item restrictions.</summary>
    public short Alignment;
    /// <summary>The word at pc +0x100: a hundredth of it lowers the parry rating (the body's weight; meaning UNCERTAIN).</summary>
    public short BodyWeight;
    /// <summary>The to-hit rating (pc +0x11C).</summary>
    public short HitRating;
    /// <summary>The parry rating (pc +0x120).</summary>
    public short ParryRating;
    /// <summary>The armour class (pc +0x122).</summary>
    public short ArmorClass;
    /// <summary>The shield rating (pc +0x124).</summary>
    public short ShieldRating;
    /// <summary>The armour class in hundredths (pc +0x128).</summary>
    public int ArmorClassFine;

    // the fields party creation writes that no ported rule read before (semantics/pc.csv; what is unknown there is named by its offset's use)
    /// <summary>How many bytes the name holds (pc +8), its terminating zero included.</summary>
    public const int NameBytes = 16;
    /// <summary>The name (pc +8), zero-terminated, as the text request edits it in place.</summary>
    public byte[] Name { get; } = new byte[NameBytes];
    /// <summary>The member's slot in the roster file (pc +4): <c>CreateChar_</c> sets it, <c>SavePC_</c> writes the record there.</summary>
    public int RosterSlot;
    /// <summary>The word after the alignment (pc +0xF4): creation sets it to 50 with the alignment (meaning UNCERTAIN).</summary>
    public short SecondAlignment;
    /// <summary>The age in years (pc +0x10C), as the sheet shows it.</summary>
    public int Age;
    /// <summary>The word after the level (pc +0x11A): -1 on a blank record, 0 on a new member (meaning UNCERTAIN).</summary>
    public short LevelMark;
    /// <summary>The model's picture number (pc +0x130), by race and sex (<c>SetPicture_</c>).</summary>
    public short ModelPicture;
    /// <summary>The portrait chosen (pc +0x132): the first likeness of the race and sex plus the one picked; <see cref="Portrait"/> is what the panels show.</summary>
    public short PortraitChoice;
    /// <summary>The likeness picked among those of the race and sex (pc +0x134), and the byte after it (+0x135; meaning UNCERTAIN).</summary>
    public byte Likeness, LikenessMark;
    /// <summary>The word at pc +0x274E: -1 on a blank record, 0 on a new member (meaning UNCERTAIN).</summary>
    public short RoleLock2;
    /// <summary>The dword at pc +0x2750: the height in inches times 1,024 times a constant (the model's scale; meaning UNCERTAIN).</summary>
    public int ModelScale;
    /// <summary>The byte at pc +0x1FD4 (meaning UNCERTAIN): bit 2 hangs the head item 317 on the member's model (<c>SetPCCostume_</c>).</summary>
    public byte HeadItemFlags;
    /// <summary>The byte at pc +0x275A: 1 on a blank record (meaning UNCERTAIN).</summary>
    public byte BlankMark;
    /// <summary>The town the member was made in (pc +0x2764).</summary>
    public int HomeTown;
    /// <summary>The dword at pc +0x2768: 0 on a new member (meaning UNCERTAIN).</summary>
    public int Dword2768;
    /// <summary>The member's account at the town hall's bank in gold (pc +0x27C0, <c>hallGold</c>).</summary>
    public int HallGold;

    /// <summary>The name as text: the bytes before the first zero.</summary>
    public string NameText
    {
        get
        {
            var end = Array.IndexOf(Name, (byte)0);
            return System.Text.Encoding.Latin1.GetString(Name, 0, end < 0 ? NameBytes : end);
        }
    }
    /// <summary>The resistances before worn items (pc +0x2E), percent.</summary>
    public short[] BaseResistances { get; } = new short[ResistanceCount];
    /// <summary>The resistances with worn items (pc +0x4E), 0 to 100.</summary>
    public short[] Resistances { get; } = new short[ResistanceCount];
    /// <summary>The spells known (pc +0x1EC): a bit per spell, 7 words per school.</summary>
    public uint[] SpellsKnown { get; } = new uint[SpellWords];
    /// <summary>The most hit points (pc +0xF8), as the sheet shows them.</summary>
    public short MaxHitPoints;

    /// <summary>The hit points (pc +0xF6), as the sheet keeps them; the guildmasters' scripts change them (additive).</summary>
    public short HitPoints;

    /// <summary>How many NPCs an attitude and a register are kept for.</summary>
    public const int NpcCount = 160, NpcRegisterCount = 192;

    /// <summary>The attitude of each NPC toward the member (pc +0x1DE6, a signed byte per NPC number), -100 to 100 (additive).</summary>
    public sbyte[] Attitudes { get; } = new sbyte[NpcCount];

    /// <summary>The member's group byte (pc +0x2758): an NPC talks to the members of one group together (additive).</summary>
    public byte Group;

    /// <summary>Which use list the use mode steps through (pc +0x275F, PCCH 10079): 0 the usable items, 1 every pack item (the use-all mode); the repeat buttons set it.</summary>
    public byte UseListKind;

    /// <summary>The record's offset of <see cref="UseListKind"/>.</summary>
    public const int UseListKindOffset = 0x275F;

    /// <summary>32 bits per NPC that the scripts set and test (pc +0x1EA8, a dword per register; guildmasters use 161 to 166) (additive).</summary>
    public uint[] NpcRegisters { get; } = new uint[NpcRegisterCount];
    /// <summary>The dword at pc +0x27E8: cleared while the member wears anything (meaning UNCERTAIN: how long it has gone bare).</summary>
    public int BareCounter;

    /// <summary>The 86 bytes before the pack (pc +0x242), inside the spells known, read as an item: a blow reads them as the ammunition when no ammunition slot is set (slot -1).</summary>
    public Fight.InventoryItem BeforeItems { get; } = new();

    /// <summary>The item in a slot, as the original reads it: slot -1 is the bytes before the items.</summary>
    // orig: ExecFight_ (combat.c); its reads of the ammunition slot's item (its hit bonus, heft, dice and parry too, not only its kind)
    public Fight.InventoryItem ItemAt(int slot) => slot == -1 ? BeforeItems : Items[slot];

    /// <summary>The kind of item in a slot, as the original reads it: slot -1 is the word before the items.</summary>
    // orig: ExecFight_ (combat.c); its read of the ammunition slot's item
    public short ItemIdAt(int slot) => ItemAt(slot).Id;

    /// <summary>An ability score.</summary>
    public short Score(Ability ability) => Abilities[(int)ability];

    /// <summary>Whether the member has a trait.</summary>
    // orig: HasPCTrait_ (pcskill.c); checked against the original; tests: WorldMoveOracleTests
    public bool HasTrait(Trait trait) => (TraitWords[(int)trait >> 5] & (1u << ((int)trait & 31))) != 0;

    /// <summary>
    /// A skill's level: the first takes 100 points, each further level half as many again as the one before (integer arithmetic, so 150, 225, 337, 505 ...),
    /// and the skill bonus trait adds two levels to a skill with any points.
    /// </summary>
    // orig: SkillLevel_ (pccreate.c); checked against the original; tests: WorldMoveOracleTests
    // C: the points are the signed word, read as the high half of the dword two bytes before it; the bonus asks for points that are not 0, so negative ones count
    public int SkillLevel(Skill skill)
    {
        int points = SkillPoints[(int)skill];
        var level = LevelFromPoints(points);
        return points != 0 && HasTrait(Trait.Enlightenment) ? level + SkillBonusLevels : level;
    }

    /// <summary>A skill's level from its points alone, without the bonus trait.</summary>
    // orig: XSkillLevel_ (pccreate.c); as the original behaves
    public int BaseSkillLevel(int skill) => LevelFromPoints(SkillPoints[skill]);

    // orig: XSkillLevel_ (pccreate.c); the loop SkillLevel_ repeats inline, checked against the original
    private static int LevelFromPoints(int points)
    {
        var level = 0;
        var step = FirstLevelPoints;
        if (points >= step)
        {
            do
            {
                points -= step;
                step = 3 * step / 2;
                level++;
            }
            while (points >= step);
        }
        return level;
    }
}

/// <summary>The party's six character records, by slot: a party member's slot is also its creature's slot, so slots 0 to 5 are the party.</summary>
// orig: _pc (d6glob.c); the array of six records
public sealed class Party
{
    /// <summary>How many slots the party has; creature slots below this are party members.</summary>
    public const int Size = 6;

    private readonly PartyMember?[] _members = new PartyMember?[Size];

    /// <summary>
    /// The three words a seventh record's traits would be (the globals after the six records, at record 6's +0x190): the trait tests accept slot 6, the first creature's, and read them.
    /// </summary>
    // orig: HasTrait_ (pcskill.c), OKHasTrait_ (pcskill.c); their test 0 <= mon <= 6 reads (meaning of the words UNCERTAIN)
    public uint[] WordsPastRecords { get; } = new uint[PartyMember.TraitWordCount];

    /// <summary>The record in a slot, or null when nothing has filled it.</summary>
    public PartyMember? this[int slot]
    {
        get => _members[slot];
        set => _members[slot] = value;
    }
}
