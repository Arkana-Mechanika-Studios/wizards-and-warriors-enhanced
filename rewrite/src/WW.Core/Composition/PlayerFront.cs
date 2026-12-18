using WW.Core.Camera;
using WW.Core.Frame;
using WW.Core.PartyMovement;
using WW.Core.Scripts;

namespace WW.Core.Composition;

/// <summary>
/// One player's machine-local state in a multiplayer session played on one host: what the original kept in
/// each player's own machine's globals. The world (<see cref="WalkWorld"/>) is one; the host puts a player's front in place (<see cref="WalkWorld.UseFront"/>)
/// to play that player's half, as each of the original's machines ran its own loop over its own globals: its steered member and camera man
/// (<c>gPCaop</c>, <c>gCamMan</c>), its view and body (<c>gCamera</c>, body.c's inertia, the mouse's look, <c>gMoveRVec</c>/<c>gMoveTVec</c>), its dialog
/// window (<c>gDialogMsg</c> and its queue), its NPC message queue (<c>npcMsg</c>, <c>gNpcMsgDialogFlag</c>), its lexicon's list and typed text, its
/// player id (<c>gLocalPlayer</c>) and its party's end (<c>gGraveTime</c>).
/// </summary>
// new: no original counterpart; the original's machine-per-player globals as one object per player on the host (model C, section 3 of the note)
public sealed class PlayerFront
{
    internal PlayerFront(int player, int member)
    {
        Player = player;
        Steered = member;
        CameraMan = member;
    }

    /// <summary>The player's id (<c>gLocalPlayer</c> on the player's machine; the member records' first word): 1 the host's, then 2 to 6.</summary>
    public int Player { get; }

    /// <summary>The member the player steers (<c>gPCaop</c> on the player's machine), kept here while another front is in place.</summary>
    public int Steered { get; internal set; }

    /// <summary>The member the player's view is taken from (<c>gCamMan</c>).</summary>
    public int CameraMan { get; internal set; }

    /// <summary>The player's view (<c>gCamera</c>).</summary>
    public CameraState Camera { get; internal set; } = new();

    /// <summary>The run key the player held at its last turn (<c>player_run</c>): its member's next steering reads it.</summary>
    public bool Run { get; internal set; }

    /// <summary>The player's party's end: the grave time and the graveyard's state (<c>gGraveTime</c>, <c>gGameState</c> 0x12).</summary>
    public PartyWipe Wipe { get; internal set; } = new();

    /// <summary>The player's member has left the world (its quit or its party's end: the player is in its own town, round R3).</summary>
    public bool LeftTheWorld { get; internal set; }

    // the world's frame moved this player's view (it ran with this front in place while the host's player was in its town): its own half leaves it
    internal bool Viewed;

    // the steering's machinery on the player's machine: body.c's inertia, the turn and step vectors, the mouse's look, the view's catch-up, the move
    internal BodyInertia? Body;
    internal SteeringVectors? Vectors;
    internal MouseLook? Mouse;
    internal ViewCamera? View;
    internal PartySteering? Steering;
    internal CameraState? StatusCamera;

    // the player's dialog window (null where the game's texts are missing) and NPC message queue with its speaking flag
    internal DialogWindow? Window;
    internal MessageTables? Tables;
    internal bool Speaking;

    // the lexicon's list and the text typed on the player's machine
    internal List<int> LexiconList { get; } = [];
    internal List<byte> Typed { get; } = [];

    // the frame's facts the player's half read (gPCaop in the NPC queue, gLocalPlayer in the kill book)
    internal int MessagesSteered;
}
