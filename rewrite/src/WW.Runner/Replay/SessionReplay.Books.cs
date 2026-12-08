using WW.Core.Screens;

namespace WW.Runner.Replay;

// new: the replay's sheet books by the screen trace's hooks: the book a status frame's input line belongs to
public sealed partial class SessionReplay
{
    // the journal book's loop (PCJournal_) and the map book's (Levelmap_DoMapView_), written as the books of hooks 3 to 7
    private const int JournalHook = 56, MapHook = 57;

    // the book of a book's input line (hook 7 is the item box, inside the inventory)
    private static SheetBook? BookOf(RecordedScreenTurn turn) => turn.Hook switch
    {
        3 or 7 => SheetBook.Inventory, 4 => SheetBook.Statistics, 5 => SheetBook.Spells, 6 => SheetBook.Skills, JournalHook => SheetBook.Journal,
        MapHook => SheetBook.Map, _ => null,
    };
}
