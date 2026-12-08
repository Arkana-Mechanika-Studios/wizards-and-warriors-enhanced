using WW.Core.Creatures;
using WW.Core.Sound;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>The world's sounds made for the walk: placed at creatures and terrain props, each sound as long as its file.</summary>
// new: the walk's making of WorldSounds, apart from the world's construction
public static class WalkSoundWiring
{
    /// <summary>
    /// The world's sounds over the cues, placed at the live creatures and terrain props; the frame's steps hear them from the main
    /// view's camera, and the seams that make sounds are given them as they are built.
    /// </summary>
    // orig: Audio__WavePlay_Ex_ (audioc.c)
    public static WorldSounds Make(SoundCues cues, CreatureTable roster, ObjectWorld world, StartingGame start) =>
        new(cues, (place, obj) => place switch
        {
            SoundPlace.Creature or SoundPlace.CreatureSpeech when obj is >= 0 and < CreatureTable.Slots && roster[obj].InUse != 0 => roster[obj].Position,
            SoundPlace.Prop => world.TerrainObjects.GetValueOrDefault(obj)?.Position,
            _ => null,
        }, sound => start.SoundLengthMs?.Invoke(sound) ?? 0);
}
