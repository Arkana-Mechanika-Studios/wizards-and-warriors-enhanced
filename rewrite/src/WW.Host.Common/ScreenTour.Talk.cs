using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common;

// new: the tour's trap screen and NPC talk stops
internal static partial class ScreenTour
{
    /// <summary>
    /// The trap screen: the party set down 700 units from the village's chest 2765 (a trap of kind 2, level 1: the walk tests' chest), a click on it examines
    /// it and the screen opens; then the disarm button pressed, the devices worked and the time running. A level without that chest (another save's level)
    /// skips the two stops with a printed line.
    /// </summary>
    public static IEnumerable<TourStop> Trap(Func<IReadOnlyList<float>, WalkGame> placedAt)
    {
        const uint ChestTag = 0x08000000 | 2765;                       // a prop's tag (ObjectRef.PropTag) and the chest's slot
        IReadOnlyList<float> before = [179565.75f, 5470.94f, 111730.12f, 512f];   // 100 above and 700 beyond the chest at (179565.75, 5370.94, 111030.12)
        int ChestOf(WalkGame game) => Enumerable.Range(0, 40000).FirstOrDefault(p => game.Scene.TagOf(p) == ChestTag, -1);
        var game = placedAt(before);
        if (ChestOf(game) < 0)
        {
            // new: Tools 1 (2026-12-04): the stop needs the village's chest; other levels (roach-game01, lastparty-game00) lack it
            Console.WriteLine("tour: the trap stops are skipped: this level has no village chest 2765");
            yield break;
        }
        yield return Walked("world-trap", game, 12, ChestOf(game), new WorldClick(3, 320, 190, Left), new WorldClick(6, 300, 300, PointerButtons.None));
        game = placedAt(before);
        yield return Walked("world-trap-disarming", game, 60, ChestOf(game), new WorldClick(3, 320, 190, Left), new WorldClick(8, 335, 450, Left),
            new WorldClick(10, 300, 300, PointerButtons.None));
    }

    /// <summary>
    /// The NPC talk: the party set down 1,200 units south of the village wood's Kerielle (creature 101), facing her. She greets by herself (her lines in the
    /// dialog window); then the talk ball opens her lexicon's keywords on the parchment, and the pointer rests on the fourth (the original's capture:
    /// <c>the project's study files</c>).
    /// </summary>
    public static IEnumerable<TourStop> Talk(Func<IReadOnlyList<float>, WalkGame> placedAt)
    {
        // 1,200 units south of her place (94208, 5152.5, 12288) and 1,000 above it, facing north (heading 1: VecAngle_ of the step, its rounding)
        IReadOnlyList<float> south = [94208f, 6152.5f, 11088f, 1f];
        yield return Walked("world-npc-greeted", placedAt(south), 300, new WorldClick(3, 320, 200, PointerButtons.None));
        yield return Walked("world-npc-talk", placedAt(south), 300, new WorldClick(250, 50, 267, Left), new WorldClick(260, 320, 200, PointerButtons.None));
        yield return Walked("world-npc-talk-hover", placedAt(south), 300, new WorldClick(250, 50, 267, Left), new WorldClick(260, 40, 380, PointerButtons.None));
        // the Trade keyword said (its line, then Enter): her answer, then the trade's parchment (TRADE, the stock's first entry, Buy and Sell)
        yield return Walked("world-npc-trade", placedAt(south), 520, new WorldClick(250, 50, 267, Left), new WorldClick(260, 40, 371, Left),
            new WorldClick(266, 300, 200, PointerButtons.None) { Typed = EnterKey });
        // then the dialog's skull taken and pulled up to 280 while held, over her lines (the original's capture: captures 1's npc.txt, d001_scroll_held)
        yield return Walked("world-npc-trade-scroll", placedAt(south), 531, new WorldClick(250, 50, 267, Left), new WorldClick(260, 40, 371, Left),
            new WorldClick(266, 300, 200, PointerButtons.None) { Typed = EnterKey }, new WorldClick(525, 519, 431, Left),
            new WorldClick(526, 519, 400, PointerButtons.LeftHeld), new WorldClick(527, 519, 360, PointerButtons.LeftHeld),
            new WorldClick(528, 519, 320, PointerButtons.LeftHeld), new WorldClick(529, 519, 280, PointerButtons.LeftHeld),
            new WorldClick(530, 519, 280, PointerButtons.LeftHeld));
    }
}
