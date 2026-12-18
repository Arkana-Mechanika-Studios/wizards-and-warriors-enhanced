namespace WW.Core.Scripts;

/// <summary>
/// The message globals the NPCs' talk and the guildmasters' share, one set for the program: the ids (<c>gMsgMDRID</c>, <c>gMsgID</c>, <c>gMsgIDNPC</c>) and
/// the queue with its tables. A level's load and a guildmaster's visit start them afresh in part; the rest goes on from whoever used them last.
/// </summary>
// orig: _gMsgMDRID, _gMsgID, _gMsgIDNPC, _npcMsgIDX (npc.c); written by npc.c, guild.c and segwrite.c
public sealed class MessageTables
{
    /// <summary>Fresh tables.</summary>
    public MessageTables()
        : this(new DialogueIds())
    {
    }

    /// <summary>
    /// Tables over another set's ids: a multiplayer session player's own queue (each machine's <c>npcMsg</c>) beside the controller's ids, which the
    /// scripts allocate and await on the one machine that runs them.
    /// </summary>
    // new: a queue per player on the host; the ids stay the controller's one set
    public MessageTables(DialogueIds ids)
    {
        Ids = ids;
    }

    /// <summary>The ids: the last given and the awaited ones with their speakers.</summary>
    public DialogueIds Ids { get; }

    /// <summary>The queue and its tables.</summary>
    public NpcMessageQueue Queue { get; } = [];

    /// <summary>
    /// A guildmaster's talk starts or ends: the ids start again at 1, no id is awaited any more (their speakers stay), the queue is empty.
    /// </summary>
    // orig: InitGM_ (from GMInitSpoke_), DoneGM_ (guild.c); gMsgMDRID 1, PurgeMSGID_, npcMsgIDX 0, the texts freed
    public void ClearForGuildmaster()
    {
        Ids.Last = 1;
        Array.Clear(Ids.Ids);
        Queue.Clear();
    }

    /// <summary>
    /// A level's load: the ids start again at 1 and the queue is empty; then a level read from its segment takes the segment's ids and queue
    /// (<paramref name="last"/> null: no segment, the awaited ids go on).
    /// </summary>
    // orig: NpcInitSpoke_ (npc.c); gMsgMDRID 1, npcMsgIDX 0, the 128 texts cleared; then SegRead_NPCMSGQueue_ (segwrite.c) after it
    public void EnterLevel(int? last, IReadOnlyList<int> ids, IReadOnlyList<int> speakers, int queued, IReadOnlyList<NpcMessage>? places)
    {
        Ids.Last = 1;
        Queue.Clear();
        if (last is not { } read)
        {
            return;
        }
        Ids.Take(read, ids, speakers);
        // the tables are read only with a message to read: an empty queue's places stay as they were
        if (queued > 0 && places is not null)
        {
            Queue.Take(queued, places);
        }
    }
}
