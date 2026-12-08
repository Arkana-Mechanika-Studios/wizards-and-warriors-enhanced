namespace WW.HostApi;

/// <summary>The viewer for the frame (the CAMERA record of the original).</summary>
/// <param name="Position">Eye position in world units.</param>
/// <param name="ViewMatrix">The view rotation the original projects with (CAMERA.matrix); camera space = (world offset) * matrix, x right, y up, z forward.</param>
/// <param name="Zoom">Focal factor: 2 is a 90 degree view (CAMERA.zoom).</param>
// new: replaces gCamera as the draw code of the original reads it
public readonly record struct SceneCamera(SceneVec3 Position, SceneMatrix ViewMatrix, float Zoom);
