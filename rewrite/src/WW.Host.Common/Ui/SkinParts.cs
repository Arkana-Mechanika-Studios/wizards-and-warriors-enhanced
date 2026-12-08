using System.Globalization;

namespace WW.Host.Common.Ui;

/// <summary>A value's text at a place: the box (<paramref name="X"/>, <paramref name="Y"/>, <paramref name="Width"/>, <paramref name="Height"/>) and its style.</summary>
/// <param name="Value">The value's name (<c>sheet.line1</c>, <c>armour</c> ...).</param>
/// <param name="X">The box's left.</param>
/// <param name="Y">The box's top.</param>
/// <param name="Width">The box's width (the text is aligned in it).</param>
/// <param name="Height">The box's height.</param>
/// <param name="Text">How it is written (its Y -1 centres it in the box).</param>
/// <param name="Shadow">A shadow's colour (hex) written one pixel down and right first, empty for none (the original's texts with a shadow colour).</param>
/// <param name="Over">Written only while the pointer is on its element (an ability's arrows on creation's page).</param>
/// <param name="Beside">The value of another label of the same list this one stands beside (an ability's marks beside its number): in HD it moves so
/// that the gap between their inks stays the original's (its bitmap glyphs' in the same boxes) at every size.</param>
// new: no original counterpart; a skin's data (the places come from the original's text calls)
internal sealed record LabelPart(string Value, int X, int Y, int Width, int Height, TextStyle Text, string Shadow = "", bool Over = false, string Beside = "");

/// <summary>
/// A value's pictures at a place: the first at (<paramref name="X"/>, <paramref name="Y"/>), each next one <paramref name="StepX"/> to the right, a new row
/// every <paramref name="PerRow"/> pictures <paramref name="StepY"/> down (negative: up), at most <paramref name="Most"/>. Each picture's set names its key
/// in <paramref name="Sets"/>; <c>{0}</c> in that picture's file is the picture's number.
/// </summary>
/// <param name="Value">The value's name.</param>
/// <param name="Sets">The set's name -> a picture key.</param>
/// <param name="X">The first picture's left (with <paramref name="Centre"/> its centre).</param>
/// <param name="Y">Its top.</param>
/// <param name="StepX">Columns to the next picture.</param>
/// <param name="StepY">Rows to the next row of pictures.</param>
/// <param name="PerRow">Pictures a row (0: one row).</param>
/// <param name="Most">The most drawn (0: all).</param>
/// <param name="Centre">The picture is centred on <paramref name="X"/>.</param>
/// <param name="Shade">The picture is drawn over its shade, its shape a pixel wider on every side in a dark brown (the original's shaded item icons).</param>
// new: no original counterpart; a skin's data
internal sealed record IconPart(string Value, Dictionary<string, string> Sets, int X = 0, int Y = 0, int StepX = 0, int StepY = 0, int PerRow = 0, int Most = 0,
    bool Centre = false, bool Shade = false);

/// <summary>An image of the values scaled into a box (a save slot's 136 x 111 picture of the view, whole or small).</summary>
/// <param name="Value">The image's name.</param>
/// <param name="X">The box's left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
// new: no original counterpart; a skin's data (SR_Draw_GameBigPic_ copies the picture at (392, 8))
internal sealed record ImagePart(string Value, int X, int Y, int Width, int Height);

/// <summary>A bar as wide as a value's share: <paramref name="Width"/> times the value (a percentage) over 100, filled with a colour.</summary>
/// <param name="Value">The value's name; its text is a whole number of percent.</param>
/// <param name="X">The bar's left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">Its width at 100 percent.</param>
/// <param name="Height">Its height.</param>
/// <param name="Colour">Its colour (hex).</param>
/// <param name="Over">Filled only while the pointer is on its element, the whole width (<paramref name="Value"/> empty): a row's highlight.</param>
// new: no original counterpart; a skin's data (the skill meter: SkillRequest_'s FillArea16 of min(18, meter * 18 / 100))
internal sealed record FillPart(string Value, int X, int Y, int Width, int Height, string Colour, bool Over = false);

/// <summary>
/// The text window's lines: up to <paramref name="Rows"/>.Count lines centred on <paramref name="Centre"/>, each at its row, a line too wide for
/// <paramref name="Width"/> broken at its last space that fits and the rest carried to the next line; '~' parts the lines given.
/// </summary>
/// <param name="Font">The font's key.</param>
/// <param name="Colour">The text's colour (hex).</param>
/// <param name="Centre">The column the lines are centred on.</param>
/// <param name="Rows">Each line's top row.</param>
/// <param name="Width">The widest a line may be, in pixels.</param>
// orig: DisplayDialogAlign3_ (dialog.c), FixFormatDialogWindow_ (dialog.c), ReformDialogStrings_ (dialog.c)
// the classic text window: font 12 in its colour 15 centred on 320 at gDialogY + 7, + 18, + 14; Font_StrMax_ over gDialogLineW[0] (408)
internal sealed record TextWindowSkin(string Font, string Colour, int Centre, List<int> Rows, int Width);

/// <summary>The place of the steered member's body (the left column's box), in the 640 x 480 screen.</summary>
/// <param name="X">Its left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
// orig: PCBox_ (d6pc.c); the body's snapshot at (0, 18), 100 x 141 (PCMDrawMaskSnap_), the live model drawn there instead
internal sealed record BodyBox(int X, int Y, int Width, int Height);

/// <summary>How a tooltip is drawn: a filled box with the text, placed as the original's button tags are (at the element's middle column, above it).</summary>
/// <param name="Font">The font's key.</param>
/// <param name="Fill">The box's colour (hex).</param>
/// <param name="Ink">The text's colour (hex).</param>
/// <param name="X">The box's left from the element's middle column.</param>
/// <param name="Y">The box's top from the element's top.</param>
/// <param name="PadX">Columns before the text (the box is the text's width and one more pad wider).</param>
/// <param name="PadY">Rows above the text.</param>
/// <param name="Height">The box's height.</param>
// orig: SB_SetTag_, SB_DrawTag_, ButtonTag_ (shopball.c)
// the tag at (buttX + width / 2, buttY - 5), StrWidth(font 3) + 3 by 10, filled colour 0x12, the text colour 0xBF at (+2, +1)
internal sealed record TooltipStyle(string Font, string Fill = "D5D2D5", string Ink = "000000", int X = 0, int Y = -5, int PadX = 2, int PadY = 1, int Height = 10);

/// <summary>Hex colours.</summary>
// new: no original counterpart; a skin's data
internal static class Colours
{
    /// <summary>RRGGBB as bytes; anything else is white.</summary>
    public static (byte R, byte G, byte B) Of(string hex) =>
        hex.Length == 6 && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v) ? ((byte)(v >> 16), (byte)(v >> 8), (byte)v) : ((byte)255, (byte)255, (byte)255);
}

/// <summary>A bar of a member's panel: the empty picture above, the full one below, as tall as the value's share (PCPartyBox_).</summary>
/// <param name="X">Its left, in from the portrait element's left.</param>
/// <param name="Y">Its top, down from the element's top.</param>
/// <param name="Full">The full picture's key; <c>{0}</c> in its file is the ramp's number (1 full, 2 to 5 lower: 5 - (v - 6) / 11).</param>
/// <param name="Empty">The empty picture's key.</param>
/// <param name="Ramp">The full picture is numbered by the value (the hit points' ramp); false: always number 1.</param>
// orig: PCPartyBox_, PCBox_ (d6pc.c); v = 56 * now / most: the top 56 - v rows of bar 0, the rest of the full or ramp picture
internal sealed record BarSkin(int X, int Y, string Full, string Empty, bool Ramp = false);

/// <summary>What a member's panel shows over its portrait element.</summary>
/// <param name="Portrait">The portrait's key, numbered by the member's portrait.</param>
/// <param name="PortraitX">The portrait's left in the element.</param>
/// <param name="PortraitY">Its top.</param>
/// <param name="HitPoints">The hit point bar, or null.</param>
/// <param name="Mana">The mana bar, or null (not drawn for a member without sorcery).</param>
/// <param name="Name">How the name is written on the name bar (upper case, as PCHead_ does).</param>
/// <param name="SteeredEdge">The outline (hex) of the steered member's portrait, empty for none.</param>
/// <param name="Steered">The steered member's own box (the left column's top), or null.</param>
// new: no original counterpart; a skin's data
internal sealed record MemberPanelSkin(string Portrait, int PortraitX, int PortraitY, BarSkin? HitPoints, BarSkin? Mana, TextStyle? Name, string SteeredEdge = "",
    SteeredBox? Steered = null);

/// <summary>The steered member's box: its name and its two bars at places of the 640 x 480 screen (the body between them is our renderer's to draw).</summary>
/// <param name="NameX">The name's left.</param>
/// <param name="NameY">The name's top.</param>
/// <param name="HitX">The hit point bar's left (its top at <paramref name="BarY"/>).</param>
/// <param name="ManaX">The mana bar's left.</param>
/// <param name="BarY">The bars' top.</param>
// orig: PCBox_, PCHead_ (d6pc.c); the name at the box's (6, 3), the bars at (87, 59) and (93, 59)
internal sealed record SteeredBox(int NameX, int NameY, int HitX, int ManaX, int BarY);

/// <summary>The dialog window's lines: the newest at the bottom, each a step higher.</summary>
/// <param name="Font">The font's key.</param>
/// <param name="X">The lines' left.</param>
/// <param name="Bottom">The newest line's top.</param>
/// <param name="Step">Rows from one line to the next.</param>
/// <param name="Lines">How many lines show.</param>
/// <param name="Colour">The letters' tint (hex).</param>
/// <param name="Width">The widest a line may be, in pixels (a wider one broken at its last space that fits); 0 for no limit.</param>
// orig: DisplayDialogText_ (dialog.c), ClearDialogWindow_ (dialog.c)
// font 12, the newest line at gDialogY + 14 * (lines - 1) + 3, then 14 higher
// orig: DisplayDialogTrapReqText_ (dialog.c); Font_StrMax_ of gDialogLineW[gDialogYSizeIndex]
internal sealed record DialogSkin(string Font, int X, int Bottom, int Step, int Lines, string Colour = "FFFFFF", int Width = 0);

/// <summary>The party's column for a screen without member elements: a portrait box a member, one under the other, its name bar inside it.</summary>
/// <param name="X">The boxes' left.</param>
/// <param name="Y">The first box's top.</param>
/// <param name="Step">Rows from one box to the next.</param>
/// <param name="Width">A box's width.</param>
/// <param name="Height">A box's height.</param>
/// <param name="NameX">The name bar's left in the box.</param>
/// <param name="NameY">Its top in the box.</param>
/// <param name="NameWidth">Its width.</param>
/// <param name="NameHeight">Its height.</param>
// orig: LPCStatusUpdate_, PCPartyBox_ (d6pc.c); the boxes at (540, 80 * row), as ClassicInterface's Portrait and NameBar
internal sealed record PartyColumn(int X, int Y, int Step, int Width, int Height, int NameX, int NameY, int NameWidth, int NameHeight);

/// <summary>The item box: its picture and its icon well's four border pictures, its place, the icon's key, the name's, lines' and price's styles.</summary>
/// <param name="Box">The box's picture.</param>
/// <param name="Left">The well's left border.</param>
/// <param name="Top">Its top border.</param>
/// <param name="Right">Its right border.</param>
/// <param name="Bottom">Its bottom border.</param>
/// <param name="X">The box's left.</param>
/// <param name="Y">Its top.</param>
/// <param name="Icon">The icon's picture key (the cell-sized icon, numbered by the item's icon).</param>
/// <param name="Shade">The colour the well is shaded towards.</param>
/// <param name="Name">The name's style.</param>
/// <param name="Line">The lines' style.</param>
/// <param name="LineShadow">The lines' shadow colour.</param>
/// <param name="Restricted">The restricted line's colour.</param>
/// <param name="Price">The price's style.</param>
/// <param name="PriceShadow">The price's shadow colour.</param>
/// <param name="Page">The picture of an item's text page (it covers the sheet's page), empty for a box that has none.</param>
/// <param name="PageText">The text page's lines' style.</param>
// orig: LoadItemBox_ (pcinvent.c), ShopBoxReq_ (pcinvent.c)
// IBOX00, IBORDERL, IBORDERT, IBORDERR, IBORDERB; the shop's box at (205, 99)
internal sealed record ItemBoxSkin(string Box, string Left, string Top, string Right, string Bottom, int X, int Y, string Icon, string Shade, TextStyle Name,
    TextStyle Line, string LineShadow, string Restricted, TextStyle Price, string PriceShadow,
    string Page = "", TextStyle? PageText = null);

/// <summary>A screen's bars and its dialog window's sizes (the trap screen's).</summary>
// new: no original counterpart; a skin's data
internal sealed partial record ScreenSkin
{
    /// <summary>Bars of the screen's values (the trap screen's time bar), at places of the 640 x 480 screen, drawn after the pictures, before the texts.</summary>
    public List<FillPart> Fills { get; init; } = [];

    /// <summary>The dialog window's lines by the window's size (<c>gDialogYSizeIndex</c>: "2" the trap screen's), over <see cref="Dialog"/>.</summary>
    public Dictionary<string, DialogSkin> DialogWindows { get; init; } = [];

    /// <summary>The pictures laid over the backdrop while the dialog window has a size (<c>gDialogYSizeIndex</c>: "1" the pulled-up window's top), keyed like <see cref="DialogWindows"/>.</summary>
    // orig: ClearDialogWindow_ (dialog.c): for size 1 it draws gMainTTop at (100, 289) over gMainBott
    public Dictionary<string, List<Placed>> DialogBackdrops { get; init; } = [];
}

/// <summary>A screen's skin laid over another's (the classic skin's files, one over the other).</summary>
// new: no original counterpart; a skin's data
internal static class ScreenSkins
{
    /// <summary>The rule of an element, or null (drawn plain): the first that matches.</summary>
    public static ElementRule? Rule(this ScreenSkin skin, string command, int argument, string kind, int set = -1, int variant = -1) =>
        skin.Elements.FirstOrDefault(r => r.Matches(command, argument, kind, set, variant));

    /// <summary>This screen with <paramref name="more"/>'s parts: its rules first, its backdrop, sets, labels and icons after these; its panels where given.</summary>
    public static ScreenSkin Extend(this ScreenSkin under, ScreenSkin more)
    {
        var models = new Dictionary<string, BodyBox>(under.Models);
        foreach (var (name, box) in more.Models)
        {
            models[name] = box;
        }
        var sets = new Dictionary<string, List<Placed>>(under.Sets);
        foreach (var (set, placed) in more.Sets)
        {
            sets[set] = [.. sets.TryGetValue(set, out var have) ? have : [], .. placed];
        }
        return under with
        {
            Elements = [.. more.Elements, .. under.Elements],
            Backdrop = [.. under.Backdrop, .. more.Backdrop],
            Regions = more.Regions.Count > 0 ? more.Regions : under.Regions,
            Sets = sets,
            Labels = [.. under.Labels, .. more.Labels],
            Icons = [.. under.Icons, .. more.Icons],
            Fills = [.. under.Fills, .. more.Fills],
            DialogWindows = new[] { under.DialogWindows, more.DialogWindows }.SelectMany(d => d).GroupBy(d => d.Key).ToDictionary(g => g.Key, g => g.Last().Value),
            DialogBackdrops = new[] { under.DialogBackdrops, more.DialogBackdrops }.SelectMany(d => d).GroupBy(d => d.Key).ToDictionary(g => g.Key, g => g.Last().Value),
            Images = [.. under.Images, .. more.Images],
            MemberLabels = [.. under.MemberLabels, .. more.MemberLabels],
            MemberIcons = [.. under.MemberIcons, .. more.MemberIcons],
            SteeredLabels = [.. under.SteeredLabels, .. more.SteeredLabels],
            SteeredIcons = [.. under.SteeredIcons, .. more.SteeredIcons],
            DeadPortrait = more.DeadPortrait.Length > 0 ? more.DeadPortrait : under.DeadPortrait,
            Body = more.Body ?? under.Body,
            Models = models,
            InfoBar = more.InfoBar ?? under.InfoBar,
            Target = more.Target ?? under.Target,
            TextWindow = more.TextWindow ?? under.TextWindow,
            ItemBox = more.ItemBox ?? under.ItemBox,
            View = more.View ?? under.View,
            Members = more.Members ?? under.Members,
            Party = more.Party ?? under.Party,
            Dialog = more.Dialog ?? under.Dialog,
        };
    }
}
