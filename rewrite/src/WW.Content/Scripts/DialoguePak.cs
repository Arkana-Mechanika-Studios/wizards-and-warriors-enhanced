using System.Buffers.Binary;
using WW.Core.Scripts;

namespace WW.Content.Scripts;

/// <summary>
/// The dialogue files: <c>NPCDATA.PAK</c> (the NPCs' scripts) and <c>GMDATA.PAK</c> (the guildmasters'). Each starts with a fixed directory of
/// (offset, size) pairs; a script is three of its slots: the byte code, the strings and the keywords (for a guildmaster: the responses).
/// </summary>
// orig: LoadNpcPakHead_, ReadNpcPakFile_, NPCLoadCode_ (npc.c)
// orig: LoadGmPakHead_, ReadGmPakFile_, GMLoadCode_ (guild.c)
// as the original behaves
public static class DialoguePak
{
    /// <summary>The NPCs' file.</summary>
    public const string NpcFile = "NPCDATA.PAK";

    /// <summary>The guildmasters' file.</summary>
    public const string GuildFile = "GMDATA.PAK";

    /// <summary>The NPCs' directory: 481 slots (0xF08 bytes read): the lexicon, then 160 codes, 160 string tables and 160 keyword tables.</summary>
    public const int NpcSlots = 481, Npcs = 160;

    /// <summary>The guildmasters' directory: 97 slots (0x308 bytes read): the lexicon, then 32 codes, 32 string tables and 32 response tables.</summary>
    public const int GuildSlots = 97, Guildmasters = 32;

    /// <summary>The slots of a file: each slot's bytes (empty when its size is 0).</summary>
    // orig: LoadNpcPakHead_ (npc.c), LoadGmPakHead_ (guild.c)
    // the directory read whole (fread of slots × 8 bytes), then each slot by fseek and fread
    public static IReadOnlyList<byte[]> Slots(ReadOnlyMemory<byte> file, int slots, string name)
    {
        var r = new ByteReader(file, name);
        if (file.Length < slots * 8)
        {
            throw r.Fail($"shorter than its directory of {slots} slots");
        }
        var found = new byte[slots][];
        for (var i = 0; i < slots; i++)
        {
            var offset = r.ReadUInt32();
            var size = r.ReadUInt32();
            if (size == 0)
            {
                found[i] = [];
                continue;
            }
            if (offset + (ulong)size > (ulong)file.Length)
            {
                throw r.Fail($"slot {i} at {offset}+{size} outside the file");
            }
            found[i] = file.Slice((int)offset, (int)size).ToArray();
        }
        return found;
    }

    /// <summary>NPC <paramref name="npc"/>'s script: code (slot 1 + n), strings (161 + n), keywords (321 + n).</summary>
    // orig: NPCLoadCode_ (npc.c); ReadNpcPakFile_'s kinds 1, 2, 3
    public static DialogueScript Npc(IReadOnlyList<byte[]> slots, int npc) =>
        new(slots[1 + npc], ReadStrings(slots[1 + Npcs + npc], NpcFile), ReadStrings(slots[1 + 2 * Npcs + npc], NpcFile));

    /// <summary>Guildmaster <paramref name="gm"/>'s script: code (slot 1 + n), strings (33 + n); its responses (65 + n) are kept as keywords' bytes, unread.</summary>
    // orig: GMLoadCode_ (guild.c); ReadGmPakFile_'s kinds 1, 2, 3
    // The response table is read only by GMFindResponse_, for the talk the game never sends (SDK npc.md)
    public static DialogueScript Guildmaster(IReadOnlyList<byte[]> slots, int gm) =>
        new(slots[1 + gm], ReadStrings(slots[1 + Guildmasters + gm], GuildFile), new ScriptStrings([slots[1 + 2 * Guildmasters + gm]]));

    /// <summary>A string table: a count, the offsets (from the table's start), and zero-terminated strings. An empty slot is an empty table.</summary>
    // orig: NPCLoadCode_ (npc.c); the table's first word becomes cstrx, the machine reads string i at table + offset[i]
    public static ScriptStrings ReadStrings(byte[] table, string name)
    {
        if (table.Length == 0)
        {
            return ScriptStrings.Empty;
        }
        var r = new ByteReader(table, name);
        var count = r.ReadInt32();
        if (count < 0 || 4 + 4L * count > table.Length)
        {
            throw r.Fail($"string count {count} does not fit the table");
        }
        var strings = new byte[count][];
        for (var i = 0; i < count; i++)
        {
            var at = BinaryPrimitives.ReadInt32LittleEndian(table.AsSpan(4 + 4 * i));
            var end = at < 0 || at >= table.Length ? -1 : Array.IndexOf(table, (byte)0, at);
            if (end < 0)
            {
                throw r.Fail($"string {i} at {at} has no end inside the table");
            }
            strings[i] = table[at..end];
        }
        return new ScriptStrings(strings);
    }
}
