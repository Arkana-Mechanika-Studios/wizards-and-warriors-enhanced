using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using CoreElement = WW.Core.Screens.ScreenElement;
using CoreKind = WW.Core.Screens.ScreenElementKind;

namespace WW.Runner.Walk;

/// <summary>
/// A session player's party column on its town's screens (v18i: the play test's inn and town showed the player's own member alone): the column shows every
/// player's member, in the session's order (<see cref="WalkGame"/>'s rows: the world's party in its order, then each player in its town in seat order), the
/// player's own at its row. The town's screens are laid out for the player's own party alone, so their party fields are moved to the own member's row and
/// the other rows get fields of their own (drawn, never clicked: a pointer on another's row goes to an empty place of the town's column, so no click on it
/// reaches the player's town). One per seat; the frame's arrays are its own, valid until its next frame.
/// </summary>
// new: no original counterpart: the original's town drew the machine's own members alone (gLocalN, gLocalI)
// orig: LPCStatusUpdate_ (d6pc.c)
// DIVERGENCE (D35 of the design note): every player's member is shown in the town's column too, as in the world
public sealed class SessionColumn
{
    private const int PanelStep = 80, PortraitLeft = 540, PortraitWidth = 100, ScreenHeight = 480;

    // the town row a pointer on another player's row is sent to: the column's last, which a session's town never fills (one member a player, D4)
    private const int EmptyRow = TownParty.Size - 1;

    // the party commands of the town's screens that show the column, by screen: the portrait's and the name bar's; null for a screen without the column
    private static (int Member, int Name)? Commands(ScreenKind kind) => kind switch
    {
        ScreenKind.TownHub => ((int)TownCommand.Member, (int)TownCommand.DragMember),
        ScreenKind.Inn => ((int)InnCommand.Member, (int)InnCommand.DragMember),
        ScreenKind.Building => ((int)BuildingCommand.Member, (int)BuildingCommand.DragMember),
        ScreenKind.MemberSheet => ((int)SheetCommand.Member, (int)SheetCommand.DragMember),
        _ => null,
    };

    private readonly ScreenFrameBuffer _frame = new();
    private readonly TownPartyBuffer _party = new();
    private int[] _own = [];
    private int _rows;
    // the column's left edge on the last frame drawn (the wide hub moves it), -1 when the last frame showed no column
    private int _left = -1;

    /// <summary>The rows of the frame being made: the panels in their order and the own members' rows (the own party's places in order).</summary>
    public ScreenParty Rows(IReadOnlyList<PartyRow> rows, int[] own)
    {
        (_own, _rows) = (own, rows.Count);
        return _party.Rows(rows);
    }

    /// <summary>
    /// The pointer of the player's input as its town's screens read it: on the own member's row, at the own member's place; on another player's row, on the
    /// column's empty last row; elsewhere where it is.
    /// </summary>
    public (short X, short Y) ToTown(short x, short y)
    {
        if (_left < 0 || x < _left || x >= _left + PortraitWidth || y < 0 || y >= ScreenHeight || y / PanelStep >= _rows)
        {
            return (x, y);
        }
        var row = y / PanelStep;
        var place = Array.IndexOf(_own, row);
        return (x, (short)(((place >= 0 ? place : EmptyRow) * PanelStep) + (y % PanelStep)));
    }

    /// <summary>
    /// The town's frame with the column of the rows (<see cref="Rows"/>): the own members' fields at their rows (the panels are paired with the fields by their
    /// argument, which becomes the row), every other row's portrait and name bar added; a screen without the column is left as it is.
    /// </summary>
    public ScreenFrame Frame(in ScreenFrame screen, IReadOnlyList<string> names)
    {
        if (Commands(screen.Kind) is not { } commands)
        {
            _left = -1;
            return screen;
        }
        var shift = screen.WideColumns;
        _left = PortraitLeft + shift;
        var elements = new List<CoreElement>(screen.ElementCount + (2 * _rows));
        var ownShown = false;
        foreach (ref readonly var e in screen.ElementSpan)
        {
            var element = new CoreElement(e.Command, e.Argument, new ScreenArea(e.Left, e.Top, e.Right, e.Bottom), (CoreKind)(byte)e.Kind, screen.TextOf(e).ToString(), e.Pressed != 0)
            {
                Variant = e.Variant,
            };
            var place = e.Top / PanelStep;
            if (e.Left >= _left && e.Left < _left + PortraitWidth && e.Top >= 0 && e.Top < ScreenHeight && place < _own.Length)
            {
                var row = _own[place];
                var party = e.Command == commands.Member || e.Command == commands.Name;
                element = element with
                {
                    Area = new ScreenArea(e.Left, e.Top + ((row - place) * PanelStep), e.Right, e.Bottom + ((row - place) * PanelStep)),
                    Argument = party && e.Argument == place ? row : e.Argument,
                };
                ownShown |= e.Command == commands.Member;
            }
            elements.Add(element);
        }
        if (ownShown || _own.Length == 0)
        {
            for (var row = 0; row < _rows; row++)
            {
                if (Array.IndexOf(_own, row) >= 0)
                {
                    continue;
                }
                var name = ClassicInterface.NameBar(row);
                var portrait = ClassicInterface.Portrait(row);
                elements.Add(new CoreElement(commands.Name, row, new ScreenArea(name.Left + shift, name.Top, name.Right + shift, name.Bottom), CoreKind.NameBar,
                    screen.Kind == ScreenKind.TownHub && row < names.Count ? names[row] : ""));
                elements.Add(new CoreElement(commands.Member, row, new ScreenArea(portrait.Left + shift, portrait.Top, portrait.Right + shift, portrait.Bottom), CoreKind.Portrait));
            }
        }
        return _frame.Frame(screen.Kind, screen.PictureSet, screen.Picture, elements) with { WideColumns = screen.WideColumns };
    }
}
