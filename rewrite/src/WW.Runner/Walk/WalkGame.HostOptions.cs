using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Menus;

namespace WW.Runner.Walk;

// new: the game room's two host options of a session: Protect the talker
// and Shared time-phase with the host's pause. No original counterpart: the original's network game was real time only (its time key and pause key did
// nothing there) and its talk held only the random encounters' creatures. With the room's Original choices (the defaults) nothing here acts; single play
// never reaches it (every step asks for a session first).
public sealed partial class WalkGame
{
    /// <summary>
    /// The room's talks option is Protect the talker (D17): while a player's member talks with an NPC, no creature targets, attacks or hurts it (spells and
    /// area effects included), and the member cannot move or act until the talk ends (<see cref="Core.Composition.WalkWorld.ShieldTalkers"/>). False: the
    /// original's way (the world runs on; only the random encounters' creatures are held).
    /// </summary>
    public bool ProtectsTalkers { get; set; }

    /// <summary>
    /// The room's time-phase option is Shared time-phase (D18): each player's time key asks for the time-phase or withdraws, every player in the world is told
    /// who asks and how many of how many; the time-phase runs while every player in the world asks and stops as soon as one withdraws (the players in their
    /// towns do not count); and the host's pause key pauses the world for everyone until the host lifts it. False: the original's real time only.
    /// </summary>
    public bool SharedTimePhase { get; set; }

    /// <summary>The words of the session's own lines in the world (D18's asks, the host's pause): the host's language.</summary>
    public MultiplayerWords Words { get; set; } = MultiplayerWords.English;

    /// <summary>The host holds the session paused (D18): the world stands still and every player in it sees the pause card until the host lifts it.</summary>
    public bool Paused { get; private set; }

    // the shared time-phase as the players were last told (the world's own clock is set to it before each step: a level starts in real time)
    private bool _phaseShared;

    // before a session's frame: the talkers shielded for this step (D17); the shared time-phase set from the asks of the players in the world (D18); while
    // the host holds the pause, a card for every player in the world (one that entered since, or closed its own) and none once the host left the world
    private void HostOptionsBeforeFrame()
    {
        if (!_world.InSession)
        {
            return;
        }
        _world.ShieldTalkers(ProtectsTalkers);
        if (!SharedTimePhase)
        {
            return;
        }
        var inWorld = _seats.Where(InTheWorld).ToList();
        foreach (var seat in _seats.Where(s => !InTheWorld(s)))
        {
            seat.AsksTimePhase = false;                 // a player in its town (or away) asks nothing; back in the world it asks again
        }
        var shared = inWorld.Count > 0 && inWorld.All(s => s.AsksTimePhase);
        if (shared != _phaseShared)
        {
            _phaseShared = shared;
            if (_world.Messages is { } messages)
            {
                Tell(messages.Say.PhaseClock(shared));      // the original's own line of its time key (2900, 2901), to every player in the world
            }
        }
        _world.SharePhaseClock(shared);
        if (Paused && !InTheWorld(_seats[0]))
        {
            LiftThePause();
        }
        if (Paused)
        {
            foreach (var seat in inWorld.Where(s => s.Question is null))
            {
                ShowThePause(seat);
            }
        }
    }

    // a seat's player has its member in the world (not in its town, not away)
    private bool InTheWorld(WalkSeat seat) =>
        !seat.InTown && !seat.Away && seat.Front is { LeftTheWorld: false } front && _world.Fronts.Contains(front);

    // the time key of the seat in play in a session with the shared time-phase (D18): its ask switched, every player in the world told who and how many
    // orig: Cmd_TogglePhaseClock_ (cmd.c): the key's command; in a network game it did nothing (its gMultiPlayer test)
    // DIVERGENCE (D18 of the multiplayer design note, a host option): the key asks for the shared time-phase instead
    private void AskTimePhase()
    {
        var seat = _seat;
        if (!InTheWorld(seat))
        {
            return;
        }
        seat.AsksTimePhase = !seat.AsksTimePhase;
        var inWorld = _seats.Where(InTheWorld).ToList();
        var asking = inWorld.Count(s => s.AsksTimePhase);
        var name = seat.PlayerName ?? MemberName(_world.Steered);
        Tell(Words.Of(seat.AsksTimePhase ? "mp.world.phaseAsks" : "mp.world.phaseWithdraws", name, asking.ToString(System.Globalization.CultureInfo.InvariantCulture),
            inWorld.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    // the host's pause key in a session with the shared time-phase (D18): the session paused for everyone (the host's own card at once, the others' before
    // the next frame), or lifted when it is paused; another player's pause key does nothing
    // orig: Cmd_Pause_ (cmd.c): single play's card (string 2902); in a network game it did nothing
    // DIVERGENCE (D18 of the multiplayer design note, a host option): the host's key pauses the session
    private void HostPause()
    {
        if (!_seat.Leads || !InTheWorld(_seat))
        {
            return;
        }
        if (Paused)
        {
            LiftThePause();
            return;
        }
        Paused = true;
        Tell(Words["mp.world.paused"]);
        ShowThePause(_seat);
    }

    // a seat's pause card: the original's "paused" warning (2902); the host's answer lifts the pause, another player's closes its card only until the next
    // frame shows it again
    private void ShowThePause(WalkSeat seat)
    {
        var text = _start.Texts is { } texts ? texts.Strings.Text(PausedText) : $"string {PausedText}";
        seat.PauseCard = seat.Question = new ButtonRequest(text, new ClassicRequestLayout(), Sounds, warning: true);
        seat.Answered = seat.Leads ? _ => LiftThePause() : null;
    }

    // the pause lifted: every seat's card closed, every player in the world told
    private void LiftThePause()
    {
        Paused = false;
        foreach (var seat in _seats)
        {
            if (seat.PauseCard is { } card && seat.Question == card)
            {
                (seat.Question, seat.Answered) = (null, null);
            }
            seat.PauseCard = null;
        }
        Tell(Words["mp.world.resumed"]);
    }

    // a member's name as the walk knows it (the session's lines' fallback for a seat without a player's name)
    private string MemberName(int member) =>
        _start.Texts?.MemberNames is { } names && member >= 0 && member < names.Count && names[member] is { } n ? n : $"member {member}";
}
