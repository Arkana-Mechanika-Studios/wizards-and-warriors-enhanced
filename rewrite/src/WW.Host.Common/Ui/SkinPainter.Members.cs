using System.Globalization;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;
using Element = WW.Host.Common.Ui.SkinElement;

namespace WW.Host.Common.Ui;

// new: the skin's drawing of the party's boxes (the right column's members and the left column's steered member)
internal sealed partial class SkinPainter
{
    // a member's portrait and its hit point and second bars over its portrait element (PCPartyBox_, DrawPartyPortrait_); the dead portrait, and the
    // member's values where the skin places them (role icon, armour, status icons, jewel, level mark, damage); overPortrait draws between the two
    // orig: PCPartyBox_ (d6pc.c); D6_Canvas_WhiteArea16_ (menu.c), CheckSplatter_ (d6pc.c)
    // C: the portrait, the busy veil, the lost air, then the blow's number; the status icons are under the veil in the original's capture (it whitens them)
    private void MemberPanel(ICanvas canvas, UiPlacement place, ScreenSkin skin, MemberPanelSkin panel, MemberPanel member, Element e, Action overPortrait)
    {
        var face = member.DeadPortrait >= 0 && skin.DeadPortrait.Length > 0 ? pictures.Picture(skin.DeadPortrait, member.DeadPortrait)
            : member.Portrait >= 0 ? pictures.Picture(panel.Portrait, member.Portrait) : null;
        if (face is { } portrait)
        {
            Draw(canvas, place, portrait, e.Left + panel.PortraitX, e.Top + panel.PortraitY);
            if (member.Steered && panel.SteeredEdge.Length > 0)
            {
                Outline(canvas, place, e.Left + panel.PortraitX, e.Top + panel.PortraitY, e.Left + panel.PortraitX + portrait.Width - 1,
                    e.Top + panel.PortraitY + portrait.Height - 1, Colours.Of(panel.SteeredEdge));
            }
        }
        if (panel.HitPoints is { } hp && member.MaxHitPoints > 0)
        {
            Bar(canvas, place, hp, member.HitPoints, member.MaxHitPoints, e);
        }
        if (panel.Mana is { } second && SecondBar(member) is { Most: > 0 } v)
        {
            SecondBarOf(canvas, place, second, member, v, e);
        }
        // the values under the veil (icons, labels), then the veil, then the blow's number and its splatter (CheckSplatter_ comes last)
        bool Blow(string value) => value == DamageValue;
        Values(canvas, place, [.. skin.MemberLabels.Where(l => !Blow(l.Value))], [.. skin.MemberIcons.Where(i => !Blow(i.Value))], member.Values, e.Left, e.Top);
        overPortrait();
        Values(canvas, place, [.. skin.MemberLabels.Where(l => Blow(l.Value))], [.. skin.MemberIcons.Where(i => Blow(i.Value))], member.Values, e.Left, e.Top);
    }

    // the second bar's values: the stamina or the readied spell's school's points (PCPartyBox_); a panel without them shows the mana
    private static (int Now, int Most) SecondBar(MemberPanel member) =>
        member.SecondBarMost > 0 ? (member.SecondBar, member.SecondBarMost) : (member.Mana, member.MaxMana);

    // the steered member's box at the left column's top (the sheet's member's while its sheet is open): its name and its bars (PCBox_); its values where
    // the skin places them
    private void SteeredMember(ICanvas canvas, UiPlacement place, ScreenSkin skin, IReadOnlyList<MemberPanel> members)
    {
        if (skin.Members is not { Steered: { } box } panel || (members.FirstOrDefault(m => m.Column) ?? members.FirstOrDefault(m => m.Steered)) is not { } member)
        {
            return;
        }
        if (panel.Name is { } name)
        {
            _writer.Text(canvas, place, name with { X = 0, Y = 0 }, member.Name.ToUpperInvariant(), (box.NameX, box.NameY, box.NameX + 80, box.NameY + 14),
                asTyped: true);
        }
        var at = new Element("Member", 0, "Portrait", 0, box.BarY, 0, box.BarY, "", false, false);
        if (panel.HitPoints is { } hp && member.MaxHitPoints > 0)
        {
            Bar(canvas, place, hp with { X = box.HitX, Y = 0 }, member.HitPoints, member.MaxHitPoints, at);
        }
        if (panel.Mana is { } second && SecondBar(member) is { Most: > 0 } v)
        {
            SecondBarOf(canvas, place, second with { X = box.ManaX, Y = 0 }, member, v, at);
        }
        Values(canvas, place, skin.SteeredLabels, skin.SteeredIcons, member.Values, 0, 0);
    }

    // the second bar: the original's picture, amber while it shows the stamina in the enhanced look (ours: the user's choice of 2026-12-12, issue #3); its
    // help line where the pointer rests on it ("Stamina 38/40", "Mana (Fire) 12/30"), the school's name in the language pack's words
    private void SecondBarOf(ICanvas canvas, UiPlacement place, BarSkin bar, MemberPanel member, (int Now, int Most) v, Element e)
    {
        var stamina = member.SecondBarMost > 0 && member.SecondBarSchool is null;
        var area = Bar(canvas, place, bar, v.Now, v.Most, e, amber: stamina && AmberStamina);
        if (member.SecondBarMost <= 0 || area is not { } spot)
        {
            return;
        }
        var (now, most) = (v.Now.ToString(CultureInfo.InvariantCulture), v.Most.ToString(CultureInfo.InvariantCulture));
        _barTips.Add((spot, stamina ? Texts.Of(StaminaTip, now, most) : Texts.Of(ManaTip, _writer.Shown(member.SecondBarSchool!), now, most)));
    }

    // the bars' help lines' keys of our own words
    internal const string StaminaTip = "panel.bar.stamina", ManaTip = "panel.bar.mana";

    /// <summary>
    /// The second bar is drawn amber while it shows the stamina (the interface look <c>enhanced</c>, live); off, it keeps the original's blue whatever it shows.
    /// </summary>
    public bool AmberStamina { get; set; }

    /// <summary>Our own words (the bars' help lines), a language pack's over a translation's; English without them.</summary>
    public Runner.Menus.MenuTexts Texts { get; set; } = Runner.Menus.MenuTexts.English;

    // the second bars drawn this picture and their help lines, for the tooltip
    private readonly List<(Element Spot, string Text)> _barTips = [];

    /// <summary>The second bars the last picture drew, each with its help line: for the checks.</summary>
    internal IReadOnlyList<(Element Spot, string Text)> BarTips => _barTips;

    // orig: PCPartyBox_ (d6pc.c): v = 56 * now / most; the empty picture's top 56 - v rows, then the full (or the ramp's) picture's last v rows;
    // the ramp's picture is 5 - (v - 6) / 11 clamped to 1..5 (1 the fullest); the bar's place on the screen (null when its pictures are missing)
    private Element? Bar(ICanvas canvas, UiPlacement place, BarSkin bar, int now, int most, Element e, bool amber = false)
    {
        var v = Math.Clamp(BarRows * Math.Max(0, now) / most, 0, BarRows);
        var ramp = bar.Ramp ? Math.Clamp(5 - ((v - 6) / 11), 1, 5) : 1;
        var (x, y) = (e.Left + bar.X, e.Top + bar.Y);
        var empty = pictures.Picture(bar.Empty);
        if (empty is not null && v < BarRows)
        {
            Draw(canvas, place, empty with { Height = Math.Min(empty.Height, BarRows - v) }, x, y);
        }
        var full = pictures.Picture(bar.Full, ramp);
        if (full is not null && v > 0)
        {
            var rows = Math.Min(v, full.Height);
            var shown = amber ? pictures.Amber(full) : full;
            Draw(canvas, place, shown with { Y = shown.Y + shown.Height - rows, Height = rows }, x, y + BarRows - rows);
        }
        var width = (full ?? empty)?.Width ?? 0;
        return width <= 0 ? null : new Element("Bar", 0, "Picture", x, y, x + width - 1, y + BarRows - 1, "", false, false);
    }
}
