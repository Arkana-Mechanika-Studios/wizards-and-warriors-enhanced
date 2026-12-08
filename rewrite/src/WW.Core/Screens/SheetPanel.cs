using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>
/// The part every book of the sheet shares: the party panel (name bars and portraits), the six book tabs, the status balls with the member's picture that
/// closes the sheet, and the step buttons; and what a click on them does: another member, another book, the closing, the level-up. A ball's deed waits for
/// its press to show (200 ms, <c>gJumpModule</c>).
/// </summary>
// orig: PCUpdateCheck_ (d6pc.c), SetPcstBookFields_, UpdatePcstBookFields_ (pccreate.c)
// orig: SetSTATButtons_ (pcstatus.c)
// orig: SetPCNEXTButtons_ (d6spoke.c); with PCInventory_'s branches of the party, step, tab, exit and ball groups and its gJumpModule
// orig: PCOKToSelect_, PCSTATUSPrevButton_, PCSTATUSNextButton_ (pcinvent.c); as the original behaves
// tests: SessionReplayTests (the sheet's recorded turns), MemberSheetTests
public sealed class SheetPanel(ISheetParty party, ISheetSeams seams, SoundCues? sounds = null)
{
    /// <summary>Where the sheet's interface sounds go (the books share the panel's); none for a sheet without sound.</summary>
    public SoundCues? Sounds => sounds;

    /// <summary>A ball's or a tab's press shows this long before its deed (ms).</summary>
    public const int PressMs = 200;

    /// <summary>The ball operations: close the sheet, rename and delete (the town's), pool the gold (the town's), rise a level.</summary>
    public const int CloseOperation = 1, LevelUpOperation = 69, RenameOperation = 45, DeleteOperation = 46, PoolOperation = 68;

    private const int NoJump = -1;

    // the book each tab opens: tab 0 the inventory, 1 the spells, 2 the statistics, 3 the skills, 4 the journal, 5 the map
    private static ReadOnlySpan<SheetBook> TabBooks => [SheetBook.Inventory, SheetBook.Spells, SheetBook.Statistics, SheetBook.Skills, SheetBook.Journal, SheetBook.Map];

    /// <summary>The operation of each status ball: 2 the level-up (69), 4 the closing (1); 0, 1 and 3 are the town's.</summary>
    // orig: SetSTATButtons_ (pcstatus.c); the values its calls of SetSHOPOPField_ give
    public static ReadOnlySpan<int> BallOperation => [45, 46, 69, 68, 1];

    /// <summary>Each tab's press time left (<c>gBookPress</c>).</summary>
    public int[] TabPress { get; } = new int[6];

    /// <summary>Each step button's press time left (<c>gPCNextPress</c>).</summary>
    public int[] StepPress { get; } = new int[2];

    /// <summary>The operation waiting for its ball's press (<c>gJumpModule</c>), -1 none.</summary>
    public int Waiting { get; private set; } = NoJump;

    /// <summary>The time left before it (<c>gJumpTime</c>).</summary>
    public int WaitingMs { get; private set; }

    /// <summary>The level-up ball is shown: the member has the experience of its next level.</summary>
    public static bool CanRise(Characters.PartyMember record) => record.NextLevelExperience <= record.Experience;

    /// <summary>The panel's press timers run down; true when one ran out (a redraw).</summary>
    // orig: UpdatePcstBookFields_ (pccreate.c); SetPCNEXTField_ (d6spoke.c) for the step buttons
    public bool CountDown(int elapsedMs)
    {
        var ended = false;
        for (var i = 0; i < TabPress.Length; i++)
        {
            if (TabPress[i] == 0)
            {
                continue;
            }
            if (TabPress[i] <= elapsedMs)
            {
                TabPress[i] = 0;
                ended = true;
            }
            else
            {
                TabPress[i] -= elapsedMs;
            }
        }
        for (var i = 0; i < StepPress.Length; i++)
        {
            StepPress[i] = StepPress[i] > elapsedMs ? StepPress[i] - elapsedMs : 0;
        }
        return ended;
    }

    /// <summary>
    /// A ball's deed after its press: the closing, or the level-up (then the sheet is drawn again). Null while it waits or with none; a turn with a deed waiting
    /// carries out no other command.
    /// </summary>
    // orig: PCInventory_ (pcinvent.c); its gJumpModule branch (45 and 46 are the town's rename and delete)
    public SheetTurn? WaitingDeed(int member, int elapsedMs)
    {
        if (Waiting == NoJump)
        {
            return null;
        }
        if (elapsedMs < WaitingMs)
        {
            WaitingMs -= elapsedMs;
            return SheetTurn.Stay;
        }
        var operation = Waiting;
        Waiting = NoJump;
        WaitingMs = 0;
        if (operation == CloseOperation)
        {
            return SheetTurn.Closed;
        }
        if (operation == LevelUpOperation)
        {
            seams.LevelUp(member);
        }
        // the inn's review's rename and delete (gPCDeleteFlag)
        else if (operation == RenameOperation && party.DeleteOffered)
        {
            seams.Rename(member);
        }
        else if (operation == DeleteOperation && party.DeleteOffered)
        {
            seams.Delete(member);
        }
        return SheetTurn.Stay;
    }

    /// <summary>
    /// A command of the shared panel, nothing held: a portrait or a step button goes to another member, a tab to another book, the picture or the closing ball
    /// waits its press and closes, the level-up ball waits its press and rises. Null for a command that is not the panel's.
    /// </summary>
    /// <param name="book">The book open.</param>
    /// <param name="member">The member shown.</param>
    /// <param name="pick">What the pointer is on.</param>
    /// <param name="pointer">The pointer.</param>
    // orig: PCInventory_ (pcinvent.c); the party, step, tab, exit and ball branches with nothing held
    public SheetTurn? Command(SheetBook book, int member, SheetPick pick, ScreenPointer pointer)
    {
        switch (pick.Command)
        {
            case SheetCommand.Member:
                if (!pointer.Clicked && !pointer.RightClicked)
                {
                    return SheetTurn.Stay;
                }
                var to = party.Member(pick.Argument);
                if (!party.CanShow(to))
                {
                    seams.Refuse();
                    return SheetTurn.Stay;
                }
                // orig: PCInventory_ (pcinvent.c); sfxHandle[43] when a left click picks the member already shown (the books' loops the same)
                if (to == member && pointer.Clicked)
                {
                    sounds?.Play(InterfaceSounds.SelectMember);
                }
                return to != member ? new SheetTurn(book, to, false) : SheetTurn.Stay;
            case SheetCommand.StepMember:
                if (!pointer.Clicked)
                {
                    return SheetTurn.Stay;
                }
                // orig: PCInventory_ (pcinvent.c); sfxHandle[42] on a step button's click
                sounds?.Play(InterfaceSounds.NextMember);
                StepPress[pick.Argument] = PressMs;
                var next = Step(member, pick.Argument != 0);
                return next != member ? new SheetTurn(book, next, false) : SheetTurn.Stay;
            case SheetCommand.Tab:
                if (!pointer.Clicked)
                {
                    return SheetTurn.Stay;
                }
                // orig: PCInventory_ (pcinvent.c); sfxHandle[23] on a tab's click
                sounds?.Play(InterfaceSounds.Click);
                TabPress[pick.Argument] = PressMs;
                return new SheetTurn(TabBooks[pick.Argument], -1, false);
            case SheetCommand.Exit:
                if (pointer.Clicked)
                {
                    // orig: PCInventory_ (pcinvent.c); sfxHandle[23] on the picture's click
                    sounds?.Play(InterfaceSounds.Click);
                    Wait(CloseOperation);
                }
                return SheetTurn.Stay;
            case SheetCommand.StatusBall when pointer.Clicked:
                // orig: PCInventory_ (pcinvent.c); sfxHandle[23] on a status ball's click
                sounds?.Play(InterfaceSounds.Click);
                var operation = BallOperation[pick.Argument];
                if (operation == PoolOperation)
                {
                    // the pool acts at once, in a town only
                    if (party.InTown)
                    {
                        seams.PoolGold(member);
                    }
                }
                else
                {
                    Wait(operation);
                }
                return SheetTurn.Stay;
            case SheetCommand.StatusBall:
                return SheetTurn.Stay;
            default:
                return null;
        }
    }

    private void Wait(int operation)
    {
        Waiting = operation;
        WaitingMs = PressMs;
    }

    /// <summary>The member after (or before) <paramref name="member"/> in the party's order that the sheet can show.</summary>
    // orig: PCSTATUSNextButton_, PCSTATUSPrevButton_ (pcinvent.c); as the original behaves
    public int Step(int member, bool next)
    {
        var count = party.Count;
        var place = 0;
        while (place < count && party.Member(place) != member)
        {
            place++;
        }
        for (var tries = 0; tries < count; tries++)
        {
            place = next ? (place + 1) % count : (count + place - 1) % count;
            var candidate = party.Member(place);
            if (candidate == member || party.CanShow(candidate))
            {
                return candidate;
            }
        }
        return member;
    }
}
