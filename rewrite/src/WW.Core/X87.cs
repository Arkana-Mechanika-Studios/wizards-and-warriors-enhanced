namespace WW.Core;

/// <summary>
/// The one door for what the x87 does and C# arithmetic does not. The game's rules run under the
/// control word 0x127F (53-bit precision, round to nearest, exceptions masked), so plain <c>+ - * /</c> in <see cref="double"/>, cast to
/// <see cref="float"/> when stored, gives the original's bits (measured there). What needs a name is here: comparisons that treat NaN as the
/// original's branches do, float to integer, and the instructions with no C# operator. Holds what the walk's modules use and no more.
/// </summary>
// new: replaces the x87 instructions the Watcom code uses directly; tests: X87VectorTests (real x87 results from a study tool)
public static class X87
{
    /// <summary>What <c>fistp dword</c> stores for NaN and anything out of range ("integer indefinite").</summary>
    public const int IntegerIndefinite = int.MinValue;

    /// <summary><c>ja</c> after <c>fcom; fnstsw; sahf</c>: a is greater; false when unordered.</summary>
    // new: x87 comparison + branch; C: a NaN sets C0, C2 and C3, so CF = ZF = 1
    public static bool Above(double a, double b) => a > b;

    /// <summary><c>jae</c>: a is greater or equal; false when unordered.</summary>
    // new: x87 comparison + branch; C: CF = 1 when unordered
    public static bool AboveOrEqual(double a, double b) => a >= b;

    /// <summary><c>jb</c> or <c>setb</c>: a is less; <b>true</b> when unordered, unlike C#'s <c>&lt;</c>.</summary>
    // new: x87 comparison + branch; C: CF = 1 when unordered
    public static bool Below(double a, double b) => !(a >= b);

    /// <summary><c>jbe</c>: a is less or equal; <b>true</b> when unordered, unlike C#'s <c>&lt;=</c>.</summary>
    // new: x87 comparison + branch; C: CF = ZF = 1 when unordered
    public static bool BelowOrEqual(double a, double b) => !(a > b);

    /// <summary><c>je</c>: equal; <b>true</b> when unordered, unlike C#'s <c>==</c>.</summary>
    // new: x87 comparison + branch; C: ZF = 1 when unordered
    public static bool Equal(double a, double b) => !(a < b || a > b);

    /// <summary>
    /// A C cast from float to int: truncates; NaN and out of range give <see cref="IntegerIndefinite"/>. A C# cast is not this: .NET saturates.
    /// </summary>
    // orig: __CHP (fchop); the fistp dword after it is at each call site; tests: X87VectorTests
    public static int Chop(double value) => ToInt32(Math.Truncate(value));

    /// <summary>The low word of a chopped 64-bit store (<c>__CHP</c> then <c>fistp qword</c>): whole values past 32 bits keep their low bits, where <see cref="Chop"/> would give the indefinite value.</summary>
    public static int ChopLowWord(double value) => double.IsNaN(value) || Math.Abs(value) >= 9.2e18 ? 0 : unchecked((int)(long)Math.Truncate(value));

    /// <summary><c>__CHP</c> with a plain store after it: the value cut to a whole number, still a floating value. NaN and infinities stay.</summary>
    // orig: __CHP (fchop); tests: WorldMoveOracleTests
    public static double Truncate(double value) => Math.Truncate(value);

    /// <summary>The C runtime's <c>floor</c>: the whole number at or below, exact in a double.</summary>
    // orig: floor_ (math); its use in MoveEntity_ (entity.c) runs in the game's 53-bit word
    public static double Floor(double value) => Math.Floor(value);

    /// <summary>The C runtime's <c>ceil</c>: the whole number at or above, exact in a double.</summary>
    public static double Ceiling(double value) => Math.Ceiling(value);

    /// <summary><c>fistp dword</c> with no <c>__CHP</c> before it: round to nearest, ties to even; NaN and out of range as <see cref="Chop"/>.</summary>
    // new: x87 fistp under the default rounding; tests: X87VectorTests
    public static int RoundToInt(double value) => ToInt32(Math.Round(value, MidpointRounding.ToEven));

    /// <summary><c>fld dword</c> then <c>fstp dword</c>: the same float, except that a signalling NaN comes out quiet.</summary>
    // new: x87 load and store of a float; tests: WorldMoveOracleTests
    // C: the FPU quiets a signalling NaN and keeps its payload: an addition does the same (the JIT drops a float to double to float round trip)
    public static float LoadStore(float value) => float.IsNaN(value) ? value + 0f : value;

    /// <summary>A float's bits compared as a signed integer below a positive limit's: negative values (minus zero and negative NaNs too) are below, positive NaNs are not.</summary>
    // new: the original's integer compares of float bits (cmp dword, jl); tests: WorldMoveOracleTests
    public static bool BitsBelow(float value, float positiveLimit) => float.IsNegative(value) || (!float.IsNaN(value) && value < positiveLimit);

    /// <summary>A float's bits compared as a signed integer above a positive limit's: positive NaNs are above, negative values are not.</summary>
    // new: the original's integer compares of float bits (cmp dword, jg); tests: WorldMoveOracleTests
    public static bool BitsAbove(float value, float positiveLimit) => !float.IsNegative(value) && (float.IsNaN(value) || value > positiveLimit);

    /// <summary><c>fabs</c>: the sign bit cleared, a NaN stays one.</summary>
    // new: x87 fabs; tests: MoveOracleTests
    public static double Abs(double value) => Math.Abs(value);

    /// <summary><c>fsqrt</c> under the 53-bit word: correctly rounded, as <see cref="Math.Sqrt"/> is.</summary>
    // new: x87 fsqrt; tests: X87VectorTests
    public static double Sqrt(double value) => Math.Sqrt(value);

    /// <summary>The arc sine.</summary>
    // new: the x87 arc sine of the math library (asin387), which the path code reaches through IF@ASIN; tests: WorldMoveOracleTests
    public static double Asin(double value) => Math.Asin(value);

    /// <summary>
    /// The arc cosine as the math library takes it: pi/2 as a double less the arc sine, which <c>fpatan</c> leaves at 64 bits; so it is the true arc cosine less
    /// the 6.12e-17 that the double pi/2 falls short of pi/2 (the arc cosine of 1 is -6.12e-17, not 0).
    /// </summary>
    // new: the x87 arc cosine of the math library (acos387), reached through IF@ACOS: pi/2 as a tbyte whose mantissa is the double's, less fpatan's arc sine
    // orig: MatrixToRotations_ (graphobj.c) calls it; tests: WW.FunctionTests AttachAdapters
    // C: at 1 fpatan's pi/2 is the 64-bit one (mantissa ...C235), 565 units of 2^-63 above the double's (...C000); elsewhere the arc cosine is far from 0 and
    // C: its float does not see how the arc sine was rounded
    public static double Acos(double value) => value == 1.0 ? -FpatanHalfPiExcess : Math.Acos(value) - HalfPiShortfall;

    // the true pi/2 less the double pi/2, rounded
    private const double HalfPiShortfall = 6.123233995736766e-17;

    // fpatan's pi/2 (64-bit mantissa 0xC90FDAA22168C235) less the double pi/2 (0xC90FDAA22168C000): 0x235 units of 2^-63
    private const double FpatanHalfPiExcess = 565.0 / 9223372036854775808.0;

    /// <summary>
    /// The cosine of the library's arc sine, as <c>fcos</c> takes it of the unrounded <c>fpatan</c> result: at 1 and -1 the arc sine is fpatan's 64-bit pi/2,
    /// 2.5e-20 beyond the true one, so the cosine is that small and negative (the double's cosine would be 6.1e-17 and positive).
    /// </summary>
    // new: the arc sine of the math library (asin387, through IF@ASIN), then fcos
    // orig: MatrixToRotations_ (graphobj.c) takes it so; tests: WW.FunctionTests AttachAdapters
    public static double CosOfAsin(double value) => Math.Abs(value) == 1.0 ? -FpatanHalfPiBeyondTrue : Cos(Asin(value));

    // fpatan's pi/2 less the true pi/2 (from the 64-bit mantissa and 60 digits of pi)
    private const double FpatanHalfPiBeyondTrue = 2.508278806334166e-20;
    /// <summary><c>fsin</c>, approximately: see the measured distance in float-policy.md. C: fsin ignores the precision control.</summary>
    // new: x87 fsin; UNCERTAIN: low bits differ from the original (measured in float-policy.md)
    public static double Sin(double radians) => IsOutOfTrigRange(radians) ? radians : Math.Sin(radians);

    /// <summary>
    /// <c>fcos</c> and <c>fsin</c> of an angle of 0 to 2 pi as the x87 computes them: the angle reduced by the x87's own pi / 2 (exactly, in two doubles), then the
    /// reduced angle's cosine and sine by quadrant. Near a quarter turn the cosine or sine is tiny and its float depends on that pi, which <see cref="Cos"/> misses.
    /// </summary>
    // new: x87 fcos and fsin for whole turns (Mat3's computed turns, checked to 0 differences by WW.FunctionTests Faithful1Adapters)
    public static (double Cos, double Sin) CosSinOfTurn(double radians)
    {
        var k = Math.Round(radians / X87HalfPiHigh);
        var product = k * X87HalfPiHigh;
        var error = Math.FusedMultiplyAdd(k, X87HalfPiHigh, -product);
        var r = radians - product - error - k * X87HalfPiLow;
        var (c, s) = (Math.Cos(r), Math.Sin(r));
        return ((int)k & 3) switch { 0 => (c, s), 1 => (-s, c), 2 => (-c, -s), _ => (s, -c) };
    }

    // the x87's own pi / 2 (its 66-bit pi halved) as a high and a low double: it lies 2e-21 below the true one
    private const double X87HalfPiHigh = 1.5707963267948966, X87HalfPiLow = 6.123031769111886e-17;

    /// <summary><c>fcos</c>, approximately: see the measured distance in float-policy.md. C: fcos ignores the precision control.</summary>
    // new: x87 fcos; UNCERTAIN: low bits differ from the original (measured in float-policy.md)
    public static double Cos(double radians) => IsOutOfTrigRange(radians) ? radians : Math.Cos(radians);

    /// <summary><c>fpatan</c> of y / x, approximately: see the measured distance in float-policy.md.</summary>
    // new: x87 fpatan; UNCERTAIN: low bits differ from the original (measured in float-policy.md)
    public static double Atan2(double y, double x) => Math.Atan2(y, x);

    // C: from 2^63 up fsin and fcos leave the operand as it is (C2 set); an infinity gives NaN, as Math does
    private static bool IsOutOfTrigRange(double radians) => double.IsFinite(radians) && Math.Abs(radians) >= 9223372036854775808.0;

    // C: the bounds are exact in a double, and the argument is already a whole number
    private static int ToInt32(double whole) =>
        whole is >= -2147483648.0 and <= 2147483647.0 ? (int)whole : IntegerIndefinite;
}
