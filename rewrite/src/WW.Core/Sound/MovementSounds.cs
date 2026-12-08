using WW.Core.PartyMovement;

namespace WW.Core.Sound;

/// <summary>
/// The sound the steered member's move makes: which looping sound plays (wading, swimming, a horse's hooves, running, a ship's creak), the gasps of a swimmer
/// coming up and of a runner, and the loop's switch. The draws of the pant and creak timers are the game's own generator's, so they are made whether or not
/// anything is heard.
/// </summary>
// orig: MoveInTheWorld_ (monster.c); the sound part, as the original behaves
// C: the original asks DirectSound for a copy of the loop; the loop here is the stage's followed voice, which a stop ends
public sealed class MovementSounds(MoveSounds state, WorldSounds sounds, GameRandom random, Func<int, bool> female, Func<int> frameMs, int spoke)
{
    // orig: MoveInTheWorld_ (monster.c); the sound numbers it stores in gNewMoveSFX or plays (MONSOUND.DAT)
    private const int WadeIndoors = 49, WadeBsp = 685, WadeOutdoors = 683, Swim = 684, HorseWalk = 677, HorseRun = 678, RunIndoors = 688, ShipCreak = 695, ShipCreakOne = 697;
    private const int GaspMale = 662, GaspFemale = 665;
    // orig: MoveInTheWorld_ (monster.c); the float 16.0 (the step that sounds), the double 1512 (the wading depth)
    private const float SoundStep = 16f;
    private const double WadeLevel = 1512.0;
    private const int RiggSpan = 3500, PantSpan = 5000, ShipSpoke = 9, Unset = -1;

    /// <summary>What this move sounds like: the sound to loop now, the one-shot gasps and creaks, and the loop's switch.</summary>
    // orig: MoveInTheWorld_ (monster.c); the sound part
    public void Choose(MovementSoundFacts f)
    {
        state.NewMove = Wanted(f);
        Switch(f.Member);
    }

    /// <summary>A cart moves a creature: its rolling sound is asked for, to be started or kept by the next <see cref="CartFrame"/>.</summary>
    // C: the events' creature-move step (events.c) sets gCartMON to the creature and gNewCartSFX to 698
    public void Cart(int creature, int sound)
    {
        state.CartCreature = creature;
        state.NewCart = sound;
    }

    /// <summary>
    /// The frame's start: a cart sound that changed stops the copy playing and, when one is asked for and a creature carries it, starts it looping on the
    /// creature; then the next frame must ask again.
    /// </summary>
    // orig: MonsterUpdate_ (monster.c)
    public void CartFrame()
    {
        if (state.Cart != state.NewCart)
        {
            if (state.CartDuplicate >= 0)
            {
                sounds.Stage.Stop(state.CartDuplicate);
                state.CartDuplicate = Unset;
            }
            state.Cart = state.NewCart;
            if (state.NewCart != Unset && state.CartCreature != Unset)
            {
                state.CartDuplicate = sounds.Stage.Play(state.NewCart, SoundPlace.Creature, state.CartCreature, default, looping: true);
            }
        }
        state.NewCart = Unset;
    }

    // orig: MoveInTheWorld_ (monster.c); the chain: water, a mount's hooves, running, else nothing (a run's end may gasp once)
    private int Wanted(MovementSoundFacts f)
    {
        if (f.Water != 0 && !X87.Below(f.WaterY + WadeLevel, f.FeetY))
        {
            return InWater(f);
        }
        if (f.AnimalMount && X87.AboveOrEqual(f.Length, SoundStep))
        {
            return f.Running ? HorseRun : HorseWalk;
        }
        if (f.Running && X87.AboveOrEqual(f.FlatLength, SoundStep))
        {
            if (Ticked(state.PantTimer, PantSpan, t => state.PantTimer = t))
            {
                Gasp(f.Member);
            }
            return RunIndoors + (f.Area == Unset ? 1 : 0);
        }
        state.RiggTimer = 0;
        if (state.PantTimer != 0)
        {
            state.PantTimer = 0;
            if (random.Next(2) != 0)
            {
                Gasp(f.Member);
            }
        }
        return Unset;
    }

    // orig: MoveInTheWorld_ (monster.c);: liquid 2, a swimmer, one coming up, a ship, wading
    private int InWater(MovementSoundFacts f)
    {
        if (f.Water == 2)
        {
            return WadeBsp;
        }
        if (f.HeadDepth < 0)
        {
            if (spoke != ShipSpoke)
            {
                return Swim;
            }
            if (Ticked(state.RiggTimer, RiggSpan, t => state.RiggTimer = t))
            {
                sounds.Creature(Swim, f.Member);
            }
            return Unset;
        }
        if (state.NewMove == Swim)
        {
            Gasp(f.Member);
        }
        if (f.Ship)
        {
            if (Ticked(state.RiggTimer, RiggSpan, t => state.RiggTimer = t))
            {
                sounds.Creature(ShipCreakOne, f.Member);
            }
            return ShipCreak;
        }
        return f.Area == Unset ? WadeOutdoors : WadeIndoors;
    }

    // orig: MoveInTheWorld_ (monster.c): a timer that is 0 draws its span and waits; one still running counts the frame down; one that has run out
    // draws again and fires. The span is the draw plus the span.
    private bool Ticked(int timer, int span, Action<int> set)
    {
        if (timer == 0)
        {
            set(random.Next(span) + span);
            return false;
        }
        if (timer > frameMs())
        {
            set(timer - frameMs());
            return false;
        }
        set(random.Next(span) + span);
        return true;
    }

    // orig: NetMsg_SFX_Ex_ (network.c); the gasp, type 1 on the member: the female's or the male's
    private void Gasp(int member) => sounds.Creature(female(member) ? GaspFemale : GaspMale, member);

    // orig: MoveInTheWorld_ (monster.c): a changed loop stops the copy playing and starts the new one on the member (type 1, looping)
    private void Switch(int member)
    {
        if (state.Move == state.NewMove)
        {
            return;
        }
        if (state.MoveDuplicate >= 0)
        {
            sounds.Stage.Stop(state.MoveDuplicate);
            state.MoveDuplicate = Unset;
        }
        state.Move = state.NewMove;
        if (state.NewMove != Unset)
        {
            state.MoveDuplicate = sounds.Stage.Play(state.NewMove, SoundPlace.Creature, member, default, looping: true);
        }
    }
}
