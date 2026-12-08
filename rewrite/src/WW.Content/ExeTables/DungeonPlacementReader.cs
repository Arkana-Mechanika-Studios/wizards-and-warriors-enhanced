using System.Text;

namespace WW.Content.ExeTables;

/// <summary>
/// Reads the dungeon placement list out of the code of <c>LoadSpokeSegment_</c>. The original has no table for it: each
/// <c>Terrain_BSPLoad_</c> call is compiled with its arguments as instruction operands (constants pushed on the stack or
/// loaded into registers, the level name copied from a string in the data segment). The reader follows the jump table
/// that selects the spoke, walks every path of each case with a small symbolic machine (registers and pushes that hold
/// constants), and records the arguments at every call. A path it cannot follow, or a constant it cannot know, is an
/// error, never a guess.
/// </summary>
// orig: LoadSpokeSegment_ (d6spoke.c), Terrain_BSPLoad_ (terrain.c)
public static class DungeonPlacementReader
{
    private const uint FunctionStart = 0x483038;
    private const int FunctionLength = 3348;
    private const uint SpokeJumpTable = 0x482FD0;
    private const int SpokeCount = 13;
    private const uint PlacementCall = 0x41454C;
    private const int StackArguments = 8;
    private const int MaxStepsPerSpoke = 5000;
    private const int MaxNameLength = 16;

    // register numbers in x86 encoding order
    private const int Eax = 0;
    private const int Ecx = 1;
    private const int Edx = 2;
    private const int Ebx = 3;
    private const int Esi = 6;
    private const int Edi = 7;

    /// <summary>The placements of all dungeon spokes in call order, spoke by spoke.</summary>
    public static IReadOnlyList<DungeonPlacement> Read(ExeImage exe)
    {
        var code = exe.Bytes(FunctionStart, FunctionLength).ToArray();
        var table = exe.ReaderAt(SpokeJumpTable, SpokeCount * 4);
        var placements = new List<DungeonPlacement>();
        var callSites = new HashSet<uint>();
        for (var spoke = 0; spoke < SpokeCount; spoke++)
        {
            placements.AddRange(WalkSpoke(exe, code, spoke, table.ReadUInt32(), callSites));
        }
        var allSites = CallSitesOfPlacementCall(code);
        if (!callSites.SetEquals(allSites))
        {
            throw new ContentFormatException(
                $"deep6.exe: {allSites.Count} placement calls in LoadSpokeSegment_ but the walk reached {callSites.Count}");
        }
        return placements;
    }

    private static List<DungeonPlacement> WalkSpoke(ExeImage exe, byte[] code, int spoke, uint entry, HashSet<uint> callSites)
    {
        var found = new List<DungeonPlacement>();
        var visited = new HashSet<uint>();
        var paths = new Stack<(uint Pc, Machine State)>();
        paths.Push((entry, new Machine()));
        var steps = 0;
        while (paths.Count > 0)
        {
            var (pc, machine) = paths.Pop();
            while (visited.Add(pc))
            {
                if (++steps > MaxStepsPerSpoke || pc < FunctionStart || pc >= FunctionStart + FunctionLength)
                {
                    throw new ContentFormatException($"deep6.exe: spoke {spoke} walk left LoadSpokeSegment_ at 0x{pc:X}");
                }
                var offset = (int)(pc - FunctionStart);
                var instruction = X86Subset.Decode(code.AsSpan(offset), pc);
                var next = pc + (uint)instruction.Length;
                if (instruction.Effect == X86Effect.Call && instruction.Target == PlacementCall)
                {
                    callSites.Add(pc);
                    found.Add(machine.PlacementAtCall(exe, spoke));
                }
                var finished = machine.Apply(instruction);
                if (finished)
                {
                    break;
                }
                if (instruction.Effect == X86Effect.Branch)
                {
                    paths.Push((instruction.Target, machine.Copy()));
                }
                pc = instruction.Effect == X86Effect.Jump ? instruction.Target : next;
            }
        }
        return found;
    }

    /// <summary>Every direct call to Terrain_BSPLoad_ in the function, found by decoding it linearly from its start.</summary>
    private static HashSet<uint> CallSitesOfPlacementCall(byte[] code)
    {
        var sites = new HashSet<uint>();
        var pc = FunctionStart;
        while (pc < FunctionStart + FunctionLength)
        {
            var instruction = X86Subset.Decode(code.AsSpan((int)(pc - FunctionStart)), pc);
            if (instruction.Effect == X86Effect.Call && instruction.Target == PlacementCall)
            {
                sites.Add(pc);
            }
            pc += (uint)instruction.Length;
        }
        return sites;
    }

    /// <summary>The registers and pushed words the walk knows; unknown values are null.</summary>
    // new: replaces nothing in the original; the walker's registers and stack, reduced to the constants it follows
    private sealed class Machine
    {
        private readonly int?[] _registers = new int?[8];
        private readonly List<int?> _pushed = [];
        private uint? _copySource; // where the latest string copy started reading: the level name

        public Machine Copy()
        {
            var copy = new Machine { _copySource = _copySource };
            Array.Copy(_registers, copy._registers, _registers.Length);
            copy._pushed.AddRange(_pushed);
            return copy;
        }

        /// <summary>Applies the instruction's effect; returns true when the path ends.</summary>
        public bool Apply(X86Instruction i)
        {
            switch (i.Effect)
            {
                case X86Effect.Clobbers:
                    _registers[i.Register & 7] = null;
                    break;
                case X86Effect.ClobbersAccumulator:
                    _registers[Eax] = null;
                    _registers[Edx] = null;
                    break;
                case X86Effect.PushConstant:
                    _pushed.Add(i.Value);
                    break;
                case X86Effect.PushRegister:
                    _pushed.Add(i.Register < 8 ? _registers[i.Register] : null);
                    break;
                case X86Effect.PopRegister:
                    _registers[i.Register] = _pushed.Count > 0 ? _pushed[^1] : null;
                    if (_pushed.Count > 0)
                    {
                        _pushed.RemoveAt(_pushed.Count - 1);
                    }
                    break;
                case X86Effect.LoadConstant:
                    _registers[i.Register] = i.Value;
                    _copySource = i.Register == Esi ? null : _copySource; // a new source address starts a new string copy
                    break;
                case X86Effect.CopyRegister:
                    _registers[i.Register] = _registers[i.Source];
                    break;
                case X86Effect.StringMove:
                    CopyString(i.Value);
                    break;
                case X86Effect.Call:
                    ForgetAfterCall();
                    break;
                case X86Effect.Stop:
                    return true;
            }
            return false;
        }

        /// <summary>Builds the placement from the registers and the eight pushed words at a Terrain_BSPLoad_ call.</summary>
        public DungeonPlacement PlacementAtCall(ExeImage exe, int spoke)
        {
            if (_pushed.Count < StackArguments || _copySource is not { } nameAddress)
            {
                throw new ContentFormatException($"deep6.exe: spoke {spoke}: a placement call without its arguments");
            }
            // Watcom passes the first four arguments in eax, edx, ebx, ecx and the rest on the stack, last argument pushed first
            var onStack = _pushed.TakeLast(StackArguments).Reverse().Select(v => Known(v, spoke)).ToArray();
            return new DungeonPlacement(
                Spoke: spoke,
                BspName: ReadName(exe, nameAddress, spoke),
                FootprintTileX: Known(_registers[Ebx], spoke),
                FootprintTileY: Known(_registers[Ecx], spoke),
                FootprintTilesWide: onStack[0],
                FootprintTilesHigh: onStack[1],
                ModelTileX: onStack[2],
                ModelHeightTiles: onStack[3],
                ModelTileY: onStack[4],
                BoundsOffsetX: onStack[5],
                BoundsOffsetY: onStack[6],
                Streamed: onStack[7] != 0);
        }

        private void CopyString(int size)
        {
            _copySource ??= (uint?)_registers[Esi];
            if (_registers[Esi] is { } source)
            {
                _registers[Esi] = source + size;
            }
            _registers[Edi] = null;
        }

        /// <summary>After a call the callee has taken its stack arguments and may have changed any register.</summary>
        private void ForgetAfterCall()
        {
            _pushed.Clear();
            Array.Clear(_registers);
            _copySource = null;
        }

        private static int Known(int? value, int spoke) =>
            value ?? throw new ContentFormatException($"deep6.exe: spoke {spoke}: a placement argument is not a constant");

        private static string ReadName(ExeImage exe, uint address, int spoke)
        {
            var bytes = exe.Bytes(address, MaxNameLength);
            var end = bytes.IndexOf((byte)0);
            var name = end > 0 ? Encoding.ASCII.GetString(bytes[..end]) : "";
            if (name.Length == 0 || !name.All(char.IsAsciiLetterOrDigit))
            {
                throw new ContentFormatException($"deep6.exe: spoke {spoke}: the level name at 0x{address:X} is not a file name");
            }
            return name;
        }
    }
}
