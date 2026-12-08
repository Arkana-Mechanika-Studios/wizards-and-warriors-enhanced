namespace WW.Core.Sound;

/// <summary>What stopping the looped movement and cart sounds asks of the sound.</summary>
// new: the boundary of MoveSounds; the member names the original's call it stands for
public interface IMoveSoundSeams
{
    /// <summary>A copy of a looping sound is stopped.</summary>
    // orig: Audio__WaveStopDup_ (audioc.c) seam: the sound
    void StopDuplicate(int sfx, int duplicate);
}

/// <summary>The sound effects the walk and the cart loop: the one playing, the one asked for next, and the copy of the playing one (-1 for none of each).</summary>
// orig: _gMoveSFX, _gNewMoveSFX, _gMoveSFXDup (monster.c)
// orig: _gCartSFX, _gNewCartSFX, _gCartSFXDup (monster.c)
// orig: _gPantTimer, _gRiggTimer (monster.c)
public sealed class MoveSounds(IMoveSoundSeams seams)
{
    private const int None = -1;

    /// <summary>The movement sound playing (<c>gMoveSFX</c>), -1 none.</summary>
    public int Move { get; set; } = None;

    /// <summary>The movement sound asked for (<c>gNewMoveSFX</c>), -1 none.</summary>
    public int NewMove { get; set; } = None;

    /// <summary>The copy of the movement sound (<c>gMoveSFXDup</c>), -1 none.</summary>
    public int MoveDuplicate { get; set; } = None;

    /// <summary>The cart sound playing (<c>gCartSFX</c>), -1 none.</summary>
    public int Cart { get; set; } = None;

    /// <summary>The cart sound asked for (<c>gNewCartSFX</c>), -1 none.</summary>
    public int NewCart { get; set; } = None;

    /// <summary>The copy of the cart sound (<c>gCartSFXDup</c>), -1 none.</summary>
    public int CartDuplicate { get; set; } = None;

    /// <summary>The creature the cart sound comes from (<c>gCartMON</c>), -1 none.</summary>
    // orig: _gCartMON (monster.c)
    public int CartCreature { get; set; } = None;

    /// <summary>The time to the next pant of a running member (<c>gPantTimer</c>, ms), 0 none.</summary>
    public int PantTimer { get; set; }

    /// <summary>The time to the next swim or creak sound of a member in the water or on a ship (<c>gRiggTimer</c>, ms), 0 none.</summary>
    public int RiggTimer { get; set; }

    /// <summary>Each sound with a copy has it stopped; then none plays and none is asked for.</summary>
    // orig: KillMoveSFX_ (monster.c); as the original behaves
    public void Kill()
    {
        if (MoveDuplicate >= 0)
        {
            seams.StopDuplicate(Move, MoveDuplicate);
            MoveDuplicate = None;
        }
        NewMove = Move = None;
        if (CartDuplicate >= 0)
        {
            seams.StopDuplicate(Cart, CartDuplicate);
            CartDuplicate = None;
        }
        NewCart = Cart = None;
    }
}

/// <summary>The stage's loops stopped as the original's <c>Audio__WaveStopDup_</c> does.</summary>
// orig: Audio__WaveStopDup_ (audioc.c)
public static class MoveSoundStops
{
    /// <summary>The seam that stops a copy of a looping sound on a stage.</summary>
    public static IMoveSoundSeams On(SoundStage stage) => new StageStops(stage);

    // new: the seam over the stage
    private sealed class StageStops(SoundStage stage) : IMoveSoundSeams
    {
        public void StopDuplicate(int sfx, int duplicate) => stage.Stop(duplicate);
    }
}
