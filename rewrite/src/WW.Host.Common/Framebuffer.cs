namespace WW.Host.Common;

/// <summary>A software colour picture (RGBA bytes, row by row, top row first) with a depth buffer holding 1/z, so larger means nearer, and a pick buffer.</summary>
// new: no original counterpart; the original draws into DirectDraw surfaces
public sealed class Framebuffer(int width, int height)
{
    /// <summary>Width in pixels.</summary>
    public int Width { get; } = width;

    /// <summary>Height in pixels.</summary>
    public int Height { get; } = height;

    /// <summary>Width x Height x 4 bytes (red, green, blue, alpha 255).</summary>
    public byte[] Rgba { get; } = new byte[width * height * 4];

    /// <summary>1/z of the nearest thing drawn at each pixel (0 = nothing).</summary>
    public float[] Depth { get; } = new float[width * height];

    /// <summary>What the nearest thing drawn at each pixel is (<see cref="WW.HostApi.ScenePick"/>): the host's pick under the cursor.</summary>
    public int[] Pick { get; } = new int[width * height];

    /// <summary>The pick at a pixel; <see cref="WW.HostApi.ScenePick.None"/> outside the picture.</summary>
    public int PickAt(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height ? Pick[(y * Width) + x] : WW.HostApi.ScenePick.None;

    /// <summary>Fills the picture with one colour and clears the depth.</summary>
    public void Clear(byte red, byte green, byte blue)
    {
        for (var i = 0; i < Width * Height; i++)
        {
            Rgba[i * 4] = red;
            Rgba[(i * 4) + 1] = green;
            Rgba[(i * 4) + 2] = blue;
            Rgba[(i * 4) + 3] = 255;
        }
        Array.Clear(Depth);
        Array.Fill(Pick, WW.HostApi.ScenePick.None);
    }
}
