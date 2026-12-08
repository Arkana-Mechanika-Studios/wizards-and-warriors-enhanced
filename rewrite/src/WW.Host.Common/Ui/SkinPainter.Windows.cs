using WW.HostApi;
using WW.Runner.Screens;
using WW.Runner.Walk;
using Element = WW.Host.Common.Ui.SkinElement;

namespace WW.Host.Common.Ui;

// A screen's message window's lines (a skin's wrapped lines; in HD the original's broken lines laid out afresh from their messages) and the labels that
// stand beside others (an ability's marks beside its number, their gap kept in HD).
// new: no original counterpart; the drawing of the original's lines (DialogFormatMsg_, PCDrawAbil_)
internal sealed partial class SkinPainter
{
    // the dialog window's lines (the elements whose rule wraps them) broken at their width, each line's rest carried to a line of its own, the newest
    // lines kept at the bottom; the other elements as they are
    // orig: ReformDialogStrings_ (dialog.c)
    private IReadOnlyCollection<Element> Wrapped(ScreenSkin skin, IReadOnlyCollection<Element> elements)
    {
        var lines = elements.Where(e => skin.Rule(e.Command, e.Argument, e.Kind, _world ? -1 : _set) is { Wrap: > 0 }).ToList();
        if (lines.Count == 0 || skin.Rule(lines[0].Command, lines[0].Argument, lines[0].Kind, _world ? -1 : _set) is not { Text: { } style, Wrap: var width })
        {
            return elements;
        }
        // the window's rows: the lines' own, and free rows above the first where the broken lines need them (each a line's height up)
        var rows = skin.Rule(lines[0].Command, lines[0].Argument, lines[0].Kind, _world ? -1 : _set)!.WrapRows;
        var step = lines[0].Bottom - lines[0].Top;
        var broken = lines.Where(e => e.Text.Length > 0).Select(e => e.Text).SelectMany(t => _writer.Broken(style, t, width))
            .TakeLast(Math.Max(rows, lines.Count)).ToList();
        var above = Enumerable.Range(1, Math.Max(0, broken.Count - lines.Count)).Reverse()
            .Select(k => lines[0] with { Top = lines[0].Top - (k * step), Bottom = lines[0].Bottom - (k * step) });
        var all = above.Concat(lines).ToList();
        var texts = Enumerable.Repeat("", all.Count - broken.Count).Concat(broken).ToList();
        return [.. elements.Where(e => !lines.Contains(e)), .. all.Select((e, i) => e with { Text = texts[i] })];
    }

    // HD: a screen's message window (its line elements' command and its messages among the values, DialogMessages) shows its messages broken afresh at
    // the HD widths of the window's text width, the newest at the bottom row; the elements' own lines (the original's) are the game's and stay as given
    // the original's breaks at gDialogLineW[0] (408), which HD does not keep
    // orig: DialogFormatMsg_ (dialog.c)
    private IReadOnlyCollection<Element> Rewrapped(ScreenSkin skin, IReadOnlyCollection<Element> elements, PanelValues values)
    {
        if (_writer.Mode != TextMode.Hd || values.Text(DialogMessages.Window) is not { Length: > 0 } command)
        {
            return elements;
        }
        var lines = elements.Where(e => e.Command == command && e.Kind == nameof(ScreenElementKind.Text) && e.Argument >= 0).OrderBy(e => e.Top).ToList();
        var messages = DialogMessages.Of(values.Text);
        if (lines.Count == 0 || messages.Count == 0 || skin.Rule(lines[0].Command, lines[0].Argument, lines[0].Kind, _world ? -1 : _set) is not { Text: { } style })
        {
            return elements;
        }
        var broken = messages.SelectMany(m => _writer.Broken(style, m, SkinWriter.WindowWidth)).TakeLast(lines.Count).ToList();
        // the lines in their rows from the bottom up; a row the fewer HD lines leave free above them is not drawn (an empty row, not a gap)
        var free = lines.Count - broken.Count;
        var rewrapped = new List<Element>();
        foreach (var e in elements)
        {
            var row = lines.IndexOf(e);
            if (row < 0 || row >= free)
            {
                rewrapped.Add(row < 0 ? e : e with { Text = broken[row - free] });
            }
        }
        return rewrapped;
    }

    // HD: how far a label beside another moves (left of it: left; right of it: right) so that the gap between their inks is at least the original's (the
    // bitmap glyphs' in the same boxes) and less than one of its pixels more; 0 outside HD or with nothing beside
    // the original's number centred on the marker's column + 97, the "+" or left arrow at + 79, the right arrow at + 109
    // orig: PCDrawAbil_ (pccreate.c)
    private int Aside(UiPlacement place, LabelPart label, IReadOnlyList<LabelPart> labels, PanelValues values, int x, int y)
    {
        if (_writer.Mode != TextMode.Hd || label.Beside.Length == 0 || labels.FirstOrDefault(l => l.Value == label.Beside) is not { } other
            || values.Text(other.Value) is not { Length: > 0 } number || values.Text(label.Value) is not { Length: > 0 } mark)
        {
            return 0;
        }
        (int, int, int, int) Box(LabelPart l) => (x + l.X, y + l.Y, x + l.X + l.Width - 1, y + l.Y + l.Height - 1);
        if (_writer.InkSpan(place, label.Text, mark, Box(label), true) is not { } markOriginal || _writer.InkSpan(place, other.Text, number, Box(other), true) is not { } numberOriginal
            || _writer.InkSpan(place, label.Text, mark, Box(label), false) is not { } markHd || _writer.InkSpan(place, other.Text, number, Box(other), false) is not { } numberHd)
        {
            return 0;
        }
        return markOriginal.Right <= numberOriginal.Left
            ? -(int)MathF.Ceiling((numberOriginal.Left - markOriginal.Right) - (numberHd.Left - markHd.Right) - 0.01f)
            : (int)MathF.Ceiling((markOriginal.Left - numberOriginal.Right) - (markHd.Left - numberHd.Right) - 0.01f);
    }
}
