using WW.Core.Atmosphere;
using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>The game's sky as the scene shows it: the fog colour and percent and the sky's fields of <see cref="SceneAtmosphere"/> from the core's <see cref="Sky"/>.</summary>
// new: no original counterpart; the scene's view of the sky globals (gFadeColor, gSkyColorPerc, gSkyColor ..), read-only
public static class SkyScene
{
    private const int Outdoors = -1;
    private const float TileSize = 1024f;

    /// <summary>The atmosphere with the fog and the sky of <paramref name="sky"/>.</summary>
    public static SceneAtmosphere With(in SceneAtmosphere atmosphere, Sky sky) => atmosphere with
    {
        FogColor = Colour(sky.FadeColor),
        FogPercent = sky.SkyColorPercent,
        HasSky = true,
        SkyColor = Colour(sky.SkyColor),
        SkyPercent = sky.SkyPercent,
        StarBrightness = sky.StarBrightness,
        LightFullOff = sky.LightFullOff,
        LightFadeOff = sky.LightFadeOff,
        YonDistance = sky.YonDistance,
        SkyDim = (sky.DimBright, new SceneColor((byte)sky.DimBrightColor.Red, (byte)sky.DimBrightColor.Green, (byte)sky.DimBrightColor.Blue)),
    };

    /// <summary>
    /// The outdoor sky at another time of day (hhmm), made afresh by the core's sky on a copy of its own: a picture's look at that hour (<c>--clock</c>), or a recorded
    /// scene's at its own clock. The view distance (tiles, 8 to 16) sets the fade's distances and the far plane: the scene's own where it has a far plane, else
    /// <paramref name="viewDistance"/>. The game's own sky is not touched.
    /// </summary>
    public static SceneAtmosphere AtClock(in SceneAtmosphere atmosphere, int hhmm, int viewDistance = Sky.DefaultViewDistance)
    {
        var sky = new Sky { ViewDistance = atmosphere.YonDistance > 0 ? (int)(atmosphere.YonDistance / TileSize) : viewDistance };
        sky.Reset(Outdoors, underwater: false, skyType: Sky.Inside, (uint)hhmm);
        return With(atmosphere, sky) with { WorldClock = hhmm };
    }

    /// <summary>
    /// The sky inside a building (interior <paramref name="area"/>), made afresh by the core's sky: black fade colour at percent 255, the light's fade from
    /// 10,240 to 16,384 units and the far plane at 16,384 (no clock or view distance takes part). A recorded scene carries only the fade colour and percent.
    /// </summary>
    public static SceneAtmosphere Inside(in SceneAtmosphere atmosphere, int area)
    {
        var sky = new Sky();
        sky.Reset(area, underwater: false, skyType: Sky.Outdoors, (uint)atmosphere.WorldClock);
        return With(atmosphere, sky);
    }

    private static SceneColor Colour(int rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
}
