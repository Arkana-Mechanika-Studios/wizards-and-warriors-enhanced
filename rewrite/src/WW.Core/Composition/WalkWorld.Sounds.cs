using WW.Core.Sound;

namespace WW.Core.Composition;

// new: the walk's sound wiring that has a place of its own: the member's move sounds, the cart, the beast's blasts, the props' records
public sealed partial class WalkWorld
{
    /// <summary>The steered member's movement sounds and the cart's.</summary>
    public MovementSounds MoveSound { get; private set; } = null!;

    /// <summary>The level's props' records, by object slot.</summary>
    internal IReadOnlyDictionary<int, StartingProp> PropKinds => _start.Props;

    // the member's move sounds: a looping step sound and gasps (the pant and creak timers draw from the game's generator, as the original's)
    // orig: MoveInTheWorld_ (monster.c); the sound part
    private void WireTheSounds(StartingGame start)
    {
        _partySeams.Sounds = Sounds;
        _partySeams.Movement = MoveSound = new MovementSounds(new MoveSounds(MoveSoundStops.On(Sounds.Stage)), Sounds, _random, member => Party[member]?.Sex == 1, () => _frameMs, start.Spoke);
    }
}
