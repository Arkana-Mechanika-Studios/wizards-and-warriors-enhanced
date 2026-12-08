using System.Buffers.Binary;
using WW.Core.Journal;

namespace WW.Content.Journal;

/// <summary>
/// A talk's entries in the members' journals: a line spoken is cached under the talker and the key ('|' and the line, a speaker's "name:" cut off), and a
/// line of the NPC's or guild master's strings becomes a record of its number with the text cached, chained after the key's last record, in the member's
/// block (a record never crosses a block: the next block begins, and the full one is written to the file).
/// </summary>
// orig: PCJournalEntry_ (jentry.c); MakeNPCJournalEntry_ (npc.c); MakeGMJournalEntry_ (guild.c)
// tests: JournalEntriesTests, fq_cs_specs_ui7_journal.py
public sealed class JournalEntries(JournalState state, IJournalLinks links) : IJournalEntries
{
    private const int NoLine = -1, RecordHead = 6, MostText = 255;
    private const byte Bar = (byte)'|', Colon = (byte)':', Space = (byte)' ';

    // orig: MakeGMJournalEntry_ (guild.c): the guild master 21 (Gareth) writes every local member's journal
    private const int EveryonesGuildmaster = 21;

    /// <summary>
    /// A journal entry for the member: a text given (not null) is cached under the talker and the key; a line's number (not -1) writes a record of it with
    /// the key's cached text (an empty one where none) as the key's last.
    /// </summary>
    // orig: PCJournalEntry_ (jentry.c); as the original behaves. C: the text is built in a 256-byte stack buffer (a longer one overruns it: cut at 255
    // here); a '|' text without ':' is read past its end (here: an empty body); a record longer than a block overruns the buffer (cut at the block here)
    public void Entry(int member, int talker, int key, int line, byte[]? text)
    {
        var found = default(JournalKey);
        if (text is not null)
        {
            var cached = Cached(text);
            found = state.Keys.Find(talker, key);
            if (found is null)
            {
                found = state.Keys.Add(talker, key, cached);
            }
            else
            {
                found.Text = cached;
            }
        }
        if (line == NoLine)
        {
            return;
        }
        found ??= state.Keys.Find(talker, key) ?? state.Keys.Add(talker, key, null);
        var body = found.Text ?? [];
        var length = RecordHead + body.Length + 1;
        var header = state.Headers[member];
        var place = header.WritePosition % JournalState.BlockBytes;
        int at;
        if (length + place >= JournalState.BlockBytes)
        {
            at = (header.WritePosition / JournalState.BlockBytes + 1) * JournalState.BlockBytes;
            links.LinkLast(member, key, at);
            links.Flush(member);
            header.WritePosition = at;
            place = at % JournalState.BlockBytes;
        }
        else
        {
            at = header.WritePosition;
            links.LinkLast(member, key, at);
        }
        if (header.First[key] == -1)
        {
            header.First[key] = at;
        }
        header.Last[key] = at;
        var block = state.Buffers[member].AsSpan(place);
        BinaryPrimitives.WriteInt32LittleEndian(block, 0);
        BinaryPrimitives.WriteInt16LittleEndian(block[4..], (short)line);
        byte[] record = [.. body, 0];
        record.AsSpan(0, Math.Min(record.Length, block.Length - RecordHead)).CopyTo(block[RecordHead..]);
        header.WritePosition += length;
    }

    /// <summary>
    /// An NPC's line in the journals of the party's members it reaches (the local player's, linked to the talk): its number, or, for a line without one,
    /// its text to cache; the key the NPC's number. A numbered line then drops the talker's cached text. Nothing for a creature without its NPC record.
    /// </summary>
    /// <param name="hasRecord">The creature has its NPC record (+0x118).</param>
    /// <param name="npcNumber">The NPC's number (+0x114), the journal's key.</param>
    /// <param name="talker">The member who talks (<c>npcMsgPCNUM</c>).</param>
    /// <param name="line">The line's number (<c>npcMsgMSGNUM</c>), -1 none.</param>
    /// <param name="text">The message's text (<c>npcMsg</c>).</param>
    /// <param name="reached">The party's members in order (<c>gPartyI</c>), the local player's whose link flag is set (<c>SetNPCLinkArray_</c>).</param>
    // orig: MakeNPCJournalEntry_ (npc.c); as the original behaves
    public void NpcEntry(bool hasRecord, int npcNumber, int talker, int line, byte[]? text, Func<IEnumerable<int>> reached)
    {
        if (!hasRecord)
        {
            return;
        }
        foreach (var member in reached())
        {
            Entry(member, talker, npcNumber, line, line == NoLine ? text : null);
        }
        if (line != NoLine)
        {
            state.Keys.Clear(talker, npcNumber);
        }
    }

    /// <summary>
    /// A guild master's line in the journal while its script has the journal on: every local member's for the guild master 21 or with the flag for all,
    /// else the talker's; the key 160 and the guild master's number. A numbered line then drops the talker's cached text.
    /// </summary>
    /// <param name="on">The guild's journal is on (<c>gGuildJournalFlag</c>).</param>
    /// <param name="all">Every local member's journal (<c>gGMJournalALLFlag</c>).</param>
    /// <param name="guildmaster">The guild master's number (<c>npcMsgNPCIDX</c>).</param>
    /// <param name="talker">The member who talks (<c>npcMsgPCNUM</c>).</param>
    /// <param name="line">The line's number (<c>npcMsgMSGNUM</c>), -1 none.</param>
    /// <param name="text">The message's text (<c>npcMsg</c>).</param>
    /// <param name="locals">The town's local members (<c>gLocalI</c>), in order.</param>
    // orig: MakeGMJournalEntry_ (guild.c); as the original behaves
    public void GuildmasterEntry(bool on, bool all, int guildmaster, int talker, int line, byte[]? text, IEnumerable<int> locals)
    {
        if (!on)
        {
            return;
        }
        var key = JournalState.FirstGuildmaster + guildmaster;
        var given = line == NoLine ? text : null;
        foreach (var member in all || guildmaster == EveryonesGuildmaster ? locals : [talker])
        {
            Entry(member, talker, key, line, given);
        }
        if (line != NoLine)
        {
            state.Keys.Clear(talker, key);
        }
    }

    // the text a line caches: '|' and the line; a line that starts with '|' loses that, its speaker up to the first ':', and the spaces after it
    // orig: PCJournalEntry_ (jentry.c)
    private static byte[] Cached(byte[] text)
    {
        var from = 0;
        if (text.Length > 0 && text[0] == Bar)
        {
            from = Array.IndexOf(text, Colon);
            if (from < 0)
            {
                return [Bar];
            }
            from++;
            while (from < text.Length && text[from] == Space)
            {
                from++;
            }
        }
        var end = Array.IndexOf(text, (byte)0, from);
        var body = text.AsSpan(from, (end < 0 ? text.Length : end) - from);
        return [Bar, .. body[..Math.Min(body.Length, MostText - 1)]];
    }
}
