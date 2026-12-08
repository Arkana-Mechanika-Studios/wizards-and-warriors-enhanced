using WW.Core.Events;
using WW.Core.Sound;

namespace WW.Core.Composition;

/// <summary>The walk's answer to the props' and entities' sounds: the world's placed sounds (silent where the host gave none).</summary>
// new: the composition; the rules are PropSounds and EntitySounds (WW.Core.Events)
// orig: Audio__WavePlay_Ex_, Audio__WaveStopDup_ (audioc.c); real through SoundStage
public sealed class WalkEntitySoundSeams(Func<WorldSounds?> sounds, Func<int, int, Vec3> entityPlace, Func<bool> soundOff) : IEntitySoundSeams
{
    /// <inheritdoc/>
    // C: a prop's far radius is the place's z (SoundStage's extra); a prop's sound loops; no voice: -1
    // C: the original's start returns -1 at once with the sound off (the oracle's runs), and an entity keeps that answer in its saved data
    public int Play(int sound, int loop, SoundPlace place, int who, Vec3 at) => soundOff() ? -1 :
        sounds()?.Stage.Play(sound, place, who, place == SoundPlace.Prop ? at with { Z = 0f } : at, loop != 0, place == SoundPlace.Prop ? at.Z : 0f) ?? -1;

    /// <inheritdoc/>
    public void Stop(int sound, int voice)
    {
        if (voice > 0)
        {
            sounds()?.Stage.Stop(voice);
        }
    }

    /// <inheritdoc/>
    public Vec3 EntityPlace(int bsp, int entity) => entityPlace(bsp, entity);
}
