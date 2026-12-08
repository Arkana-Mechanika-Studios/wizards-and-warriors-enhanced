using System.Numerics;

namespace WW.Content.Lighting;

/// <summary>One baked point light: position in BSP units and intensity (the original multiplies it by 16 on load).</summary>
// orig: Load_BSP_ColoredLights_ (cardlite.c) reads .lgt
public readonly record struct PointLight(Vector3 Position, float Intensity);

/// <summary>The lights of a level (.lgt): 16 bytes each, x y z intensity as floats. Duplicates the <c>light</c> entities of the BSP.</summary>
// orig: Load_BSP_ColoredLights_ (cardlite.c)
public sealed record PointLightList(IReadOnlyList<PointLight> Lights)
{
    private const int RecordSize = 16;

    /// <summary>Reads a .lgt file.</summary>
    public static PointLightList Parse(ReadOnlyMemory<byte> file)
    {
        if (file.Length % RecordSize != 0)
        {
            throw new ContentFormatException($"Point lights: {file.Length} bytes is not a multiple of {RecordSize}");
        }
        var reader = new ByteReader(file, "Point lights");
        var lights = new PointLight[file.Length / RecordSize];
        for (var i = 0; i < lights.Length; i++)
        {
            var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            lights[i] = new PointLight(position, reader.ReadSingle());
        }
        return new PointLightList(lights);
    }
}
