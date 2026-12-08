using System.Text;

namespace WW.Content.Events;

/// <summary>One event routine as declared in EVENTS.DCL: its name, where its code starts and what its parameters are called.</summary>
/// <param name="Name">Routine name such as "@OPENWCLOSE" (triggers refer to it case-insensitively).</param>
/// <param name="CodeOffset">Start of the routine in EVENTS.COD.</param>
/// <param name="ParameterNames">Names of the parameters in order (empty strings when the editor part of the file is absent).</param>
/// <param name="ParameterCount">How many parameters the routine takes (the game copies this into each trigger).</param>
/// <param name="Description">One-line description from the editor part; empty when absent.</param>
// orig: LoadEventDCL_ (events.c), FindEventAddress_ (events.c)
public sealed record EventDeclaration(string Name, int CodeOffset, int ParameterCount, IReadOnlyList<string> ParameterNames, string Description);

/// <summary>The declarations file EVENTS.DCL: a game part (offsets, names, parameter counts) and an editor part (descriptions, parameter names).</summary>
/// <param name="Events">The declared routines in file order; a trigger's event index is its position here.</param>
// orig: LoadEventDCL_ (events.c)
public sealed record EventDeclarations(IReadOnlyList<EventDeclaration> Events)
{
    private const int Capacity = 1024;
    private const int NameSize = 42;
    private const int ParameterNameCapacity = 2048;

    /// <summary>Parses the file. A file that stops after the game part is accepted; the editor part, when present, must be complete.</summary>
    public static EventDeclarations Parse(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, "EVENTS.DCL");
        var count = r.ReadInt32();
        if (count < 0 || count > Capacity)
        {
            throw r.Fail($"{count} declared events (at most {Capacity})");
        }
        var codeOffsets = Records.FixedRecordFile.ReadInt32s(r, Capacity);
        var names = new string[Capacity];
        for (var i = 0; i < Capacity; i++)
        {
            names[i] = r.ReadFixedString(NameSize);
        }
        var firstParameter = Records.FixedRecordFile.ReadInt32s(r, Capacity);
        var parameterCounts = Records.FixedRecordFile.ReadInt32s(r, Capacity);
        var hasEditorPart = r.Remaining > 0;
        var descriptions = new string[Capacity];
        var parameterNames = new string[ParameterNameCapacity];
        if (hasEditorPart)
        {
            ReadEditorPart(r, descriptions, parameterNames);
        }
        var events = new EventDeclaration[count];
        for (var i = 0; i < count; i++)
        {
            var parameters = new string[parameterCounts[i]];
            for (var p = 0; p < parameters.Length; p++)
            {
                var index = firstParameter[i] + p;
                parameters[p] = index >= 0 && index < ParameterNameCapacity ? parameterNames[index] ?? "" : "";
            }
            events[i] = new EventDeclaration(names[i], codeOffsets[i], parameterCounts[i], parameters, descriptions[i] ?? "");
        }
        return new EventDeclarations(events);
    }

    /// <summary>Reads description offsets plus pool, then the parameter-name table (the editor part).</summary>
    private static void ReadEditorPart(ByteReader r, string[] descriptions, string[] parameterNames)
    {
        var offsets = Records.FixedRecordFile.ReadInt32s(r, Capacity);
        var poolSize = r.ReadInt32();
        if (poolSize < 0 || poolSize > r.Remaining)
        {
            throw r.Fail($"description pool of {poolSize} bytes runs past the end");
        }
        var pool = r.Take(poolSize);
        for (var i = 0; i < Capacity; i++)
        {
            var at = offsets[i];
            if (at < 0 || at >= pool.Length)
            {
                continue; // no description for this routine
            }
            var rest = pool[at..];
            var end = rest.IndexOf((byte)0);
            descriptions[i] = Encoding.ASCII.GetString(end < 0 ? rest : rest[..end]);
        }
        var used = r.ReadInt32();
        if (used < 0 || used > ParameterNameCapacity)
        {
            throw r.Fail($"{used} parameter names (at most {ParameterNameCapacity})");
        }
        for (var i = 0; i < ParameterNameCapacity; i++)
        {
            parameterNames[i] = r.ReadFixedString(NameSize);
        }
        if (r.Remaining != 0)
        {
            throw r.Fail($"{r.Remaining} bytes after the editor part");
        }
    }
}
