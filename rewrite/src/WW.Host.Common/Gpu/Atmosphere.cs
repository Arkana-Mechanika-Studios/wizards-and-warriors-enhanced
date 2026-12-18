using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Common.Gpu;

/// <summary>
/// The look of the air for a frame: outdoors the level's sky band with a fog that fades the distance; inside a building a fade to the game's
/// colour there (black, from 10,240 to 16,384 units: the game's inside sky); under water a fog of the water's colour. Where the scene carries the game's sky (the walk: <see cref="SceneAtmosphere.HasSky"/>; a recorded
/// scene outdoors: the sky made from its clock), its colours rule as the original's software renderer draws them: above the band
/// the sky's colour (D6ReadyCanvas_ fills it), the band moved to the sky's colour and dimmed toward it at dawn, dusk and night (MakeSkyPal2K565_), below the horizon
/// trees their fill pattern faded (RemapFillPatterns_); the world's colours are its palettes' plain shades (the palettes are not faded: per-pixel colouring is on), and
/// every pixel of the world is taken toward the fade colour by its depth (<see cref="PixelFog"/>) from <see cref="SceneAtmosphere.LightFullOff"/> to
/// <see cref="SceneAtmosphere.LightFadeOff"/>, by at most the sky's percent; nothing of the world past the far plane (<see cref="SceneAtmosphere.YonDistance"/>).
/// With neither, our own day curve (<see cref="DayLight"/>) and the band's own colours.
/// </summary>
/// <param name="band">The level's sky band, or null.</param>
// new: no original counterpart; draws what SetSkyColor_, SetSkyFade_, RPal__Update_ and D6DrawHorizonSKY_ leave, in its own way
internal sealed class Atmosphere(TextureImage? band)
{
    /// <summary>Where the fog starts outdoors, in world units.</summary>
    public const float FogStart = 9000f;

    /// <summary>Where it is whole outdoors: just inside the far objects' reach (WalkScene.FarRange), so nothing pops in.</summary>
    public const float FogEnd = 39000f;

    // the band's misty middle rows give the horizon; its top row the sky above it
    private readonly Vector3 _horizon = band is null ? new Vector3(0.62f, 0.68f, 0.75f) : Mean(band, 0.40f, 0.62f);
    private readonly Vector3 _bandTop = band is null ? new Vector3(0.20f, 0.35f, 0.70f) : Mean(band, 0f, 0.05f);

    /// <summary>The band's lowest row lies this far below the horizon and its top this far above, as sines of the elevation.</summary>
    public static (float Bottom, float Top) BandSpan => (-0.035f, 0.36f);

    /// <summary>What a frame's air is.</summary>
    /// <param name="FogColour">rgb the fog's colour, a how much of it at most.</param>
    /// <param name="FogStart">Where it starts.</param>
    /// <param name="FogEnd">Where it is whole.</param>
    /// <param name="DayLight">The day's light, 0 to 1.</param>
    /// <param name="Zenith">The sky straight up.</param>
    /// <param name="Horizon">The sky at and below the horizon.</param>
    /// <param name="ShowSky">Whether the sky is drawn (outdoors, above water).</param>
    /// <param name="Clear">The colour behind everything where no sky is drawn.</param>
    /// <param name="Veil">How much of the horizon colour lies over the band (a recorded scene's fog percent), 0 to 1.</param>
    /// <param name="PaletteFade">How much of the fade colour the horizon trees' palette takes (the game's palette fade, RPal__SetColor_: the percent's low byte / 256).</param>
    /// <param name="BandShift">What the band's colours move by (the sky's colour less the day's blue, 0 to 1 a channel).</param>
    /// <param name="BandDim">rgb how far the band is mixed toward <paramref name="SkyColour"/> (the dim weights / 256), a 1 when it is.</param>
    /// <param name="SkyColour">The game's sky colour (gSkyColor).</param>
    /// <param name="Far">Nothing of the world is drawn past this depth (the game's far plane); 0: no limit but the fog's end.</param>
    /// <param name="Stars">The stars' brightness, 0 (none, by day) to 1 (gStarBrite).</param>
    // new: no original counterpart
    public readonly record struct Look(Vector4 FogColour, float FogStart, float FogEnd, float DayLight, Vector3 Zenith, Vector3 Horizon, bool ShowSky, Vector3 Clear, float Veil = 0,
        float PaletteFade = 0, Vector3 BandShift = default, Vector4 BandDim = default, Vector3 SkyColour = default, float Far = 0, float Stars = 0)
    {
        /// <summary>How far a pass draws: the far plane, or the fog's end without one.</summary>
        public float Farthest => Far > 0 ? Far : FogEnd;
    }

    // the forest's floor below the horizon trees: two patterns of two colours each
    // orig: _treePatternRGB (d6spoke.c)
    private static (int R, int G, int B) TreeFloor(int i) => i switch
    {
        0 => (0x29, 0x21, 0x00),
        1 => (0x29, 0x18, 0x00),
        2 => (0x1F, 0x13, 0x00),
        _ => (0x2F, 0x21, 0x00),
    };

    private const int TreeFloorColours = 4;

    // the day's blue as the band palette subtracts it (origSkyRGB[0] masked by 0xF8, 0xFC, 0xF8: MakeSkyPal2K565_)
    private static readonly Vector3 DayBlue = new Vector3(0x30, 0x68, 0xC0) / 255f;

    /// <summary>
    /// The view distance in tiles (8 to 16) a recorded scene was played with (the scene tap does not record it: the original's graphics options set it); 12 unless
    /// told, what the oracle's runs on this machine start with (StartingGame.ViewDistance: the medium options, slider 50).
    /// </summary>
    public int RecordedViewDistance { get; set; } = 12;

    /// <summary>The air of a frame; <paramref name="clock"/> (hhmm) stands for the game's clock when given (a picture's look at another time of day).</summary>
    // orig: Card_InitLightFade_ (d6spoke.c); our renderer's own fog and view distance
    public Look For(in SceneFrame scene, int? clock = null)
    {
        if (scene.Atmosphere.HasSky)
        {
            var outdoors = !scene.Atmosphere.Underwater && scene.InteriorBspId < 0;
            return GameSky(scene, clock is { } at && outdoors ? SkyScene.AtClock(scene.Atmosphere, at) : scene.Atmosphere);
        }
        var day = DayLight(clock ?? scene.Atmosphere.WorldClock);
        if (scene.Atmosphere.Underwater)
        {
            var green = new Vector3(0.05f, 0.22f, 0.24f) * day;
            return new Look(new Vector4(green, 1f), 200f, 6000f, day * 0.8f, green, green, false, green);
        }
        if (scene.InteriorBspId >= 0)
        {
            // a recorded scene inside a building: the game's inside sky (ResetTheSky_), as the walk makes it
            return GameSky(scene, SkyScene.Inside(scene.Atmosphere, scene.InteriorBspId));
        }
        var fog = scene.Atmosphere.FogColor;
        if (fog != default)
        {
            // a recorded scene outdoors (the scene tap's fade colour and percent and the game's clock): the game's sky made from its clock, as the walk makes it
            // (SetSkyColor_ and kin give the recorded fade colour and percent from the clock: SkyTests), so a recorded frame is drawn as the walk draws it
            return GameSky(scene, SkyScene.AtClock(scene.Atmosphere, clock ?? scene.Atmosphere.WorldClock, RecordedViewDistance));
        }
        var night = new Vector3(0.55f, 0.65f, 1f);
        var tint = Vector3.Lerp(night, Vector3.One, Smooth(0.35f, 1f, day));
        var horizon = _horizon * tint * day;
        var zenith = Vector3.Lerp(_bandTop * 0.75f, new Vector3(0.10f, 0.20f, 0.45f), 0.5f) * tint * day;
        return new Look(new Vector4(horizon, 1f), FogStart, FogEnd, day, zenith, horizon, band is not null, horizon);
    }

    // the game's own colours (the walk's ported sky): the world fogged by depth toward the fade colour, by at most the percent / 255, over the game's light fade
    // (SetSkyFade_: from 8,136 to 16,358 units by day, 1,024 to 13,107 by night; inside 10,240 to 16,384; under water 0 to 16,384), to the game's far plane
    // orig: D6ProcessSpoke_ (d6spoke.c); its Pix_ChangePixTables_ call with gFadeColor, gSkyColorPerc, gLightFadeOff, gLightFullOff; gYonDist
    // orig: D6ReadyCanvas_ (d6spoke.c); the sky's colour above the band's top (gD6StarHorizonClip), the trees' fill pattern below their bottom
    private Look GameSky(in SceneFrame scene, in SceneAtmosphere air)
    {
        var fade = Colour(air.FogColor);
        var fog = new Vector4(fade, air.FogPercent / 255f);
        var paletteFade = (air.FogPercent & 0xFF) / 256f;
        var (start, end) = air.LightFadeOff > air.LightFullOff ? (air.LightFullOff, air.LightFadeOff) : (FogStart, FogEnd);
        if (air.Underwater || scene.InteriorBspId >= 0)
        {
            return new Look(fog, start, end, 1f, fade, fade, false, fade, PaletteFade: paletteFade, Far: air.YonDistance);
        }
        var sky = Colour(air.SkyColor);
        var (mode, weights) = air.SkyDim;
        var dim = mode != 0 ? new Vector4(new Vector3(weights.R, weights.G, weights.B) / 256f, 1f) : Vector4.Zero;
        return new Look(fog, start, end, 1f, sky, FloorFill(air.FogColor, air.FogPercent), band is not null, fade, 0f, paletteFade, sky - DayBlue, dim, sky,
            air.YonDistance * WalkScene.DrawnFurther, air.StarBrightness);
    }

    /// <summary>The mean colour of the horizon trees' fill pattern faded toward <paramref name="fade"/> by <paramref name="percent"/> (its low byte), 0 to 1 a channel.</summary>
    // orig: RemapFillPatterns_ (d6spoke.c); each colour masked to 565, times 255 - perc, plus the fade colour times perc, each over 256
    // new: the mean of the four pattern colours (the original lays them as a 2 x 2 dither)
    public static Vector3 FloorFill(SceneColor fade, int percent)
    {
        var p = percent & 0xFF;
        var sum = Vector3.Zero;
        for (var i = 0; i < TreeFloorColours; i++)
        {
            var (r, g, b) = TreeFloor(i);
            sum += new Vector3(Mix(r & 0xF8, fade.R, p), Mix(g & 0xFC, fade.G, p), Mix(b & 0xF8, fade.B, p));
        }
        return sum / (TreeFloorColours * 255f);
    }

    private static int Mix(int colour, int fade, int percent) => (((255 - percent) * colour) >> 8) + ((percent * fade) >> 8);

    private static Vector3 Colour(SceneColor colour) => new Vector3(colour.R, colour.G, colour.B) / 255f;

    /// <summary>The day's light at a time of day (hhmm): 1 from 7:30 to 17:30, 0.35 from 21:00 to 4:00, smooth between.</summary>
    public static float DayLight(int hhmm)
    {
        var hours = (hhmm / 100) + (hhmm % 100 / 60f);
        var morning = Smooth(4f, 7.5f, hours);
        var evening = 1 - Smooth(17.5f, 21f, hours);
        return 0.35f + (0.65f * Math.Min(morning, evening));
    }

    private static float Smooth(float from, float to, float x)
    {
        var t = Math.Clamp((x - from) / (to - from), 0f, 1f);
        return t * t * (3 - (2 * t));
    }

    // the mean colour of a band of rows (fractions of the height), 0 to 1 a channel
    private static Vector3 Mean(TextureImage image, float from, float to)
    {
        var sum = Vector3.Zero;
        var count = 0;
        for (var y = (int)(from * image.Height); y < Math.Max((int)(to * image.Height), (int)(from * image.Height) + 1); y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var at = ((y * image.Width) + x) * 4;
                sum += new Vector3(image.Rgba[at], image.Rgba[at + 1], image.Rgba[at + 2]);
                count++;
            }
        }
        return sum / (count * 255f);
    }
}

/// <summary>
/// The dynamic lights of a frame: the scene's own (the lights the spell effects cast) and, from what the scene shows, props whose model is a fire, a torch,
/// a brazier, a candle or a lamp give a flickering warm light. The game exposes no light sources of its own yet;
/// the nearest <see cref="Most"/> to the eye are kept.
/// </summary>
// new: no original counterpart; a host choice standing in for the original's light lists (D6GetPointLight_ and the emitters' glows) until the core exposes them
internal sealed class LightSources(IReadOnlyList<string> modelNames)
{
    /// <summary>The most lights a frame (world.hlsl's MostLights).</summary>
    public const int Most = 16;

    private static readonly IReadOnlyList<string> Fiery = ["fire", "torch", "brazier", "candle", "lamp", "lantern"];
    private readonly Dictionary<int, bool> _fiery = [];
    private readonly List<(Vector3 At, float Reach, Vector3 Colour, float Distance)> _found = [];

    /// <summary>For shadows the reference point is a character. Use the flame's actual attachment and the spell's object radius.</summary>
    public IReadOnlyList<(Vector3 At, float Reach, Vector3 Colour, float Distance)> Find(in SceneFrame scene, Vector3 eye, uint timeMs,
        SceneAssets? shadowAssets = null)
    {
        _found.Clear();
        foreach (ref readonly var o in scene.ObjectSpan)
        {
            if (!o.Visible || o.Kind != SceneObjectKind.Prop || (uint)o.ModelId >= modelNames.Count)
            {
                continue;
            }
            var flame = shadowAssets?.FlamePosition(modelNames[o.ModelId], o);
            if (flame.HasValue || IsFiery(o.ModelId))
            {
                // a flicker of its own: two sines at the prop's own phase
                var phase = (o.Id.Value * 1.7f) + (timeMs * 0.001f);
                var flicker = 0.85f + (0.1f * MathF.Sin(phase * 7.3f)) + (0.05f * MathF.Sin(phase * 13.1f));
                var at = flame ?? new Vector3(o.Position.X, o.Position.Y + 300f, o.Position.Z);
                Add(at, flame.HasValue ? 4096f : 2600f, new Vector3(1.1f, 0.62f, 0.28f) * flicker, eye);
            }
        }
        foreach (ref readonly var light in scene.LightSpan)
        {
            // the rules' own effect lights: warm, as far as the original lights the level's surfaces (the terrain's 2,048, an interior's 128)
            var reach = shadowAssets is null ? light.WorldRadius : light.ObjectRadius;
            var strength = shadowAssets is null ? 1f : Math.Max(0, light.Intensity / 5f);
            Add(new Vector3(light.Position.X, light.Position.Y, light.Position.Z), reach, new Vector3(0.8f, 0.5f, 0.25f) * strength, eye);
        }
        // The shader takes the nearest lights. Shadows select by strength after testing for walls.
        if (shadowAssets is not null)
        {
            return _found;
        }
        _found.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        if (_found.Count > Most)
        {
            _found.RemoveRange(Most, _found.Count - Most);
        }
        return _found;
    }

    private void Add(Vector3 at, float reach, Vector3 colour, Vector3 eye) => _found.Add((at, reach, colour, Vector3.Distance(at, eye)));

    private bool IsFiery(int modelId)
    {
        if (!_fiery.TryGetValue(modelId, out var fiery))
        {
            var name = modelId >= 0 && modelId < modelNames.Count ? Path.GetFileName(modelNames[modelId]) : "";
            fiery = Fiery.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));
            _fiery[modelId] = fiery;
        }
        return fiery;
    }
}
