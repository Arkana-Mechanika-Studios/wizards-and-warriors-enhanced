using System.Text;

namespace WW.Host.Sdl;

// new: SDL hands over text as a pointer to zero-ended UTF-8; this reads it without the interop helpers the architecture rules keep out of the host
/// <summary>Reads the zero-ended UTF-8 text SDL's events and dialogs hand over.</summary>
internal static unsafe class NativeText
{
    /// <summary>The text at the pointer (null pointer: null).</summary>
    public static string? Utf8(byte* text)
    {
        if (text == null)
        {
            return null;
        }
        var length = 0;
        while (text[length] != 0)
        {
            length++;
        }
        return Encoding.UTF8.GetString(new ReadOnlySpan<byte>(text, length));
    }
}
