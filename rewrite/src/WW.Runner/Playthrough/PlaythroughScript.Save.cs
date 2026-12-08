using WW.Core;
using WW.Core.Screens;
using WW.HostApi;

namespace WW.Runner.Playthrough;

// The playthrough's save from the game's own save screen, the quit to the hub and to the main menu, the load from the hub's load screen, the way back to
// the town: the crypt's lever, level 0's gate.
// new: no original counterpart; the playthrough's player
public sealed partial class PlaythroughScript
{
    private const string Description = "pt";
    private const int QuitOption = 0, SaveOption = 2, ScreenTurns = 400, GateSwitch = 5, Village = 0;


    /// <summary>The save the game's save screen wrote.</summary>
    public byte[]? Saved { get; private set; }

    /// <summary>The save the loaded game writes at once, before its first frame: the loaded records (the test compares it with <see cref="Saved"/>).</summary>
    public byte[]? Reloaded { get; private set; }

    /// <summary>The description and the date the save screen wrote, for <see cref="Reloaded"/>.</summary>
    public (string Description, string Date) SavedTexts { get; private set; }

    // the save option, the first slot, its description typed; the save screen left; then the quit option, the save screen's exit, the question's yes:
    // the village's hub; its exit and its question's yes: the main menu; START THE GAME, the hub's load ball, the slot resumed
    private IEnumerable<FrameInput> SaveQuitAndLoad()
    {
        Begin("the save");
        var slot = -1;
        foreach (var t in ClickArea(ClassicInterface.Option(SaveOption)).Concat(Until(() => _view.Screen.Kind == ScreenKind.SaveLoad, ScreenTurns, "the save screen")))
        {
            yield return t;
        }
        slot = Arguments("Slot").FirstOrDefault(-1);
        foreach (var t in Press("Slot", slot).Concat(Press("Save")).Concat(Until(() => _view.Screen.Kind == ScreenKind.Request, ScreenTurns, "the description's request")))
        {
            yield return t;
        }
        // the slot's element is the screen's (its argument is not the file's number): the file written is found in the save folder, which was empty
        foreach (var t in Type(Description + "\r").Concat(Until(() => WrittenSlot() >= 0 && _view.Screen.Kind == ScreenKind.SaveLoad, ScreenTurns, "the save written")))
        {
            yield return t;
        }
        Saved = Walk.SaveFolder!.Read(WrittenSlot())!;
        var saved = Content.Saves.SaveFile.Parse(Saved);
        SavedTexts = (Text(saved.Description), Text(saved.Date));
        Note(Step, $"slot {WrittenSlot()} (the screen's element {slot}) saved as \"{SavedTexts.Description}\" ({Saved.Length} bytes) on level {Spoke}");
        foreach (var t in Press("Exit").Concat(Until(() => Walk.SaveLoad is null, ScreenTurns, "the world after the save screen")))
        {
            yield return t;
        }
        foreach (var t in Quit().Concat(Load(slot)))
        {
            yield return t;
        }
    }

    // the quit option: its save screen left by the exit, the question answered yes (the village's hub); the hub's exit, its question yes (the main menu)
    private IEnumerable<FrameInput> Quit()
    {
        Begin("the quit");
        foreach (var t in ClickArea(ClassicInterface.Option(QuitOption)).Concat(Until(() => _view.Screen.Kind == ScreenKind.SaveLoad, ScreenTurns, "the quit's save screen")))
        {
            yield return t;
        }
        foreach (var t in Press("Exit").Concat(Yes()).Concat(Until(() => Walk.AtHome && Town.Hub is not null, LevelTurns, "the village's hub after the quit")))
        {
            yield return t;
        }
        Note(Step, $"the hub of town {Town.Town}, {Town.Party.Count} members back");
        foreach (var t in Press("ExitGame").Concat(Yes()).Concat(Until(() => _view.Front is not null, ScreenTurns, "the main menu after the hub's quit")))
        {
            yield return t;
        }
        Note(Step, "the main menu");
    }

    // a question's yes (its left button)
    private IEnumerable<FrameInput> Yes() =>
        Until(() => _view.Screen.Kind == ScreenKind.Request, ScreenTurns, "the question").Concat(Press("Left"));

    // START THE GAME, the hub's load ball, the slot resumed: the walk from the save, with the town of the roster
    private IEnumerable<FrameInput> Load(int slot)
    {
        Begin("the load");
        foreach (var t in Until(() => _view.Screen.Kind == ScreenKind.Front && _view.Screen.PictureSet == (int)FrontPicture.Menu, ScreenTurns, "the main menu's picture")
            .Concat(Press("Start", quiet: 0)).Concat(Until(() => _view.NewGame?.Hub is not null, ScreenTurns, "the hub")))
        {
            yield return t;
        }
        foreach (var t in Press("LoadGame").Concat(Until(() => _view.Load is not null && _view.Screen.Kind == ScreenKind.SaveLoad, ScreenTurns, "the load screen")))
        {
            yield return t;
        }
        // the loaded game's save is written before its first frame (the resume closes the load screen at the button's press, before its release): the
        // records as the load made them, nothing played on them
        foreach (var t in Press("Slot", slot).Concat(Press("Resume", quiet: 0)).Concat(Until(() => _view.Walk is not null, ScreenTurns, "the loaded game")))
        {
            if (_view.Walk is not null)
            {
                break;
            }
            yield return t;
        }
        Reloaded = Walk.SaveFileNow(SavedTexts.Description, SavedTexts.Date);
        Note(Step, $"slot {slot} loaded: level {Spoke}, {Walk.World.World.Party.Count} members");
    }

    // the way back: up out of the chamber and back through the valleys into the gate's box, the gate's switch: the village. The level's graveyard skeletons
    // gather in the chamber's stair behind the party (they follow it down the valleys): when they wipe it out the warning is answered and the temple's
    // graveyard leads back to the village's hub instead (the game's own way home for a dead party)
    private IEnumerable<FrameInput> BackToTown()
    {
        Begin("back to town");
        foreach (var t in WalkThrough(Back(IntoTheChamber), StairNear, stand: true))
        {
            yield return t;
        }
        foreach (var t in Town.Graves is null ? WalkThrough(Back(ToChamber).Concat(ToTheGate).ToList(), Near, stand: true) : [])
        {
            yield return t;
        }
        if (Town.Graves is not null)
        {
            WipedOut = true;
            Begin(GraveyardStep);
            foreach (var t in Press("Exit").Concat(Until(() => Town.Hub is not null, ScreenTurns, "the hub after the graveyard")))
            {
                yield return t;
            }
            Note(Step, $"the party wiped out on the way back: the graveyard, the hub of town {Town.Town}");
        }
        else
        {
            foreach (var t in ClickSwitch(GateSwitch).Concat(Until(() => Walk.AtHome && Town.Hub is not null, LevelTurns, "the village")))
            {
                yield return t;
            }
            Note(Step, $"the gate's switch: the hub of town {Town.Town} with {Town.Party.Count} members");
        }
        if (Town.Town != Village)
        {
            throw Break($"back in town {Town.Town}, not the village");
        }
    }

    /// <summary>The step's name when the party was wiped out on the way back.</summary>
    public const string GraveyardStep = "the graveyard";

    /// <summary>The party was wiped out on the way back and came home through the temple's graveyard.</summary>
    public bool WipedOut { get; private set; }

    // the first slot of the save folder that holds a file, -1 none
    private int WrittenSlot() => Enumerable.Range(0, Menus.MenuLoadScreen.Slots).FirstOrDefault(n => Walk.SaveFolder?.Read(n) is not null, -1);

    private static string Text(byte[] field) => System.Text.Encoding.Latin1.GetString(field).Split('\0')[0];
}
