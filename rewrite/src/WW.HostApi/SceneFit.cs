namespace WW.HostApi;

/// <summary>
/// How a hung object sits at its parent's attachment point when it does not sit at the point itself (a helmet on a member's head): a turn (scaled) and a
/// move in the point's own space. <see cref="None"/> (the default) for an object at the point.
/// </summary>
/// <param name="Offset">The move in the point's space.</param>
/// <param name="Turn">The turn and scale of the object in its own space, before the point's turn.</param>
// orig: Attachment_DrawModified_ (model.c): the helmet data laid in before the point's turn
public readonly record struct SceneFit(SceneVec3 Offset, SceneMatrix Turn)
{
    /// <summary>No fit: the object sits at the point.</summary>
    public static SceneFit None => default;

    /// <summary>True for <see cref="None"/>.</summary>
    public bool IsNone => this == default;

    /// <summary>
    /// The attachment point (its offset and turn in the parent model's space) with the fit laid in: the object turned by the fit, then by the point; moved by
    /// the fit's offset turned by the point, then by the point's offset. The point itself for <see cref="None"/>.
    /// </summary>
    // orig: Attachment_DrawModified_ (model.c): Vec3_MulMat3Copy_ of the offset by the point's turn, Vec3_AddVec3_ of the point's offset; the turn
    // Mat3_MulMat3Copy_ by the point's, then Mat3_MulMat3_ by the fit's (the fit's first)
    public (SceneVec3 Offset, SceneMatrix Rotation) Within((SceneVec3 Offset, SceneMatrix Rotation) point)
    {
        if (IsNone)
        {
            return point;
        }
        var r = point.Rotation;
        var o = Offset;
        var moved = new SceneVec3((o.X * r.M11) + (o.Y * r.M21) + (o.Z * r.M31) + point.Offset.X, (o.X * r.M12) + (o.Y * r.M22) + (o.Z * r.M32) + point.Offset.Y,
            (o.X * r.M13) + (o.Y * r.M23) + (o.Z * r.M33) + point.Offset.Z);
        var a = Turn;
        return (moved, new SceneMatrix(
            (a.M11 * r.M11) + (a.M12 * r.M21) + (a.M13 * r.M31), (a.M11 * r.M12) + (a.M12 * r.M22) + (a.M13 * r.M32), (a.M11 * r.M13) + (a.M12 * r.M23) + (a.M13 * r.M33),
            (a.M21 * r.M11) + (a.M22 * r.M21) + (a.M23 * r.M31), (a.M21 * r.M12) + (a.M22 * r.M22) + (a.M23 * r.M32), (a.M21 * r.M13) + (a.M22 * r.M23) + (a.M23 * r.M33),
            (a.M31 * r.M11) + (a.M32 * r.M21) + (a.M33 * r.M31), (a.M31 * r.M12) + (a.M32 * r.M22) + (a.M33 * r.M32), (a.M31 * r.M13) + (a.M32 * r.M23) + (a.M33 * r.M33)));
    }
}
