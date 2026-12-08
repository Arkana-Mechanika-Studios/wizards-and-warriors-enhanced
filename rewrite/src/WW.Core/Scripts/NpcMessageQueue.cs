using System.Collections.ObjectModel;

namespace WW.Core.Scripts;

/// <summary>
/// The message queue (<c>npcMsgIDX</c> messages, the first the one being spoken) and the eight tables it lives in, 129 places each, as the original holds
/// them: the NPCs' and the guildmasters' lines share it. A message is added at the count's place; one that leaves is covered by the later ones moving down,
/// and the last place keeps its values (only its text is cleared); a message moved to the front is parked at the count's place first. So the places past
/// the count hold what was last there, which the save writes whole.
/// </summary>
// orig: _npcMsgIDX, MoveNPCMSG_, PopNPCMSG_, DisplayLocalMsg_, CheckNpcMsgQueue_ (npc.c)
// orig: NpcInitSpoke_ (npc.c), InitGM_ (guild.c); a clear sets the count to 0 and the first 128 texts to none, the other tables kept
public sealed class NpcMessageQueue : Collection<NpcMessage>
{
    /// <summary>The tables' places (516 bytes of dwords each).</summary>
    public const int Places = 129;

    /// <summary>The most messages queued: a line is dropped when 127 wait.</summary>
    public const int MostQueued = 127;

    private const int TextsCleared = 128;
    // the places with their values (the program's start leaves them zero)
    private readonly NpcMessage[] _places = [.. Enumerable.Range(0, Places).Select(_ => new NpcMessage { Npc = 0, Member = 0, Line = 0 })];

    /// <summary>The message at <paramref name="index"/> moves to the front, the ones before it one place down; it is parked at the count's place first.</summary>
    // orig: CheckNpcMsgQueue_ (npc.c); as the original behaves: i above 0: MoveNPCMSG_(npcMsgIDX, i), MoveNPCMSG_(k, k - 1) down to 1, MoveNPCMSG_(0, npcMsgIDX)
    public void MoveToFront(int index)
    {
        // the first one is not moved: nothing is parked
        if (index == 0)
        {
            return;
        }
        Keep();
        var m = this[index];
        if (Count < Places)
        {
            _places[Count].CopyFrom(m);
        }
        base.RemoveItem(index);
        base.InsertItem(0, m);
        Keep();
    }

    /// <summary>The 129 places now: the messages with their values now, the places past the count as they were left (copies).</summary>
    public NpcMessage[] PlacesNow()
    {
        Keep();
        return [.. _places.Select(p => p.Copy())];
    }

    /// <summary>The queue and its places are set (a segment's read): every place takes its values, the first <paramref name="count"/> are queued.</summary>
    // orig: SegRead_NPCMSGQueue_ (segwrite.c); npcMsgIDX, then each message's text and the seven tables whole
    public void Take(int count, IReadOnlyList<NpcMessage> places)
    {
        base.ClearItems();
        for (var i = 0; i < Places && i < places.Count; i++)
        {
            _places[i].CopyFrom(places[i]);
        }
        for (var i = 0; i < count && i < Places; i++)
        {
            base.InsertItem(i, _places[i].Copy());
        }
    }

    /// <inheritdoc/>
    // orig: DisplayLocalMsg_ (npc.c); the message is written at the count's place (the callers keep the count below 127)
    protected override void InsertItem(int index, NpcMessage item)
    {
        Keep();
        base.InsertItem(index, item);
        Keep();
    }

    /// <inheritdoc/>
    // orig: PopNPCMSG_ (npc.c); the later messages move down one place, and the text of the place the last one left is cleared
    protected override void RemoveItem(int index)
    {
        Keep();
        base.RemoveItem(index);
        Keep();
        if (Count < Places)
        {
            _places[Count].Text = null;
        }
    }

    /// <inheritdoc/>
    protected override void SetItem(int index, NpcMessage item)
    {
        base.SetItem(index, item);
        Keep();
    }

    /// <inheritdoc/>
    // orig: NpcInitSpoke_ (npc.c), InitGM_, DoneGM_ (guild.c)
    protected override void ClearItems()
    {
        Keep();
        base.ClearItems();
        for (var i = 0; i < TextsCleared; i++)
        {
            _places[i].Text = null;
        }
    }

    // the messages in their places, with their values now (a message's resume is cleared in place)
    private void Keep()
    {
        for (var i = 0; i < Count && i < Places; i++)
        {
            _places[i].CopyFrom(this[i]);
        }
    }
}
