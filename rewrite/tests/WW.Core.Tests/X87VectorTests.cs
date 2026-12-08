using System.Text;
using WW.Core;
using WW.Core.Collision;

namespace WW.Core.Tests;

/// <summary>
/// <see cref="X87"/> and C# arithmetic against real x87 results. Limits, fixed before the first
/// run (float-policy.md): under the game's word every class of <see cref="ExactOperations"/> must be exact, except registered cases; any NaN counts
/// as equal to any NaN, payload differences are counted apart. The transcendentals are only measured here. The 64-bit and 24-bit runs show the
/// comparison can fail (see <see cref="FullVectorsReport"/>).
/// </summary>
public sealed class X87VectorTests
{
    private enum Op : byte
    {
        AddFF = 1, SubFF, MulFF, DivFF, AddFD, SubFD, MulFD, DivFD, SqrtFF, SqrtDD, DotF, DotD, Compare, ChopF, ChopD, RoundF, RoundD, FildF, LoadStore,
        SinF, SinD, CosF, CosD, Atan2F, Atan2D, SinMulF, TinyProduct, TinyCompare,
    }

    private const int GameWord = 2;

    private static readonly Op[] ExactOperations =
    [
        Op.AddFF, Op.SubFF, Op.MulFF, Op.DivFF, Op.AddFD, Op.SubFD, Op.MulFD, Op.DivFD, Op.SqrtFF, Op.SqrtDD, Op.DotF, Op.DotD, Op.Compare,
        Op.ChopF, Op.ChopD, Op.RoundF, Op.RoundD, Op.FildF,
    ];

    private readonly record struct Vector(Op Op, int Pc, ulong[] Args, ulong Result);

    private static IEnumerable<Vector> Read(string path) => path.EndsWith(".txt", StringComparison.Ordinal) ? ReadText(path) : ReadBinary(path);

    // one vector per line, in hex after the first two: op, control word, operands, result
    private static IEnumerable<Vector> ReadText(string path)
    {
        foreach (var line in File.ReadLines(path))
        {
            var f = line.Split(' ');
            var values = f.Skip(2).Select(v => Convert.ToUInt64(v, 16)).ToArray();
            yield return new Vector((Op)int.Parse(f[0]), int.Parse(f[1]), values[..^1], values[^1]);
        }
    }

    private static IEnumerable<Vector> ReadBinary(string path)
    {
        using var reader = new BinaryReader(new BufferedStream(File.OpenRead(path), 1 << 20));
        var end = reader.BaseStream.Length;
        while (reader.BaseStream.Position < end)
        {
            var op = (Op)reader.ReadByte();
            var pc = reader.ReadByte();
            var args = new ulong[reader.ReadByte()];
            for (var i = 0; i < args.Length; i++)
            {
                args[i] = reader.ReadUInt64();
            }
            yield return new Vector(op, pc, args, reader.ReadUInt64());
        }
    }

    private static float F(ulong bits) => BitConverter.UInt32BitsToSingle((uint)bits);
    private static double D(ulong bits) => BitConverter.UInt64BitsToDouble(bits);
    private static ulong Bits(float value) => BitConverter.SingleToUInt32Bits(value);
    private static ulong Bits(double value) => BitConverter.DoubleToUInt64Bits(value);

    // the status word's C0, C2, C3 (bits 0, 2, 6 of ah), rebuilt from the door's branches: CF = C0, ZF = C3, and C2 = unordered
    private static ulong Flags(double a, double b)
    {
        var unordered = X87.Below(a, b) && X87.Equal(a, b) && X87.BelowOrEqual(a, b) && !X87.Above(a, b) && !X87.AboveOrEqual(a, b);
        return unordered ? 0x45UL : (X87.Below(a, b) ? 0x01UL : 0UL) | (X87.Equal(a, b) ? 0x40UL : 0UL);
    }

    /// <summary>What the rewrite computes for an operation: the policy's <c>double</c> arithmetic, cast when stored, and <see cref="X87"/>.</summary>
    private static ulong Compute(Op op, ulong[] a) => op switch
    {
        Op.AddFF => Bits((float)((double)F(a[0]) + F(a[1]))),
        Op.SubFF => Bits((float)((double)F(a[0]) - F(a[1]))),
        Op.MulFF => Bits((float)((double)F(a[0]) * F(a[1]))),
        Op.DivFF => Bits((float)((double)F(a[0]) / F(a[1]))),
        Op.AddFD => Bits((double)F(a[0]) + F(a[1])),
        Op.SubFD => Bits((double)F(a[0]) - F(a[1])),
        Op.MulFD => Bits((double)F(a[0]) * F(a[1])),
        Op.DivFD => Bits((double)F(a[0]) / F(a[1])),
        Op.SqrtFF => Bits((float)X87.Sqrt(F(a[0]))),
        Op.SqrtDD => Bits(X87.Sqrt(D(a[0]))),
        Op.DotF => Bits((float)Dot(a)),
        Op.DotD => Bits(Dot(a)),
        Op.Compare => Flags(F(a[0]), F(a[1])),
        Op.ChopF => (uint)X87.Chop(F(a[0])),
        Op.ChopD => (uint)X87.Chop(D(a[0])),
        Op.RoundF => (uint)X87.RoundToInt(F(a[0])),
        Op.RoundD => (uint)X87.RoundToInt(D(a[0])),
        Op.FildF => Bits((float)(double)(int)(uint)a[0]),
        Op.LoadStore => Bits(F(a[0])),
        Op.SinF => Bits((float)X87.Sin(D(a[0]))),
        Op.SinD => Bits(X87.Sin(D(a[0]))),
        Op.CosF => Bits((float)X87.Cos(D(a[0]))),
        Op.CosD => Bits(X87.Cos(D(a[0]))),
        Op.Atan2F => Bits((float)X87.Atan2(D(a[0]), D(a[1]))),
        Op.Atan2D => Bits(X87.Atan2(D(a[0]), D(a[1]))),
        Op.SinMulF => Bits((float)(X87.Sin(D(a[0])) * F(a[1]))),
        Op.TinyProduct => Bits((double)F(a[0]) * F(a[1]) * F(a[2]) * F(a[3])),
        Op.TinyCompare => Flags(0.0, (double)F(a[0]) * F(a[1]) * F(a[2]) * F(a[3])),
        _ => throw new ArgumentOutOfRangeException(nameof(op)),
    };

    // the product's own plane test, against the sequence Watcom emits (the vector generator's a*b is the x term, c*d the y term, added first, e*f the z term)
    private static double Dot(ulong[] a) => VectorMath.PlaneSide(new Vec3(F(a[0]), F(a[2]), F(a[4])), new HullPlane(new Vec3(F(a[1]), F(a[3]), F(a[5])), F(a[6])));

    private static bool IsFloatResult(Op op) => op is Op.AddFF or Op.SubFF or Op.MulFF or Op.DivFF or Op.SqrtFF or Op.DotF or Op.FildF or Op.LoadStore
        or Op.SinF or Op.CosF or Op.Atan2F or Op.SinMulF;

    private static bool IsDoubleResult(Op op) => op is Op.AddFD or Op.SubFD or Op.MulFD or Op.DivFD or Op.SqrtDD or Op.DotD or Op.SinD or Op.CosD or Op.Atan2D or Op.TinyProduct;

    private static bool BothNaN(Op op, ulong x, ulong y) =>
        (IsFloatResult(op) && float.IsNaN(F(x)) && float.IsNaN(F(y))) || (IsDoubleResult(op) && double.IsNaN(D(x)) && double.IsNaN(D(y)));

    /// <summary>The distance in units in the last place of the stored width; ulong.MaxValue when one side is NaN or the result is an integer or flags.</summary>
    private static ulong Ulps(Op op, ulong x, ulong y)
    {
        if (IsFloatResult(op))
        {
            return float.IsNaN(F(x)) || float.IsNaN(F(y)) ? ulong.MaxValue : Distance(Ordered32((uint)x), Ordered32((uint)y));
        }
        if (IsDoubleResult(op))
        {
            return double.IsNaN(D(x)) || double.IsNaN(D(y)) ? ulong.MaxValue : Distance(Ordered64(x), Ordered64(y));
        }
        return ulong.MaxValue;
    }

    private static long Ordered32(uint bits) => (bits & 0x80000000) != 0 ? -(long)(bits & 0x7FFFFFFF) : bits;
    private static long Ordered64(ulong bits) => (bits >> 63) != 0 ? -(long)(bits & long.MaxValue) : (long)bits;
    private static ulong Distance(long a, long b) => a > b ? (ulong)a - (ulong)b : (ulong)b - (ulong)a;

    private sealed class Tally
    {
        public long Total, Exact, NaNPayload, Within1, Within2, Within16, Beyond;
        public ulong Worst;
        public string? FirstBad;

        public void Add(Vector v, ulong mine)
        {
            Total++;
            if (mine == v.Result)
            {
                Exact++;
                return;
            }
            if (BothNaN(v.Op, mine, v.Result))
            {
                NaNPayload++;
                return;
            }
            var ulps = Ulps(v.Op, mine, v.Result);
            if (ulps != ulong.MaxValue)
            {
                Worst = Math.Max(Worst, ulps);
            }
            if (ulps <= 1) { Within1++; }
            else if (ulps <= 2) { Within2++; }
            else if (ulps <= 16) { Within16++; }
            else { Beyond++; }
            FirstBad ??= $"args {string.Join(' ', v.Args.Select(a => a.ToString("X")))}: x87 {v.Result:X}, C# {mine:X}";
        }

        public long Different => Within1 + Within2 + Within16 + Beyond;
        public override string ToString() =>
            $"{Total,9} exact {Exact,9} nan-payload {NaNPayload,7} 1ulp {Within1,8} 2ulp {Within2,7} <=16 {Within16,7} beyond {Beyond,7} worst {Worst}" + (FirstBad is null ? "" : $"  first: {FirstBad}");
    }

    private static Dictionary<(int Pc, Op Op), Tally> Run(string path)
    {
        var tallies = new Dictionary<(int, Op), Tally>();
        foreach (var v in Read(path))
        {
            if (!tallies.TryGetValue((v.Pc, v.Op), out var tally))
            {
                tallies[(v.Pc, v.Op)] = tally = new Tally();
            }
            tally.Add(v, Compute(v.Op, v.Args));
        }
        return tallies;
    }

    private static string Report(Dictionary<(int Pc, Op Op), Tally> tallies)
    {
        var text = new StringBuilder();
        foreach (var ((pc, op), tally) in tallies.OrderBy(t => t.Key.Pc == GameWord ? 0 : 1).ThenBy(t => t.Key.Pc).ThenBy(t => t.Key.Op))
        {
            text.AppendLine($"pc={pc} {op,-12} {tally}");
        }
        return text.ToString();
    }

    /// <summary>fsin and fcos under the game's word, by the size of the angle: the table float-policy.md quotes.</summary>
    private static string TranscendentalsByRange(string path)
    {
        var tallies = new SortedDictionary<string, Tally>();
        foreach (var v in Read(path))
        {
            if (v.Pc == GameWord && v.Op is Op.SinF or Op.SinD or Op.CosF or Op.CosD or Op.SinMulF)
            {
                var size = Math.Abs(D(v.Args[0]));
                var range = size <= 2 * Math.PI ? "1: |x| <= 2 pi" : size <= 65536 ? "2: |x| <= 2^16" : size < 9.2233720368547758e18 ? "3: |x| < 2^63" : "4: beyond";
                var key = $"{v.Op,-8} {range,-16}";
                if (!tallies.TryGetValue(key, out var tally))
                {
                    tallies[key] = tally = new Tally();
                }
                tally.Add(v, Compute(v.Op, v.Args));
            }
        }
        var text = new StringBuilder().AppendLine().AppendLine("by angle, game's word");
        foreach (var (key, tally) in tallies)
        {
            text.AppendLine($"{key} {tally}");
        }
        return text.ToString();
    }

    private static string CommittedVectors => Path.Combine(AppContext.BaseDirectory, "Data", "x87-vectors.txt");

    /// <summary>Under the game's word, every operation the policy calls exact is exact, on the committed vectors.</summary>
    [Fact]
    public void ThePolicysExactOperationsMatchRealX87Bits()
    {
        var tallies = Run(CommittedVectors);
        var wrong = ExactOperations.Where(op => tallies[(GameWord, op)].Different != 0).Select(op => $"{op}: {tallies[(GameWord, op)]}").ToList();
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }

    /// <summary>A C# cast saturates, the original does not: the reason <see cref="X87.Chop"/> exists.</summary>
    [Fact]
    public void APlainCastIsNotChop()
    {
        var big = 3e9;
        Assert.Equal(int.MaxValue, (int)big);
        Assert.Equal(X87.IntegerIndefinite, X87.Chop(big));
        Assert.Equal(X87.IntegerIndefinite, X87.Chop(double.NaN));
        Assert.Equal(-1, X87.Chop(-1.9));
        Assert.Equal(2, X87.RoundToInt(2.5));
        Assert.Equal(4, X87.RoundToInt(3.5));
    }

    /// <summary>The full table for float-policy.md, when the large (uncommitted) vector file exists; it is not a gate beyond the exact operations.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void FullVectorsReport()
    {
        var full = Path.Combine(RepoScratch.Folder, "x87-vectors-full.bin");
        if (!File.Exists(full))
        {
            var message = $"NOT RUN: FullVectorsReport needs {full}";
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", message);
            Console.WriteLine(message);
            return;
        }
        var tallies = Run(full);
        File.WriteAllText(Path.Combine(RepoScratch.Folder, "x87-report.txt"), Report(tallies) + TranscendentalsByRange(full));
        var wrong = ExactOperations.Where(op => tallies[(GameWord, op)].Different != 0).Select(op => $"{op}: {tallies[(GameWord, op)]}").ToList();
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
        // the comparison can fail: the same C# against the 64-bit and the 24-bit word differs, so the pass above says something
        Assert.True(tallies[(3, Op.DotD)].Different > 0, "64-bit word not told apart");
        Assert.True(tallies[(0, Op.DotF)].Different > 0, "24-bit word not told apart");
    }
}
