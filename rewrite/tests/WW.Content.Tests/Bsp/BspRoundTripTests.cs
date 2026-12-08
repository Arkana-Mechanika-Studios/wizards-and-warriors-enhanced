using WW.Content.Bsp;

namespace WW.Content.Tests.Bsp;

/// <summary>Parse, re-serialise with the test writer and compare bytes: proves the lump table and records lose nothing.</summary>
public class BspRoundTripTests
{
    [Fact]
    public void EveryBspRoundTripsByteForByte()
    {
        var files = BspLevelTests.AllBsp(nameof(EveryBspRoundTripsByteForByte));
        var different = new List<string>();
        foreach (var path in files)
        {
            var original = File.ReadAllBytes(path);
            var again = BspWriter.Write(BspLevel.Parse(original));
            // The compiler padded the end of the file to 4 bytes; two vehicle BSPs have stale non-zero bytes there. The reader
            // does not keep padding, so those bytes are ignored in the comparison (they are not inside any lump).
            Assert.Equal(again.Length, original.Length);
            var padStart = LastLumpEnd(original);
            if (!original.AsSpan(0, padStart).SequenceEqual(again.AsSpan(0, padStart)) || again.AsSpan(padStart).ContainsAnyExcept((byte)0))
            {
                different.Add($"{Path.GetFileName(path)} ({original.Length} vs {again.Length} bytes)");
            }
        }
        Assert.True(different.Count == 0, "round trip differs: " + string.Join(", ", different));
    }

    /// <summary>End of the furthest lump = start of the final padding.</summary>
    private static int LastLumpEnd(byte[] file)
    {
        var end = 0;
        for (var i = 0; i < 15; i++)
        {
            end = Math.Max(end, BitConverter.ToInt32(file, 4 + 8 * i) + BitConverter.ToInt32(file, 8 + 8 * i));
        }
        return end;
    }
}
