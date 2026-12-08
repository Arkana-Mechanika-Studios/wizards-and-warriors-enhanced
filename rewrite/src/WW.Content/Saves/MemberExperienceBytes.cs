using System.Buffers.Binary;
using WW.Core.Characters;

namespace WW.Content.Saves;

/// <summary>
/// A member's experience and the next level's (pc +0x110, +0x114): the walk reads them from the save (the sheet's level-up ball) and
/// pays the owed experience into the first (<c>AwardExp_</c>); the replay lays both over the saved records, as the lexicon's.
/// </summary>
// orig: _pc (d6glob.c); +0x110 written by AwardExp_ (monster.c), +0x114 read with it by the sheet's level-up test
public static class MemberExperienceBytes
{
    private const int ExperienceAt = 0x110, NextLevelAt = 0x114;

    /// <summary>Writes the member's experience and the next level's over a record.</summary>
    public static void Write(PartyMember member, Span<byte> record)
    {
        BinaryPrimitives.WriteInt32LittleEndian(record[ExperienceAt..], member.Experience);
        BinaryPrimitives.WriteInt32LittleEndian(record[NextLevelAt..], member.NextLevelExperience);
    }
}
