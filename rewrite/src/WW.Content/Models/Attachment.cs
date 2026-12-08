using WW.Core;

namespace WW.Content.Models;

/// <summary>
/// One attachment slot of a model: where a child model (weapon, shield, helm, rider) sits in each frame. A child vertex v
/// is drawn at <c>v * Rotation + Translation</c> in this model's space (row vectors). Slots used by the costume code:
/// 8 helm, 12 shield, 13 left-hand weapon, 14 right-hand weapon (SDK, from PCMSetCostume_).
/// </summary>
/// <param name="Frames">Placement per frame; empty for an unused slot. Usually one per model frame, a few monsters have one less.</param>
// orig: Model_Read_ (model.c) attach points; Attachment_Draw_ (model.c) for the meaning
public sealed record Attachment(IReadOnlyList<AttachmentFrame> Frames);

/// <summary>Placement of an attachment slot in one frame.</summary>
/// <param name="Translation">Offset in the parent model's space.</param>
/// <param name="Rotation">Orientation of the child in the parent's space.</param>
// orig: Model_Read_ (model.c) one 12-byte position and one 36-byte matrix per frame
public readonly record struct AttachmentFrame(Vec3 Translation, Matrix3 Rotation);

/// <summary>A 3 x 3 single-precision matrix, row-major as in the original (row vectors are multiplied from the left).</summary>
/// <param name="M11">Row 1, column 1.</param>
/// <param name="M12">Row 1, column 2.</param>
/// <param name="M13">Row 1, column 3.</param>
/// <param name="M21">Row 2, column 1.</param>
/// <param name="M22">Row 2, column 2.</param>
/// <param name="M23">Row 2, column 3.</param>
/// <param name="M31">Row 3, column 1.</param>
/// <param name="M32">Row 3, column 2.</param>
/// <param name="M33">Row 3, column 3.</param>
// new: plain value type for the original's MAT3 (nine floats)
public readonly record struct Matrix3(
    float M11, float M12, float M13,
    float M21, float M22, float M23,
    float M31, float M32, float M33);
