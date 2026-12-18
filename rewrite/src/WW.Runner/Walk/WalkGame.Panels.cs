using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

// new: a session's party column (v18i; the play test: in the inn and the town a player's column showed its own member alone, in the world both): the party is
// one group, so every player's column shows every player's member wherever it is, in one order: the world's party in its order (while anyone is in it), then
// each player in its own town with its member, in seat order. The others' rows are shown, never clicked: a click there steers nothing (the town's screens
// never see it, the world's interface has no field past the world's party and refuses another player's member, WalkInterface.Steerable).
// No original counterpart: the original's town drew its machine's own members alone, its world every member in play.
// orig: LPCStatusUpdate_ (d6pc.c)
// DIVERGENCE (D35 of the design note): the others' members in the town's column, and the players in their towns in the world's column; the original has no
// mark for a member elsewhere, so none is drawn
public sealed partial class WalkGame
{
    // the world's rows: each member of the world's party in its order, its hit points its creature's
    private List<PartyRow> WorldRows()
    {
        var rows = new List<PartyRow>();
        if (_worldSetAside || !_world.AnyoneInTheWorld)
        {
            return rows;
        }
        var names = _start.Texts?.MemberNames;
        foreach (var slot in _world.World.Party)
        {
            if (_world.Inventory.Members[slot] is { } m)
            {
                var c = _world.Creatures[slot];
                var name = names is not null && slot < names.Count && names[slot] is { } n ? n : m.NameText;
                rows.Add(new PartyRow(m, name, m.Portrait, c.HitPoints, c.MaxHitPoints, false));
            }
        }
        return rows;
    }

    // the players' rows in their own towns, in seat order, each town's party in its order: added to rows; the viewer's own members' rows returned (steered as
    // its town steers them)
    private int[] TownRows(List<PartyRow> rows, WalkSeat? viewer)
    {
        var own = new List<int>();
        foreach (var seat in _seats)
        {
            if (seat is not { InTown: true, StayingAtInn: false, Town: { } town })
            {
                continue;
            }
            for (var place = 0; place < town.Party.Count; place++)
            {
                var slot = town.Party.Member(place);
                var m = town.Party.Records[slot]!;
                if (seat == viewer)
                {
                    own.Add(rows.Count);
                }
                rows.Add(new PartyRow(m, m.NameText, LevelLoader.PortraitOf(town.Roster.RecordOf(m)), m.HitPoints, m.MaxHitPoints, seat == viewer && slot == town.Party.Steered));
            }
        }
        return [.. own];
    }

    // a seat's column on its town's screens: every row's panel (the frame's party) and the rows' names
    private (ScreenParty Party, IReadOnlyList<string> Names) ColumnOf(WalkSeat seat)
    {
        var rows = WorldRows();
        var own = TownRows(rows, seat);
        return (seat.Column.Rows(rows, own), [.. rows.Select(r => r.Name)]);
    }

    // a seat's world column in a session: the players in their towns after the world's members, their panels and their portraits' and name bars' places;
    // added once to the frame's own overlay (v19c: a frame that made no overlay of its own, under a question, kept the last, and each frame added the rows
    // again: the play test's host column showed the guest's member five times under its wipe-out notice)
    private void TownPlayersShown(WalkSeat seat)
    {
        var overlay = ReferenceEquals(seat.LastOverlay, seat.ColumnShown) && seat.ColumnBase is { } before ? before : seat.LastOverlay;
        seat.LastOverlay = overlay;
        var rows = new List<PartyRow>();
        TownRows(rows, null);
        if (!_world.InSession || rows.Count == 0)
        {
            return;
        }
        var members = overlay.Members.ToList();
        var elements = overlay.Interface.ToList();
        foreach (var panel in TownPanels.Of(seat.TownPlayers.Rows(rows)))
        {
            var row = members.Count;
            if (row >= TownParty.Size)
            {
                break;
            }
            var (name, portrait) = (ClassicInterface.NameBar(row), ClassicInterface.Portrait(row));
            elements.Add(new OverlayElement(name.Left, name.Top, name.Right, name.Bottom, "", false)
            {
                Command = nameof(WorldCommand.DragMember), Argument = row, Kind = nameof(Core.Screens.ScreenElementKind.NameBar),
            });
            elements.Add(new OverlayElement(portrait.Left, portrait.Top, portrait.Right, portrait.Bottom, "", false)
            {
                Command = nameof(WorldCommand.Member), Argument = row, Kind = nameof(Core.Screens.ScreenElementKind.Portrait),
            });
            members.Add(panel);
        }
        seat.ColumnBase = overlay;
        seat.LastOverlay = seat.ColumnShown = overlay with { Members = members, Interface = elements };
    }
}
