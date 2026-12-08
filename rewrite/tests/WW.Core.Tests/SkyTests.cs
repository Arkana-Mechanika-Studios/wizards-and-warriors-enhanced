using WW.Content.Scenes;
using WW.Core.Atmosphere;
using WW.Content.Tests;

namespace WW.Core.Tests;

/// <summary>
/// The ported sky against what the original's own frames recorded: the fade colour (gFadeColor) and its percent (gSkyColorPerc)
/// of every frame of the session's scene file (WW_SCENE_FILE), from the frame's clock alone. The function tests compare each function on generated states; this
/// compares the chain on the game's real frames.
/// </summary>
// new: test of Sky; replaces nothing in the original
public sealed class SkyTests
{
    /// <summary>At 7:16 outdoors the original's sky fades to (86, 72, 52) at 179: the gate's comparison frames.</summary>
    [Fact]
    public void TheMorningOfTheComparisonFrames()
    {
        var sky = new Sky();
        Assert.Equal(Sky.Outdoors, sky.Reset(-1, underwater: false, Sky.Inside, 716));
        Assert.Equal((0x564834, 179, 179), (sky.FadeColor, sky.SkyColorPercent, sky.SkyPercent));
        Assert.Equal(0x6C5430, sky.SkyColor);
    }

    /// <summary>By day the sky is 128 and blue with no stars, by night 255 and dark with stars, and the band's dimming follows the night.</summary>
    [Fact]
    public void DayAndNight()
    {
        var day = new Sky();
        day.Reset(-1, false, Sky.Inside, 1200);
        Assert.Equal((128, 0x3068C0, 0f, 0), (day.SkyPercent, day.SkyColor, day.StarBrightness, day.DimBright));
        var night = new Sky();
        night.Reset(-1, false, Sky.Inside, 2230);
        Assert.Equal((255, 0x000014, 1f, -1), (night.SkyPercent, night.SkyColor, night.StarBrightness, night.DimBright));
        Assert.Equal((255, 240, 240), night.DimBrightColor);
    }

    /// <summary>Every recorded frame: the ported chain, run frame by frame on the frames' clocks and places, gives the original's fade colour and percent.</summary>
    [Fact]
    public void TheRecordedFramesFadeAsTheOriginal()
    {
        var path = GameFiles.SceneFile();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: TheRecordedFramesFadeAsTheOriginal needs WW_SCENE_FILE");
            Console.WriteLine("NOT RUN: TheRecordedFramesFadeAsTheOriginal needs WW_SCENE_FILE");
            return;
        }
        var scene = SceneFileReader.Parse(File.ReadAllBytes(path));
        var sky = new Sky();
        var skyType = -1;
        int compared = 0, outdoors = 0;
        var previous = 0u;
        var wrong = new List<string>();
        foreach (var frame in scene.Frames)
        {
            // the scene tap reads the colours before the frame's sky step: a frame shows what the step before it left (frame 1 the start values, black at 255)
            // a frame after a gap in the recording (a pause, a screen) follows a step that was not recorded: not compared
            var fade = (frame.Fade.R << 16) | (frame.Fade.G << 8) | frame.Fade.B;
            var follows = frame.Number == previous + 1;
            previous = frame.Number;
            compared += follows ? 1 : 0;
            if (follows && (fade != sky.FadeColor || frame.FadePercent != sky.SkyColorPercent))
            {
                wrong.Add($"frame {frame.Number} clock {frame.Clock}: {fade:X6}/{frame.FadePercent} recorded, {sky.FadeColor:X6}/{sky.SkyColorPercent} ported");
            }
            var area = frame.BspLevel >= 0 ? frame.BspLevel : -1;
            var water = frame.Fade == (0x08, 0x2E, 0x46) && frame.FadePercent == 225;
            // SkyUpdate_: a new kind of place sets the sky afresh; outdoors the colours follow the clock each frame
            var kind = water ? Sky.Underwater : area == -1 ? Sky.Outdoors : Sky.Inside;
            if (kind != skyType)
            {
                skyType = sky.Reset(area, water, skyType, (uint)frame.Clock);
            }
            else if (kind == Sky.Outdoors)
            {
                sky.UpdateOutdoors((uint)frame.Clock);
            }
            sky.UpdatePalettes();
            outdoors += kind == Sky.Outdoors ? 1 : 0;
        }
        Console.WriteLine($"sky: {scene.Frames.Count} frames ({outdoors} outdoors), {compared} compared, {wrong.Count} differ");
        Assert.True(outdoors > 100, $"only {outdoors} outdoor frames");
        Assert.True(wrong.Count == 0, string.Join("\n", wrong.Take(10)));
    }
}
