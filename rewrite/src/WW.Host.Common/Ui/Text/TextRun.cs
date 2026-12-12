namespace WW.Host.Common.Ui;

/// <summary>
/// How a run is painted: its fill (null: none, an outline-only run), an outline all round (its width and colour), a drop shadow (how far down and right,
/// and its colour). Widths and depths are canvas pixels; a canvas draws them at its own pixels (a depth of one original pixel is 2 window pixels at
/// 1920 x 1080, 3 at 2560 x 1440).
/// </summary>
/// <param name="Fill">The letters' colour, or null.</param>
/// <param name="Outline">The outline's colour, or null.</param>
/// <param name="OutlineWidth">The outline's width.</param>
/// <param name="Shadow">The drop shadow's colour, or null.</param>
/// <param name="ShadowDepth">How far the shadow reaches down and right.</param>
// new: no original counterpart; the project's design notes (TextPaint), the effects measured as section 4.5 says
internal sealed record TextPaint((byte R, byte G, byte B)? Fill, (byte R, byte G, byte B)? Outline = null, float OutlineWidth = 0,
    (byte R, byte G, byte B)? Shadow = null, float ShadowDepth = 0);

/// <summary>
/// One run of HD interface text, laid out by the shared layout (<see cref="TextLayout"/>) with no decision left to the canvas that draws it: the face, the
/// size, where each glyph's pen stands, the paint, the clip. Everything is in canvas pixels (the layout placed the 640 x 480 screen's coordinates through
/// <see cref="UiPlacement"/>); a canvas whose pixels are several window pixels (the GPU canvas) rasterises at its window pixels. A host with its own font
/// machinery (Godot) loads <see cref="TextFace.Name"/> and draws <see cref="Glyphs"/> at <see cref="Pens"/>: it lays out, breaks and fits nothing.
/// </summary>
/// <param name="Text">The run's characters (for reports and tests; the glyphs are drawn).</param>
/// <param name="Face">The face.</param>
/// <param name="Size">The em size in canvas pixels.</param>
/// <param name="Baseline">The first glyph's pen on the baseline, canvas pixels.</param>
/// <param name="Glyphs">The glyphs (the face's indices, after its OpenType features), one per character.</param>
/// <param name="Pens">Each glyph's pen from <see cref="Baseline"/>'s X, canvas pixels (the squeeze applied).</param>
/// <param name="Paint">The paint.</param>
/// <param name="Clip">Nothing is drawn outside this rectangle (canvas pixels, right and bottom excluded).</param>
/// <param name="Squeeze">The horizontal scale the fit chose (1: none; at least 0.9, a language pack's line as its room needs).</param>
// new: no original counterpart; the project's design notes (TextRun), its coordinates canvas pixels (Phase 2)
internal sealed record TextRun(string Text, TextFace Face, float Size, (float X, float Y) Baseline, IReadOnlyList<int> Glyphs, IReadOnlyList<float> Pens,
    TextPaint Paint, (float Left, float Top, float Right, float Bottom) Clip, float Squeeze = 1);
