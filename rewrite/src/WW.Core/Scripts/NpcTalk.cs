using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Scripts;

/// <summary>
/// The NPCs' machine's own state beside the dialogue's shared one: the running NPC (its creature slot and number), the typed talk and its keyword, whether an
/// answer is still owed, the 160 words of global NPC bits, and what it reads of the game: the creatures and their objects, the field party, the party's order
/// and the experience owed to each member.
/// </summary>
// orig: _NPCI, _NPCNUM, _gTalkString, _gTalkKey, _genResponseFlag
// orig: _gNpcMBits (npc.c)
// orig: _gNpcStopTime (npc.c), _pc (d6glob.c), _gPartyI, _gPartyN, _gPCExpAcc (combat.c)
public sealed class NpcTalk(DialogueTalk dialogue, CreatureTable creatures, ObjectWorld world, Party members, int[] experienceOwed)
{
    /// <summary>The number of NPCs with global bits.</summary>
    public const int NpcCount = 160;

    /// <summary>The state both dialogue machines share (cursor, member, acts, reply, branches, world states, NPC states).</summary>
    public DialogueTalk Dialogue => dialogue;

    /// <summary>The running NPC's creature slot (<c>_NPCI</c>).</summary>
    public int Npc { get; set; }

    /// <summary>The running NPC's number (<c>_NPCNUM</c>, the creature's species word +0x114).</summary>
    public int NpcNumber { get; set; }

    /// <summary>The typed or clicked talk (<c>_gTalkString</c>), null none.</summary>
    public byte[]? TalkString { get; set; }

    /// <summary>The lexicon's keyword of the talk (<c>_gTalkKey</c>), -1 none.</summary>
    public int TalkKey { get; set; } = -1;

    /// <summary>The talk still waits for an answer (<c>_genResponseFlag</c>); a matching IFKEY clears it.</summary>
    public int Answering { get; set; }

    /// <summary>32 global bits per NPC number (<c>_gNpcMBits</c>), cleared at start-up.</summary>
    public uint[] MindBits { get; } = new uint[NpcCount];

    /// <summary>The milliseconds an NPC's act may hold the game (<c>_gNpcStopTime</c>), 60,000 per act.</summary>
    public int StopTime { get; set; }

    /// <summary>The party slots in order (<c>_gPartyI</c>, its length <c>_gPartyN</c>).</summary>
    public List<int> PartyOrder { get; } = [];

    /// <summary>This machine runs a multi-player game (<c>_gMultiPlayer</c>) and controls it (<c>_gController</c>).</summary>
    public bool MultiPlayer { get; set; }

    /// <inheritdoc cref="MultiPlayer"/>
    public bool Controller { get; set; }

    /// <summary>The creatures.</summary>
    public CreatureTable Creatures => creatures;

    /// <summary>The creatures' objects.</summary>
    public ObjectWorld World => world;

    /// <summary>The field party's records (<c>_pc</c>).</summary>
    public Party Members => members;

    /// <summary>The experience owed to each member, paid at the frame's end (<c>_gPCExpAcc</c>).</summary>
    public int[] ExperienceOwed => experienceOwed;

    /// <summary>The running NPC's creature.</summary>
    public Creature Self => creatures[Npc];

    /// <summary>The running NPC's record; an NPC without one cannot run.</summary>
    public NpcMind Mind => Self.Mind ?? throw new ScriptFault($"creature {Npc} has no NPC record");

    /// <summary>A member's record; a slot with no record cannot be run.</summary>
    public PartyMember Record(int slot) => members[slot] ?? throw new ScriptFault($"no party record in slot {slot}");

    /// <summary>Whether the running NPC has greeted (is linked to) a member (NPC record +0xC4).</summary>
    public bool Linked(int member) => Self.NpcGreeted[member] != 0;

    /// <summary>The NPC's attending member (NPC record +0x65), 0xFF none.</summary>
    // orig: ExecuteCode_ (npc.c); its writes of the NPC record's byte +0x65 (ATTEND, CLEARTARGET), kept in the creature's NpcFacts
    public void Attend(int member) => Self.Npc = (Self.Npc ?? default) with { TalkingTo = unchecked((sbyte)member) };
}
