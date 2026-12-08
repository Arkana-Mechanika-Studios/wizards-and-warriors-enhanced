using System.Buffers.Binary;

namespace WW.Content.Records;

/// <summary>
/// The fight's fields of a monster template (a D6MONS.DAT record as the game loads it), read at the offsets the fight's code uses: the scores and resistances
/// <c>InitMONSToMonster_</c> copies into the creature, the experience it is worth, and the type fields the blows read.
/// </summary>
// orig: InitMONSToMonster_ (monster.c)
// its copies from the template (+0x2C 16 bytes, +0x4C 32 bytes, +0x9C), as the original behaves; the type fields of fight-history.md (stream version 17)
public static class MonsterFightFields
{
    /// <summary>How many scores and resistances the template holds.</summary>
    public const int ScoreCount = 8, ResistanceCount = 16;

    private const int ScoresAt = 0x2C, ResistancesAt = 0x4C, ExperienceAt = 0x9C;
    private const int LevelAt = 0x6C, SizeAt = 0x8E, BloodAt = 0x82, TreasureAt = 0xA8, SkillAt = 0x80, BowDelayAt = 0x12C;

    /// <summary>The eight scores (+0x2C), strength first.</summary>
    public static short[] Scores(MonsterRecord r) => Shorts(r, ScoresAt, ScoreCount);

    /// <summary>The sixteen resistances (+0x4C).</summary>
    public static short[] Resistances(MonsterRecord r) => Shorts(r, ResistancesAt, ResistanceCount);

    /// <summary>The experience it is worth (+0x9C), before the difficulty scales it.</summary>
    public static int Experience(MonsterRecord r) => Int(r, ExperienceAt);

    /// <summary>The type's level (+0x6C).</summary>
    public static int Level(MonsterRecord r) => Int(r, LevelAt);

    /// <summary>The type's size (+0x8E).</summary>
    public static short Size(MonsterRecord r) => Short(r, SizeAt);

    /// <summary>The type's blood (+0x82).</summary>
    public static short Blood(MonsterRecord r) => Short(r, BloodAt);

    /// <summary>The type's treasure word (+0xA8) as the file has it. UNCERTAIN: the loaded record may hold a pointer there; the fight only hands it to a seam.</summary>
    public static int Treasure(MonsterRecord r) => Int(r, TreasureAt);

    /// <summary>The type's fighting skill (+0x80).</summary>
    public static short Skill(MonsterRecord r) => Short(r, SkillAt);

    /// <summary>The frames after the bow animation begins before the arrow is in hand (+0x12C).</summary>
    public static int BowDelay(MonsterRecord r) => Int(r, BowDelayAt);

    private static short Short(MonsterRecord r, int at) => BinaryPrimitives.ReadInt16LittleEndian(r.RecordBytes.Span[at..]);

    private static int Int(MonsterRecord r, int at) => BinaryPrimitives.ReadInt32LittleEndian(r.RecordBytes.Span[at..]);

    private static short[] Shorts(MonsterRecord r, int at, int count)
    {
        var values = new short[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = Short(r, at + 2 * i);
        }
        return values;
    }
}
