using WW.Runner.Menus;
using Xunit.Abstractions;

namespace WW.Net.Tests;

public sealed class RecordingMemoryTests(ITestOutputHelper output)
{
    [Fact]
    public void CompressingATapeDoesNotCopyTheUncompressedLog()
    {
        // A compressible payload isolates a second copy of the input from the cost of the output.
        const int payloadSize = 512 * 1024;
        var tape = new SessionTape([7, 9]);
        tape.Seat(1, "Bo", null, new Dictionary<string, byte[]> { ["stock"] = new byte[payloadSize] }, 1, true, new MouseSettings());
        var first = tape.Bytes();
        var before = GC.GetAllocatedBytesForCurrentThread();
        var second = tape.Bytes();
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"Payload {payloadSize} bytes, compressed {second.Length} bytes, managed allocation {allocated} bytes.");
        Assert.Equal(first, second);
        Assert.Equal([7, 9], SessionTape.StartOf(second));
        Assert.True(allocated < payloadSize, $"Compression allocated {allocated} bytes for a {payloadSize} byte payload.");
    }
}
