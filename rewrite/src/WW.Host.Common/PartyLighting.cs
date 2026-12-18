using System.Numerics;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Common;

// new: Horizontal travel for each unit a ray descends, and the opacity of the projection.
internal readonly record struct ShadowLight(Vector2 Slope, float Opacity)
{
    public static readonly ShadowLight Contact = new(Vector2.Zero, 0.21f);

    // Keep shadows local even when a light is nearly level with the feet.
    public static ShadowLight From(Vector3 towardsLight, float opacity)
    {
        var away = new Vector2(-towardsLight.X, -towardsLight.Z);
        var height = Math.Max(towardsLight.Y, away.Length() / 1.35f);
        return new ShadowLight(height > 0 ? away / height : Vector2.Zero, opacity);
    }
}

// new: Choose light at the character, so orbiting the camera cannot rotate or switch its shadow.
internal sealed class PartyLighting(SceneAssets assets, IReadOnlyList<string> models)
{
    private const float TorsoHeight = 850f;
    private const float SunTraceLength = 6000f;
    private readonly LightSources _sources = new(models);

    public (ShadowLight Main, ShadowLight Other) At(CameraSpace space, in SceneFrame scene, Vector3 feet, int? clock)
    {
        var torso = feet + Vector3.UnitY * TorsoHeight;
        if (SkyDirections.HasSun(scene))
        {
            var sky = scene.Atmosphere;
            if (clock.HasValue || !sky.HasSky)
            {
                sky = SkyScene.AtClock(sky, clock ?? sky.WorldClock);
            }
            var sun = SkyDirections.Sun(sky.WorldClock);
            // The original sky value measures darkness, from 128 at full daylight to 255 at night.
            var daylight = Math.Clamp((255 - sky.SkyPercent) / 127f, 0f, 1f);
            if (daylight <= 0 || sun.Y <= 0 || !space.LightReaches(scene, torso, sun * SunTraceLength))
            {
                return (ShadowLight.Contact, default);
            }
            return (ShadowLight.From(sun, 0.6f * MathF.Sqrt(daylight)), default);
        }

        return Nearby(space, scene, feet, torso);
    }

    private (ShadowLight Main, ShadowLight Other) Nearby(CameraSpace space, in SceneFrame scene, Vector3 feet, Vector3 torso)
    {
        ShadowLight main = default, other = default;
        foreach (var light in _sources.Find(scene, torso, scene.TimeMs, assets))
        {
            if (light.Distance >= light.Reach || light.At.Y <= feet.Y)
            {
                continue;
            }
            var fade = 1 - light.Distance / light.Reach;
            var weight = fade * fade * light.Colour.X;
            if (weight < 1f / 255 || weight <= other.Opacity || !space.LightReaches(scene, torso, light.At - torso))
            {
                continue;
            }
            var candidate = ShadowLight.From(light.At - feet, weight);
            if (weight > main.Opacity)
            {
                other = main;
                main = candidate;
            }
            else
            {
                other = candidate;
            }
        }

        // Two separate silhouettes fade past one another between lamps. Bound their combined darkness.
        var total = main.Opacity + other.Opacity;
        if (total == 0)
        {
            return (ShadowLight.Contact, default);
        }
        var scale = Math.Min(1f, 0.57f / total);
        return (main with { Opacity = main.Opacity * scale }, other with { Opacity = other.Opacity * scale });
    }
}
