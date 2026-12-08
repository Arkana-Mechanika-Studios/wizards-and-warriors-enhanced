namespace WW.Core;

/// <summary>
/// The game's sine and cosine tables, 1,024 steps to its turn, and the turns about the vertical axis made from them. The game builds the tables with the FPU at
/// start-up; the same arithmetic in double gives every entry bit for bit (CollisionOracleTests: TheTrigTablesFollowFromTheDoor).
/// </summary>
// orig: BuildTrigTables_ (trig.c); the tables _gCos and _gSin
// as the original behaves; tests: CollisionOracleTests, WorldMoveOracleTests
public sealed class TrigTables
{
    /// <summary>Steps in a turn: an angle is taken modulo this.</summary>
    public const int Steps = 1024;

    private const int StepMask = Steps - 1;
    // orig: BuildTrigTables_ (trig.c); the doubles: the original's 2 pi is 6.28, so its turn is 0.05 % short
    private const double TwoPi = 6.28;
    private const double PerStep = 1.0 / Steps;

    private readonly float[] _sine = new float[Steps];
    private readonly float[] _cosine = new float[Steps];

    private TrigTables()
    {
        for (var i = 0; i < Steps; i++)
        {
            // C: fild, then times 6.28, then times 1/1024: the order rounds
            var angle = (double)i * TwoPi * PerStep;
            _sine[i] = (float)X87.Sin(angle);
            _cosine[i] = (float)X87.Cos(angle);
        }
    }

    /// <summary>The tables as the game builds them.</summary>
    public static TrigTables Game { get; } = new();

    /// <summary>Tables given whole (1,024 entries each): a function test's, as the host's memory holds them.</summary>
    public static TrigTables From(float[] sine, float[] cosine)
    {
        var t = new TrigTables();
        sine.CopyTo(t._sine, 0);
        cosine.CopyTo(t._cosine, 0);
        return t;
    }

    /// <summary>The sine of an angle in steps, any whole number.</summary>
    public float Sine(int angle) => _sine[angle & StepMask];

    /// <summary>The cosine of an angle in steps, any whole number.</summary>
    public float Cosine(int angle) => _cosine[angle & StepMask];

    /// <summary>The turn about the vertical axis by an angle in steps, as the original builds it: the bare turn times an identity matrix.</summary>
    // orig: Mat3_RotateY_ (vector.c), Identity_ (mathlib.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the turn's -sin is the stored negation of the table's entry; Mat3_MulMat3_ then multiplies it into the identity, which can turn a minus zero to plus
    public Mat3 TurnY(int angle) => TurnY(Mat3.Identity, angle);

    /// <summary><paramref name="m"/> turned about the vertical axis: the turn times <paramref name="m"/>.</summary>
    // orig: Mat3_RotateY_ (vector.c); tests: WorldMoveOracleTests
    public Mat3 TurnY(Mat3 m, int angle)
    {
        var c = Cosine(angle);
        var s = Sine(angle);
        return Mat3.Product(new Mat3(c, 0f, -s, 0f, 1f, 0f, s, 0f, c), m);
    }

    /// <summary><paramref name="m"/> turned about the x axis (the pitch): the turn times <paramref name="m"/>.</summary>
    // orig: Mat3_RotateX_ (vector.c); tests: WorldMoveOracleTests
    // C: the turn's [2][1] is the stored negation of its [1][2]
    public Mat3 TurnX(Mat3 m, int angle)
    {
        var c = Cosine(angle);
        var s = Sine(angle);
        return Mat3.Product(new Mat3(1f, 0f, 0f, 0f, c, s, 0f, -s, c), m);
    }

    /// <summary><paramref name="m"/> turned about the z axis (the roll): the turn times <paramref name="m"/>.</summary>
    // orig: Mat3_RotateZ_ (vector.c); tests: WorldMoveOracleTests
    public Mat3 TurnZ(Mat3 m, int angle)
    {
        var c = Cosine(angle);
        var s = Sine(angle);
        return Mat3.Product(new Mat3(c, s, 0f, -s, c, 0f, 0f, 0f, 1f), m);
    }
}
