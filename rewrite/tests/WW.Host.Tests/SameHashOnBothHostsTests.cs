using WW.TestSupport;
using System.Diagnostics;

namespace WW.Host.Tests;

/// <summary>
/// The same scene recording must give the same per-frame hash on the headless host and on the SDL3 host (the project's design notes
/// section 6.7, "same hash on all hosts"). Needs the recording and a game folder copy (the SDL host reads terrain, buildings and models);
/// without them the test reports NOT RUN. The SDL host runs with SDL's dummy video driver, so no display is needed.
/// </summary>
// new: replaces nothing in the original; the cross-host check of the viewer step
public sealed class SameHashOnBothHostsTests
{
    [Trait("Speed", "Slow")]
    [Fact]
    public void HeadlessAndSdlHostsGiveTheSamePerFrameHash()
    {
        var scene = TestSettings.Setting("WW_SCENE_FILE", "rewrite-scene-file.txt");
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        if (scene is null || game is null)
        {
            var message = "NOT RUN: HeadlessAndSdlHostsGiveTheSamePerFrameHash needs a scene file and a game folder (WW_SCENE_FILE / WW_GAME_DIR or local/rewrite-scene-file.txt / rewrite-game-dir.txt)";
            TestSettings.NotRun(message);
            return;
        }
        var headless = Path.Combine(Path.GetTempPath(), $"ww-headless-{Environment.ProcessId}.txt");
        var sdl = Path.Combine(Path.GetTempPath(), $"ww-sdl-{Environment.ProcessId}.txt");
        try
        {
            var headlessOut = HostProcess.Run("WW.Host.Headless.dll", false, "--scene", scene, "--hashes", headless);
            var sdlOut = HostProcess.Run("WW.Host.Sdl.dll", true, "--scene", scene, "--game", game, "--hashes", sdl, "--draw-every", "250");
            var headlessLines = File.ReadAllLines(headless);
            var sdlLines = File.ReadAllLines(sdl);
            Assert.True(headlessLines.Length > 1000, $"only {headlessLines.Length} frames");
            Assert.Equal(headlessLines.Length, sdlLines.Length);
            for (var i = 0; i < headlessLines.Length; i++)
            {
                Assert.True(headlessLines[i] == sdlLines[i], $"frame line {i}: headless '{headlessLines[i]}', sdl '{sdlLines[i]}'");
            }
            Assert.Equal(headlessOut.Split("combined hash ")[1].Trim(), sdlOut.Split("combined hash ")[1].Trim());
        }
        finally
        {
            File.Delete(headless);
            File.Delete(sdl);
        }
    }
}
