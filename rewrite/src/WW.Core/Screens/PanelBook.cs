namespace WW.Core.Screens;

/// <summary>
/// A book of the sheet with no fields of its own: the shared panel and its commands (another member, another book, the closing, the level-up). The statistics
/// page is exactly this (its numbers are drawn, nothing on it is clicked); for the journal (PCJournal_) and the map (Levelmap_DoMapView_), whose loops are other
/// screens, it shows the shared panel only.
/// </summary>
// orig: PCStatBook_ (pcstats.c); as the original behaves (StatRequest_ registers no field; the drawing is the drawer's)
public sealed class PanelBook(SheetBook book, int member, ISheetParty party, SheetPanel panel, ISheetLayout layout) : ISheetBook
{
    /// <inheritdoc/>
    public SheetBook Book => book;

    /// <inheritdoc/>
    public int Member => member;

    /// <inheritdoc/>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <inheritdoc/>
    public SheetPick LastPick { get; private set; }

    /// <inheritdoc/>
    public SheetTurn Turn(ScreenPointer pointer, int elapsedMs)
    {
        panel.CountDown(elapsedMs);
        var e = new List<ScreenElement>();
        layout.PartyFields(e, party, member);
        layout.BookFields(e, party, member, panel, book);
        Layout = new ScreenLayout(e);
        LastPick = layout.Pick(Layout, pointer);
        if (panel.WaitingDeed(member, elapsedMs) is { } deed)
        {
            return deed;
        }
        return LastPick.Field == 0 ? SheetTurn.Stay : panel.Command(book, member, LastPick, pointer) ?? SheetTurn.Stay;
    }
}
