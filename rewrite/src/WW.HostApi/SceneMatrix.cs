namespace WW.HostApi;

/// <summary>A 3 x 3 single-precision matrix, row-major; row vectors are multiplied from the left.</summary>
/// <param name="M11">Row 1, column 1.</param>
/// <param name="M12">Row 1, column 2.</param>
/// <param name="M13">Row 1, column 3.</param>
/// <param name="M21">Row 2, column 1.</param>
/// <param name="M22">Row 2, column 2.</param>
/// <param name="M23">Row 2, column 3.</param>
/// <param name="M31">Row 3, column 1.</param>
/// <param name="M32">Row 3, column 2.</param>
/// <param name="M33">Row 3, column 3.</param>
// new: replaces the original's MAT3 (GRAPHOBJ +44, CAMERA +12 and +48); plain data for hosts
public readonly record struct SceneMatrix(
    float M11, float M12, float M13,
    float M21, float M22, float M23,
    float M31, float M32, float M33);
