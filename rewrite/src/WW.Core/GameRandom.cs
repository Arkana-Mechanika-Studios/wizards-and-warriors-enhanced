namespace WW.Core;

/// <summary>
/// The game rules' random generator: the original's linear congruential generator, injected into whatever rolls. Its state is visible so that a
/// trace can compare it, frame by frame, with the original's seed. Never <see cref="System.Random"/>.
/// </summary>
// orig: Random_ (random.ASM); tests: GameRandomOracleTests
public sealed class GameRandom(uint seed)
{
    private const uint Multiplier = 0x1DF5E0D;

    /// <summary>The generator's state after the last roll.</summary>
    public uint Seed { get; private set; } = seed;

    /// <summary>Sets the state: restoring a recorded game, or the test's way to take the original's seed at a boundary.</summary>
    // new: the original's generator is seeded by writing its global; this is the C#'s equivalent
    public void Reseed(uint seed) => Seed = seed;

    /// <summary>Advances the state one step and returns a number below <paramref name="range"/>.</summary>
    // orig: Random_ (random.ASM); tests: GameRandomOracleTests
    // C: the product of the seed's top 16 bits and the range is taken in 32 bits, so a range above 65536 wraps, and the shift is logical: the result
    // is only below the range for ranges up to 65536; a negative range gives a large result. All as the original.
    public int Next(int range)
    {
        Seed = unchecked(Seed * Multiplier);
        return (int)(unchecked((Seed >> 16) * (uint)range) >> 16);
    }
}
