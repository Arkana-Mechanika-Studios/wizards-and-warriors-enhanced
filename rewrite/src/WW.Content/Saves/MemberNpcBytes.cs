using System.Buffers.Binary;
using WW.Core.Characters;

namespace WW.Content.Saves;

/// <summary>
/// What a member's record keeps of the NPCs: each NPC number's attitude toward the member (a signed byte from pc +0x1DE6) and its 32
/// script bits (a dword per register from pc +0x1EA8). The walk reads them from the save; the replay lays them over the saved records, as the lexicon's.
/// </summary>
// orig: _pc (d6glob.c)
// orig: GMEvalExpr_ (guild.c), ExecuteCode_ (npc.c)
// the record's attitudes (read by GMEvalExpr_) and registers (written by ExecuteCode_)
public static class MemberNpcBytes
{
    private const int AttitudesAt = 0x1DE6, RegistersAt = 0x1EA8;

    /// <summary>The record is long enough to hold both.</summary>
    public static bool Holds(int recordLength) => recordLength >= RegistersAt + sizeof(uint) * PartyMember.NpcRegisterCount;

    /// <summary>Reads the attitudes and the registers into the member.</summary>
    public static void Read(ReadOnlySpan<byte> record, PartyMember member)
    {
        for (var i = 0; i < PartyMember.NpcCount; i++)
        {
            member.Attitudes[i] = unchecked((sbyte)record[AttitudesAt + i]);
        }
        for (var i = 0; i < PartyMember.NpcRegisterCount; i++)
        {
            member.NpcRegisters[i] = BinaryPrimitives.ReadUInt32LittleEndian(record[(RegistersAt + sizeof(uint) * i)..]);
        }
    }

    /// <summary>Writes the member's attitudes and registers over a record.</summary>
    public static void Write(PartyMember member, Span<byte> record)
    {
        for (var i = 0; i < PartyMember.NpcCount; i++)
        {
            record[AttitudesAt + i] = unchecked((byte)member.Attitudes[i]);
        }
        for (var i = 0; i < PartyMember.NpcRegisterCount; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(record[(RegistersAt + sizeof(uint) * i)..], member.NpcRegisters[i]);
        }
    }
}
