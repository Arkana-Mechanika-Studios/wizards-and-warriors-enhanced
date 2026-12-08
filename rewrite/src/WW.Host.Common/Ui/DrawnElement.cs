namespace WW.Host.Common.Ui;

/// <summary>What the painter gave one element of a screen: the check that every element a player sees shows a picture or a text (renderer.md, the screens' check).</summary>
// new: no original counterpart; a check of the drawing
internal enum DrawnAs
{
    /// <summary>A picture, a text, an icon or an image of the values was drawn on it.</summary>
    Drawn,

    /// <summary>Nothing drawn, by the skin's intent: the original leaves the place empty too (a field over the backdrop, an unused cell of a list).</summary>
    Empty,

    /// <summary>A gap: no rule of the skin matches it, or its picture cannot be read; the plain box is drawn.</summary>
    Plain,

    /// <summary>A gap: its rule drew nothing (or only a plain fill) and is not marked empty.</summary>
    Blank,

    /// <summary>A gap: the screen's values name a picture for it that was not drawn.</summary>
    PictureMissing,
}

/// <summary>One element of a painted screen and what it got.</summary>
/// <param name="Screen">The screen's name (the skin's: <c>World</c>, <c>Creation</c> ...).</param>
/// <param name="Command">The element's command name.</param>
/// <param name="Argument">Its argument.</param>
/// <param name="Kind">Its kind.</param>
/// <param name="Left">Its left on the 640 x 480 screen.</param>
/// <param name="Top">Its top.</param>
/// <param name="Right">Its right.</param>
/// <param name="Bottom">Its bottom.</param>
/// <param name="As">What it got.</param>
/// <param name="Detail">The picture keys and texts drawn, or why nothing was.</param>
// new: no original counterpart; a check of the drawing
internal sealed record DrawnElement(string Screen, string Command, int Argument, string Kind, int Left, int Top, int Right, int Bottom, DrawnAs As, string Detail)
{
    /// <summary>Whether this is a gap a player would see (a plain box, an empty rule, a missing picture).</summary>
    public bool IsGap => As is DrawnAs.Plain or DrawnAs.Blank or DrawnAs.PictureMissing;

    /// <summary>The original file of the picture its rule drew it with (the skin's picture source), empty where it drew none.</summary>
    public string Files { get; init; } = "";
}
