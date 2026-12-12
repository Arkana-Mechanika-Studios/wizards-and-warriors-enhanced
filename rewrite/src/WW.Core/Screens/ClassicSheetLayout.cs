using WW.Core.Characters;

namespace WW.Core.Screens;

/// <summary>The layout of the member's sheet: where its elements are, what the pointer is on, and where a held item would go. The books' rules never see a place.</summary>
// new: the door between the books' rules and their places; the original's places are ClassicSheetLayout
public interface ISheetLayout
{
    /// <summary>The party panel every book registers first: the name bars and portraits.</summary>
    void PartyFields(List<ScreenElement> e, ISheetParty party, int member);

    /// <summary>The book's tabs, the status balls with the member's picture, the step buttons: after the page's own fields.</summary>
    void BookFields(List<ScreenElement> e, ISheetParty party, int member, SheetPanel panel, SheetBook book);

    /// <summary>The sheet's panel around a level-up's page (the party's portraits, the tabs, the step buttons): the status balls are not set.</summary>
    // orig: PCLevelUpBuild_ (pccreate.c); DrawPCStatusHeader_, the status panel and the book buttons drawn, no field set (nMouseFields 0)
    IReadOnlyList<ScreenElement> RisingPanel(ISheetParty party, int member, SheetPanel panel, SheetBook page)
    {
        var e = new List<ScreenElement>();
        PartyFields(e, party, member);
        BookFields(e, party, member, panel, page);
        return [.. e.Where(f => f.Command != (int)SheetCommand.StatusBall)];
    }

    /// <summary>The spell book's spells of the open school (level, row), with the one pointed at.</summary>
    void Spells(List<ScreenElement> e, IReadOnlyList<(int Level, int Row, string Name)> known, int pointed);

    /// <summary>The skill book's skills and traits, each list's shown part by its scroll.</summary>
    void Skills(List<ScreenElement> e, IReadOnlyList<int> skills, IReadOnlyList<int> traits, ScrolledList skillScroll, ScrolledList traitScroll);

    /// <summary>The map book's six buttons (zoom in, zoom out, red, green, blue, skull), each shown pressed or not.</summary>
    void MapButtons(List<ScreenElement> e, IReadOnlyList<bool> down);

    /// <summary>The journal book's four buttons (page left, page right, index up, index down) and its index's rows by their values.</summary>
    void JournalFields(List<ScreenElement> e, IReadOnlyList<int> rowValues);

    /// <summary>The school of the spell book's cover under the pointer, -1 none.</summary>
    int SchoolAt(ScreenPointer pointer);

    /// <summary>The inventory's pack cells and worn slots, with what they hold.</summary>
    void Inventory(List<ScreenElement> e, IReadOnlyList<string> packNames, IReadOnlyList<string> wornNames);

    /// <summary>An open pouch's 16 cells over two rows of the pack from <paramref name="firstRow"/>, with what they hold.</summary>
    void Pouch(List<ScreenElement> e, int firstRow, IReadOnlyList<string> names);

    /// <summary>An item box's balls: one for each operation offered, with its press.</summary>
    void ItemBox(List<ScreenElement> e, IReadOnlyList<ItemOperation> offered, int[] press);

    /// <summary>The turn button of an item's text page, shown pressed or not.</summary>
    void TextPage(List<ScreenElement> e, bool pressed);

    /// <summary>The five fields of the open stack division.</summary>
    ScreenLayout Division(StackDivision division);

    /// <summary>The pack cell (0 to 55; outside the pack another number) a held item would be put in.</summary>
    int PointedCell(ScreenPointer pointer, int offsetX, int offsetY);

    /// <summary>A held item's offset from the pointer, by its icon's size in cells.</summary>
    (int X, int Y) HeldOffset(Items.IconSize icon);

    /// <summary>What the pointer is on in a built layout.</summary>
    SheetPick Pick(ScreenLayout built, ScreenPointer pointer);
}

/// <summary>
/// The original's places of the member's sheet: the party panel on the right (as the world's), the six tabs above the page, the status balls on the left
/// panel and the member's picture that closes the sheet, the step buttons; the inventory's pack of 8 by 7 cells and its eighteen worn slots around the
/// member's figure. The fields come out in the order the books' loops register them; the session replay compares them with the original's every turn.
/// </summary>
// orig: SetPcstBookFields_ (pccreate.c), SetSTATButtons_ (pcstatus.c), SetSHOPOPField_ (shopball.c)
// orig: MakeInventory_ (pcinvent.c)
// C: the tabs' and balls' picture sizes and the worn slots' places (EqSlotData) are taken from the recorded mouse fields, where they are compared
// tests: SessionReplayTests, MemberSheetTests
public sealed class ClassicSheetLayout(IndexedPicture? spellMask, Text.FontMetrics panelFont) : ISheetLayout
{
    private const int TabLeft = 108, TabStep = 34, TabTop = 88;
    private const int ExitLeft = 392, ExitTop = 8, ExitWidth = 136, ExitHeight = 111;
    private const int CellLeft = 116, CellTop = 169, Cell = 27;
    private const int PointedLeft = 102, PointedTop = 155;

    /// <summary>A tab's size (gPcstIcon).</summary>
    public static ScreenSize TabSize => new(29, 29);

    /// <summary>The status balls' places (ball 2 the level-up at the large ball's place, 4 the closing).</summary>
    // orig: SetSTATButtons_ (pcstatus.c); SetSHOPOPField_ (shopball.c) sizes each by its operation's picture (gShopBall)
    private static ReadOnlySpan<int> BallX => [7, 52, 7, 35, 67];

    private static ReadOnlySpan<int> BallY => [208, 208, 208, 286, 286];

    // the worn slots by number (item slot less 60): x, y, width, height, from the recorded fields (EqSlotData + (100, 136))
    private static IReadOnlyList<(int X, int Y, int W, int H)> Worn { get; } =
    [
        (397, 154, 26, 26), (367, 154, 26, 26), (384, 184, 53, 53), (384, 244, 53, 53), (384, 304, 53, 53), (441, 214, 26, 53), (354, 184, 26, 173),
        (471, 184, 53, 83), (471, 271, 53, 26), (471, 301, 53, 26), (471, 331, 53, 26), (427, 154, 26, 26), (457, 154, 26, 26), (487, 154, 26, 26),
        (441, 184, 26, 26), (441, 271, 26, 26), (441, 301, 26, 26), (441, 331, 26, 26),
    ];

    /// <summary>The number of worn slots.</summary>
    public static int WornSlots => Worn.Count;

    /// <summary>The name bars and portraits of the members in play.</summary>
    // orig: PCUpdateCheck_ (d6pc.c) (no option balls in the sheet: ClearOps_)
    public void PartyFields(List<ScreenElement> e, ISheetParty party, int member)
    {
        for (var place = 0; place < party.Count; place++)
        {
            if (party.InPlay(party.Member(place)))
            {
                e.Add(new((int)SheetCommand.DragMember, place, ClassicInterface.NameBar(place), ScreenElementKind.NameBar));
            }
        }
        for (var place = 0; place < party.Count; place++)
        {
            if (party.InPlay(party.Member(place)))
            {
                e.Add(new((int)SheetCommand.Member, place, ClassicInterface.Portrait(place), ScreenElementKind.Portrait, "", party.Member(place) == member));
            }
        }
    }

    /// <summary>The tabs, the status balls (the level-up one when the member can rise, else rename and delete from the inn; the pool in a town; the closing one always) with the member's picture, the step buttons.</summary>
    // orig: SetPcstBookFields_ (pccreate.c), SetSTATButtons_ (pcstatus.c), SetPCNEXTButtons_ (d6spoke.c)
    public void BookFields(List<ScreenElement> e, ISheetParty party, int member, SheetPanel panel, SheetBook book)
    {
        for (var tab = 0; tab < 6; tab++)
        {
            e.Add(new((int)SheetCommand.Tab, tab, ScreenArea.OfPicture(TabLeft + TabStep * tab, TabTop, TabSize), ScreenElementKind.Button, "", panel.TabPress[tab] > 0 || TabOf(book) == tab));
        }
        if (SheetPanel.CanRise(party.Record(member)))
        {
            e.Add(new((int)SheetCommand.StatusBall, 2, Ball(2), ScreenElementKind.Button, "level"));
        }
        else if (party.DeleteOffered)
        {
            // the inn's review (gPCDeleteFlag): rename and delete
            e.Add(new((int)SheetCommand.StatusBall, 0, Ball(0), ScreenElementKind.Button, "rename"));
            e.Add(new((int)SheetCommand.StatusBall, 1, Ball(1), ScreenElementKind.Button, "delete"));
        }
        if (party.InTown)
        {
            // in a town (gPCStatusFlag 0): the pool ball
            e.Add(new((int)SheetCommand.StatusBall, 3, Ball(3), ScreenElementKind.Button, "pool"));
        }
        e.Add(new((int)SheetCommand.StatusBall, 4, Ball(4), ScreenElementKind.Button, "close"));
        e.Add(new((int)SheetCommand.Exit, 1, new ScreenArea(ExitLeft, ExitTop, ExitLeft + ExitWidth, ExitTop + ExitHeight), ScreenElementKind.Portrait, "the member (closes)"));
        for (var button = 0; button < 2; button++)
        {
            e.Add(new((int)SheetCommand.StepMember, button, ClassicInterface.Step(button), ScreenElementKind.Button, button == 0 ? "<" : ">", panel.StepPress[button] > 0));
        }
    }

    // a book's tab: the inverse of the panel's tab table
    private static int TabOf(SheetBook book) => book switch
    {
        SheetBook.Inventory => 0, SheetBook.Spells => 1, SheetBook.Statistics => 2, SheetBook.Skills => 3, SheetBook.Journal => 4, SheetBook.Map => 5, _ => -1,
    };

    // the rename, delete and level-up balls (0, 1, 2) are the large ones, 41 by 40 (the town tour's fields; the level-up's from its picture,
    // ICLVLUPU.BMP, 41 by 40: none recorded); the others 29 by 29
    private static ScreenArea Ball(int ball) => ScreenArea.OfPicture(BallX[ball], BallY[ball], ball is 0 or 1 or 2 ? new ScreenSize(41, 40) : new ScreenSize(29, 29));

    /// <summary>The inventory's own fields: the 56 cells of the pack (their value the cell), then the 18 worn slots (their value the slot less 60).</summary>
    // orig: MakeInventory_ (pcinvent.c); STAND-IN(MakeInventory_): show the member's pack grid for an open pack's cells (gINVType).
    // C: with gINVType set the original's loop runs from its 4th argument (273, PCInvent_'s) to a stack local written only when the type is 0: what it
    // shows is the stack's leftover, so the open pack keeps the member's grid here (a difference)
    public void Inventory(List<ScreenElement> e, IReadOnlyList<string> packNames, IReadOnlyList<string> wornNames)
    {
        for (var cell = 0; cell < Items.PackGrid.Cells; cell++)
        {
            var x = CellLeft + Cell * (cell % Items.PackGrid.Columns);
            var y = CellTop + Cell * (cell / Items.PackGrid.Columns);
            e.Add(new((int)SheetCommand.PackCell, cell, new ScreenArea(x, y, x + Cell, y + Cell), ScreenElementKind.Button, packNames[cell]));
        }
        for (var slot = 0; slot < Worn.Count; slot++)
        {
            var (x, y, w, h) = Worn[slot];
            e.Add(new((int)SheetCommand.WornSlot, slot, new ScreenArea(x, y, x + w, y + h), ScreenElementKind.Button, wornNames[slot]));
        }
    }

    /// <summary>An open pouch's cells (their value the pouch's cell, 0 to 15), on the pack's grid from a row: the original's pictures, our layout.</summary>
    // new: the pouch's own grid (switch 2.2.4, Fixed); the pack cells under it are left out by the inventory's book
    public void Pouch(List<ScreenElement> e, int firstRow, IReadOnlyList<string> names)
    {
        for (var cell = 0; cell < Items.PouchContents.Cells; cell++)
        {
            var x = CellLeft + Cell * (cell % Items.PouchRules.Columns);
            var y = CellTop + Cell * (firstRow + cell / Items.PouchRules.Columns);
            e.Add(new((int)SheetCommand.PouchCell, cell, new ScreenArea(x, y, x + Cell, y + Cell), ScreenElementKind.Button, names[cell]));
        }
    }

    /// <summary>
    /// The spells of the open school: by level, the first three levels centred on column 386, the others on 480; a level's first row at 233, 277 and 321 (levels 1
    /// to 3) or 189, 233, 277 and 321 (4 to 7), ten rows apart; each as wide as its name in the small font, plus 2; the value is the spell's row.
    /// </summary>
    // orig: SpellRequest_ (pcspell.c); as the original behaves (no recorded open school, the places are the original's)
    public void Spells(List<ScreenElement> e, IReadOnlyList<(int Level, int Row, string Name)> known, int pointed)
    {
        var rowOfLevel = new int[SpellIndex.Levels];
        foreach (var (level, row, name) in known)
        {
            var centre = level <= 2 ? 386 : 480;
            var y = 189 + 10 * rowOfLevel[level]++ + 44 * (level <= 2 ? level + 1 : level - 3);
            var width = panelFont.StrWidth(name);
            var left = centre - width / 2 - 1;
            e.Add(new((int)SheetCommand.BookElement, row, new ScreenArea(left, y, left + width + 2, y + 10), ScreenElementKind.Text, name, row == pointed));
        }
    }

    /// <summary>
    /// The skills in two columns of ten (115 and 254, from row 182, 17 apart, 123 by 14), then the traits (column 400); the value is the number. A list
    /// longer than its page shows nine rows a column from its scroll's top, with its two arrows (<see cref="ScrollArrows"/>) after the traits.
    /// </summary>
    // orig: SkillRequest_, TraitRequest_ (pcskill.c); as the original behaves, compared with the tour's recorded fields;
    // the original stops at 20 skills (columns while x < 393) and 10 traits; within them the places are the original's (ScrolledList)
    public void Skills(List<ScreenElement> e, IReadOnlyList<int> skills, IReadOnlyList<int> traits, ScrolledList skillScroll, ScrolledList traitScroll)
    {
        foreach (var (i, column, row) in skillScroll.Shown(skills.Count))
        {
            var (x, y) = (SkillLeft + SkillColumn * column, ListTop + ListStep * row);
            e.Add(new((int)SheetCommand.BookElement, skills[i], new ScreenArea(x, y, x + ListWidth, y + ListHeight), ScreenElementKind.Text, $"skill {skills[i]}"));
        }
        foreach (var (i, _, row) in traitScroll.Shown(traits.Count))
        {
            var y = ListTop + ListStep * row;
            e.Add(new((int)SheetCommand.BookElement, traits[i], new ScreenArea(TraitLeft, y, TraitLeft + ListWidth, y + ListHeight), ScreenElementKind.Text, $"trait {traits[i]}") { Group = 1 });
        }
        if (skillScroll.Scrolls(skills.Count))
        {
            ScrollArrows(e, (int)SheetCommand.ListScroll, 0, false, skillScroll);
        }
        if (traitScroll.Scrolls(traits.Count))
        {
            ScrollArrows(e, (int)SheetCommand.ListScroll, 2, true, traitScroll);
        }
    }

    private const int SkillLeft = 115, SkillColumn = 139, TraitLeft = 400, ListTop = 182, ListStep = 17, ListWidth = 123, ListHeight = 14;

    /// <summary>
    /// A scrolled list's two arrows on the skill page (the journal index's pictures, 133 by 12), centred on the list's box (the skills' 109 to 383, the
    /// traits' 393 to 530): the up arrow in the box's margin over the first row (170), the down arrow in the tenth row's place (336); their values
    /// <paramref name="first"/> (up) and the next (down). The level-up's skill list has the same.
    /// </summary>
    // new: the page has no arrows in the original (original-register 8.8); the box's edges measured on its picture (PCST5DS.BMP at (100, 136))
    public static void ScrollArrows(List<ScreenElement> e, int command, int first, bool traits, ScrolledList scroll)
    {
        var left = traits ? 395 : 180;
        e.Add(new(command, first + ScrolledList.Up, ScreenArea.OfPicture(left, 170, ArrowSize), ScreenElementKind.Button, "scroll up", scroll.Pressed(ScrolledList.Up)));
        e.Add(new(command, first + ScrolledList.Down, ScreenArea.OfPicture(left, ListTop + ListStep * ScrolledList.ScrolledRows + 1, ArrowSize), ScreenElementKind.Button,
            "scroll down", scroll.Pressed(ScrolledList.Down)));
    }

    // J4PAGEUF.BMP's size
    private static readonly ScreenSize ArrowSize = new(133, 12);

    /// <inheritdoc/>
    // orig: Levelmap_SetMFields_ (levelmap.c); SetMField_(367, y, 389, y + 22) at the page's +267 and +37, +63, +108, +133, +158, +199
    public void MapButtons(List<ScreenElement> e, IReadOnlyList<bool> down)
    {
        for (var i = 0; i < MapButtonTops.Length; i++)
        {
            e.Add(new((int)SheetCommand.BookElement, i, new ScreenArea(367, MapButtonTops[i], 389, MapButtonTops[i] + 22), ScreenElementKind.Button, $"map button {i}", down[i]));
        }
    }

    private static ReadOnlySpan<int> MapButtonTops => [173, 199, 244, 269, 294, 335];

    /// <inheritdoc/>
    // orig: Journal_SetMFields_, Journal_SetIndexPage_ (journal.c); the rows at (396, 193 + 16 r) to (525, 208 + 16 r)
    public void JournalFields(List<ScreenElement> e, IReadOnlyList<int> rowValues)
    {
        ScreenArea[] buttons = [new(367, 172, 389, 194), new(367, 198, 389, 220), new(394, 173, 527, 185), new(394, 344, 527, 356)];
        for (var i = 0; i < buttons.Length; i++)
        {
            e.Add(new((int)SheetCommand.BookElement, i, buttons[i], ScreenElementKind.Button, $"journal button {i}"));
        }
        for (var r = 0; r < rowValues.Count; r++)
        {
            e.Add(new((int)SheetCommand.BookElement, rowValues[r], new ScreenArea(396, 193 + 16 * r, 525, 208 + 16 * r), ScreenElementKind.Text, $"journal row {r}") { Group = 1 });
        }
    }

    // the spell mask's values 1 to 6 by school (SpellMaskField_'s table): 1 school 4, 2 school 5, 3 school 0, 4 school 2, 5 school 3, 6 school 1
    private static ReadOnlySpan<sbyte> MaskSchools => [-1, 4, 5, 0, 2, 3, 1];

    /// <summary>The school under the pointer: the spell mask's value at the pointer less (100, 136), outside the mask or 0 none.</summary>
    // orig: SpellMaskField_ (pcspell.c); as the original behaves; the mask is SPELLMASK.BMP (LoadSpellPage_, pcstatus.c)
    public int SchoolAt(ScreenPointer pointer)
    {
        if (spellMask is not { } mask)
        {
            return -1;
        }
        var x = pointer.X - 100;
        var y = pointer.Y - 136;
        if (x < 0 || x >= mask.Width || y < 0 || y >= mask.Height)
        {
            return -1;
        }
        var value = (sbyte)mask.Pixels[y * mask.Width + x];
        return value is < 0 or > 6 ? -1 : MaskSchools[value];
    }

    /// <summary>An item box's balls: the n-th offered at (390 - 37 * (n % 4), 319 - 37 * (n / 4)), rows going up, 34 by 34; the value is the operation.</summary>
    // orig: ItemBoxReq_ (pcinvent.c); as the original behaves; the box's picture, the item's icon and its lines are the drawer's
    public void ItemBox(List<ScreenElement> e, IReadOnlyList<ItemOperation> offered, int[] press)
    {
        for (var n = 0; n < offered.Count; n++)
        {
            var operation = offered[n];
            e.Add(new((int)SheetCommand.BookElement, (int)operation, ScreenArea.OfPicture(390 - 37 * (n % 4), 319 - 37 * (n / 4), new ScreenSize(34, 34)),
                ScreenElementKind.Button, operation.ToString(), press[(int)operation] > 0));
        }
    }

    /// <inheritdoc/>
    // orig: PCItemBox_ (pcinvent.c); the field at (502, 328), the size of gParchTurn's picture (PTURN00.BMP: 17 by 22)
    public void TextPage(List<ScreenElement> e, bool pressed) =>
        e.Add(new((int)SheetCommand.TextPageTurn, 0, ScreenArea.OfPicture(502, 328, new ScreenSize(17, 22)), ScreenElementKind.Button, "TurnPage", pressed));

    /// <inheritdoc/>
    // orig: DivvyItemReq_ (pcinvent.c); relative to the box at (205, 160)
    public ScreenLayout Division(StackDivision division)
    {
        var fields = new List<ScreenElement>();
        void Add(int x, int y, int width, int height, bool down = false) =>
            fields.Add(new((int)SheetCommand.DivideControl, fields.Count, ScreenArea.OfPicture(x, y, new(width, height)), ScreenElementKind.Button, Pressed: down));
        Add(217, 332, 17, 17, division.Press[0] != 0);
        Add(328, 332, 17, 17, division.Press[1] != 0);
        Add(237 + division.Thumb, 331, 17, 19);
        Add(353, 319, 34, 34, division.Press[2] != 0);
        Add(390, 319, 34, 34, division.Press[3] != 0);
        return new ScreenLayout(fields);
    }

    /// <summary>The pack cell under a held item: the pointer less the item's offset, in 27-pixel cells from (102, 155), row by row; outside the pack it is out of 0 to 55.</summary>
    // orig: PickUpSlotSelect_ (pcinvent.c); as the original behaves: 8 * ((y - my - 155) / 27) + (x - mx + 14 - 116) / 27, divisions toward zero
    public int PointedCell(ScreenPointer pointer, int offsetX, int offsetY) =>
        Items.PackGrid.Columns * ((pointer.Y - offsetY - PointedTop) / Cell) + (pointer.X - offsetX - PointedLeft) / Cell;

    /// <summary>The held item's pointer offset: half its icon's size in cells.</summary>
    // orig: MakeItemPointer_ (pcinvent.c); itemPointerMX = 27 * width / 2, itemPointerMY = 27 * height / 2
    public (int X, int Y) HeldOffset(Items.IconSize icon) => (Cell * icon.Width / 2, Cell * icon.Height / 2);

    /// <summary>What the pointer is on in a built layout.</summary>
    public SheetPick Pick(ScreenLayout built, ScreenPointer pointer)
    {
        var number = built.FieldAt(pointer.X, pointer.Y);
        return built.Field(number) is { } field ? new SheetPick((SheetCommand)field.Command, field.Argument, number, field.Group) : default;
    }
}
