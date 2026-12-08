namespace WW.Core.Tests;

/// <summary>
/// The C run time's generator as <c>rand_</c> computes it: next = next * 1103515245 + 12345, the draw its bits 16 to 30. From the start value 1 the first
/// draw is the familiar 16,838. The values are the multiplication's, not read from the game (the start value is a stand-in a recording checks).
/// </summary>
// new: unit test for CrtRandom (orig: rand_, rand)
public sealed class CrtRandomTests
{
    [Fact]
    public void TheFirstDrawsFromOneAreTheLinearCongruencesOnes()
    {
        var r = new CrtRandom();
        int[] expected = [16838, 5758, 10113, 17515, 31051];
        foreach (var e in expected)
        {
            Assert.Equal(e, r.Next());
        }
        Assert.Equal(0xF94BDF32u, r.Seed);
    }

    [Fact]
    public void EveryDrawIsBelow32768()
    {
        var r = new CrtRandom(0xFFFFFFFF);
        for (var i = 0; i < 10_000; i++)
        {
            Assert.InRange(r.Next(), 0, 0x7FFF);
        }
    }
}
