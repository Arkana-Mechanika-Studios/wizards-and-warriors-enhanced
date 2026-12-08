namespace WW.Core.Composition;

// new: the walk's weather and the effects' pool whose C run time's generator the snow draws from
public sealed partial class WalkWorld
{
    /// <summary>The effects' pool of the level's tests and the C run time's generator (the plasma's, the bubbles', the snow's).</summary>
    public WalkEffectPoolSeams EffectPool { get; }

    /// <summary>The weather: the storms, the wind, the rain and the snow.</summary>
    public Atmosphere.Weather Weather { get; } = new();

    // The weather at the program's start. InitStuff_ calls InitAtmos_ before the seed a walk starts from is set, so its draws are taken from a generator of the
    // walk's own start seed and the start's draws stay the original's (UNCERTAIN: the storm's first delay is not the original's); the C run time's draws (the
    // stars, the flakes) are the walk's generator's first. A load goes on with the weather before (KeepAcrossTheLoad).
    // orig: InitStuff_ (deep6.c), InitAtmos_ (atmos.c)
    // A world that follows another (StartingGame.FollowsAnotherWorld) starts none: the program's start is not run again.
    private void StartWeather(StartingGame start)
    {
        if (!start.FollowsAnotherWorld)
        {
            Weather.Init(new GameRandom(start.RandomSeed), EffectPool.CrtRandom);
        }
    }
}
