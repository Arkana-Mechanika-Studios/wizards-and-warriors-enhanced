namespace WW.Runner.Assets;

/// <summary>Colour conversion shared by the mesh builders.</summary>
// new: no original counterpart; the original converts to the display format in its draw routines
internal static class Rgb565
{
    /// <summary>Writes a 5-6-5 colour as four RGBA bytes with the given alpha.</summary>
    public static void Write(ushort colour, byte alpha, byte[] rgba, int offset)
    {
        var r = (colour >> 11) & 31;
        var g = (colour >> 5) & 63;
        var b = colour & 31;
        rgba[offset] = (byte)((r << 3) | (r >> 2));
        rgba[offset + 1] = (byte)((g << 2) | (g >> 4));
        rgba[offset + 2] = (byte)((b << 3) | (b >> 2));
        rgba[offset + 3] = alpha;
    }
}
