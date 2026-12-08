namespace WW.Content.Journal;

/// <summary>
/// The keys a talk is writing (<c>gJournalNpcKey</c>), in the order made: each the member who talks and the journal's key (each kept as a byte, as the
/// original's node keeps them), and the text cached for the key's next record (none: null).
/// </summary>
// orig: _gJournalNpcKey (jentry.c); a list of 12-byte nodes: the member's byte, the key's byte, the text's pointer, the next node
public sealed class JournalKeys
{
    private readonly List<JournalKey> _keys = [];

    /// <summary>The keys in the order made.</summary>
    public IReadOnlyList<JournalKey> All => _keys;

    /// <summary>The first key of the member and the key, or null; the node's bytes are compared with the whole numbers (-1 matches none).</summary>
    // orig: FindNpcKey_ (jentry.c); as the original behaves
    public JournalKey? Find(int member, int key) => _keys.FirstOrDefault(k => k.Member == member && k.Key == key);

    /// <summary>A new key at the end of the list, with a copy of the text (null: none).</summary>
    // orig: NewNpcKey_ (jentry.c); as the original behaves (a failed allocation, which C# does not have, returns 0)
    public JournalKey Add(int member, int key, byte[]? text)
    {
        var k = new JournalKey((byte)member, (byte)key) { Text = text is null ? null : [.. text] };
        _keys.Add(k);
        return k;
    }

    /// <summary>The key's cached text dropped; the key stays.</summary>
    // orig: ClearJournalNpcKey_ (jentry.c); as the original behaves
    public void Clear(int member, int key)
    {
        if (Find(member, key) is { } k)
        {
            k.Text = null;
        }
    }

    /// <summary>Every key dropped.</summary>
    // orig: ClosePCJournals_ (jentry.c) frees the list; LoadPCJournals_ starts it empty
    public void Reset() => _keys.Clear();
}

/// <summary>A key of the list: the member's byte, the journal key's byte, the cached text (without its ending zero), null none.</summary>
/// <param name="Member">The member who talks (the node's byte 0).</param>
/// <param name="Key">The journal's key (the node's byte 1).</param>
// orig: _gJournalNpcKey (jentry.c); a node's bytes 0 and 1, its text at +4
public sealed record JournalKey(byte Member, byte Key)
{
    /// <summary>The text cached for the key's next record, null none.</summary>
    public byte[]? Text { get; set; }
}
