using WW.Core.Items;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The town's sheet over the creation tour's party at the hub: an item that teaches is used from its box (the use ball: InvokeTheItem_ with the status
/// screen's flag), and the level ball of a member with its next level's experience runs the level-up over the sheet as the walk's does (LevelUpTests: two
/// points on Strength, the sword skill), then the sheet is back on its book.
/// </summary>
public sealed class TownSheetUseTests
{
    private const PointerButtons Left = PointerButtons.LeftPressed | PointerButtons.LeftHeld;

    [Fact]
    public void AnItemThatTeachesIsUsedFromTheTownsSheet()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        var member = town.Party.Steered;
        var record = town.Party.Records[member]!;
        // the first kind that teaches an ability (invoke kind 1) and that the member may use (not restricted to its role), laid in a free pack cell
        var slot = Enumerable.Range(0, Equipment.PackSlots).First(s => record.Items[s].Id == 0);
        var kinds = Enumerable.Range(1, town.ItemKinds.Count - 1).Where(k => town.ItemKinds[k].InvokeKind == ItemUse.TeachesAbility && town.ItemKinds[k].InvokeParameter < 8);
        Core.Screens.ScreenElement? use = null;
        var kind = 0;
        foreach (var k in kinds)
        {
            record.Items[slot].Id = (short)k;
            town.MemberSheet(member);
            Click(town, town.Turn(0, 0, PointerButtons.None, 45, []), "PackCell", slot, PointerButtons.RightPressed | PointerButtons.RightHeld);
            var box = Assert.IsType<InventoryBook>(town.Sheet!.Sheet.Current).Box!;
            use = box.Layout.Elements.FirstOrDefault(e => e.Command == (int)SheetCommand.BookElement && e.Argument == (int)ItemOperation.Use);
            if (use is not null)
            {
                kind = k;
                break;
            }
        }
        Assert.NotNull(use);
        var ability = town.ItemKinds[kind].InvokeParameter;
        var before = record.Abilities[ability];
        // the box's use ball clicked and its press waited
        var (x, y) = ((short)((use.Area.Left + use.Area.Right) / 2), (short)((use.Area.Top + use.Area.Bottom) / 2));
        town.Turn(x, y, Left, 45, []);
        for (var n = 0; n < 8; n++)
        {
            town.Turn(x, y, PointerButtons.None, 45, []);
        }
        Assert.Equal((before + 1, (int)ItemUse.Invoked), (record.Abilities[ability], record.Items[slot].Flags & ItemUse.Invoked));
    }

    // a click on the frame's element with a command name and argument, then turns until it acts (a ball's press is 200 ms)
    private static ScreenFrame Click(TownGame town, ScreenFrame frame, string command, int argument, PointerButtons buttons = Left)
    {
        var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command && e.Argument == argument);
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        town.Turn(x, y, buttons, 45, []);
        for (var n = 0; n < 8; n++)
        {
            frame = town.Turn(x, y, PointerButtons.None, 45, []);
        }
        return frame;
    }

    [Fact]
    public void TheLevelBallRunsTheLevelUpOverTheTownsSheet()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        var member = town.Party.Steered;
        var record = town.Party.Records[member]!;
        record.Experience = 1000;
        var level = record.Level;
        town.MemberSheet(member);
        var lines = new HashSet<string>();
        var risen = false;
        (uint Frame, short X, short Y, PointerButtons B)[] clicks =
            [(6, 21, 222, Left), (101, 180, 292, Left), (104, 180, 292, Left), (107, 81, 266, Left), (129, 180, 189, Left), (139, 81, 266, Left)];
        for (uint f = 0; f < 170; f++)
        {
            var (x, y, b) = clicks.Where(c => c.Frame == f).Select(c => (c.X, c.Y, c.B)).DefaultIfEmpty(((short)320, (short)200, PointerButtons.None)).First();
            var frame = town.Turn(x, y, b, 45, []);
            if (town.Sheet?.Rising is { } rise)
            {
                risen = true;
                Assert.Equal(ScreenKind.MemberSheet, frame.Kind);
                lines.UnionWith(rise.Lines.Where(l => l.Length > 0));
            }
        }
        Assert.True(risen, string.Join(", ", town.Sheet?.Asked ?? []));
        Assert.Null(town.Sheet!.Rising);
        Assert.Equal(level + 1, record.Level);
        Assert.Contains("You Made 2nd Level!", lines);
        Assert.Equal(SheetBook.Inventory, town.Sheet.Sheet.Current.Book);
    }
}
