namespace WW.Core;

/// <summary>
/// The C run time's random generator (<c>rand</c>), a second generator beside <see cref="GameRandom"/>: the bubbles, the plasma's hot spots and the drawing
/// draw from it. The game never seeds it (<c>srand_</c> has no caller), so it starts where the run time starts it.
/// </summary>
// orig: rand_ (rand)
// as the original behaves: next = next * 1103515245 + 12345, the result (next >> 16) & 0x7FFF; its state is the thread data's word at +0xC (initrandnext_)
// STAND-IN(-): the start value 1 is the Watcom run time's thread data's, not read from the EXE; the first recording that reaches a bubble checks it
public sealed class CrtRandom(uint seed = 1)
{
    private const uint Multiplier = 0x41C64E6D, Increment = 0x3039;

    /// <summary>The generator's state after the last draw.</summary>
    public uint Seed { get; private set; } = seed;

    /// <summary>Sets the state, as a world built again takes the generator of the world before (one generator for the process).</summary>
    // new: the process's one rand_ state carried into a world built again (WalkWorld.KeepAcrossTheLoad)
    public void Reseed(uint seed) => Seed = seed;

    /// <summary>Advances the state one step and returns 0 to 32,767.</summary>
    // orig: rand_ (rand); as the original behaves
    public int Next()
    {
        Seed = unchecked(Seed * Multiplier + Increment);
        return (int)((Seed >> 16) & 0x7FFF);
    }
}
