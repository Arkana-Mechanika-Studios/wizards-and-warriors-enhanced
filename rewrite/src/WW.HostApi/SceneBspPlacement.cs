namespace WW.HostApi;

/// <summary>
/// Where one BSP model (interior, ship, castle) sits in the world. The .bsp file has no world position: the game feeds it in
///, so it is part of the frame data.
/// </summary>
/// <param name="BspId">Id of the model, resolved to a file name by the runner assets.</param>
/// <param name="Origin">The model origin in world units.</param>
/// <param name="MinX">World box (footprint plus margin), smallest x.</param>
/// <param name="MinZ">World box, smallest z.</param>
/// <param name="MaxX">World box, largest x.</param>
/// <param name="MaxZ">World box, largest z.</param>
// new: replaces bspListBSP[] with BSPFILE.origin and world box of the original (Terrain_BSPLoad_ sets them)
public readonly record struct SceneBspPlacement(int BspId, SceneVec3 Origin, float MinX, float MinZ, float MaxX, float MaxZ);
