namespace WW.Core.Scripts;

/// <summary>
/// The program counter over the running script's byte code, which both dialogue machines share (<c>_code</c> and <c>_codex</c>: the NPCs' and the guildmasters'
/// loaders point the same globals at the script they load). Operands follow their opcode: bytes, and little-endian words.
/// </summary>
// orig: _code, _codex (npc.c)
// orig: ExecuteCode_, EvalExpr_ (npc.c), GMExecuteCode_ (guild.c); read and advanced by these
// C: reading past the code's end reads whatever follows it in the original; here it throws
public sealed class ScriptCursor
{
    /// <summary>The byte code being run (<c>_code</c>).</summary>
    public byte[] Code { get; set; } = [];

    /// <summary>The offset of the next byte to read (<c>_codex</c>).</summary>
    public int Pc { get; set; }

    /// <summary>The next byte, unsigned.</summary>
    public int Byte() => Code[Pc++];

    /// <summary>The next word, signed (<c>movsx</c>).</summary>
    public short Word()
    {
        var value = (short)(Code[Pc] | (Code[Pc + 1] << 8));
        Pc += 2;
        return value;
    }
}
