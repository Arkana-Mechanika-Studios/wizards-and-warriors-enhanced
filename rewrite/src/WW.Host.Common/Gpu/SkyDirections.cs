using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common.Gpu;

// new: The sky and ground shadows must agree on the sun's position, independent of the viewing direction.
internal static class SkyDirections
{
    private const int Turn = 1024;

    public static bool HasSun(in SceneFrame scene) => scene.InteriorBspId < 0 && scene.Spoke is 0 or 3 or 11;

    /// <summary>The sun's direction at a time of day (hhmm): a turn of the x-y plane, overhead at noon.</summary>
    // orig: SetSunPosition_, SpaceSphericalVector_ (stars.c); angle (160 * (minutes - 720) / 360 + 1280) % 1024 at elevation 0
    public static Vector3 Sun(int clock) => OnTurn(((160 * ((60 * (clock / 100)) + (clock % 100) - 720) / 360) + 1280) % Turn);

    /// <summary>The moon's direction at a time of day (hhmm): its own faster turn, overhead at midnight.</summary>
    // orig: SetMoonPosition_ (stars.c): minutes before noon count as the next day's; angle (160 * (minutes - 1440) / 240 + 1280) % 1024
    public static Vector3 Moon(int clock)
    {
        var minutes = (60 * (clock / 100)) + (clock % 100);
        minutes += minutes < 720 ? 1440 : 0;
        return OnTurn(((160 * (minutes - 1440) / 240) + 1280) % Turn);
    }

    // SpaceSphericalVector_(0, angle, r): (cos angle, sin angle, 0), the turn in steps of 1/1024
    private static Vector3 OnTurn(int angle) => new(MathF.Cos(angle * MathF.Tau / Turn), MathF.Sin(angle * MathF.Tau / Turn), 0);
}
