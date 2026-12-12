namespace WW.Core;

/// <summary>A 3 by 3 matrix of floats, by rows, as the original keeps them in memory.</summary>
// new: names the float[3][3] of BSPENTITY (bspfile.h) and of the rotation code
public readonly record struct Mat3(float M00, float M01, float M02, float M10, float M11, float M12, float M20, float M21, float M22)
{
    /// <summary>The identity matrix.</summary>
    // orig: Identity_ (mathlib.c)
    public static Mat3 Identity { get; } = new(1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f);

    /// <summary>The matrix with rows and columns exchanged: for a rotation, the turn back.</summary>
    // orig: Mat3_TransposeCopy_ (vector.c); checked against the original; tests: MoveOracleTests
    public Mat3 Transposed() => new(M00, M10, M20, M01, M11, M21, M02, M12, M22);

    /// <summary><paramref name="b"/> times <paramref name="a"/>, each element rounded to a float.</summary>
    // orig: Mat3_MulMat3_ (vector.c); as the original behaves; tests: WorldMoveOracleTests
    // C: element (r, c) adds b[r][1] a[1][c] to b[r][0] a[0][c] first, then b[r][2] a[2][c]: with an identity a only the signs of zeros depend on it
    public static Mat3 Product(Mat3 b, Mat3 a)
    {
        float E(float b0, float b1, float b2, float a0, float a1, float a2) => (float)((double)b1 * a1 + (double)b0 * a0 + (double)b2 * a2);
        return new Mat3(
            E(b.M00, b.M01, b.M02, a.M00, a.M10, a.M20), E(b.M00, b.M01, b.M02, a.M01, a.M11, a.M21), E(b.M00, b.M01, b.M02, a.M02, a.M12, a.M22),
            E(b.M10, b.M11, b.M12, a.M00, a.M10, a.M20), E(b.M10, b.M11, b.M12, a.M01, a.M11, a.M21), E(b.M10, b.M11, b.M12, a.M02, a.M12, a.M22),
            E(b.M20, b.M21, b.M22, a.M00, a.M10, a.M20), E(b.M20, b.M21, b.M22, a.M01, a.M11, a.M21), E(b.M20, b.M21, b.M22, a.M02, a.M12, a.M22));
    }

    /// <summary><paramref name="m"/> turned about the vertical axis by an angle in 1/1024 turns, its sine and cosine computed: the turn times <paramref name="m"/>.</summary>
    // orig: Mat3_RotateY_REAL_ (vector.c); as the original behaves; tests: WW.FunctionTests Faithful1Adapters
    public static Mat3 TurnYComputed(Mat3 m, float angle)
    {
        var (c, s) = SineCosine(angle, keepsWholeTurn: false);
        return Product(new Mat3(c, 0f, -s, 0f, 1f, 0f, s, 0f, c), m);
    }

    /// <summary><paramref name="m"/> turned about the z axis (the roll) by an angle in 1/1024 turns, its sine and cosine computed: the turn times <paramref name="m"/>.</summary>
    // orig: Mat3_RotateZ_REAL_ (vector.c); as the original behaves; tests: WW.FunctionTests Faithful1Adapters
    public static Mat3 TurnZComputed(Mat3 m, float angle)
    {
        var (c, s) = SineCosine(angle, keepsWholeTurn: false);
        return Product(new Mat3(c, s, 0f, -s, c, 0f, 0f, 0f, 1f), m);
    }

    /// <summary><paramref name="m"/> turned about the x axis (the pitch) by an angle in 1/1024 turns, its sine and cosine computed: the turn times <paramref name="m"/>.</summary>
    // orig: Mat3_RotateX_REAL_ (vector.c); as the original behaves; tests: WW.FunctionTests Faithful1Adapters
    public static Mat3 TurnXComputed(Mat3 m, float angle)
    {
        var (c, s) = SineCosine(angle, keepsWholeTurn: true);
        return Product(new Mat3(1f, 0f, 0f, 0f, c, s, 0f, -s, c), m);
    }

    // orig: Mat3_RotateY_REAL_ (vector.c); the head the three share, as the original behaves
    // C: one loop brings the angle into 0 to 1024: its bits compared as an integer with 1024.0f's (jl; the turn about x jle, so it keeps 1024
    // itself), 1024 taken off, else while below 0 1024 added, and back to the test; then times the double 6.2831853071796 and the double 1/1024 (53-bit
    // precision, the game's 0x127F) and fcos, fsin of that, each stored as a float
    // BUG (hang, fixed in both modes): an angle that is not a number, infinite, or so large that adding 1024 no longer moves it never comes into the turn, and
    // a large one takes millions of rounds: the original spins there. Such an angle is folded into one turn first (NaN and the infinities to 0); an angle
    // below 2^24 never is, so every angle the game meets turns as in the original
    private static (float Cos, float Sin) SineCosine(float angle, bool keepsWholeTurn)
    {
        const float WholeTurn = 1024f, FoldAbove = 16777216f;
        if (!float.IsFinite(angle))
        {
            angle = 0f;
        }
        else if (X87.Abs(angle) > FoldAbove)
        {
            angle = (float)(angle - (double)WholeTurn * X87.Floor(angle / (double)WholeTurn));
        }
        while (true)
        {
            if (X87.BitsAbove(angle, WholeTurn) || (angle == WholeTurn && !keepsWholeTurn))
            {
                angle = (float)((double)angle + -1024f);
            }
            else if (0f > angle)
            {
                angle = (float)((double)angle + 1024f);
            }
            else
            {
                break;
            }
        }
        var (cos, sin) = X87.CosSinOfTurn((double)angle * 6.2831853071796 * 0.0009765625);
        return ((float)cos, (float)sin);
    }
}
