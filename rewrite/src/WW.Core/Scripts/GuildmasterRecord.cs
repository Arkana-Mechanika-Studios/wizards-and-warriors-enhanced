namespace WW.Core.Scripts;

/// <summary>An event queued for a guildmaster's script: who, what, and where to resume or what was pressed (14 bytes an entry).</summary>
/// <param name="Member">The party slot it is for (+0).</param>
/// <param name="Type">What happened (+2): 3 a reply chosen, 6 a button; 0 a member leaves, 4 talk (never sent by the shipped game).</param>
/// <param name="Resume">Where a reply resumes (+4).</param>
/// <param name="Choice">The button's code, or the reply chosen (+6).</param>
/// <param name="Item">The item of an item button, or a reply's extra (+8).</param>
// orig: GMProcessButton_, GMProcessItemButton_, GMOpReply_ (guild.c); the entries at GM record +0x164
public readonly record struct GuildEvent(short Member, short Type, short Resume, short Choice, short Item);

/// <summary>A waiting run of a guildmaster's script (18 bytes an entry): who, whether it waits for time, where it resumes and how long is left.</summary>
// orig: GMExecuteCode_ (guild.c); WAIT's entries at GM record +0x248, and GMGreet_'s immediate ones
public sealed class ScriptWait
{
    /// <summary>The party slot it is for (+0).</summary>
    public short Member;

    /// <summary>0 waits for <see cref="MsLeft"/>, 1 runs at once (a greeting); another kind blocks the queue for good (+2).</summary>
    public short Kind;

    /// <summary>Where the script resumes (+4).</summary>
    public short Resume;

    /// <summary>The milliseconds left (+6).</summary>
    public int MsLeft;

    // new: a multiplayer NPC can pause a quest gift before it updates the world.
    // Kept only in the live session, like the action that supplied it.
    internal int Gift;
}

/// <summary>
/// The guildmaster of the open building (<c>_gGuildMaster</c>, 0x368 bytes): its script, its 32 script flags, its event handlers and two queues: the events the
/// buttons and replies post, and the waiting runs.
/// </summary>
// orig: LoadGM_ (guild.c); the record it allocates, read as LoadGM_ behaves, GMExecuteCode_ and GMCodeLoop_
public sealed class GuildmasterRecord
{
    /// <summary>The number of script flags, event handlers and queue entries.</summary>
    public const int FlagCount = 32, HandlerCount = 8, QueueSize = 16;

    /// <summary>The guildmaster's number (+0x1C): its script is that slot of <c>GMDATA.PAK</c>.</summary>
    public int Id;

    /// <summary>The script (code +0x60, strings +0x64, responses +0x68).</summary>
    public DialogueScript Script = new([], ScriptStrings.Empty, ScriptStrings.Empty);

    /// <summary>The script flags (+0x20), cleared at every visit.</summary>
    public short[] Flags { get; } = new short[FlagCount];

    /// <summary>Each event's handler: where its run starts in the code, -1 none (+0x6C).</summary>
    // BUG: LoadGM_ sets only the first seven to -1; the eighth keeps what the allocation held. Here it starts at 0 (a stand-in: the heap's contents)
    public short[] Handlers { get; } = [-1, -1, -1, -1, -1, -1, -1, 0];

    /// <summary>The dword at +0x7C: cleared at every yield of the script, read by nothing.</summary>
    public int YieldMark;

    /// <summary>The queued events (count +0x160, entries +0x164), at most 16.</summary>
    public List<GuildEvent> Events { get; } = [];

    /// <summary>The waiting runs (count +0x244, entries +0x248), at most 16.</summary>
    public List<ScriptWait> Waits { get; } = [];
}
