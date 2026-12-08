using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Common;

/// <summary>A mesh batch with where it stands in the world: world = local * Rotation + Offset (row vectors), lit at a fixed brightness.</summary>
/// <param name="Batch">The triangles.</param>
/// <param name="Rotation">Local to world rotation.</param>
/// <param name="Offset">World position of the local origin.</param>
/// <param name="Brightness">0..1, multiplied into every vertex's own brightness.</param>
// new: no original counterpart; the original multiplies the same data inside Model_Draw_ and Terrain_Draw_
public readonly record struct PlacedBatch(MeshBatch Batch, SceneMatrix Rotation, SceneVec3 Offset, float Brightness);
