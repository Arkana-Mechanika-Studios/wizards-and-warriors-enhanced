using WW.Content.Objects;

namespace WW.Content.Records;

/// <summary>Raw fields of records that have no property of their own yet, read where raw layouts belong.</summary>
// new: small readers that keep raw byte access out of the runner
public static class RecordFacts
{
    private const int SkillsAt = 76;

    /// <summary>A monster template's skill score (the 16 words copied to the creature at +0x1DC).</summary>
    // orig: InitMONSToMonster_ (monster.c); TPL_SKILLS, the template's word array at +76
    public static short SkillScore(this MonsterRecord record, int index) => BitConverter.ToInt16(record.RecordBytes.Span[(SkillsAt + (index * sizeof(short)))..]);

    /// <summary>A nav point's radius: bytes 32..35 of its record.</summary>
    // orig: LoadTerrainNavPnts_ (scenload.c); as the original behaves
    public static float NavRadius(this ObjectRecord r) => BitConverter.ToSingle([r.Parameter, r.Extra33, r.Extra34, r.Extra35]);

    /// <summary>A nav point's flags byte: byte 48 of its record, the first of the unparsed tail.</summary>
    // orig: LoadTerrainNavPnts_ (scenload.c); as the original behaves
    public static byte NavFlagsByte(this ObjectRecord r) => r.Unparsed.Span[0];
}
