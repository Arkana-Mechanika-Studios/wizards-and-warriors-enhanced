namespace WW.HostApi;

/// <summary>Fog, sky and time of day for the frame (the game computes them; hosts only show them). A recorded scene has the fog and the clock only.</summary>
/// <param name="FogColor">Fog / fade colour (gFadeColor).</param>
/// <param name="FogPercent">How strongly the fog colour mixes in, percent-like value 128..255 (gSkyColorPerc).</param>
/// <param name="WorldClock">Time of day, hhmm (gWorldClock).</param>
// new: replaces the reads of gFadeColor, gSkyColorPerc and gWorldClock in the draw half of D6ProcessSpoke_
public readonly record struct SceneAtmosphere(SceneColor FogColor, int FogPercent, int WorldClock)
{
    /// <summary>The outdoor water's wave phase this frame (gWavePhase): a host waves the water's surface with it (<see cref="SceneWater"/>). 0 where the game has no water.</summary>
    public int WavePhase { get; init; }

    /// <summary>Which sky the game chose for the camera's place (ResetTheSky_'s answer; in the walk a stand-in).</summary>
    public int SkyType { get; init; }

    /// <summary>The game's rules hold a sprite's and a model's light to its range (switch 1.1.25, Fixed): no extreme light wraps to black.</summary>
    public bool SpriteLightHeld { get; init; }

    /// <summary>The camera is under the outdoor water's surface this frame.</summary>
    public bool Underwater { get; init; }

    /// <summary>Whether the game's sky below is known (the walk's ported sky); a recorded scene carries only the fog colour and percent.</summary>
    public bool HasSky { get; init; }

    /// <summary>The sky's colour by the time of day (gSkyColor): blue by day, sunset red, night, dawn.</summary>
    public SceneColor SkyColor { get; init; }

    /// <summary>How bright the sky is, 128 (night) to 255 (day) (gSkyPerc).</summary>
    public int SkyPercent { get; init; }

    /// <summary>The stars' brightness, 0 to 1 (gStarBrite).</summary>
    public float StarBrightness { get; init; }

    /// <summary>Where the world's light starts to fade into the fog colour, in world units (gLightFullOff).</summary>
    public float LightFullOff { get; init; }

    /// <summary>Where it has faded out (gLightFadeOff).</summary>
    public float LightFadeOff { get; init; }

    /// <summary>The far plane, in world units: nothing of the world is drawn past it (gYonDist; the view distance in tiles times 1,024). 0 where the game gives none.</summary>
    public float YonDistance { get; init; }

    /// <summary>The sky band's dimming: 0 by day, 1 at dawn and dusk, -1 by night (gDimBright), with its colour weights (gDimBrightRED, GREEN, BLUE).</summary>
    public (int Mode, SceneColor Weights) SkyDim { get; init; }
}
