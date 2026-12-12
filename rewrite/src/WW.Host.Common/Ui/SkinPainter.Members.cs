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
            Bar(canvas, place, second, v.Now, v.Most, e);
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
            Bar(canvas, place, second with { X = box.ManaX, Y = 0 }, v.Now, v.Most, at);
        }
        Values(canvas, place, skin.SteeredLabels, skin.SteeredIcons, member.Values, 0, 0);
    }

    // orig: PCPartyBox_ (d6pc.c): v = 56 * now / most; the empty picture's top 56 - v rows, then the full (or the ramp's) picture's last v rows;
    // the ramp's picture is 5 - (v - 6) / 11 clamped to 1..5 (1 the fullest)
    private void Bar(ICanvas canvas, UiPlacement place, BarSkin bar, int now, int most, Element e)
    {
        var v = Math.Clamp(BarRows * Math.Max(0, now) / most, 0, BarRows);
        var ramp = bar.Ramp ? Math.Clamp(5 - ((v - 6) / 11), 1, 5) : 1;
        var (x, y) = (e.Left + bar.X, e.Top + bar.Y);
        if (pictures.Picture(bar.Empty) is { } empty && v < BarRows)
        {
            Draw(canvas, place, empty with { Height = Math.Min(empty.Height, BarRows - v) }, x, y);
        }
        if (pictures.Picture(bar.Full, ramp) is { } full && v > 0)
        {
            var rows = Math.Min(v, full.Height);
            Draw(canvas, place, full with { Y = full.Y + full.Height - rows, Height = rows }, x, y + BarRows - rows);
        }
    }
}
