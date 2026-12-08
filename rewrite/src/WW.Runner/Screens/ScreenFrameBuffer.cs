using WW.HostApi;
using CoreElement = WW.Core.Screens.ScreenElement;
using HostElement = WW.HostApi.ScreenElement;

namespace WW.Runner.Screens;

/// <summary>
/// Turns a screen's layout into the plain <see cref="ScreenFrame"/> a host draws: its elements and their texts in pinned arrays, valid until the next frame.
/// One buffer a screen.
/// </summary>
// new: the runner's half of the screen drawer interface; shared by the hub and the member's sheet
public sealed unsafe class ScreenFrameBuffer(int mostElements = 160, int mostText = 4096)
{
    private readonly HostElement[] _elements = GC.AllocateArray<HostElement>(mostElements, pinned: true);
    private readonly char[] _text = GC.AllocateArray<char>(mostText, pinned: true);

    /// <summary>The frame of a screen's elements (the arrays are pinned for this object's life, so the addresses stay valid after the call).</summary>
    public ScreenFrame Frame(ScreenKind kind, int pictureSet, int picture, IEnumerable<CoreElement> elements)
    {
        var count = 0;
        var used = 0;
        foreach (var e in elements.Take(_elements.Length))
        {
            var text = e.Text.AsSpan(0, Math.Min(e.Text.Length, _text.Length - used));
            text.CopyTo(_text.AsSpan(used));
            _elements[count++] = new HostElement(e.Command, e.Argument, (short)e.Area.Left, (short)e.Area.Top, (short)e.Area.Right, (short)e.Area.Bottom,
                (HostApi.ScreenElementKind)(byte)e.Kind, e.Pressed, used, text.Length) { Variant = e.Variant };
            used += text.Length;
        }
        fixed (HostElement* first = _elements)
        fixed (char* chars = _text)
        {
            return new ScreenFrame(kind, pictureSet, picture, first, count, chars, used);
        }
    }
}
