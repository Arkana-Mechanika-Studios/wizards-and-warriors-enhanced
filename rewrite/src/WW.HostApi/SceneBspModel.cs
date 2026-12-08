namespace WW.HostApi;

/// <summary>
/// A model of a placed BSP that does not stand where the file has it: a door, a lift, a turning part that the game moved. A point of the model, in world units from the
/// BSP's origin, is drawn at <c>point * Rotation + Offset</c> from that origin (row vectors). Models not listed stand as the file has them.
/// </summary>
/// <param name="BspId">The placement's BSP id (<see cref="SceneBspPlacement.BspId"/>).</param>
/// <param name="Model">The model's number in the BSP file (0 is the building itself, which never moves).</param>
/// <param name="Rotation">Its turn.</param>
/// <param name="Offset">Its shift after the turn, in world units.</param>
// new: replaces what the original's BSP drawing reads of BSPMODEL.origin and its BSPENTITY's rot and matrix (bspfile.h), as MoveEntity_ (entity.c) leaves them
public readonly record struct SceneBspModel(int BspId, int Model, SceneMatrix Rotation, SceneVec3 Offset);
