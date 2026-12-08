namespace WW.Core.Tests;

/// <summary>Counts a comparison of the original with the C#: exact, near, wrong; a NaN meeting a NaN is counted apart. Keeps the first differences to show.</summary>
internal sealed class Tally
{
    public long Cases, Floats, Exact, NaNs, Near, WrongFloats, WrongIntegers, Over1024;
    public long Different => Near + WrongFloats + WrongIntegers;
    public List<string> First { get; } = [];

    public void Note(string what)
    {
        if (First.Count < 20)
        {
            First.Add(what);
        }
    }

    public void Integer(long theirs, long mine, string what)
    {
        if (theirs != mine)
        {
            WrongIntegers++;
            Note($"{what}: original {theirs}, C# {mine}");
        }
    }

    public void Float(uint theirs, uint mine, string what)
    {
        Floats++;
        if (theirs == mine)
        {
            Exact++;
            return;
        }
        var a = BitConverter.UInt32BitsToSingle(theirs);
        var b = BitConverter.UInt32BitsToSingle(mine);
        if (float.IsNaN(a) && float.IsNaN(b))
        {
            NaNs++;
            return;
        }
        var ulps = float.IsNaN(a) || float.IsNaN(b) ? long.MaxValue : Math.Abs(Ordered(theirs) - Ordered(mine));
        if (ulps <= 2)
        {
            Near++;
        }
        else
        {
            WrongFloats++;
        }
        Note($"{what}: original {theirs:X8} ({a}), C# {mine:X8} ({b}), {(ulps == long.MaxValue ? "NaN" : ulps + " ulp")}");
    }

    private static long Ordered(uint bits) => (bits & 0x80000000) != 0 ? -(long)(bits & 0x7FFFFFFF) : bits;

    public override string ToString() =>
        $"cases {Cases,8}  floats {Floats,10}  exact {Exact,10}  nan {NaNs,6}  near {Near,6}  wrong floats {WrongFloats,6}  wrong integers {WrongIntegers,6}  over 1024 pieces {Over1024}";
}
