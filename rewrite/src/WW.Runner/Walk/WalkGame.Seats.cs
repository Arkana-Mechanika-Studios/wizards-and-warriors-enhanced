using WW.Core.Composition;
using WW.Core.Sound;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: the seats: one world, a front per player; single play is the leader's seat
// alone and plays as before the seats. With more seats the world runs a multiplayer session: each seat plays its player's front (its member, view, keys,
// dialog window, lexicon) over the one world the leader's frame steps. No original counterpart: the original kept one front per machine (its globals).
public sealed partial class WalkGame
{
    // the seats in their order (0 the leader's), and the seat whose input is being played (the leader's between frames)
    private readonly List<WalkSeat> _seats = [new(0, null)];
    private WalkSeat _seat;
    // the scene of the leader's frame
    private SceneFrame _leaderScene;

    /// <summary>The last frame's overlay (the leader's seat's): a host reads it after the frame, while the game waits for the next input.</summary>
    public WalkOverlay LastOverlay
    {
        get => _seat.LastOverlay;
        private set => _seat.LastOverlay = value;
    }

    /// <summary>The seats, the leader's first; one in single play.</summary>
    public IReadOnlyList<WalkSeat> Seats => _seats;

    /// <summary>
    /// The world starts a multiplayer session with the game room's safeguard (<paramref name="safeMode"/>: 3 Safe, 2 Protected, 1 PC Guard, 0 Deathmatch)
    /// before any seat is added; <see cref="AddSeat(IReadOnlyList{int})"/> starts one at PC Guard otherwise.
    /// </summary>
    public void StartSession(int safeMode = WalkWorld.PcGuard) => StartPlayers(safeMode, WalkWorld.HostPlayer);

    private void StartPlayers(int safeMode, int firstPlayer)
    {
        if (_world.InSession)
        {
            return;
        }
        _seats[0].Front = _world.StartSession(safeMode, firstPlayer);
        LevelTargetsChanged();
        ApplyStackLimit();
        if (_home is { } home)
        {
            // the host's town is its seat's own in the session: one member at its inn, no load, no other town
            (home.MultiPlayer, _seats[0].Town) = (true, home);
            // and its message globals its own, as every player's town has them (each machine's npc.c globals in the original): the world keeps the ones it
            // shares in single play, so a world built or loaded while the host's player talks in its town (another player through a gate) does not empty the
            // town's talk's queue under its shown line, nor a guildmaster's visit start the world's ids again (v18g's crash in Gareth's talk)
            // orig: _gMsgMDRID, _gMsgID, _gMsgIDNPC, _npcMsgIDX (npc.c): one set per machine; the controller's world and its town share them only in single play
            home.Messages = new Core.Scripts.MessageTables();
        }
    }

    /// <summary>
    /// A seat for another player, owning one member of the party (D4 of the design note: one member per player); the leader's seat then owns the members no
    /// other seat owns. The first seat starts the multiplayer session (<see cref="StartSession"/>). Only tests add seats until the network (R5).
    /// </summary>
    public WalkSeat AddSeat(IReadOnlyList<int> members)
    {
        if (members.Count != 1 || !_world.World.Party.Contains(members[0]) || _seats.Skip(1).Any(s => s.Owns(members[0])))
        {
            throw new ArgumentException("a seat owns one member, in the party and owned by no other seat", nameof(members));
        }
        StartSession();
        var seat = new WalkSeat(_seats.Count, [.. members]) { Steered = members[0] };
        seat.Front = _world.AddPlayer(members[0], seat.Player);
        _seats.Add(seat);
        Reseat();
        return seat;
    }

    /// <summary>
    /// One frame of every seat: the leader's input first (its frame steps the world once for all, as <see cref="Frame"/> does), then each other seat's in
    /// seat order over the world that frame made, its player's front in place. One seat: exactly <see cref="Frame"/>. In a session each seat's frame carries
    /// its own sounds (round R4): the world's step's to every player in the world, the sounds of its own turn and its own town's to it alone; and while the
    /// world waits to load another level each player in it sees the loading message.
    /// </summary>
    /// <param name="inputs">One input per seat, in seat order.</param>
    public FrameOutput[] Frames(IReadOnlyList<FrameInput> inputs)
    {
        if (inputs.Count != _seats.Count)
        {
            throw new ArgumentException($"{_seats.Count} seats, {inputs.Count} inputs", nameof(inputs));
        }
        return PlaySeats(seat => inputs[seat.Number]);
    }

    /// <summary>Read each seat's input just before its turn. An earlier turn can change levels or remove a target.</summary>
    public FrameOutput[] PlaySeats(Func<WalkSeat, FrameInput> read)
    {
        ChangedLevel = false;
        var outputs = new FrameOutput[_seats.Count];
        HostOptionsBeforeFrame();                       // a session's host options (D17, D18): nothing in single play
        // a session's host's player in its own town: its town's frames, the world running on (D2)
        var hostInTown = _seats[0] is { InTown: true, Town: not null };
        var host = read(_seats[0]);
        outputs[0] = hostInTown ? TownSeatFrame(_seats[0].Town!, host) with { Music = Music.Turn(host.ElapsedMilliseconds) } : Frame(host);
        var shared = WorldSounds(ref outputs[0], hostInTown);
        _seats[0].LastFrame = outputs[0];
        _seats[0].TakesEscape = SeatTakesEscape(_seats[0], outputs[0]);
        if (!hostInTown)
        {
            TownPlayersShown(_seats[0]);
        }
        _leaderScene = outputs[0].Scene;
        for (var s = 1; s < outputs.Length; s++)
        {
            // A guest staying at the inn has no connection. Keep their town frozen until they return.
            if (_seats[s].StayingAtInn) continue;
            _seat = _seats[s];
            try
            {
                var (seat, input, place) = (_seat, read(_seat), s);
                if (seat.InTown && seat.Town is { } own)
                {
                    outputs[s] = TownSeatFrame(own, input);
                }
                else if (seat.Front is not { } front || !_world.Fronts.Contains(front) || seat.InTown)
                {
                    // a world without the seat's player (a load) has no front of it: the seat sees the leader's frame; so does a seat out of the world with no
                    // town of its own (R2's seat of members alone, after its quit or drop: v19b found its frame played the world loop with no camera)
                    outputs[s] = outputs[0] with { FrameNumber = input.FrameNumber };
                }
                else if (_loadWaits)
                {
                    // the controller holds every player in the world while it loads the next level: each sees the loading message (5031)
                    // orig: ProcMsgSEGLOAD_ on each player's machine: NewSpokeSegment_'s MessageWindow_ there
                    outputs[s] = new FrameOutput(input.FrameNumber, outputs[0].StateHash, WalkCursor, default) { Screen = LoadingScreen() };
                }
                else
                {
                    _world.AtFront(front, () => outputs[place] = SeatFrame(outputs[0], input));
                    TownPlayersShown(seat);
                }
                outputs[s] = seat.LastFrame = _world.InSession ? WithOwnSounds(seat, outputs[s], shared) with { Music = SeatMusic(seat, input.ElapsedMilliseconds) } : outputs[s];
                seat.TakesEscape = SeatTakesEscape(seat, outputs[s]);
            }
            finally
            {
                _seat = _seats[0];
            }
        }
        ReturnGateUsers();
        return outputs;
    }

    /// <summary>The town of a session's host's player while it is in its own town (its seat's), null otherwise.</summary>
    // new: v17b; the host's town screen's values (WalkSession)
    public Screens.TownGame? HostTown => _seats[0] is { InTown: true, Town: { } own } ? own : null;

    /// <summary>The host's town has its own screen. Use the same Escape decision as every other seat.</summary>
    public bool HostScreenTakesEscape => World.InSession ? _seats[0].TakesEscape : ScreenTakesEscape;

    // whether the seat's frame reads Escape (WalkSeat.TakesEscape): its town's screen, or the world's screen (ScreenTakesEscape), or its talk (Talking); the
    // seat is the one played (_seat)
    // new: v17b, as WalkSession.TakesEscape reads a single play's frame
    private bool SeatTakesEscape(WalkSeat seat, in FrameOutput output) =>
        seat.InTown && seat.Town is { } own ? own.TakesEscape : output.Screen.Kind != ScreenKind.None ? ScreenTakesEscape : seat.Front is not null && Talking;

    // the sounds of the world's step this frame, which every player in the world hears: in a session, the host's frame's sounds but its interface's (its
    // own clicks); while the host's player is in its town, the world's cues (ControllerTurn's) apart, its frame given its town's own. None in single play.
    // new: the original's controller sent each effect's message and every machine played its sound (NetMsg_*); here the host's frame's cues are copied
    // DIVERGENCE (D23 of the note): a shared sound's volume and pan are as the world's step made them (the view of the front in place then), not each player's own
    private SoundCue[] WorldSounds(ref FrameOutput host, bool hostInTown)
    {
        if (!_world.InSession)
        {
            return [];
        }
        if (!hostInTown)
        {
            return [.. LastSounds.Where(c => c.Heard != Core.Sound.CueVolume.Interface)];
        }
        var world = _world.SoundCues.Take();
        LastSounds = [.. _seats[0].Town!.Sounds.Take(), .. Sounds.Take()];
        host = host with { Sounds = _soundFrame.Frame(LastSounds) };
        return world;
    }

    // a seat's own music (round R5): its player's music state pumped as that player's machine pumped its own, in the world or outside it (its town)
    // new: the original's machines each ran their own music (playsam.c's globals, CheckW95Msg_'s pump); here one state a seat on the host
    private MusicRequest SeatMusic(WalkSeat seat, uint ms)
    {
        seat.Music ??= Music.Another();
        seat.Music.Rules.Pump((int)ms, inWorld: !seat.InTown && InWorld, _start.Spoke);
        return seat.Music.Take();
    }

    // a seat's frame with its own sounds: the world's step's while it is in the world, then those its own turn made (its clicks, its questions, its town's)
    private FrameOutput WithOwnSounds(WalkSeat seat, FrameOutput output, SoundCue[] shared)
    {
        IEnumerable<SoundCue> heard = seat.InTown ? [] : shared;
        heard = heard.Concat(_world.SoundCues.Take()).Concat(Sounds.Take()).Concat(seat.Town?.Sounds.Take() ?? []);
        return output with { Sounds = seat.SoundFrame.Frame([.. heard]) };
    }

    /// <summary>The pose omitted from the single-player scene for replay compatibility. Network scenes already include it.</summary>
    public int? SoloPoseFrame => _seats[0].Front is null && _world.World.CreatureObjects.TryGetValue(SeatSteered, out var body)
        ? body.Frame : null;

    // the member the seat in play steers: the world's (the front in place's) for the leader and in a session, the seat's own otherwise
    private int SeatSteered => _seat.Leads || _seat.Front is not null ? _world.Steered : _seat.Steered;

    // the scene of the seat in play's frame: the leader's is the game's; another seat's is built from its own view, in its own scene (its own buffers), its
    // models named in the leader's list (v19c: a model one id in every player's frame, the one list the session's host sends; the play test's guest saw no
    // encounter creatures, named in a list of the guest's scene the host never sent)
    private SceneFrame SeatScene() => SceneOf(_seat.Leads ? _scene : _seat.Scene ??= SceneForLevel(_walkStart, _scene.Names));

    private bool _v19bScenes;
    private bool _legacySessionItems;
    private bool _legacySessionRules;

    // The host may start a session in an existing level or build the next level mid-session.
    private void ApplyStackLimit() => _world.Inventory.Inventory.LimitManualStacks = _world.InSession && !_legacySessionRules;

    /// <summary>Use the scene, item identities and adventure rollback rules the recorded players saw.</summary>
    public void ReplaySessionVersion(int version, bool v19bScenes = false)
    {
        _scene.V19bScenes = _v19bScenes = v19bScenes;
        _scene.LegacyItemPicks = _legacySessionItems = version < 7;
        _legacySessionRules = version < 8;
        ApplyStackLimit();
        if (_home is { } home)
        {
            home.LegacySessionRules = _legacySessionRules;
        }
    }

    // v19b gave each scene a fresh model list, including when a guest came through a gate.
    private WalkScene SceneForLevel(WalkStart start, List<string>? names = null) =>
        new(_world, start, _v19bScenes ? null : names) { V19bScenes = _v19bScenes, LegacyItemPicks = _legacySessionItems };

    // the scene the seat in play's pointer picked in (the object ids are its own frame's)
    private WalkScene SeatPicks => _seat.Leads ? _scene : _seat.Scene ?? _scene;

    // the interface made for the seat in play: the leader's stops the world's mouse look on its fields; with other seats, each steers only its own members,
    // and another seat's steering is its own front's
    private WalkInterface Seated(WalkInterface ui)
    {
        var seat = _seat;
        if (seat.Leads)
        {
            _world.InterfaceFieldAt = (x, y) => ui.Screen.Layout.FieldAt(x, y);
        }
        else
        {
            ui.Screen.Steered = seat.Steered;
            ui.SeatSteer = member =>
            {
                seat.Steered = member;
                _world.SetSteered(member);              // the front in place is the seat's (Frames)
            };
            ui.Options = new GameOptions(this, seat);   // its quit (a network game's: back to its town); the options book is the host's
            if (_seats[0].Interface is { } leader && _world.Clicks is { } clicks)
            {
                clicks.Chests.Modes = leader.Modes;     // the chests' spell memory steps with the leader's balls, as before
            }
        }
        if (_seats.Count > 1)
        {
            ui.Steerable = seat.Owns;
        }
        return ui;
    }

    // a frame of a seat that does not lead, its front in place: its question, its graves, its sheet, or its turn of the world loop's player half (its view,
    // its keys and the interface; the world itself stepped in the leader's frame); while the host is in a screen of its own (the save screen, single play's
    // town), a seat without a screen of its own sees the leader's frame
    private FrameOutput SeatFrame(FrameOutput leader, FrameInput input)
    {
        if (_seat.Question is { } question)
        {
            return QuestionFrame(question, input);
        }
        if (_seat.Graves is { } graves)
        {
            return GravesFrame(graves, input);
        }
        if (_seat.Sheet is { } sheet)
        {
            return SheetFrame(sheet, input);
        }
        if (_saveLoad is not null || !InWorld)
        {
            return leader with { FrameNumber = input.FrameNumber };
        }
        var buttons = (WalkButtons)input.PressedButtons;
        _hostMotion = (input.MouseMoveX, input.MouseMoveY);            // the seat's own mouse motion, which its look reads (its machine's GetMouseDelta_)
        var target = SeatPicks.TagOf(input.PickedObjectId);
        _seat.PointerTarget = target;
        _world.Controls.SafeModeOverride = input.SafeModeOverride;      // the seat's own Ctrl keys (its machine's override)
        if (Interface.Screen.Arrows.Tilting is not null)
        {
            Interface.TiltTurn(PointerOf(input, buttons), (int)input.ElapsedMilliseconds);
        }
        else
        {
            WorldLoopTurn(input, buttons, target);
        }
        if (!_seat.Front!.LeftTheWorld && _world.CheckPartyWipe((int)input.ElapsedMilliseconds))
        {
            WipedOut();
        }
        LastOverlay = Overlay();
        return new FrameOutput(input.FrameNumber, leader.StateHash, WalkCursor, SeatScene());
    }

    // the world behind the leader's question: in single play it stands still (the question's pump only); in a session it runs on for the other players (the
    // network game has no pause, D11), the leader's member standing, unless the host paused the session (D18's host option)
    // orig: CheckW95Msg_ (d6win95.c) in single play; new: the controller's world frame in a session
    private void WorldBehindTheQuestion(int frameMs)
    {
        if (_world.InSession && Paused)
        {
            _world.Pump(frameMs);                       // the host's pause (D18): the world stands still for everyone, as single play's behind its card
        }
        else if (_world.InSession && _seats[0].Front is { LeftTheWorld: true })
        {
            // the host's member left the world (its graves): the world runs on for the players in it
            if (!_worldSetAside && _world.AnyoneInTheWorld)
            {
                _world.ControllerTurn(frameMs);
            }
        }
        else if (_world.InSession)
        {
            _world.Turn(default, frameMs, 0);
        }
        else
        {
            _world.Pump(frameMs);
        }
    }

    // the party wiped out, answered: single play leaves the level for the temple's graveyard; in a session the seat in play's player alone leaves the world
    // (the others play on) for the graveyard of its town
    // orig: PartyToTempleGraveyard_ (pccreate.c); on that player's machine, after ReturnToTown_ (d6spoke.c) with 0x12
    private void AfterTheWipe()
    {
        if (!_world.InSession)
        {
            ToGraveyard();
            return;
        }
        var member = _world.Steered;
        var name = _start.Texts?.MemberNames is { } names && member < names.Count && names[member] is { } n ? n : $"member {member}";
        var portrait = _world.Inventory.Members[member] is { } pc ? Screens.WorldValues.DeadPortrait(pc) : 0;
        var seat = _seat;
        SeatLeaves(seat, Core.Frame.PartyWipe.GraveyardState);
        if (seat.Town is { } town)
        {
            town.Graveyard();
            return;
        }
        // a seat without a town of its own (a test's seat over the world's party): the graves alone
        seat.Graves = new Core.Screens.Graveyard([new Core.Screens.Grave(name, portrait)], Sounds);
        seat.InTown = false;
    }

    // one turn of the graves of a seat without a town of its own (the world runs on behind them); closed, the seat stays there
    private FrameOutput GravesFrame(Core.Screens.Graveyard graves, FrameInput input)
    {
        if (_seat.Leads)
        {
            WorldBehindTheQuestion((int)input.ElapsedMilliseconds);
        }
        graves.Turn(PointerOf(input, (WalkButtons)input.PressedButtons));
        _seat.InTown |= graves.Done;
        return new FrameOutput(input.FrameNumber, 0, WalkCursor, default) { Screen = _seat.RequestFrame.Frame(ScreenKind.Graveyard, 0, -1, graves.Layout.Elements) };
    }
}
