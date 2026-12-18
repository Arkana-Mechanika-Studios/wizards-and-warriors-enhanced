using WW.Core.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>The guide's scene: a new party's first exit from the inn shows the village's guide over the hub before the hub runs.</summary>
// orig: PlayDeep6_ (deep6.c), Deep6Town_, Deep6GarethTown_ (townhub.c)
// after the inn gInitGarethFlag is set when gGarethFlag is on and the party has members; the hub runs the guide's scene first while it is set
// tests: GuideSceneTests
public sealed partial class TownGame
{
    private GuideScene? _guide;

    /// <summary>The guide's scene shown over the hub, or null.</summary>
    public GuideScene? Guide => _guide;

    /// <summary>The hub's contents (its map of the panorama, the map's tables): what a scripted player reads to find a building in the view.</summary>
    public TownContent HubContent => _town;

    /// <summary>The columns the hub may widen by (<see cref="HostApi.FrameInput.WideColumns"/>): the pointer of the next turns is on a screen that much wider.</summary>
    public int WideColumns { get; set; }

    /// <summary>
    /// The guide's scene opens over the open hub: the world data gets the guide's state and the game's start time (<see cref="WorkingFiles.GarethGreets"/>),
    /// then guildmaster 21 greets the member steered. A town without the guide's script opens the hub alone.
    /// </summary>
    // orig: InitGareth_ (townhub.c)
    // its calls: InitDialogWindow_, LoadAnim_(24), SetAnimSeq_(4 + Random_(3)), LoadLPCJournals_, GMInitSpoke_, GMInitGM_(21), GMGreet_(gConPC), then
    // LoadWorldGameData_, WState[31] = 1, SetWorldTime_(gWorldStartTime), SaveWorldGameData_
    // DIVERGENCE: gGarethFlag is on in every new game (ResetAdventures_ and our new game set it); the original writes it off to gameopt.dat at the scene's
    // end, so a later new game without ResetAdventures_ skips the scene
    public void OpenGuide()
    {
        GarethGreeting = false;
        if (Buildings.Scripts.Count <= GuideScene.Guildmaster)
        {
            Asked.Add("guide's script");
            return;
        }
        var (equipment, inventory) = GameItems();
        _guide = new GuideScene(GuildmasterTalk(GuideScene.Guildmaster, equipment, inventory), Party.Steered);
        // a session's world may have run before the host's player left its inn (another player went through a gate first): its time is kept, not set
        // back to the start (single play's guide always comes first, the clock at the start then)
        // new: no original counterpart (the original's controller played its own adventure)
        Folder.GarethGreets(MultiPlayer ? Math.Max(Folder.WorldClock, NewGameWorld.StartSeconds()) : NewGameWorld.StartSeconds());
    }

    /// <summary>
    /// No speech starts (the original's run with the sound off: <c>Audio__WavePlay_Ex_</c> fails, each line ends at the next pass): the comparison with a
    /// capture of the original made so. Off in a game: a guildmaster's line shows while its voice plays.
    /// </summary>
    public bool SpeechOff { get; set; }

    /// <summary>
    /// The sheet's skill page keeps the original's limits (20 skills, 10 traits, no scroll): the comparison with a recording of the original, whose page
    /// cannot scroll. Off in a game: the lists scroll (original-register 8.8).
    /// </summary>
    public bool OriginalLimits { get; set; }

    // the speech folders' file (LoadPaths_)
    private const string PathsFile = "SSPATH.DAT";

    // the inn's turn: its exit opens the hub, under the guide's scene for a party's first exit
    // orig: PlayDeep6_ (deep6.c); gInitGarethFlag set after the inn when gGarethFlag is on and the party has members
    private void InnTurn(Inn inn, ScreenPointer pointer, int elapsed)
    {
        inn.Turn(pointer, elapsed);
        if (!inn.Left)
        {
            return;
        }
        OpenHub(Town);
        if (GarethGreeting && Party.Count > 0)
        {
            OpenGuide();
        }
    }

    // one pass of the scene's loop over the hub; at its end the journals are closed and the hub runs
    // orig: Deep6GarethTown_ (townhub.c); after the loop: DoneTOWNButtons_, DoneDialogWindow_, GMDoneGM_, DoneGM_, CloseLPCJournals_, FreeAnim_,
    // gGarethFlag and gInitGarethFlag 0, ConfigOptions_Write_
    private void GuideTurn(GuideScene guide, TownScreen hub, ScreenPointer pointer, int elapsed, IReadOnlyList<byte> typed)
    {
        guide.Turn(pointer, hub.OnSkull(pointer), elapsed, typed);
        if (guide.Left)
        {
            Asked.AddRange(guide.Asked);
            Journals.Close(Party);
            guide.Talk.Close();
            _guide = null;
        }
    }

    // the hub's frame under the scene: the guide's lines in the dialog window
    // orig: Deep6GarethTown_ (townhub.c); DisplayDialogText_ each pass (C# TownDialogLines)
    private HostApi.ScreenFrame GuideFrame(GuideScene guide, TownScreen hub) =>
        hub.GuideFrame(guide.Dialog.Pixels, TownDialogLines.Of(guide.Talk, guide.Dialog, _content.DialogFont, (int)TownCommand.DialogLine));
}
