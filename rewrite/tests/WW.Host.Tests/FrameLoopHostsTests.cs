namespace WW.Host.Tests;

/// <summary>
/// The frame-loop prototype gives the same per-frame hash on the headless host, the SDL3 host (dummy video driver) and an engine-style
/// host that only advances from its update callback. The runs go through the status screen, the
/// requester nested in it, loads, and end with the quit from inside the requester. Needs no game files, so it always runs.
/// </summary>
// new: replaces nothing in the original; the cross-host proof
public sealed class FrameLoopHostsTests
{
    [Trait("Speed", "Slow")]
    [Theory]
    [InlineData(1u, 3000u)]
    [InlineData(5u, 4000u)]
    public void HeadlessSdlAndEngineStyleHostsGiveTheSamePerFrameHash(uint seed, uint frames)
    {
        var quitFrom = frames - 60;
        var headless = Path.Combine(Path.GetTempPath(), $"ww-loop-headless-{Environment.ProcessId}-{seed}.txt");
        var sdl = Path.Combine(Path.GetTempPath(), $"ww-loop-sdl-{Environment.ProcessId}-{seed}.txt");
        try
        {
            string[] script = ["--frames", $"{frames}", "--seed", $"{seed}", "--quit-from", $"{quitFrom}"];
            var headlessOut = HostProcess.Run("WW.Host.Headless.dll", false, [.. script, "--hashes", headless]);
            var sdlOut = HostProcess.Run("WW.Host.Sdl.dll", true, ["--prototype", .. script, "--hashes", sdl, "--draw-every", "100"]);
            using var engine = new EngineStyleHost(seed, frames, quitFrom);
            FakeEngine.Run(engine.Update, () => engine.Done, seed, TimeSpan.FromMinutes(2));

            var headlessLines = File.ReadAllLines(headless);
            var sdlLines = File.ReadAllLines(sdl);
            Assert.True(headlessLines.Length > 2000, $"only {headlessLines.Length} frames");
            Assert.True(headlessLines.Length < frames, "the run did not end by its quit"); // the quit comes before the frame limit
            Assert.Equal(headlessLines.Length, sdlLines.Length);
            Assert.Equal(headlessLines.Length, engine.Lines.Count);
            for (var i = 0; i < headlessLines.Length; i++)
            {
                Assert.True(headlessLines[i] == sdlLines[i] && headlessLines[i] == engine.Lines[i],
                    $"frame line {i}: headless '{headlessLines[i]}', sdl '{sdlLines[i]}', engine '{engine.Lines[i]}'");
            }
            var combined = headlessOut.Split("combined hash ")[1].Trim();
            Assert.Equal(combined, sdlOut.Split("combined hash ")[1].Trim());
            Assert.Equal(combined, $"{engine.Combined:X16}");
            // the engine really did vary: display frames with no advance and frames with two or more
            Assert.True(engine.AdvancesPerUpdate[0] > 0 && engine.AdvancesPerUpdate[2] + engine.AdvancesPerUpdate[3] > 0,
                "advances per update: " + string.Join(",", engine.AdvancesPerUpdate));
        }
        finally
        {
            File.Delete(headless);
            File.Delete(sdl);
        }
    }
}
