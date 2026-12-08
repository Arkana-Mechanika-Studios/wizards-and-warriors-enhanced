namespace WW.Core.Text;

/// <summary>One message header of TEXTPAK.000: the message's number, where its text starts and its size with the closing zero.</summary>
// new: MSGHEAD of textmsg.h, 12 bytes: num, offset, size
public readonly record struct TextPakHead(int Number, int Offset, int Size);

/// <summary>
/// The game's numbered messages (TEXTPAK.000): the narration and the event texts (the TEXTMSG instruction's), read by number. The original keeps the file open
/// and reads a message when it is asked for; here the file's bytes are held.
/// </summary>
// orig: _gMsgHead, _gText_FP, _gMsgN (textmsg.c), OpenTextMessages_ (textmsg.c), GetTextMsgIndex_ (textmsg.c)
// orig: GetTextMsg_ (textmsg.c)
// tests: WW.FunctionTests Window6Adapters
public sealed class TextPak(IReadOnlyList<TextPakHead> heads, byte[] file)
{
    /// <summary>The size of a header in the original's array (the index function answers byte offsets).</summary>
    public const int HeadSize = 12;

    /// <summary>The headers, in the file's order (by number).</summary>
    public IReadOnlyList<TextPakHead> Heads => heads;

    /// <summary>The byte offset of message <paramref name="number"/>'s header in the header array, or -1 when there is none.</summary>
    // orig: GetTextMsgIndex_ (textmsg.c); as the original behaves: a binary search over signed numbers, the middle rounded toward zero; the test for the end comes
    // after the compare, so a one-element range is still compared
    public int IndexOf(int number)
    {
        var lo = 0;
        var hi = heads.Count - 1;
        while (true)
        {
            var mid = (lo + hi) / 2;
            var n = heads[mid].Number;
            if (n == number)
            {
                return mid * HeadSize;
            }
            if (lo >= hi)
            {
                return -1;
            }
            if (n < number)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid - 1;
            }
        }
    }

    /// <summary>Message <paramref name="number"/>'s text, up to its first zero; <see cref="KeyNotFoundException"/> where the original stops with "TextMsg# NOT FOUND".</summary>
    // orig: GetTextMsg_ (textmsg.c): reads the message's size bytes at its offset (the caller keeps them as a C string)
    public string Message(int number)
    {
        var at = IndexOf(number);
        if (at < 0)
        {
            throw new KeyNotFoundException($"TextMsg# {number} NOT FOUND");
        }
        var h = heads[at / HeadSize];
        var end = h.Offset + h.Size < file.Length ? h.Offset + h.Size : file.Length;
        var text = StringTable.CString(file[..end], h.Offset);
        return text;
    }
}
