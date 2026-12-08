namespace WW.Core.Tests;

/// <summary>
/// A fight callee's record. Up to stream version 19 its seam number was 100 plus the callee's index (FightCalleesV19.g.cs); from version 20 it is
/// 100 followed by the index in 16 bits (FightCallees.g.cs), since the script machines' callees took the list past 156.
/// </summary>
// new: the reading of turnoracle.c's R_MSEAM for a fight callee
public sealed partial class WorldMoveOracleTests
{
    private sealed partial class Replay
    {
        /// <summary>The seam number marks a fight callee.</summary>
        private bool IsCalleeSeam(byte seam) => _in.Version >= 20 ? seam == FirstFightCallee : seam >= FirstFightCallee;

        /// <summary>The next record is a fight callee's.</summary>
        private bool AtFightCallee => _in.Peek == RecordMSeam && IsCalleeSeam(_in.Raw(_in.At + 1));

        /// <summary>The name of the fight callee whose record is next.</summary>
        private string CalleeNameAt() => CalleeName(_in.Raw(_in.At + 1), _in.Version >= 20 ? _in.Raw(_in.At + 2) | _in.Raw(_in.At + 3) << 8 : 0);

        /// <summary>A fight callee's name from its seam number and (version 20) its 16-bit index.</summary>
        private string CalleeName(byte seam, int index) => _in.Version >= 20 ? FightCallees.Names[index] : FightCalleesV19.Names[seam - FirstFightCallee];
    }
}
