namespace WW.Content.ExeTables;

/// <summary>What one decoded instruction does to the few things the placement walker follows.</summary>
// new: replaces nothing in the original; support for reading constants out of the EXE's code (see DungeonPlacementReader)
internal enum X86Effect
{
    /// <summary>Nothing the walker tracks (compares, stores to memory, nops).</summary>
    None,

    /// <summary>Register <see cref="X86Instruction.Register"/> now holds an unknown value.</summary>
    Clobbers,

    /// <summary>Registers eax and edx now hold unknown values (multiply, divide, sign extension).</summary>
    ClobbersAccumulator,

    /// <summary>Pushes the constant <see cref="X86Instruction.Value"/>.</summary>
    PushConstant,

    /// <summary>Pushes the register (value unknown to the walker unless it holds a constant).</summary>
    PushRegister,

    /// <summary>Pops into the register.</summary>
    PopRegister,

    /// <summary>Loads the constant <see cref="X86Instruction.Value"/> into the register.</summary>
    LoadConstant,

    /// <summary>Copies register <see cref="X86Instruction.Source"/> into <see cref="X86Instruction.Register"/>.</summary>
    CopyRegister,

    /// <summary>Copies bytes from [esi] to [edi] and advances both by <see cref="X86Instruction.Value"/>.</summary>
    StringMove,

    /// <summary>Calls <see cref="X86Instruction.Target"/> (relative call).</summary>
    Call,

    /// <summary>Unconditional jump to <see cref="X86Instruction.Target"/>.</summary>
    Jump,

    /// <summary>Conditional jump: continues at the next instruction or at <see cref="X86Instruction.Target"/>.</summary>
    Branch,

    /// <summary>Return or indirect jump: the walk of this path ends.</summary>
    Stop,
}

/// <summary>One decoded instruction: its length and effect.</summary>
// new: replaces nothing in the original; see X86Subset
internal readonly record struct X86Instruction(int Length, X86Effect Effect, int Register = 0, int Source = 0, int Value = 0, uint Target = 0);

/// <summary>
/// A length decoder for the 32-bit x86 instructions found in one Watcom-compiled function (LoadSpokeSegment_), with just
/// enough meaning to follow constants through registers and pushes. An opcode outside that set raises
/// <see cref="ContentFormatException"/> naming its address, so a different build can never be misread silently.
/// </summary>
// new: replaces nothing in the original; the placement arguments exist only as instruction operands in the EXE
internal static class X86Subset
{
    private const byte OperandSizePrefix = 0x66;
    private const byte CodeSegmentPrefix = 0x2E;
    private const byte RepeatPrefix = 0xF3;

    /// <summary>Decodes the instruction at <paramref name="code"/>[0..], which sits at virtual address <paramref name="address"/>.</summary>
    public static X86Instruction Decode(ReadOnlySpan<byte> code, uint address)
    {
        var at = 0;
        var wide = true; // 32-bit operands unless the 0x66 prefix says 16
        while (code[at] is OperandSizePrefix or CodeSegmentPrefix or RepeatPrefix)
        {
            wide &= code[at] != OperandSizePrefix;
            at++;
        }
        var op = code[at++];
        var immediate = wide ? 4 : 2;
        switch (op)
        {
            case >= 0x50 and <= 0x57:
                return new(at, X86Effect.PushRegister, op - 0x50);
            case >= 0x58 and <= 0x5F:
                return new(at, X86Effect.PopRegister, op - 0x58);
            case 0x6A:
                return new(at + 1, X86Effect.PushConstant, Value: (sbyte)code[at]);
            case 0x68:
                return new(at + immediate, X86Effect.PushConstant, Value: ReadImmediate(code[at..], immediate));
            case >= 0xB8 and <= 0xBF:
                return new(at + immediate, X86Effect.LoadConstant, op - 0xB8, Value: ReadImmediate(code[at..], immediate));
            case >= 0xB0 and <= 0xB7:
                return new(at + 1, X86Effect.Clobbers, (op - 0xB0) & 3); // mov r8, imm8 changes part of a register
            case 0xA4 or 0xA5:
                return new(at, X86Effect.StringMove, Value: op == 0xA4 ? 1 : wide ? 4 : 2);
            case 0xE8:
                return new(at + 4, X86Effect.Call, Target: Relative(code[at..], address, at + 4));
            case 0xE9:
                return new(at + 4, X86Effect.Jump, Target: Relative(code[at..], address, at + 4));
            case 0xEB:
                return new(at + 1, X86Effect.Jump, Target: address + (uint)(at + 1) + (uint)(sbyte)code[at]);
            case >= 0x70 and <= 0x7F:
                return new(at + 1, X86Effect.Branch, Target: address + (uint)(at + 1) + (uint)(sbyte)code[at]);
            case 0xC3:
                return new(at, X86Effect.Stop);
            case 0x90 or 0xC9:
                return new(at, X86Effect.None);
            case 0x99:
                return new(at, X86Effect.ClobbersAccumulator);
            case >= 0x40 and <= 0x4F:
                return new(at, X86Effect.Clobbers, op & 7);
            case >= 0xA0 and <= 0xA3:
                return new(at + 4, op == 0xA1 || op == 0xA0 ? X86Effect.Clobbers : X86Effect.None);
            case 0x0F:
                return DecodeTwoByte(code, at, address);
            default:
                return DecodeWithModRm(code, at, op, immediate, address);
        }
    }

    private static X86Instruction DecodeTwoByte(ReadOnlySpan<byte> code, int at, uint address)
    {
        var op = code[at++];
        if (op is >= 0x80 and <= 0x8F)
        {
            return new(at + 4, X86Effect.Branch, Target: Relative(code[at..], address, at + 4));
        }
        if (op is 0xB6 or 0xB7 or 0xBE or 0xBF or 0xAF)
        {
            var length = ModRmLength(code, at);
            return new(at + length, X86Effect.Clobbers, (code[at] >> 3) & 7);
        }
        throw Unsupported(address, 0x0F00 | op);
    }

    /// <summary>The opcodes with a ModRM byte: moves, arithmetic, compares, lea, the 0x80/0x81/0x83 group, 0xC6/0xC7, 0xF6/0xF7, 0xFF.</summary>
    private static X86Instruction DecodeWithModRm(ReadOnlySpan<byte> code, int at, byte op, int immediate, uint address)
    {
        var modrm = code[at];
        var mod = modrm >> 6;
        var reg = (modrm >> 3) & 7;
        var rm = modrm & 7;
        var length = at + ModRmLength(code, at);
        var byteOp = op is 0x88 or 0x8A or 0xC6 or 0x80 or 0xF6 or 0x84 or 0x00 or 0x02 or 0x08 or 0x0A or 0x20 or 0x22 or 0x28 or 0x2A or 0x30 or 0x32 or 0x38 or 0x3A;
        X86Instruction Writes(int register) => new(length, X86Effect.Clobbers, byteOp ? register & 3 : register);
        switch (op)
        {
            case 0x89 or 0x8B when mod == 3:
                return op == 0x89
                    ? new(length, X86Effect.CopyRegister, rm, reg)
                    : new(length, X86Effect.CopyRegister, reg, rm);
            case 0x31 or 0x33 when mod == 3 && reg == rm:
                return new(length, X86Effect.LoadConstant, reg, Value: 0);
            case 0x8D or 0x8B or 0x8A or 0x03 or 0x2B or 0x33 or 0x23 or 0x0B or 0x02 or 0x2A or 0x22 or 0x0A or 0x32:
                return Writes(reg);
            case 0x89 or 0x88 or 0x01 or 0x29 or 0x31 or 0x21 or 0x09 or 0x00 or 0x28 or 0x20 or 0x08 or 0x30:
                return mod == 3 ? Writes(rm) : new(length, X86Effect.None);
            case 0x39 or 0x3B or 0x38 or 0x3A or 0x85 or 0x84:
                return new(length, X86Effect.None);
            case 0xC7:
                return new(length + immediate, mod == 3 ? X86Effect.Clobbers : X86Effect.None, rm);
            case 0xC6:
                return new(length + 1, mod == 3 ? X86Effect.Clobbers : X86Effect.None, rm & 3);
            case 0x80 or 0x83:
                return new(length + 1, mod == 3 && reg != 7 ? X86Effect.Clobbers : X86Effect.None, byteOp ? rm & 3 : rm);
            case 0x81:
                return new(length + immediate, mod == 3 && reg != 7 ? X86Effect.Clobbers : X86Effect.None, rm);
            case 0xF6 or 0xF7 when reg == 0:
                return new(length + (op == 0xF6 ? 1 : immediate), X86Effect.None);
            case 0xF7 when reg >= 4:
                return new(length, X86Effect.ClobbersAccumulator);
            case 0xF7:
                return mod == 3 ? new(length, X86Effect.Clobbers, rm) : new(length, X86Effect.None);
            case 0xFF when reg == 4:
                return new(length, X86Effect.Stop); // jmp [table + index*4]: ends the path
            case 0xFF when reg == 2:
                return new(length, X86Effect.Clobbers, 0); // indirect call: the result lands in eax
            case 0xFF when reg == 6:
                return new(length, X86Effect.PushRegister, 8); // push of a memory operand: value unknown
            case 0xFF:
                return mod == 3 ? new(length, X86Effect.Clobbers, rm) : new(length, X86Effect.None);
            default:
                throw Unsupported(address, op);
        }
    }

    private static int ModRmLength(ReadOnlySpan<byte> code, int at)
    {
        var modrm = code[at];
        var mod = modrm >> 6;
        var rm = modrm & 7;
        var length = 1;
        if (mod != 3 && rm == 4)
        {
            length += code[at + 1] is { } sib && mod == 0 && (sib & 7) == 5 ? 5 : 1;
        }
        if (mod == 0 && rm == 5)
        {
            length += 4;
        }
        else if (mod == 1)
        {
            length += 1;
        }
        else if (mod == 2)
        {
            length += 4;
        }
        return length;
    }

    private static int ReadImmediate(ReadOnlySpan<byte> code, int size) =>
        size == 4 ? BitConverter.ToInt32(code) : (short)BitConverter.ToUInt16(code);

    private static uint Relative(ReadOnlySpan<byte> code, uint address, int instructionLength) =>
        address + (uint)instructionLength + (uint)BitConverter.ToInt32(code);

    private static ContentFormatException Unsupported(uint address, int op) =>
        new($"deep6.exe: instruction 0x{op:X} at 0x{address:X} is outside the subset the placement reader understands");
}
