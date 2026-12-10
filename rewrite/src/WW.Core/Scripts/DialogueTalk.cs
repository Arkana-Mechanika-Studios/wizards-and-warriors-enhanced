using WW.Core.Characters;
using WW.Core.Events;

namespace WW.Core.Scripts;

/// <summary>
/// The state the guildmasters' machine keeps between runs and reads from the rest of the game: the running script's cursor, the member it talks to, what was
/// pressed or given, the reply chosen and the branch table, the journal's switches, the 32 saved unique bits, and the town's party records.
/// </summary>
// orig: _PCNUM, _ACTITEM, _ACTGOLD, _gCodeReply, _replyx, _Branch (npc.c)
// orig: _ACTBUTTON, _gGuildJournalFlag, _gGMJournalALLFlag, _gGMUniqueBits (guild.c)
// orig: _lpc, _gLocalN, _gLocalI (d6glob.c); _gNpcStatus (npc.c); _WState (events.c)
public sealed class DialogueTalk(Party members, WorldStates states, short[] npcStatus, GuildFlags? guild = null)
{
    /// <summary>The branch table's size.</summary>
    public const int Branches = 32;

    /// <summary>The running script's code and program counter (shared with the NPCs' machine).</summary>
    public ScriptCursor Cursor { get; } = new();

    /// <summary>The rules the game plays with (Classic when none is given): the guilds' kill quests ask switch 8.5.</summary>
    public RuleSets.GameRules GameRules { get; set; } = RuleSets.GameRules.Classic;

    /// <summary>The party slot the running script is for (<c>_PCNUM</c>).</summary>
    public int Member { get; set; }

    /// <summary>The item of the last item button (<c>_ACTITEM</c>).</summary>
    public int ActItem { get; set; }

    /// <summary>The gold an NPC was given (<c>_ACTGOLD</c>): the NPCs' value, which nothing in the guilds writes.</summary>
    public int ActGold { get; set; }

    /// <summary>The last button's code (<c>_ACTBUTTON</c>).</summary>
    public int ActButton { get; set; }

    /// <summary>The reply chosen (<c>_gCodeReply</c>), -1 none; the guilds never set it back.</summary>
    public int Reply { get; set; } = -1;

    /// <summary>The last reply's number of answers (<c>_replyx</c>).</summary>
    public int ReplyCount { get; set; }

    /// <summary>The branch table of ONREPLY and ONEXPR (<c>_Branch</c>).</summary>
    public short[] Branch { get; } = new short[Branches];

    /// <summary>The guild's journal is written (<c>_gGuildJournalFlag</c>).</summary>
    public bool Journal { get; set; }

    /// <summary>The journal is written for every local member (<c>_gGMJournalALLFlag</c>).</summary>
    public int JournalAll { get; set; }

    /// <summary>32 global bits the scripts set and test, saved with the game (<c>_gGMUniqueBits</c>).</summary>
    public uint UniqueBits { get => _guild.Unique; set => _guild.Unique = value; }

    private readonly GuildFlags _guild = guild ?? new();

    /// <summary>The members' sheets have changed (<c>_gNewInfoReady</c>), for the screen.</summary>
    public bool SheetsChanged { get; set; }

    /// <summary>The party slots of the members present at the building (<c>_gLocalI</c>, <c>_gLocalN</c>).</summary>
    public List<int> Local { get; } = [];

    /// <summary>The town's party records the guildmasters change (<c>_lpc</c>).</summary>
    public Party Members => members;

    /// <summary>The world states of every spoke (<c>_WState</c>).</summary>
    public WorldStates States => states;

    /// <summary>Each NPC's life state (<c>_gNpcStatus</c>).</summary>
    public short[] NpcStatus => npcStatus;

    /// <summary>The record of a party slot; a slot with no record cannot be run.</summary>
    public PartyMember Record(int slot) => members[slot] ?? throw new ScriptFault($"no party record in slot {slot}");
}
