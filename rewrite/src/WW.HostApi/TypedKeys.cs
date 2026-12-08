namespace WW.HostApi;

/// <summary>
/// The keys typed in a frame, in order, as the game's key codes: a character's Latin-1 code, 8 backspace, 13 enter, 27 escape. At most
/// <see cref="Most"/> a frame; plain data, so a host fills it without the game's types.
/// </summary>
// new: replaces the original's keyboard buffer (MyKBHit_, MyKBGet_: the codes WndProc's WM_CHAR queued), which the talk and the text requests read
public readonly struct TypedKeys
{
    /// <summary>The most keys a frame carries.</summary>
    public const int Most = 16;

    private const int PerWord = 8, BitsPerKey = 8;
    private readonly ulong _first, _second;

    private TypedKeys(ulong first, ulong second, int count)
    {
        _first = first;
        _second = second;
        Count = count;
    }

    /// <summary>How many keys were typed.</summary>
    public int Count { get; }

    /// <summary>The key typed <paramref name="index"/>-th.</summary>
    public byte this[int index] => (byte)((index < PerWord ? _first : _second) >> (index % PerWord * BitsPerKey));

    /// <summary>The keys of a text, each character's Latin-1 code (characters past <see cref="Most"/> are dropped).</summary>
    public static TypedKeys Of(string? text)
    {
        ulong first = 0, second = 0;
        var count = 0;
        foreach (var c in (text ?? "").Take(Most))
        {
            var code = (ulong)(byte)c << (count % PerWord * BitsPerKey);
            if (count < PerWord)
            {
                first |= code;
            }
            else
            {
                second |= code;
            }
            count++;
        }
        return new TypedKeys(first, second, count);
    }

    /// <summary>The keys as an array, in order.</summary>
    public byte[] ToArray()
    {
        var codes = new byte[Count];
        for (var i = 0; i < Count; i++)
        {
            codes[i] = this[i];
        }
        return codes;
    }
}
