namespace WW.Host.Common.Ui;

/// <summary>An element as the painter sees it, from the world's overlay or a screen frame: its command name, argument, kind, box, text and state.</summary>
/// <param name="Command">Its command's name.</param>
/// <param name="Argument">Its argument.</param>
/// <param name="Kind">Its kind.</param>
/// <param name="Left">Its left on the 640 x 480 screen.</param>
/// <param name="Top">Its top.</param>
/// <param name="Right">Its right.</param>
/// <param name="Bottom">Its bottom.</param>
/// <param name="Text">Its text.</param>
/// <param name="Pressed">It is pressed.</param>
/// <param name="Selected">It is selected (the world's glowing ball).</param>
// new: no original counterpart
internal sealed record SkinElement(string Command, int Argument, string Kind, int Left, int Top, int Right, int Bottom, string Text, bool Pressed, bool Selected)
{
    /// <summary>Which of its pictures (the special ball's operation), -1 by its argument.</summary>
    public int Variant { get; init; } = -1;

    /// <summary>Its box on the 640 x 480 screen.</summary>
    public (int Left, int Top, int Right, int Bottom) Box => (Left, Top, Right, Bottom);

    /// <summary>Its name among the screen's values: its command and place ("BookElement@115,182").</summary>
    public string Key => $"{Command}@{Left.ToString(System.Globalization.CultureInfo.InvariantCulture)},{Top.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>Whether a point of the 640 x 480 screen is on it.</summary>
    public bool Holds((int X, int Y) at) => at.X >= Left && at.X <= Right && at.Y >= Top && at.Y <= Bottom;
}
