namespace WW.Core.Screens;

/// <summary>The town's map: which value the mask movie of a town has at a point of a panorama frame. The content reader gives it.</summary>
// orig: TownAVI_ViewPoint2MaskVal_ (townavi.c); the mask movie's frame as a 440 x 374 picture of 16-bit values
public interface ITownMap
{
    /// <summary>The value at view point (<paramref name="x"/>, <paramref name="y"/>) of a town's frame; the point lies inside the view.</summary>
    ushort ValueAt(int town, int frame, int x, int y);
}

/// <summary>The sizes of the pictures the hub's layout is built from: the original places a button by its picture's width and height.</summary>
/// <param name="LeftArrow">The left arrow (LEFTUP.BMP).</param>
/// <param name="RightArrow">The right arrow (RIGHTUP.BMP).</param>
/// <param name="TownBall">A ball that goes to a town (ICTOWNnU.BMP).</param>
/// <param name="SheetBall">The sheet ball (ICPCINVU.BMP).</param>
/// <param name="PoolBall">The gold ball (ICPOOLU.BMP).</param>
/// <param name="Option">An option's ball.</param>
/// <param name="Step">A step button.</param>
/// <param name="Skull">The dialog window's skull.</param>
// orig: LoadTOWNButtons_ (townhub.c); the pictures it loads, whose first two dwords are the width and height the fields are made from
public sealed record TownHubPictures(
    ScreenSize LeftArrow, ScreenSize RightArrow, ScreenSize TownBall, ScreenSize SheetBall, ScreenSize PoolBall, ScreenSize Option, ScreenSize Step, ScreenSize Skull)
{
    /// <summary>
    /// The sizes of the three pictures the hub shares with the world's screen, whose files are not traced: read from the original's recorded mouse
    /// fields (the screen trace), where they are compared on every turn.
    /// </summary>
    // orig: OptionMenu_ (d6pc.c), SetPCNEXTField_, SetDialogSkull_ (d6spoke.c); gOpBall, gPCNextButt and gLexiSkull's sizes
    public static ScreenSize SharedOption => new(29, 29);

    /// <summary>A step button's size (see <see cref="SharedOption"/>).</summary>
    public static ScreenSize SharedStep => new(23, 25);

    /// <summary>The skull's size (see <see cref="SharedOption"/>).</summary>
    public static ScreenSize SharedSkull => new(12, 17);
}

/// <summary>
/// The original's layout of the town's hub: the view with its two arrows, the party's name bars and portraits on the right, the options at the bottom left,
/// the balls and the step buttons on the left panel, the skull, the text box and the info bar. The fields come out in the order and at the places the original
/// registers them, which the session replay compares with the original's own field table on every recorded turn.
/// </summary>
// orig: DrawTheTown_, SetTOWNButtons_ (townhub.c); LPCStatusUpdate_, OptionMenu_ (d6pc.c);
// orig: SetPCNEXTButtons_, SetDialogSkull_ (d6spoke.c); MakeARROWButt_ (townsmit.c); SetSHOPOPField_ (shopball.c)
// orig: TownAVI_ViewPointInBounds_, TownAVI_ViewPoint2MaskVal_ (townavi.c); tests: SessionReplayTests, TownHubTests
public sealed class ClassicTownHubLayout(TownHubPictures pictures, ITownMap map, TownMapTables tables) : ITownHubLayout
{
    /// <summary>The view's left edge on the screen, its width and its height.</summary>
    public const int ViewLeft = 100, ViewWidth = 440, ViewHeight = 374;

    private const int ArrowInset = 8, LeftArrowX = 108;
    private const int PartyLeft = 540, PartyRight = 640, PartyStep = 80;
    private const int NameLeft = 543, NameRight = 637, NameTop = 2, NameBottom = 16;   // LPCStatusUpdate_'s name bar, from the recorded fields
    private const int OptionLeft = 3, OptionStep = 32, OptionTop = 443;               // OptionMenu_'s three balls, from the recorded fields
    private const int OptionsValue = 0x34, LoadValue = 0x33;
    private const int SheetBall = 3, PoolBall = 4, SheetX = 67, SheetY = 252, PoolX = 35, PoolY = 286;
    private const int TownBallY = 208, FirstTownBallX = 7, SecondTownBallX = 52;
    private const int StepY = 176, PreviousX = 12, NextX = 64;
    private const int SkullX = 515, SkullY = 424;                                    // gDialogSkullX[0], gDialogSkullY[0]
    private const int InfoLeft = 144, InfoTop = 455, InfoWidth = 352, InfoHeight = 17;   // infobar_x, infobar_y, infobar_w, infobar_h
    // the text box's place is read from the original's picture, not from its code (the dialog window's own layout is another screen's)
    private const int LinesLeft = 108, LinesRight = 532, LinesTop = 386, LineHeight = 17;
    private ScreenLayout _built = ScreenLayout.Empty;

    /// <inheritdoc/>
    // orig: TownBuild_ (townhub.c); the fields its callees register, in their order
    public ScreenLayout Build(TownHub hub)
    {
        var e = new List<ScreenElement>();
        var arrowTop = ViewHeight - pictures.LeftArrow.Height - ArrowInset;
        e.Add(new((int)TownCommand.Scroll, 0, ScreenArea.OfPicture(LeftArrowX, arrowTop, pictures.LeftArrow), ScreenElementKind.Button, "<", hub.ArrowPressed(0)));
        // C: the right arrow's row is made from the left arrow's height, its column from the left arrow's width
        e.Add(new((int)TownCommand.Scroll, 1, ScreenArea.OfPicture(ViewLeft + ViewWidth - pictures.LeftArrow.Width - ArrowInset, arrowTop, pictures.RightArrow),
            ScreenElementKind.Button, ">", hub.ArrowPressed(1)));
        e.Add(new((int)TownCommand.View, 0, new ScreenArea(ViewLeft, 0, ViewLeft + ViewWidth, ViewHeight), ScreenElementKind.View));
        var party = hub.Party;
        for (var place = 0; place < party.Count; place++)
        {
            e.Add(new((int)TownCommand.DragMember, place, new ScreenArea(NameLeft, NameTop + PartyStep * place, NameRight, NameBottom + PartyStep * place),
                ScreenElementKind.NameBar, party.Name(party.Member(place))));
        }
        for (var place = 0; place < party.Count; place++)
        {
            e.Add(new((int)TownCommand.Member, place, new ScreenArea(PartyLeft, PartyStep * place, PartyRight, PartyStep * (place + 1)), ScreenElementKind.Portrait,
                party.Name(party.Member(place)), party.Member(place) == hub.Selected));
        }
        if (hub.PartyDrag is { Active: true } drag)
        {
            // orig: LPCStatusUpdate_ (d6pc.c): the two outlines of a party box (100 x 80)
            e.Add(new((int)TownCommand.DragTarget, 0, new ScreenArea(PartyLeft, drag.Box * PartyStep, PartyRight - 1, ((drag.Box + 1) * PartyStep) - 1), ScreenElementKind.Text) { Inert = true });
            e.Add(new((int)TownCommand.DragHolder, 0, new ScreenArea(PartyLeft, drag.Y, PartyRight - 1, drag.Y + PartyStep - 1), ScreenElementKind.Text) { Inert = true });
        }
        Option(e, hub, 0, TownCommand.ExitGame, 0, "exit");
        Option(e, hub, 1, TownCommand.GameOptions, OptionsValue, "options");
        Option(e, hub, 2, TownCommand.LoadGame, hub.MultiPlayer ? -1 : LoadValue, hub.MultiPlayer ? "" : "load");
        if (party.Count > 0)
        {
            e.Add(new((int)TownCommand.MemberSheet, SheetBall, ScreenArea.OfPicture(SheetX, SheetY, pictures.SheetBall), ScreenElementKind.Button, "sheet"));
            e.Add(new((int)TownCommand.PoolGold, PoolBall, ScreenArea.OfPicture(PoolX, PoolY, pictures.PoolBall), ScreenElementKind.Button, "gold"));
        }
        else if (!hub.MultiPlayer)
        {
            // no party yet: the two other towns
            var first = hub.Town == 0 ? 1 : 0;
            var second = hub.Town != 2 ? 2 : 1;
            e.Add(new((int)TownCommand.GoToTown, first, ScreenArea.OfPicture(FirstTownBallX, TownBallY, pictures.TownBall), ScreenElementKind.Button, $"town {first + 1}"));
            e.Add(new((int)TownCommand.GoToTown, second, ScreenArea.OfPicture(SecondTownBallX, TownBallY, pictures.TownBall), ScreenElementKind.Button, $"town {second + 1}"));
        }
        e.Add(new((int)TownCommand.StepMember, 0, ScreenArea.OfPicture(PreviousX, StepY, pictures.Step), ScreenElementKind.Button, "<", hub.StepPressed(0)));
        e.Add(new((int)TownCommand.StepMember, 1, ScreenArea.OfPicture(NextX, StepY, pictures.Step), ScreenElementKind.Button, ">", hub.StepPressed(1)));
        e.Add(new((int)TownCommand.DialogSkull, 0, ScreenArea.OfPicture(SkullX, SkullY, pictures.Skull), ScreenElementKind.Button));
        _built = new ScreenLayout(e);
        return _built;
    }

    /// <inheritdoc/>
    // orig: DisplayTextAlign3_, DisplayInfoBarLine_ (textmsg.c); where the hub's texts go
    public IEnumerable<ScreenElement> Texts(TownHub hub)
    {
        var texts = new List<ScreenElement>();
        for (var line = 0; line < hub.Lines.Count; line++)
        {
            var top = LinesTop + LineHeight * line;
            texts.Add(new ScreenElement(0, line, new ScreenArea(LinesLeft, top, LinesRight, top + LineHeight), ScreenElementKind.Text, hub.Lines[line]));
        }
        texts.Add(new ScreenElement(0, hub.Lines.Count, new ScreenArea(InfoLeft, InfoTop, InfoLeft + InfoWidth, InfoTop + InfoHeight), ScreenElementKind.Text, hub.Info));
        return texts;
    }

    /// <inheritdoc/>
    // orig: ProcessMouseIO_ (mouse.c); Deep6Town_ (townhub.c) reads the field's buttVal by its group
    public TownPick Pick(ScreenPointer pointer)
    {
        var number = _built.FieldAt(pointer.X, pointer.Y);
        return _built.Field(number) is { } field ? new TownPick((TownCommand)field.Command, field.Argument, number) : new TownPick(TownCommand.None, 0, 0);
    }

    /// <inheritdoc/>
    // orig: TownAVI_ViewPointInBounds_ (townavi.c); the view's own bounds: its right and bottom edges are outside, unlike a mouse field's
    public bool InView(ScreenPointer pointer) => pointer.X >= ViewLeft && pointer.X < ViewLeft + ViewWidth && pointer.Y >= 0 && pointer.Y < ViewHeight;

    /// <inheritdoc/>
    // orig: TownAVI_ViewPoint2MaskVal_, TownAVI_SetMask_ (townavi.c); outside the view the value is 0
    public TownSpot SpotAt(ScreenPointer pointer, int town, int mapFrame) =>
        tables.Spot(town, InView(pointer) ? map.ValueAt(town, mapFrame, pointer.X - ViewLeft, pointer.Y) : (ushort)0);

    // an option's ball: its value is the original's (0, 0x34, 0x33)
    private void Option(List<ScreenElement> e, TownHub hub, int option, TownCommand command, int value, string name) =>
        e.Add(new((int)command, value, ScreenArea.OfPicture(OptionLeft + OptionStep * option, OptionTop, pictures.Option), ScreenElementKind.Button, name,
            hub.OptionPressed(option)));
}
