using WW.Core.Composition;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

/// <summary>
/// One player's front over the one world: the member the player steers, the world screen's
/// interface, the open sheet, the open question, the pointer's target, the last overlay and the screen buffers the player's frames are made in. The world
/// (<see cref="WalkGame.World"/>) is one; the seats are many. Single play is one seat, the leader's, and plays exactly as before the seats.
/// </summary>
/// <remarks>
/// The leader (seat 0, the host) walks the party: its keys move the party and its frame steps the world, as single play does. Another seat acts in the
/// world its frame stood in: its interface's turn (mode balls, portraits, answers, clicks in the view) for its own member, its sheet and its question; its
/// movement keys are not played (one group, led by the host: the design's first step). Its camera is the party's view in R1.
/// </remarks>
// new: no original counterpart; the original's machine-per-player state (gPCaop, the interface, the open screens) as one object per player on one machine
public sealed class WalkSeat
{
    internal WalkSeat(int number, IReadOnlyList<int>? members)
    {
        Number = number;
        Members = members;
    }

    /// <summary>The seat's number (the player's slot): the order the host plays the seats' inputs in each frame; 0 the leader (the host).</summary>
    public int Number { get; }

    /// <summary>The seat's player's id in a session (<c>gLocalPlayer</c> of its machine): the seat's number plus one, the host's 1.</summary>
    public int Player => Number + 1;

    /// <summary>The seat's player's own town (its roster, its shops' files, its inn), null where the seat has none (single play's leader: the game's).</summary>
    public TownGame? Town { get; internal set; }

    /// <summary>The leader's seat walks the party and steps the world.</summary>
    public bool Leads => Number == 0;

    /// <summary>The seat's player's mouse options (its own settings, sent with its greeting), with which the host turns its member; null: the world's.</summary>
    public Core.PartyMovement.MouseOptions? Mouse { get; private set; }

    // Tab switches this player's mouse axis on both press and release.
    internal bool YAxisHeld { get; set; }

    /// <summary>The seat's player's own mouse settings (sent with its greeting): the host turns its member with them, as the player's program would.</summary>
    public void UseMouse(Menus.MouseSettings settings) => Mouse = settings.Options();

    /// <summary>The members this seat's player owns and steers, null for every member (single play, or the leader's while no other seat owns them).</summary>
    public IReadOnlyList<int>? Members { get; internal set; }

    /// <summary>Whether this seat's player owns <paramref name="member"/>.</summary>
    public bool Owns(int member) => Members is null || Members.Contains(member);

    /// <summary>
    /// The member another seat steers (the leader's is the world's <see cref="WalkWorld.Steered"/>): its mode balls, clicks, spells and sheet act for it.
    /// </summary>
    public int Steered { get; internal set; }

    /// <summary>The seat's last frame's overlay (the world's dialog window, panels and interface as this seat sees them).</summary>
    public WalkOverlay LastOverlay { get; internal set; } = WalkOverlay.Empty;

    /// <summary>The seat's last frame.</summary>
    public FrameOutput LastFrame { get; internal set; }

    /// <summary>The level, creature slots and party rows in this seat's last scene.</summary>
    public uint TargetRevision { get; internal set; }

    /// <summary>
    /// Whether the seat's last frame reads the menu key as a typed Escape (its talk, or a 2D screen that reads it: <see cref="WalkGame.ScreenTakesEscape"/>,
    /// <see cref="Screens.TownGame.TakesEscape"/>): a session's window then leaves nothing with it.
    /// </summary>
    // new: v17b; a player's Escape in its talk left the session (MenuHost.MultiplayerTurn), where single play's ends the talk (WalkSession.TakesEscape)
    public bool TakesEscape { get; internal set; }

    // the world screen's interface of this seat, made over the world when first asked (and again after a load or a level change)
    internal WalkInterface? Interface { get; set; }

    // the member's sheet while it is open in this seat, and what runs when it closes
    internal WalkSheet? Sheet { get; set; }

    internal Action? SheetClosed { get; set; }

    /// <summary>The seat's player's name (the session's, as the game room showed it), null where none was given (single play, a test's seat).</summary>
    // new: v19a (D18's lines say who asks for the time-phase)
    public string? PlayerName { get; set; }

    /// <summary>The name of the seat's player's character as last seen in the world or chosen at its inn (the host's player list, R6), null before one.</summary>
    // new: R6; what the list shows for a player away
    public string? Character { get; internal set; }

    /// <summary>
    /// The seat's player asks for the shared time-phase with its time key (D18 of the design note, a session's host option): the time-phase runs while every
    /// player in the world asks; a player in its town asks nothing.
    /// </summary>
    // new: v19a; the original's time key toggled one machine's clock (Cmd_TogglePhaseClock_), and did nothing in a network game
    public bool AsksTimePhase { get; internal set; }

    // the host's pause card this seat shows while the host holds the session paused (D18), null otherwise
    internal ButtonRequest? PauseCard { get; set; }

    // the yes/no question open in this seat, and what its answer does
    internal ButtonRequest? Question { get; set; }

    internal Action<int>? Answered { get; set; }

    // the frame's target under this seat's pointer (the pointer's picture)
    internal uint PointerTarget { get; set; }

    // the screen buffers this seat's frames are made in (a frame's screen points into them until the next frame)
    internal ScreenFrameBuffer SheetFrame { get; } = new();

    internal ScreenFrameBuffer RequestFrame { get; } = new();

    // the party column of this seat's town's screens in a session: every player's member (v18i, WalkGame.Panels)
    internal SessionColumn Column { get; } = new();

    // the panels of the players in their towns this seat's world column adds (v18i, WalkGame.Panels)
    internal TownPartyBuffer TownPlayers { get; } = new();

    // the overlay the players in their towns were last added to, and the overlay with them (a frame that made none of its own keeps the last: v19c)
    internal WalkOverlay? ColumnBase { get; set; }

    internal WalkOverlay? ColumnShown { get; set; }

    /// <summary>The player's machine-local state in the world (its member, view, dialog window, NPC queue): null in single play.</summary>
    public PlayerFront? Front { get; internal set; }

    // the scene this seat's frames are built in (its own buffers: every seat's frame stands until the next frame); the leader's is the game's
    internal WalkScene? Scene { get; set; }

    // the graves' screen after the seat's member was wiped out (the graveyard of its town), and whether it was left (the seat then waits in its town: R3)
    internal Core.Screens.Graveyard? Graves { get; set; }

    /// <summary>The seat's player is in its own town, out of the world (round R3): its town's screens are its frames.</summary>
    public bool InTown { get; internal set; }

    /// <summary>The player has returned to the hub and has no town or world action in progress.</summary>
    public bool ReadyForCampaignSave => (!Away || StayingAtInn) && TownIdle && Town!.Hub is not null;

    private bool TownIdle => InTown && Sheet is null && Graves is null && Question is null && Town is { IdleForCampaign: true };

    /// <summary>A guest chose to let the group continue without them. Losing a connection never sets this.</summary>
    public bool StayingAtInn { get; internal set; }

    /// <summary>Reserve an idle campaign town and its selected character until the owner returns.</summary>
    public bool TryStayAtInn()
    {
        if (Leads || Away || !TownIdle) return false;
        var town = Town!;
        if (town.Hub is null)
        {
            if (town.Inn is not { Busy: false, Left: false, Pending: < 0 }) return false;
            town.OpenHub(town.Town);
        }
        StayingAtInn = Away = true;
        return true;
    }

    /// <summary>
    /// The host keeps the player's town and records until they return (<see cref="WalkGame.Rejoin"/>).
    /// A disconnected town runs without input. A guest staying at the inn has a frozen town.
    /// </summary>
    public bool Away { get; internal set; }

    // the buffer this seat's frames' sound requests are made in (another seat's: the leader's are the game's own)
    internal SoundFrameBuffer SoundFrame { get; } = new();

    // the music of this seat's player (another seat's, in a session: each player's machine played its own; the leader's is the game's own)
    internal MusicSession? Music { get; set; }

    private InventoryBook? OpenInventory => Sheet?.Sheet.Current as InventoryBook;

    internal bool CanReturnHeldItem() => OpenInventory?.CanReturnHeldItem() ?? true;

    internal void ReturnHeldItem() => OpenInventory?.ReturnHeldItem();

    // the world was made anew (a load, a level entered): the interface and the sheet go, made again over the new world when asked
    internal void WorldChanged()
    {
        Interface = null;
        Sheet = null;
        Scene = null;
    }
}
