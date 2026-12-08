namespace WW.HostApi;

/// <summary>A point or direction in world units (y up), single precision as the original keeps it.</summary>
/// <param name="X">East-west.</param>
/// <param name="Y">Height.</param>
/// <param name="Z">North-south.</param>
// new: replaces the original's float[3] positions (GRAPHOBJ +8, CAMERA +0); plain data for hosts
public readonly record struct SceneVec3(float X, float Y, float Z);
