using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.Recording.Marks;

/// <summary>One point the player clicked in a mark: where, in the window and on the 640 x 480 screen, and what is under it.</summary>
/// <param name="WindowX">The column in the window's pixels.</param>
/// <param name="WindowY">The row in the window's pixels.</param>
/// <param name="ScreenX">The column on the game's 640 x 480 screen (through the interface's placement).</param>
/// <param name="ScreenY">The row on the 640 x 480 screen.</param>
/// <param name="Crop">The small crop around the point (a PNG file of the report, under <c>marks/</c>), empty where the picture has none.</param>
/// <param name="Facts">What is under the point.</param>
// new: not in the original; a point of a glitch mark
public sealed record MarkSpot(int WindowX, int WindowY, int ScreenX, int ScreenY, string Crop, PointFacts Facts);

/// <summary>
/// A glitch the player marked while playing (rewrite/public/the project's design notes): the frame (a replay of the report's recording stops there), the points
/// clicked with what is under each, the note, the whole picture and where the party and the camera were.
/// </summary>
/// <param name="Number">The mark's number in the report, from 1.</param>
/// <param name="Walk">The walk it was made in (from 1, in the recording's order).</param>
/// <param name="Frame">The frames of that walk played when it was made: the replay stops after them.</param>
/// <param name="Hash">The combined hash of the walk's outputs at that frame (hex): the replay's check that it got to the same game.</param>
/// <param name="Note">What the player wrote.</param>
/// <param name="Renderer">What drew the picture the points were picked in (the GPU or the software renderer).</param>
/// <param name="WindowWidth">The window's width in pixels.</param>
/// <param name="WindowHeight">The window's height in pixels.</param>
/// <param name="Screen">What the game showed: <c>world</c>, or the 2D screen's kind.</param>
/// <param name="Camera">The camera's eye and the party's place.</param>
/// <param name="Picture">The whole picture of the world (a PNG file of the report), empty where the drawing cannot make one.</param>
/// <param name="Spots">The points clicked.</param>
// new: not in the original; a glitch mark
public sealed record GlitchMark(int Number, int Walk, long Frame, string Hash, string Note, string Renderer, int WindowWidth, int WindowHeight, string Screen, string Camera,
    string Picture, IReadOnlyList<MarkSpot> Spots)
{
    /// <summary>The name of the marks' file in a report.</summary>
    public const string FileName = "marks.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,           // a note's accents and letters of any script stay readable in the file
    };

    /// <summary>The marks as the report's <c>marks.json</c>.</summary>
    public static byte[] ToJson(IReadOnlyList<GlitchMark> marks) => JsonSerializer.SerializeToUtf8Bytes(marks, Options);

    /// <summary>The marks of a report's <c>marks.json</c>.</summary>
    public static IReadOnlyList<GlitchMark> FromJson(ReadOnlySpan<byte> json) => JsonSerializer.Deserialize<List<GlitchMark>>(json, Options) ?? [];
}
