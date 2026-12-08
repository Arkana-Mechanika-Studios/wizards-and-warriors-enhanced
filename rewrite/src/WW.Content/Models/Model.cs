namespace WW.Content.Models;

/// <summary>
/// One 3D model file (<c>models/**/*.mdl</c>): monsters, items, props, player characters and effects. Geometry is fully
/// decoded: every stored animation frame carries its vertices, every level of detail its corners and polygons.
/// Model coordinates are world units (about 1 mm), y up, origin at the ground point, facing +Z at yaw 0.
/// </summary>
/// <param name="Version">File version: 9 (one level of detail) or 10 (four levels of detail).</param>
/// <param name="Palette">The colours the textures index.</param>
/// <param name="FrameCount">Number of animation frames the file describes (the header count).</param>
/// <param name="StoredFrames">
/// Per frame, whether the parts store its vertices; null when the file has no such table (then every frame is stored).
/// Only the player-character models have one: the developers' reducer dropped frames the game never shows.
/// </param>
/// <param name="Animations">The 256 animation slots, indexed by animation id (0 = idle).</param>
/// <param name="Attachments">Attachment slots (weapon hands, shield, helm, rider...), each with a per-frame placement.</param>
/// <param name="Parts">The parts in file order (the original links them newest first; drawing order is not modelled here).</param>
// orig: Model_Read_ (model.c) readable-unproven; checked against the SDK and all retail files
public sealed record Model(
    int Version,
    ModelPalette Palette,
    int FrameCount,
    IReadOnlyList<bool>? StoredFrames,
    IReadOnlyList<AnimationRange> Animations,
    IReadOnlyList<Attachment> Attachments,
    IReadOnlyList<ModelPart> Parts)
{
    /// <summary>
    /// The model's height in one frame: the highest y of any vertex of any part, floored at 0 (0 for a model without
    /// vertices). The game keeps <c>Height(0) * 0.5</c> as the collision half height of every object and uses the height of
    /// other frames for monsters (combat, polymorph).
    /// </summary>
    /// <param name="frame">Animation frame; it must be stored in every part.</param>
    /// <exception cref="ArgumentOutOfRangeException">A part has fewer frames.</exception>
    /// <exception cref="InvalidOperationException">A part does not store this frame (the original reports "Frame# Not Loaded").</exception>
    // orig: CalcModelHeight_ (model.c) readable-unproven; tests: ModelReaderTests
    // C: the original sums the signed-byte deltas in floats; every value is an integer below 2^24, so integer maths is exact
    // C: ymax starts at -100000.0 and the result is floored at 0.0, so no vertices (or all below 0) give 0
    public float Height(int frame)
    {
        var top = int.MinValue;
        foreach (var part in Parts)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, part.Frames.Count);
            ArgumentOutOfRangeException.ThrowIfNegative(frame);
            var vertices = part.Frames[frame].Vertices
                ?? throw new InvalidOperationException($"frame {frame} is not stored in the model");
            foreach (var v in vertices)
            {
                top = v.Y > top ? v.Y : top;
            }
        }
        return top > 0 ? top : 0f;
    }
}

/// <summary>One animation slot: the frames it plays.</summary>
/// <param name="First">First frame.</param>
/// <param name="Last">Last frame; below <paramref name="First"/> the animation plays backwards. First = Last = 0 means unused.</param>
/// <param name="ActionFrame">
/// The frame at which the action happens (hit, sound).
/// UNCERTAIN: Model_Read_ never reads it; the meaning is the SDK's, from the attack code.
/// </param>
// orig: Model_Read_ (model.c) the 256 x 6-byte sequence table
// C: both ends 0 is how unused slots look; the loader's "animation present" mask skips such slots (a one-frame animation
// on frame 0 looks the same, and frame 0 is always loaded anyway)
public readonly record struct AnimationRange(ushort First, ushort Last, ushort ActionFrame);
