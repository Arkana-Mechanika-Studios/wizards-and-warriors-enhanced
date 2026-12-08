namespace WW.Core.Scripts;

/// <summary>
/// The NPC record's script half (the record at creature +0x118, 0x40C bytes): its number, purse, 32 script flags, run state, trade, sell list, the members to
/// see off, its event handlers, its waiting runs and its script. The record's other fields live on the creature (greeted members
/// +0xC4, ranges +0xE8 and +0xEC, the act queue +0x208, stock +0x6C, prices +0x7C, <see cref="Physics.NpcFacts"/>).
/// </summary>
// orig: LoadNPC_ (npc.c); the record it allocates, read as ExecuteCode_ behaves, NPCCodeLoop_ and SetNpcAlone_
public sealed class NpcMind
{
    /// <summary>The number of script flags, event handlers, waiting runs and sell-list entries.</summary>
    public const int FlagCount = 32, HandlerCount = 16, QueueSize = 16, SellCount = 8;

    /// <summary>The NPC's number (+0x18 and +0x1C): its script is that slot of <c>NPCDATA.PAK</c>, its record that of <c>D6NPC.DAT</c>.</summary>
    public int Number;

    /// <summary>The gold in its purse (+0x20).</summary>
    public int Purse;

    /// <summary>The script flags (+0x24).</summary>
    public short[] Flags { get; } = new short[FlagCount];

    /// <summary>Its run state (+0x64): 0 normal, 1 it said goodbye (BYE), 2 it leaves (LEAVE).</summary>
    public byte RunState;

    /// <summary>It trades (+0x66).</summary>
    public byte Trade;

    /// <summary>The items it buys (+0x9C), 0 an empty entry.</summary>
    public short[] SellList { get; } = new short[SellCount];

    /// <summary>The treasure record its stock is rolled from (+0x68), 0 or less none (additive).</summary>
    // orig: LoadNPCInventory_ (npc.c); the record's words +0x68 and +0x6A, read from D6NPC.DAT with the record
    public short StockRecord;

    /// <summary>The treasure record its second stock is rolled from (+0x6A): those entries are kept negative, which a member cannot buy (meaning UNCERTAIN).</summary>
    public short ReservedRecord;

    /// <summary>Its selling price as a percent of an item's price (+0xAC), 0 or less the price itself; below 125 a bought item is resold at 125.</summary>
    // orig: GetNPCItemPrice_, GetNPCSellItemPrice_ (npc.c); the record's words +0xAC and +0xAE
    public short SellPercent;

    /// <summary>What it pays as a percent of twice the town's price (+0xAE), 0 or less twice the town's price.</summary>
    public short BuyPercent;

    /// <summary>Members were present last frame (+0xBC).</summary>
    public int Present;

    /// <summary>Its idle time in seconds (+0xF0), 30 when loaded; a lonely NPC waits a thousand times it in milliseconds.</summary>
    public int IdleSeconds = 0x1E;

    /// <summary>The members to see off (count +0xF4, slots +0xF8), at most 6.</summary>
    public List<byte> Leaving { get; } = [];

    /// <summary>Each event's handler (+0xFE): where its run starts, -1 none; the 17th word (+0x11E) is what ONACT slot 16 writes (not set at load: 0 here).</summary>
    public short[] Handlers { get; } = [.. Enumerable.Repeat((short)-1, HandlerCount), 0];

    /// <summary>The dword at +0x120: cleared at every yield of the script, read by nothing.</summary>
    public int YieldMark;

    /// <summary>The waiting runs (count +0x2E8, 18-byte entries +0x2EC).</summary>
    public WaitQueue Waits { get; } = [];

    /// <summary>The script (code +0xB0, strings +0xB4, keywords +0xB8).</summary>
    public DialogueScript Script = new([], ScriptStrings.Empty, ScriptStrings.Empty);
}
