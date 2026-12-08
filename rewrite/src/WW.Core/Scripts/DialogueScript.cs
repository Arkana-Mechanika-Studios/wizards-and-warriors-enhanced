namespace WW.Core.Scripts;

/// <summary>
/// A table of a script's strings: what an NPC or guildmaster says and offers, or the keywords its talk is as the original behaves against. Each string is kept as the file's
/// bytes (Latin-1, without its terminating zero), because the machines compare them byte by byte.
/// </summary>
// orig: NPCLoadCode_ (npc.c), GMLoadCode_ (guild.c)
// the tables they load (u32 count, u32 offsets from the table's start), as the original behaves
public sealed class ScriptStrings(IReadOnlyList<byte[]> strings)
{
    /// <summary>No strings.</summary>
    public static ScriptStrings Empty { get; } = new([]);

    /// <summary>The number of strings (the table's first word: <c>cstrx</c>, <c>rspcstrx</c>).</summary>
    public int Count => strings.Count;

    /// <summary>A string's bytes.</summary>
    public byte[] this[int index] => strings[index];
}

/// <summary>One NPC's or guildmaster's script: its byte code, its strings and its keywords (or, for a guildmaster, its response table's bytes).</summary>
// orig: NPCLoadCode_ (npc.c); the NPC record's three blocks at +0xB0, +0xB4 and +0xB8
// orig: GMLoadCode_ (guild.c); the GM record's three blocks at +0x60, +0x64 and +0x68
public sealed record DialogueScript(byte[] Code, ScriptStrings Strings, ScriptStrings Keywords);
