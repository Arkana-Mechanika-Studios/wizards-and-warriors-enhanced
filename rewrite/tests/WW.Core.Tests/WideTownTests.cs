using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>
/// The town's wide hub: the places and the picks (the original's frame centred in the wider view, nothing picked beside it); with no extra columns the hub
/// is the original's (the same places, the same spots).
/// </summary>
// new: tests of WideTownHub and WideTownHubLayout; replaces nothing in the original
public sealed class WideTownTests
{
    /// <summary>Every place of the original's hub widens and folds back to itself; the view, the bar's texts and the right side move as the screen says.</summary>
    [Fact]
    public void TheWidePlacesFoldBack()
    {
        var places = new (ScreenArea Area, ScreenElementKind Kind, ScreenArea Wide)[]
        {
            (new(100, 0, 540, 374), ScreenElementKind.View, new(100, 0, 740, 374)),
            (new(108, 330, 144, 366), ScreenElementKind.Button, new(108, 330, 144, 366)),      // the left arrow stays by the left panel
            (new(496, 330, 532, 366), ScreenElementKind.Button, new(696, 330, 732, 366)),      // the right arrow by the right panel
            (new(540, 0, 640, 80), ScreenElementKind.Portrait, new(740, 0, 840, 80)),
            (new(3, 443, 32, 472), ScreenElementKind.Button, new(3, 443, 32, 472)),
            (new(108, 386, 532, 403), ScreenElementKind.Text, new(108, 386, 732, 403)),        // a line of the bar widens
            (new(515, 424, 527, 441), ScreenElementKind.Button, new(715, 424, 727, 441)),      // the skull at the bar's right end
        };
        foreach (var (area, kind, wide) in places)
        {
            Assert.Equal(area, WideTownHub.Widen(area, kind, 0));
            Assert.Equal(wide, WideTownHub.Widen(area, kind, 200));
            Assert.Equal(area, WideTownHub.Narrow(wide, kind, 200));
        }
    }

    /// <summary>
    /// The wide hub's spot: on the original's frame (centred in the view) the original's mask of the shown frame, beside it nothing; with no extra columns
    /// every point gives what the original's layout gives.
    /// </summary>
    [Fact]
    public void TheWideViewReadsTheFramesMaskAndNothingBesideIt()
    {
        var map = new FrameMap();
        var tables = new TownMapTables([[0, .. Enumerable.Range(1, 64).Select(v => (ushort)v)]], [[]], 18);
        var classic = new ClassicTownHubLayout(new TownHubPictures(new(36, 36), new(36, 36), new(29, 29), new(29, 29), new(29, 29), new(29, 29), new(23, 25), new(12, 17)),
            map, tables);
        var layout = new WideTownHubLayout(classic, tables);

        foreach (var (x, y) in new[] { (100, 0), (320, 200), (539, 373), (50, 50), (600, 100), (320, 400) })
        {
            Assert.Equal(classic.SpotAt(new(x, y, 0), 0, 18), layout.SpotAt(new(x, y, 0), 0, 18));
            Assert.Equal(classic.InView(new(x, y, 0)), layout.InView(new(x, y, 0)));
        }
        layout.Extra = 200;                                                               // the frame fills x 200 to 639
        Assert.Equal(19, layout.SpotAt(new(200, 50, 0), 0, 18).MapValue);                 // its first column: frame 18's value
        Assert.Equal(19, layout.SpotAt(new(639, 50, 0), 0, 18).MapValue);                 // its last
        Assert.Equal(0, layout.SpotAt(new(199, 50, 0), 0, 18).MapValue);                  // beside it on the left
        Assert.Equal(0, layout.SpotAt(new(640, 50, 0), 0, 18).MapValue);                  // and on the right
        Assert.True(layout.InView(new(739, 0, 0)));
        Assert.False(layout.InView(new(740, 0, 0)));
    }

    // a mask whose value at every point is its frame + 1
    private sealed class FrameMap : ITownMap
    {
        public ushort ValueAt(int town, int frame, int x, int y) => (ushort)(frame + 1);
    }
}
