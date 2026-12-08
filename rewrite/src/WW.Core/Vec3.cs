namespace WW.Core;

/// <summary>A point or direction in the game's world, in the original's single-precision floats.</summary>
// new: shared plain value type for readers and rules; the original spreads three floats across many structs
public readonly record struct Vec3(float X, float Y, float Z);
