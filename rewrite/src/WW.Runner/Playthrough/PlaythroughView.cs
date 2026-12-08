using WW.HostApi;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Playthrough;

/// <summary>
/// What the program shows at a turn, as the playthrough's script reads it: the screen last drawn and the game objects behind it, the program flow's. The
/// host sets the screen after each turn (the headless <see cref="PlaythroughRun"/>, or the SDL host's menu loop); the script only reads it.
/// </summary>
// new: no original counterpart; the scripted player's eyes
public sealed class PlaythroughView(ProgramFlow flow)
{
    /// <summary>The 2D screen of the last turn (kind None in the world); valid until the next turn.</summary>
    public ScreenFrame Screen { get; set; }

    /// <summary>The main menu, while it is shown.</summary>
    public FrontScreen? Front => flow.Stage == ProgramStage.Front ? flow.Front : null;

    /// <summary>The new game's screens (the hub, the inn, creation, the buildings), before its first walk.</summary>
    public NewGame? NewGame => flow.NewGame;

    /// <summary>The walk, once a gate or a load made one (it shows the town too when the party is back).</summary>
    public WalkGame? Walk => flow.Walk;

    /// <summary>The main menu's load screen (the hub's load ball opens it), while it is shown.</summary>
    public MenuLoadScreen? Load => flow.Load;

    /// <summary>The town in front: the new game's, or the walk's home.</summary>
    public TownGame? Town => flow.Town;
}
