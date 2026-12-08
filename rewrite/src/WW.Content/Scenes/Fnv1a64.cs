namespace WW.Content.Scenes;

/// <summary>
/// A 64-bit FNV-1a hash that is fed 32-bit values (floats by their bit pattern), so every layer that wants to show two runs saw the
/// same data hashes it the same way. Lives in Content because it looks at the bits of floats, which only Content may do.
/// </summary>
// new: no original counterpart; the common hash of the host checks (study section 6.7)
public struct Fnv1a64()
{
    private const ulong Prime = 1099511628211UL;

    /// <summary>The hash so far (starts at the FNV offset basis).</summary>
    public ulong Value { get; private set; } = 14695981039346656037UL;

    /// <summary>Adds the four bytes of <paramref name="value"/>, least significant first.</summary>
    public void Add(uint value)
    {
        var h = Value;
        for (var shift = 0; shift < 32; shift += 8)
        {
            h = (h ^ (byte)(value >> shift)) * Prime;
        }
        Value = h;
    }

    /// <summary>Adds a signed value.</summary>
    public void Add(int value) => Add((uint)value);

    /// <summary>Adds a float by its bits.</summary>
    public void Add(float value) => Add(BitConverter.SingleToUInt32Bits(value));
}
