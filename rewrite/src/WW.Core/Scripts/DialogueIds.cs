namespace WW.Core.Scripts;

/// <summary>The pending dialogue continuations shared by the NPC and guild machines.</summary>
// orig: AddMSGID_, ValidMSGID_ (npc.c)
public sealed class DialogueIds
{
    /// <summary>The last allocated number, reset when a new dialogue machine starts.</summary>
    public int Last { get; set; } = 1;

    /// <summary>The 256 pending IDs, with zero in a free slot.</summary>
    public int[] Ids { get; } = new int[NpcMessages.IdCount];

    /// <summary>The speaker corresponding to each pending ID.</summary>
    public int[] Speakers { get; } = new int[NpcMessages.IdCount];

    /// <summary>The last id given and the awaited ids with their speakers are set (a segment's read, or the ones the level before left).</summary>
    // orig: SegRead_NPCMSGQueue_ (segwrite.c); _gMsgMDRID, _gMsgID and _gMsgIDNPC
    public void Take(int last, IReadOnlyList<int> ids, IReadOnlyList<int> speakers)
    {
        Last = last;
        for (var i = 0; i < Ids.Length; i++)
        {
            Ids[i] = i < ids.Count ? ids[i] : 0;
            Speakers[i] = i < speakers.Count ? speakers[i] : 0;
        }
    }

    /// <summary>Allocate one ID for a line with a script continuation.</summary>
    // orig: GMDisplayResponse_ (guild.c), DisplayResponse_ (npc.c); the increment before AddMSGID_
    public int Allocate(int resume, int speaker)
    {
        if (resume == 0)
        {
            return 0;
        }
        var id = unchecked(Last + 1);
        Last = id > 0 ? id : 1;
        Add(id, speaker);
        return id;
    }

    /// <summary>Remember a continuation in the first available slot.</summary>
    // orig: AddMSGID_ (npc.c)
    public void Add(int id, int speaker)
    {
        var slot = Array.IndexOf(Ids, 0);
        if (slot >= 0)
        {
            Ids[slot] = id;
            Speakers[slot] = speaker;
        }
    }

    /// <summary>Consume the first matching pending ID.</summary>
    // orig: ValidMSGID_ (npc.c)
    public bool Take(int id)
    {
        var slot = id == 0 ? -1 : Array.IndexOf(Ids, id);
        if (slot < 0)
        {
            return false;
        }
        Ids[slot] = 0;
        return true;
    }
}
