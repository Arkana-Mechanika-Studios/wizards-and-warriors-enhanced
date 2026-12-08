using WW.Fonts;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>
/// The plain drawing of the walk's overlay, for a host without the game's pictures (<c>--skin plain</c>, or no skin): the dialog window's lines in a dark band
/// at the bottom, the party's hit point panel at the top left and the interface's elements outlined at their places, in its own 5 x 7 font. With the game's
/// pictures the skin draws the original's dialog window, portraits and bars (<c>SkinPainter.World</c>).
/// </summary>
// new: the plain fallback of SkinPainter.World; no original counterpart
internal static class OverlayPainter
{
    private const int CharW = PixelFont.Advance, CharH = 9, Margin = 4;
    private static readonly (byte R, byte G, byte B) Text = (235, 225, 190), Label = (150, 150, 150), Hurt = (230, 90, 70), Fight = (240, 200, 60), Band = (12, 12, 20);

    /// <summary>Draws the overlay on a canvas; nothing when it is empty.</summary>
    public static void Paint(WalkOverlay overlay, ICanvas picture)
    {
        if (overlay.Members.Count > 0)
        {
            Panel(overlay.Members, picture);
        }
        if (overlay.Lines.Count > 0)
        {
            Dialog(overlay.Lines, picture);
        }
        Interface(overlay.Interface, picture);
    }

    // the world screen's interface, each element an outlined box at its place in the game's 640 x 480 scaled to the picture (the mode balls show
    // their mode's number, a pressed or selected element is filled); the click goes to the game through the cursor
    private static void Interface(IReadOnlyList<OverlayElement> elements, ICanvas p)
    {
        const int ScreenWidth = 640, ScreenHeight = 480;
        foreach (var e in elements)
        {
            var (x0, y0) = (e.Left * p.Width / ScreenWidth, e.Top * p.Height / ScreenHeight);
            var (x1, y1) = (e.Right * p.Width / ScreenWidth, e.Bottom * p.Height / ScreenHeight);
            if (e.Pressed)
            {
                p.Shade(x0, y0, x1 - x0, y1 - y0, (90, 80, 40));
            }
            p.Fill(x0, y0, x1, y0, Label);
            p.Fill(x0, y1, x1, y1, Label);
            p.Fill(x0, y0, x0, y1, Label);
            p.Fill(x1, y0, x1, y1, Label);
            var text = e.Text;
            p.Write(text.Length * CharW > x1 - x0 - 2 ? text[..Math.Max(0, (x1 - x0 - 2) / CharW)] : text, x0 + 2, y0 + 2, Text);
        }
    }

    // the dialog window's lines, newest at the bottom, in a band across the bottom of the picture
    private static void Dialog(IReadOnlyList<string> lines, ICanvas p)
    {
        var height = (lines.Count + 1) * CharH + 2 * Margin;
        var top = p.Height - height;
        p.Shade(0, top, p.Width, height, Band);
        p.Write("dialog window (stand-in)", Margin, top + Margin, Label);
        for (var i = 0; i < lines.Count; i++)
        {
            p.Write(lines[i], Margin, top + Margin + (i + 1) * CharH, Text);
        }
    }

    // one line a member: a mark for the steered one, the name, the hit points, the fight mode
    private static void Panel(IReadOnlyList<MemberPanel> members, ICanvas p)
    {
        const int width = 52 * CharW;
        var height = (members.Count + 1) * CharH + 2 * Margin;
        p.Shade(0, 0, width + 2 * Margin, height, Band);
        p.Write("party (stand-in panel)", Margin, Margin, Label);
        for (var i = 0; i < members.Count; i++)
        {
            var m = members[i];
            var hp = m.MaxHitPoints > 0 ? $"{m.HitPoints}/{m.MaxHitPoints}" : $"{m.HitPoints}";
            var name = m.Name.Length > 14 ? m.Name[..14] : m.Name;
            var line = $"{(m.Steered ? '>' : ' ')}{name,-14} HP {hp,-9}{(m.FightMode ? " FIGHT" : m.ReadiedItem.Length > 0 ? " " + m.ReadiedItem : string.Empty)}";
            var colour = m.FightMode ? Fight : m.MaxHitPoints > 0 && m.HitPoints * 2 < m.MaxHitPoints ? Hurt : Text;
            p.Write(line, Margin, Margin + (i + 1) * CharH, colour);
        }
    }
}
