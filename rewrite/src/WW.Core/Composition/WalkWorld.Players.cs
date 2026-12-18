using WW.Core.Camera;
using WW.Core.Events;
using WW.Core.Frame;
using WW.Core.PartyMovement;
using WW.Core.Scripts;
using WW.Core.World;

namespace WW.Core.Composition;

// new: a multiplayer session on one host: the network role on, the players and their
// fronts, each player's half played with its front in place. No original counterpart: the original ran one machine per player, each over its own globals;
// the host plays the controller's machine (the world, the host's player) and every other player's machine in turn over the one world.
public sealed partial class WalkWorld
{
    /// <summary>The host's player id (<c>gLocalPlayer</c> of the controller's machine; single play's one player).</summary>
    public const int HostPlayer = LocalPlayer;

    /// <summary>The game room's safeguard choice by default: PC Guard (<c>gSafeMode</c> 1, the original's default).</summary>
    public const int PcGuard = 1;

    // Fronts are in world entry order. The first player can be a guest.
    private readonly List<PlayerFront> _fronts = [];
    private PlayerFront? _front;
    private WalkMemberSeams _memberSeams;

    /// <summary>A multiplayer session runs: the network role is the controller's of a network game (<c>gMultiPlayer</c>, <c>gController</c>).</summary>
    public bool InSession => _net.MultiPlayer;

    /// <summary>The session's players: their ids and steered members by place; null in single play.</summary>
    public SessionPlayers? Players { get; private set; }

    /// <summary>The players' fronts in entry order, empty in single play.</summary>
    public IReadOnlyList<PlayerFront> Fronts => _fronts;

    /// <summary>The front in place (the player whose half is played), null in single play.</summary>
    public PlayerFront? FrontInPlace => _front;

    /// <summary>The player whose front is in place (<c>gLocalPlayer</c>): single play's one player, else the front's.</summary>
    internal int LocalPlayerInPlace => _front?.Player ?? LocalPlayer;

    /// <summary>
    /// The session starts over this world: the network role becomes the controller's (the original's multiplayer branches play as written: no following, the
    /// creatures' and the events' network sends close on the one world), real time at the session's speed (time-phase and pause are off), the game room's
    /// safeguard is set, every member is the host's player's and the host's front is the world's own state. Returns the host's front.
    /// </summary>
    /// <param name="safeMode">The game room's safeguard (<c>gSafeMode</c>: 3 Safe, 2 Protected, 1 PC Guard, 0 Deathmatch).</param>
    /// <param name="player">The player whose members the world holds (the host's, or a player who entered a level no other player was in).</param>
    // orig: InitSpoke_ (d6spoke.c): its multiplayer branch (the phase clock); the game room's options (mpconn.c) set gSafeMode
    public PlayerFront StartSession(int safeMode = PcGuard, int player = HostPlayer)
    {
        if (_front is { } started)
        {
            return started;
        }
        _net = new NetRole(MultiPlayer: true, Controller: true);
        _roster.InSession = true;
        RestoreAssistCredit();
        Speech.Shared = true;                            // one speech queue for every player's window
        Players = new SessionPlayers(_roster);
        ItemObjects.LeftTheWorld += ItemRemoved;
        (Fight.Book.MultiPlayer, Fight.Book.Controller, Npcs.Npc.MultiPlayer, Npcs.Npc.Controller) = (true, true, true, true);
        if (Events is { } events)
        {
            (events.World.MultiPlayer, events.World.Controller) = (true, true);
            // Event checks need the same live membership as combat, including late arrivals and departures.
            events.World.PlayerIds = Players.Ids;
            events.World.PlayerSteered = Players.Steered;
        }
        (FightSeams.Players, Items.Players, _memberSeams.Players, Npcs.ReachSeams.Players) = (Players, Players, Players, Players);
        (Items.ToOwner, Npcs.Local.ToOwner) = (AtOwner, AtOwner);
        Npcs.ChatToOthers = ChatToOthers;
        _spellWorld.SafeMode = safeMode;
        Time.StartMultiPlayer();
        Fight.Rules.PhaseMultiplier = Time.PhaseMultiplier;
        foreach (var member in World.Party)
        {
            Seat(member, player);
        }
        var host = new PlayerFront(player, Steered) { CameraMan = CameraMan };
        _fronts.Add(host);
        (Players.Ids[0], Players.Steered[0]) = (player, Steered);
        _front = host;
        SaveFront(host);
        LoadFront(host);
        return host;
    }

    private readonly Dictionary<int, int> _itemRevisions = [];

    /// <summary>How many times this terrain slot has been released during the session on this level.</summary>
    public int ItemRevision(int slot) => _itemRevisions.GetValueOrDefault(slot);

    private void ItemRemoved(int slot)
    {
        _itemRevisions[slot] = ItemRevision(slot) + 1;
        // A slower player may still be walking towards loot that another player has already taken.
        foreach (var member in World.Party)
        {
            if (Motion.OrderType[member] == (short)OrderType.Take && Motion.OrderTarget[member] == ObjectRef.Item(slot).Value)
            {
                Motion.ClearOrder(member);
            }
        }
    }

    /// <summary>
    /// Another player joins the world with <paramref name="member"/> (one member per player, D4 of the note): the member becomes the new player's, who gets a
    /// front of its own (its view on the member, its body and mouse, its dialog window, its NPC queue). Starts the session if none runs.
    /// </summary>
    /// <param name="member">A member of the party no other player has.</param>
    /// <param name="player">The player's id; null: the next (the number of fronts plus one).</param>
    // new: the host's half of a player entering the world (the original's PCMonsterEntry_ on the controller and the player's own Deep6Spoke_ start)
    public PlayerFront AddPlayer(int member, int? player = null)
    {
        StartSession();
        // A player in town keeps its front for re-entry, but releases its party slot.
        if (!World.Party.Contains(member) || _fronts.Skip(1).Any(f => !f.LeftTheWorld && f.Steered == member) || _fronts.Count >= Characters.Party.Size)
        {
            throw new ArgumentException("a player takes one member of the party that no other player has", nameof(member));
        }
        var id = player ?? _fronts.Count + 1;
        if (_fronts.Any(f => f.Player == id))
        {
            throw new ArgumentException($"player {id} has a front already", nameof(player));
        }
        var front = new PlayerFront(id, member) { Window = Messages?.NewWindow(), Tables = new MessageTables(Npcs.Messages.Tables.Ids) };
        Seat(member, id);
        (Players!.Ids[_fronts.Count], Players.Steered[_fronts.Count]) = (id, member);
        _fronts.Add(front);
        Machinery(front, member);
        if (_front!.Steered == member)
        {
            // the front in place steered it: its player takes another of its own members
            SetSteered(World.Party.First(m => Party[m]!.Player == _front.Player));
        }
        return front;
    }

    // a player's machine starts on its member: a body, steering, mouse and views of its own, the view put on the member (PCToCam_ at its entry)
    private void Machinery(PlayerFront front, int member)
    {
        (front.Steered, front.CameraMan, front.LeftTheWorld, front.Wipe, front.Camera) = (member, member, false, new PartyWipe(), new CameraState());
        (front.Body, front.Vectors, front.Mouse) = (new BodyInertia(), new SteeringVectors(), new MouseLook(MouseOptions.Gog, WorldViewArea.Initial));
        (front.View, front.StatusCamera) = (new ViewCamera(World, Motion, TrigTables.Game, _clip, _level, _partySeams), new CameraState());
        front.Steering = new PartySteering(World, Party, Motion, front.Body, _partySeams) { GameRules = GameRules };
        var before = _front!;
        UseFront(front);
        View(new FrameView(Camera, member, IsMain: true));
        UseFront(before);
    }

    // a member becomes a player's: its record's and its creature's player id (pc +0, the creature's copy InitPCToMonster_ makes)
    private void Seat(int member, int player)
    {
        Party[member]!.Player = player;
        _roster[member].Player = player;
    }

    /// <summary>The front in place looks with <paramref name="options"/> (a seat's player's own mouse settings): its look is made again when they differ.</summary>
    // new: a network player's mouse, turned on the host as its own program would
    public void UseMouse(MouseOptions options)
    {
        if (Mouse.Options != options)
        {
            Mouse = new MouseLook(options, WorldViewArea.Initial);
        }
    }

    /// <summary>
    /// Puts a player's front in place: the world's steered member and camera man, view, body, mouse and steering vectors, the dialog window, the NPC message
    /// queue, the lexicon's list and the local player become that player's, as that player's machine has them. Nothing in single play.
    /// </summary>
    public void UseFront(PlayerFront front)
    {
        if (_front is null || front == _front)
        {
            return;
        }
        SaveFront(_front);
        _front = front;
        LoadFront(front);
    }

    /// <summary>
    /// Runs <paramref name="act"/> on the machine of <paramref name="member"/>'s player (that player's front in place, its lines to its own window), as a
    /// message the controller sends to that player is applied there; a member whose player has no front takes nothing (the original's PlayerIndex_ -1).
    /// Single play runs it here.
    /// </summary>
    // orig: Network_Send_ (network.c) to a member's player and that machine's ProcMsg*_; new: on one host, that player's front in place
    public void AtOwner(int member, Action act)
    {
        if (_front is null)
        {
            act();
            return;
        }
        if (_fronts.FirstOrDefault(f => f.Player == _roster[member].Player) is { } owner)
        {
            AtFront(owner, act);
        }
    }

    // a member's chat line to every other player in the world: shown in each one's dialog window, as that machine's ProcMsgCHATMSG_ shows it
    // orig: NetMsg_CHATMSG_ (network.c) with the target -1 (to everyone); ProcMsgCHATMSG_: DisplayLocalMsg_(text, -1, member, 0, 0, 0, 0, 0)
    private void ChatToOthers(int member, byte[] line)
    {
        var speaker = _roster[member].Player;
        foreach (var front in _fronts.Where(f => f.Player != speaker && !f.LeftTheWorld).ToArray())
        {
            AtFront(front, () => Npcs.Local.Display(line, -1, member, 0, 0, 0, 0, 0));
        }
    }

    /// <summary>Runs <paramref name="act"/> with <paramref name="front"/> in place, its lines to its own window only; the front before is put back.</summary>
    public void AtFront(PlayerFront front, Action act)
    {
        var (before, everyone) = (_front!, Messages?.ToEveryone ?? true);
        UseFront(front);
        if (Messages is { } messages)
        {
            messages.ToEveryone = false;
        }
        try
        {
            act();
        }
        finally
        {
            if (Messages is { } back)
            {
                back.ToEveryone = everyone;
            }
            UseFront(before);
        }
    }

    // each machine runs its own part of the frame (its NPC message queue, its dialog window's queue): every front's in turn; single play's one
    internal void OnEachMachine(Action act)
    {
        if (_fronts.Count < 2)
        {
            act();
            return;
        }
        foreach (var front in _fronts.ToArray())
        {
            AtFront(front, act);
        }
    }

    // the movement loop's steering on every other player's machine: its member by its own vectors, its run key, its steered member; the players' steered
    // members as the members' turns read them (gPlayerPCAop)
    // orig: D6ProcessMoveIO_ (d6spoke.c); each player's machine runs it for its own gPCaop before the controller's world frame
    private void SteerTheOtherPlayers()
    {
        if (_front is not { } host)
        {
            return;
        }
        foreach (var front in _fronts.Where(f => f != host && !f.LeftTheWorld).ToArray())
        {
            UseFront(front);
            _steering.ProcessMoveInput(Steered, HoldATalker(Steered, _vectors), _partyFrame with { Run = front.Run, Steered = Steered, Ramping = Simulation.Ramping });
        }
        UseFront(host);
        for (var p = 0; p < _fronts.Count; p++)
        {
            Players!.Steered[p] = _fronts[p].LeftTheWorld ? -1 : _fronts[p] == _front ? Steered : _fronts[p].Steered;
        }
    }

    /// <summary>
    /// The half of the movement loop a player's own machine runs after the controller's world frame, for the front in place: its view follows its member,
    /// the frame's draw and the mouse's look, then its keys and the mouse put its member's turn and step for its next steering (the world itself does not step).
    /// </summary>
    /// <param name="keys">The player's keys held.</param>
    /// <param name="frameMs">The frame's whole milliseconds.</param>
    /// <param name="pick">The object under the player's pointer.</param>
    /// <param name="pointer">The player's pointer and buttons.</param>
    // orig: MovementLoop_ (d6spoke.c) on a player's machine: PCToCam_ (the view), DrawTargetName_, ProcessMouseIO_, ProcessKeyboardIO_
    public void PlayerTurn(MovementKeys keys, int frameMs, uint pick, Screens.ScreenPointer pointer)
    {
        var seconds = (float)(frameMs / MsPerSecond);
        var clock = new FrameClock(frameMs, frameMs / ThrottleBase, seconds);
        _viewFrame = new ViewFrame(seconds, keys.Run, _start.OwnCamera, SmartCamera: true);
        _front!.Run = keys.Run;
        if (!_front.Viewed)
        {
            View(new FrameView(Camera, CameraMan, IsMain: true));
        }
        _front.Viewed = false;
        Mouse.AfterDraw(Interface.PointerRules.NamedTarget(pick, slot => _roster[slot].Type?.KindFlags ?? 0, slot => (Clicks as ITargetActionSeams)?.Prop(slot), EntityNamed));
        Mouse.Read(0, pointer, () => MouseMotion(), frameMs, _vectors, (x, y) => InterfaceFieldAt(x, y), keys, MoveArrows.FieldCount > 0, MoveArrows.FirstField);
        var m = Mouse.Keys;
        keys = keys with
        {
            Forward = keys.Forward || m.Forward, Back = keys.Back || m.Back, MoveLeft = keys.MoveLeft || m.StepLeft, MoveRight = keys.MoveRight || m.StepRight,
            LookLeft = keys.LookLeft || m.LookLeft, LookRight = keys.LookRight || m.LookRight,
        };
        Body.Walk(World.CreatureObjects[CameraMan], keys, clock, _vectors, World);
        _viewCamera.TakeRoll(Camera, _vectors.ViewRoll);
    }

    // the front's state out of the world into the front
    private void SaveFront(PlayerFront f)
    {
        (f.Steered, f.CameraMan, f.Camera, f.Body, f.Vectors, f.Mouse, f.View, f.Steering, f.StatusCamera, f.Wipe) =
            (Steered, CameraMan, Camera, Body, _vectors, Mouse, _viewCamera, _steering, StatusCamera, Wipe);
        (f.Window, f.Tables, f.Speaking) = (Messages?.InPlace, Npcs.Messages.Tables, Npcs.Messages.Speaking);
        f.LexiconList.Clear();
        f.LexiconList.AddRange(Lexicon.List);
        f.Typed.Clear();
        f.Typed.AddRange(Lexicon.Typed);
    }

    // the front's state into the world: the steered member and the camera man where every rule reads them, the player's machinery, its local player
    private void LoadFront(PlayerFront f)
    {
        (Steered, CameraMan) = (f.Steered, f.CameraMan);
        (Camera, Body, _vectors, Mouse, _viewCamera, _steering, StatusCamera, Wipe) =
            (f.Camera, f.Body ?? Body, f.Vectors ?? _vectors, f.Mouse ?? Mouse, f.View ?? _viewCamera, f.Steering ?? _steering, f.StatusCamera ?? StatusCamera, f.Wipe);
        if (Messages is not null && f.Window is { } window)
        {
            Messages.InPlace = window;
        }
        var npc = Npcs.Messages;
        (npc.Tables, npc.Speaking, npc.Steered, npc.LocalPlayer) = (f.Tables ?? npc.Tables, f.Speaking, f.Steered, f.Player);
        Fight.Book.LocalPlayer = f.Player;
        if (Clicks is not null)
        {
            Clicks.Steered = f.Steered;
        }
        Items.Steered = f.Steered;
        if (Events is not null)
        {
            (Events.World.Steered, Events.World.CameraMan) = (f.Steered, f.CameraMan);
        }
        LexiconWorld.Steered = f.Steered;
        Lexicon.List.Clear();
        Lexicon.List.AddRange(f.LexiconList);
        Lexicon.Typed.Clear();
        Lexicon.Typed.AddRange(f.Typed);
    }
}
