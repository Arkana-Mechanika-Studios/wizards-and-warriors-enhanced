using WW.Core.Screens;

namespace WW.Runner.Screens;

/// <summary>The wide hub's places for a host (<see cref="WideTownHub"/>): the edges of the original's view and panels, and a wide place folded back.</summary>
// new: no original counterpart; a host's door to WideTownHub (the hosts do not reference the core)
public static class WideHubPlaces
{
    /// <summary>The view's left column, the right panel's first column, the view's last row + 1, the pulled-up dialog window's top row.</summary>
    public const int ViewLeft = WideTownHub.ViewLeft, PanelLeft = WideTownHub.PanelLeft, ViewBottom = WideTownHub.ViewBottom, PulledTop = WideTownHub.PulledTop;

    /// <summary>The columns the view gains on each side.</summary>
    public static int Side(int extra) => WideTownHub.Side(extra);

    /// <summary>The original's place of an element of the wide hub, its kind named as the host API names it (an unknown kind keeps its place).</summary>
    public static (int Left, int Top, int Right, int Bottom) Narrow(int left, int top, int right, int bottom, string kind, int extra)
    {
        if (!Enum.TryParse<ScreenElementKind>(kind, out var k))
        {
            return (left, top, right, bottom);
        }
        var a = WideTownHub.Narrow(new ScreenArea(left, top, right, bottom), k, extra);
        return (a.Left, a.Top, a.Right, a.Bottom);
    }
}
