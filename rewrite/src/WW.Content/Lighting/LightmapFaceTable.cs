namespace WW.Content.Lighting;

/// <summary>Where one face's lightmap lies: a grid of luxels and the position of its texels in the texel blob.</summary>
// orig: BSP_LoadSurfaceLight_ (bspfile.c) reads these as LFREC; BSP_LoadSWSurfLight_ (bspfile.c) reads the software variant
public readonly record struct FaceLightmap(int MinS, int MinT, int Width, int Height, int TexelCount, int TexelOffset);

/// <summary>
/// The per-face lightmap table, one 24-byte record per BSP face. Same layout for the hardware (.lf) and
/// software (.lfs) variant; they differ in luxel grid and in what <see cref="FaceLightmap.TexelOffset"/> counts
/// (bytes into the .ls blob versus texel index into the .lss blob).
/// </summary>
// orig: BSP_LoadSurfaceLight_ (bspfile.c) for .lf; BSP_LoadSWSurfLight_ (bspfile.c) for .lfs
public sealed record LightmapFaceTable(IReadOnlyList<FaceLightmap> Faces)
{
    private const int RecordSize = 24;

    /// <summary>Reads a .lf or .lfs file.</summary>
    public static LightmapFaceTable Parse(ReadOnlyMemory<byte> file)
    {
        if (file.Length % RecordSize != 0)
        {
            throw new ContentFormatException($"Lightmap face table: {file.Length} bytes is not a multiple of {RecordSize}");
        }
        var reader = new ByteReader(file, "Lightmap face table");
        var faces = new FaceLightmap[file.Length / RecordSize];
        for (var i = 0; i < faces.Length; i++)
        {
            faces[i] = new FaceLightmap(
                reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        }
        return new LightmapFaceTable(faces);
    }
}
