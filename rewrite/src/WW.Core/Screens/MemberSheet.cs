using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>The books of a member's sheet, by the number the original's switch box runs them by.</summary>
// orig: PCStatusSwitchBox_ (pcstatus.c); its jump table's cases
public enum SheetBook
{
    /// <summary>No book: the sheet is closed.</summary>
    None = 0,
    /// <summary>The statistics (PCStatBook_).</summary>
    Statistics = 1,
    /// <summary>The inventory (PCInventory_).</summary>
    Inventory = 2,
    /// <summary>The spell book (PCSpellBook_).</summary>
    Spells = 3,
    /// <summary>The skills and traits (PCSkillBook_).</summary>
    Skills = 4,
    /// <summary>Journal page of the member's sheet (PCJournal_, JournalBook).</summary>
    Journal = 5,
    /// <summary>Map page of the member's sheet (Levelmap_DoMapView_, MapBook).</summary>
    Map = 6,
}

/// <summary>The named commands of the member's sheet: what a click on an element means, whatever the layout looks like.</summary>
// orig: PCInventory_, PCStatBook_, PCSpellBook_, PCSkillBook_ (pcinvent.c, pcstats.c, pcspell.c, pcskill.c)
// their branches by group
public enum SheetCommand
{
    /// <summary>Nothing under the cursor.</summary>
    None = 0,
    /// <summary>A member's name bar (argument: the place in the party).</summary>
    DragMember,
    /// <summary>A member's portrait (argument: the place): the sheet goes to that member, or an item held is given to it.</summary>
    Member,
    /// <summary>A book's tab (argument: the tab, 0 to 5).</summary>
    Tab,
    /// <summary>A status ball (argument: the ball, its operation by <see cref="SheetPanel.BallOperation"/>).</summary>
    StatusBall,
    /// <summary>The member's picture: it closes the sheet.</summary>
    Exit,
    /// <summary>The previous (0) or next (1) member.</summary>
    StepMember,
    /// <summary>A cell of the inventory's pack (argument: the cell, 0 to 55).</summary>
    PackCell,
    /// <summary>A worn slot of the inventory (argument: 0 to 17, the item slot less 60).</summary>
    WornSlot,
    /// <summary>A book's own element (argument: the book's value).</summary>
    BookElement,
    /// <summary>An arrow, the slider, OK or cancel in the stack division.</summary>
    DivideControl,
    /// <summary>The turn button of an item's text page.</summary>
    TextPageTurn,
    /// <summary>A scroll arrow of the skill page's longer lists (argument: 0 the skills up, 1 down, 2 the traits up, 3 down).</summary>
    // new: the original's page does not scroll (original-register 8.8)
    ListScroll,
    /// <summary>A cell of an open pouch's grid (argument: the cell, 0 to 15), over two rows of the pack.</summary>
    // new: the pouch's own grid (switch 2.2.4, Fixed); the original's open pack has no page of its own
    PouchCell,
}

/// <summary>What the pointer is on in a sheet's layout.</summary>
/// <param name="Command">The command.</param>
/// <param name="Argument">Its argument (the field's buttVal).</param>
/// <param name="Field">The field's number, 1 the first, 0 none.</param>
/// <param name="Group">The book's own group of the field, for <see cref="SheetCommand.BookElement"/>.</param>
// orig: ProcessMouseIO_ (mouse.c); the field number a book's loop gets and the buttVal it reads for it
public readonly record struct SheetPick(SheetCommand Command, int Argument, int Field, int Group = 0);

/// <summary>What a book's turn asks of the switch box.</summary>
/// <param name="Next">Stay (<see cref="SheetBook.None"/> with <paramref name="Close"/> false), another book, or the same book for another member.</param>
/// <param name="Member">The member the sheet goes to (the jump), or -1.</param>
/// <param name="Close">The sheet is closed.</param>
// orig: PCStatusSwitchBox_ (pcstatus.c); a book's return: 0x10000 | book switches, 0x20000 | book jumps to gStatusJumpPC, anything else closes
public readonly record struct SheetTurn(SheetBook Next, int Member, bool Close)
{
    /// <summary>The book goes on.</summary>
    public static SheetTurn Stay => new(SheetBook.None, -1, false);

    /// <summary>The sheet closes.</summary>
    public static SheetTurn Closed => new(SheetBook.None, -1, true);

    /// <summary>The book goes on: nothing asked.</summary>
    public bool Stays => Next == SheetBook.None && !Close;
}

/// <summary>The party as the sheet reads it: the members by place, their records and creatures, and who can be shown.</summary>
// orig: gPartyN, gPartyI, pc, gMonster; PCOKToSelect_ (pcinvent.c)
public interface ISheetParty
{
    /// <summary>How many members.</summary>
    int Count { get; }

    /// <summary>An item held on the sheet was given (or not) to a member: the line the original writes.</summary>
    // orig: GiveTheItem_ (pcinvent.c): spokestr 90 to 92 by InvName_ and MyName_, CombatMessage_
    void Gave(GiveResult result, int receiver, InventoryItem held)
    {
    }

    /// <summary>The member at a place.</summary>
    int Member(int place);

    /// <summary>The member's creature is in use: it has a name bar and a portrait.</summary>
    bool InPlay(int member);

    /// <summary>The sheet can show the member: in play, played here, not charmed (+0x248) nor confused (+0x228).</summary>
    // orig: PCOKToSelect_ (pcinvent.c)
    bool CanShow(int member);

    /// <summary>A member's record.</summary>
    PartyMember Record(int member);

    /// <summary>A member's creature.</summary>
    Creature Creature(int member);

    /// <summary>The sheet is shown in a town (<c>gPCStatusFlag</c> 0): the pool ball is offered and acts at once.</summary>
    // orig: SetSTATButtons_ (pcstatus.c); gPCStatusFlag
    bool InTown => false;

    /// <summary>The sheet was opened from the inn's review (<c>gPCDeleteFlag</c>): the rename and delete balls are offered.</summary>
    // orig: InnPCReview_ (pccreate.c) sets pcDeleteFlag around PCStatusSwitchBox_
    bool DeleteOffered => false;
}

/// <summary>What a book's own rules and screens ask outside the sheet.</summary>
// new: the books' calls out of their loops
public interface ISheetSeams
{
    /// <summary>The member rises a level (the level-up ball, after its press).</summary>
    // orig: PCLevelUp_ (pccreate.c)
    void LevelUp(int member);

    /// <summary>The refusal sound.</summary>
    void Refuse();

    /// <summary>The member is renamed (the rename ball from the inn's review): a text request over the record's name.</summary>
    // orig: GetPCName_ (pccreate.c) with spokestr[66]
    void Rename(int member)
    {
    }

    /// <summary>The member is struck off the roster (the delete ball from the inn's review): the seam closes the sheet when it was (<see cref="MemberSheet.Close"/>).</summary>
    // orig: DeletePC_ (pccreate.c)
    void Delete(int member)
    {
    }

    /// <summary>All the town's party's gold to the member (the pool ball in a town).</summary>
    // orig: PoolPCGold_ (townsmit.c)
    void PoolGold(int member)
    {
    }

    /// <summary>The member's model loaded into the sheet's left box, its idle animation drawing from the game's generator; null where the sheet animates none.</summary>
    // orig: PCMInit_, PCMLoadModel_ (pcmodel.c) seam: the model's sequence table
    MemberModelAnimation? LoadModel(int member) => null;

    /// <summary>The member's robes changed: its model is read again (in the walk its body's model too).</summary>
    // orig: PCMChangeModel_ (pcmodel.c) seam: the models
    void ChangeModel(int member)
    {
    }
}

/// <summary>One book of the sheet: one turn of its loop after the world frame.</summary>
// new: the shape every book's loop has (the switch box runs one at a time)
public interface ISheetBook
{
    /// <summary>The book.</summary>
    SheetBook Book { get; }

    /// <summary>The member it shows.</summary>
    int Member { get; }

    /// <summary>The layout of its last turn.</summary>
    ScreenLayout Layout { get; }

    /// <summary>What the screen shows: the layout, or under a modal box the page it covers with the box's fields over it (only the box's are live).</summary>
    ScreenLayout Shown => Layout;

    /// <summary>What the pointer was on in its last turn.</summary>
    SheetPick LastPick { get; }

    /// <summary>One turn: the fields, the pointer read, the command carried out.</summary>
    SheetTurn Turn(ScreenPointer pointer, int elapsedMs);
}

/// <summary>
/// A member's sheet: its books, one at a time, as the original's switch box runs them. A book's turn may switch to another book, go to another member of
/// the party (the same book for it), or close the sheet; <see cref="Closed"/> is then set and the caller's continuation runs.
/// </summary>
// orig: PCStatusSwitchBox_ (pcstatus.c); as the original behaves. Its set-up and its end are presentation (the town's thumbnail, the balls' pictures, the
// spell page's pictures, the model) and the network (NetMsg_REVIEW_); CurrentPCLevel_ is the member's level at each entry
// tests: SessionReplayTests (the session's status screen), MemberSheetTests
public sealed class MemberSheet
{
    private readonly Func<SheetBook, int, ISheetBook> _open;
    private readonly int _firstMember;
    private readonly SheetBook _firstBook;
    private readonly SoundCues? _sounds;

    /// <summary>Opens a member's sheet at a book.</summary>
    /// <param name="member">The member.</param>
    /// <param name="book">The book.</param>
    /// <param name="open">Makes a book for a member (the loop's entry).</param>
    /// <param name="sounds">Where the interface sounds go; none for a sheet without sound.</param>
    public MemberSheet(int member, SheetBook book, Func<SheetBook, int, ISheetBook> open, SoundCues? sounds = null)
    {
        _sounds = sounds;
        _open = open;
        _firstMember = member;
        _firstBook = book;
        Current = open(book, member);
    }

    /// <summary>The book open now.</summary>
    public ISheetBook Current { get; private set; }

    /// <summary>The sheet was closed.</summary>
    public bool Closed { get; private set; }

    /// <summary>The sheet ended on another member or book than it was opened at (the switch box's answer, 1).</summary>
    public bool Moved { get; private set; }

    /// <summary>A book's turn left its member: the sheet closed or went to another member (not a switch of book). The town records the member (<c>RecordPC_</c>).</summary>
    public Action<int>? Left { get; init; }

    /// <summary>One turn of the open book; a switch or a jump opens the next book for the next turn.</summary>
    // orig: PCStatusSwitchBox_ (pcstatus.c); its loop over the books' returns
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        if (Closed)
        {
            return;
        }
        var turn = Current.Turn(pointer, elapsedMs);
        if (turn.Stays)
        {
            return;
        }
        if (turn.Close || turn.Member >= 0)
        {
            // orig: PCStatusSwitchBox_ (pcstatus.c);: a return that switches no book, with gPCStatusFlag 0 and gLocalS set: RecordPC_(pc, -1)
            Left?.Invoke(Current.Member);
        }
        if (turn.Close)
        {
            Closed = true;
            Moved = Current.Member != _firstMember || Current.Book != _firstBook;
            return;
        }
        if (turn.Member >= 0)
        {
            // orig: PCStatusSwitchBox_ (pcstatus.c); sfxHandle[43] when a book's return jumps to another member
            _sounds?.Play(InterfaceSounds.SelectMember);
        }
        var member = turn.Member >= 0 ? turn.Member : Current.Member;
        // orig: DeleteMapView_, Levelmap_Free_ (levelmap.c); the host's own book and six map controls share a lifetime
        Current = _open(turn.Next, member);
    }

    /// <summary>The sheet closes from outside a book's turn (<c>DeletePC_</c> answered from its question, the book's loop then ends).</summary>
    public void Close()
    {
        Closed = true;
        Moved = true;
    }
}
