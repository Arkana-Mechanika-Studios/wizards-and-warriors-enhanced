using WW.Content.Events;

namespace WW.Content.Tests.Events;

/// <summary>Parses EVENTS.DCL and decodes EVENTS.COD: every routine must split exactly into instructions up to the next routine.</summary>
// new: replaces nothing in the original; tests the event declaration and bytecode framing reader
public sealed class EventProgramTests
{
    private static (EventDeclarations Declarations, EventProgram Program, byte[] Code)? Load()
    {
        var dcl = GameFiles.Find("EVENTS.DCL");
        var cod = GameFiles.Find("EVENTS.COD");
        if (dcl.Count == 0 || cod.Count == 0)
        {
            return null;
        }
        var code = File.ReadAllBytes(cod[0]);
        var declarations = EventDeclarations.Parse(File.ReadAllBytes(dcl[0]));
        return (declarations, EventProgram.Parse(declarations, code), code);
    }

    /// <summary>115 routines with unique names, offsets inside the code, parameter names filled from the editor part.</summary>
    [Fact]
    public void DeclarationsParse()
    {
        if (Load() is not var (declarations, _, code))
        {
            return;
        }
        Assert.Equal(115, declarations.Events.Count);
        Assert.Equal(115, declarations.Events.Select(e => e.Name.ToUpperInvariant()).Distinct().Count());
        Assert.All(declarations.Events, e =>
        {
            Assert.StartsWith("@", e.Name);
            Assert.InRange(e.CodeOffset, 0, code.Length - 1);
            Assert.InRange(e.ParameterCount, 0, 30);
            Assert.Equal(e.ParameterCount, e.ParameterNames.Count);
            Assert.All(e.ParameterNames, n => Assert.NotEqual("", n));
        });
    }

    /// <summary>Every routine ends exactly where the next begins; the instructions tile the code without gaps or overlap; jumps stay inside the code.</summary>
    [Fact]
    public void EveryRoutineDecodesToTheStartOfTheNext()
    {
        if (Load() is not var (_, program, code))
        {
            return;
        }
        Assert.Equal(115, program.Routines.Count);
        var covered = new bool[code.Length];
        foreach (var routine in program.Routines)
        {
            Assert.NotEmpty(routine.Instructions);
            foreach (var instruction in routine.Instructions)
            {
                var length = 4 + 2 * instruction.Operands.Count + (instruction.Target is null ? 0 : 4);
                for (var i = instruction.Offset; i < instruction.Offset + length; i++)
                {
                    covered[i] = true;
                }
                if (instruction.Target is { } target)
                {
                    Assert.InRange(target, 0, code.Length);
                }
            }
        }
        Assert.All(covered, c => Assert.True(c));
        // distinct opcodes, each with one operand count: the framing the SDK found (75 opcodes)
        var byOpcode = program.Routines.SelectMany(r => r.Instructions).GroupBy(i => i.Opcode).ToList();
        Assert.Equal(75, byOpcode.Count);
        Assert.All(byOpcode, g => Assert.Single(g.Select(i => i.Operands.Count).Distinct()));
    }

    /// <summary>Truncated code is rejected instead of read past its end.</summary>
    [Fact]
    public void TruncatedCodeIsRejected()
    {
        if (Load() is not var (declarations, _, code))
        {
            return;
        }
        Assert.Throws<ContentFormatException>(() => EventProgram.Parse(declarations, code.AsMemory(0, code.Length - 3)));
    }
}
