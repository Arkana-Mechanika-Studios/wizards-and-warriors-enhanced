namespace WW.Content.Lighting;

/// <summary>
/// The lightmap texel blob: an int32 byte count followed by that many bytes. In a .ls file the blob is RGB565 texels
/// (2 bytes each); in a .lss file one intensity byte (0..31) per texel. The reader does not interpret them.
/// </summary>
// orig: BSP_LoadSurfaceLight_ (bspfile.c) for .ls; BSP_LoadSWSurfLight_ (bspfile.c) for .lss
public sealed record LightmapTexels(ReadOnlyMemory<byte> Data)
{
    /// <summary>Reads a .ls or .lss file; the stored byte count must match the file size exactly.</summary>
    public static LightmapTexels Parse(ReadOnlyMemory<byte> file)
    {
        var reader = new ByteReader(file, "Lightmap texels");
        var size = reader.ReadInt32();
        if (size < 0 || size != reader.Remaining)
        {
            throw reader.Fail($"stored size {size} but {reader.Remaining} bytes follow");
        }
        return new LightmapTexels(reader.ReadBytes(size));
    }
}
