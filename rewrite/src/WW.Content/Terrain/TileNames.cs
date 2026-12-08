namespace WW.Content.Terrain;

/// <summary>
/// The terrain tile names: four characters, one per tile corner. The files exist only for the smallest of the four rotations of a
/// name; a tile with another rotation shows that file turned by 90 degrees times the rotation count.
/// </summary>
// new: no original counterpart as a type; the logic is Terrain_NameToRotation_ (terrain.c) and Terrain_LoadTextures_ (terrain.c)
public static class TileNames
{
    private const int NameLength = 4;
    private const byte DrawFlagBit = 0x80;

    /// <summary>
    /// The name of the file that holds the texture of <paramref name="name"/> and how many rotation steps it takes from that name to this one.
    /// The bytes are compared as the original compares them (<c>memcmp</c>, first byte first); bit 7 of the last character is a runtime mark and is dropped.
    /// </summary>
    // orig: Terrain_NameToRotation_ (terrain.c) the smallest rotation of the name; Terrain_LoadTextures_ (terrain.c) clears bit 7 of out[3]
    public static (string FileName, int Rotation) Canonical(string name)
    {
        if (name.Length != NameLength)
        {
            throw new ArgumentException($"tile name '{name}' is not {NameLength} characters", nameof(name));
        }
        var best = name.ToCharArray();
        var steps = 0;
        for (var i = 1; i < NameLength; i++)
        {
            var rotated = new char[NameLength];
            for (var j = 0; j < NameLength; j++)
            {
                // the original rotates the 32-bit word left by one byte per step: byte j of the result is byte j - i of the name
                rotated[j] = name[(j - i + NameLength) % NameLength];
            }
            if (string.CompareOrdinal(new string(rotated), new string(best)) < 0)
            {
                steps = i;
                best = rotated;
            }
        }
        best[NameLength - 1] = (char)(best[NameLength - 1] & ~DrawFlagBit);
        return (new string(best), steps % NameLength);
    }
}
