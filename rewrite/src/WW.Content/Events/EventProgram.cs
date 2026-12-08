namespace WW.Content.Events;

/// <summary>One decoded instruction of an event routine. Only the framing is decoded here; what each opcode does is the rules layer's business.</summary>
/// <param name="Offset">Position of the instruction in EVENTS.COD.</param>
/// <param name="Opcode">Operation number (1..0x56); the queued bit is split off into <paramref name="Queued"/>.</param>
/// <param name="Queued">True for operations that run over time and resume at <paramref name="Target"/> when done.</param>
/// <param name="Operands">Indices into the trigger's parameter list (the value is read from that parameter).</param>
/// <param name="Target">Absolute code offset for jumps and queued operations; null for the others.</param>
// orig: ExecuteEventCode_ (events.c), ProcessEventQueue_ (events.c)
public sealed record EventInstruction(int Offset, int Opcode, bool Queued, IReadOnlyList<short> Operands, int? Target);

/// <summary>One routine of EVENTS.COD with its declaration.</summary>
/// <param name="Declaration">Name, parameters and start offset.</param>
/// <param name="Instructions">The routine's instructions up to the start of the next routine (or the end of the code).</param>
// orig: ExecuteEventCode_ (events.c)
public sealed record EventRoutine(EventDeclaration Declaration, IReadOnlyList<EventInstruction> Instructions);

/// <summary>EVENTS.COD decoded against EVENTS.DCL: every declared routine split into instructions.</summary>
/// <param name="Routines">One routine per declaration, in declaration order.</param>
// orig: ExecuteEventCode_ (events.c), ProcessEventQueue_ (events.c)
public sealed record EventProgram(IReadOnlyList<EventRoutine> Routines)
{
    private const int HeaderSize = 4; // u16 opcode + i16 operand count
    private const ushort QueuedBit = 0x8000;

    /// <summary>
    /// Decodes <paramref name="code"/> routine by routine. A routine runs from its declared offset to the next larger declared
    /// offset (or the end of the code) and must be covered by whole instructions, otherwise <see cref="ContentFormatException"/>.
    /// </summary>
    public static EventProgram Parse(EventDeclarations declarations, ReadOnlyMemory<byte> code)
    {
        var starts = declarations.Events.Select(e => e.CodeOffset).Distinct().Order().ToList();
        var routines = new List<EventRoutine>();
        foreach (var declaration in declarations.Events)
        {
            var next = starts.Where(s => s > declaration.CodeOffset).DefaultIfEmpty(code.Length).First();
            routines.Add(new EventRoutine(declaration, DecodeRange(code, declaration.Name, declaration.CodeOffset, next)));
        }
        return new EventProgram(routines);
    }

    private static List<EventInstruction> DecodeRange(ReadOnlyMemory<byte> code, string name, int start, int end)
    {
        var r = new ByteReader(code, $"EVENTS.COD routine {name}");
        if (start < 0 || end > code.Length || start > end)
        {
            throw r.Fail($"routine range {start}..{end} lies outside the code ({code.Length} bytes)");
        }
        r.Seek(start);
        var list = new List<EventInstruction>();
        while (r.Position < end)
        {
            var offset = r.Position;
            var word = r.ReadUInt16();
            var count = r.ReadInt16();
            if (count < 0 || r.Position + 2 * count > end)
            {
                throw r.Fail($"instruction at {offset} has {count} operands and does not fit its routine");
            }
            var queued = (word & QueuedBit) != 0;
            var opcode = word & ~QueuedBit;
            var operands = new short[count];
            for (var i = 0; i < count; i++)
            {
                operands[i] = r.ReadInt16();
            }
            int? target = null;
            if (queued || HasJumpTarget(opcode))
            {
                if (r.Position + 4 > end)
                {
                    throw r.Fail($"instruction at {offset} lacks its 4-byte target");
                }
                target = r.ReadInt32();
            }
            list.Add(new EventInstruction(offset, opcode, queued, operands, target));
        }
        return list;
    }

    /// <summary>Operations that carry an absolute target after their operands (jumps and the time-consuming operations).</summary>
    private static bool HasJumpTarget(int opcode) =>
        opcode is 0x03 or 0x04 or 0x05 or 0x06 or 0x07 or 0x1E or 0x23 or 0x24 or 0x2B or 0x2C or 0x2F or 0x32 or 0x33 or 0x3C
            or 0x43 or 0x51 or 0x55;
}
