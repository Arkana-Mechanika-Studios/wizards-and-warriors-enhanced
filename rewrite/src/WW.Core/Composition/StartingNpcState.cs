using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Core.Composition;

/// <summary>
/// An active NPC as the save left it: its slot in the active list and its creature, and the script half of its record, which the load reads over the
/// record <c>NpcInitNPC_</c> made. The creature's dialogue facts (whom it talks to, the members greeted, busy and waiting, its greeting range) are restored with
/// the creature.
/// </summary>
/// <param name="ActiveSlot">Its slot in the active NPCs' list (<c>ActiveNpc</c>).</param>
/// <param name="Creature">Its creature slot.</param>
/// <param name="Number">Its NPC number.</param>
/// <param name="Purse">The purse (record +0x20).</param>
/// <param name="Stock">The stock (+0x6C, eight kinds).</param>
/// <param name="Prices">The stock's prices (+0x7C).</param>
/// <param name="SellList">The kinds it buys (+0x9C).</param>
/// <param name="RunState">The run state (+0x64).</param>
/// <param name="Trade">It trades (+0x66).</param>
/// <param name="Flags">The 32 script flags (+0x24).</param>
/// <param name="ByeRange">The farewell reach (+0xEC).</param>
/// <param name="IdleSeconds">The idle time in seconds (+0xF0).</param>
/// <param name="Handlers">The 16 event handlers (+0xFE).</param>
/// <param name="YieldMark">The dword at +0x120.</param>
/// <param name="Acts">The queued acts (+0x204, +0x208).</param>
/// <param name="Waits">The waiting runs (+0x2E8, +0x2EC).</param>
/// <param name="WaitEntries">The 16 waiting entries as read (the places past the count as they were left); empty for zeros.</param>
// orig: SegRead_NPCData_ (segwrite.c); what it reads over the record (the original's order); Core reads no file
public sealed record StartingNpcState(int ActiveSlot, int Creature, int Number, int Purse, IReadOnlyList<short> Stock, IReadOnlyList<int> Prices,
    IReadOnlyList<short> SellList, byte RunState, byte Trade, IReadOnlyList<short> Flags, int ByeRange, int IdleSeconds, IReadOnlyList<short> Handlers,
    int YieldMark, IReadOnlyList<NpcAction> Acts, IReadOnlyList<(short Member, short Kind, short Resume, int MsLeft)> Waits, IReadOnlyList<WaitEntry> WaitEntries)
{
    /// <summary>Reads the saved half over an NPC's record and creature: purse, stock, prices, sell list, states, flags, reaches, handlers, acts and waits.</summary>
    // orig: SegRead_NPCData_ (segwrite.c); its freads over the record, in their order
    public void Restore(Creature c, NpcMind mind)
    {
        mind.Purse = Purse;
        Copy(Stock, c.NpcStock);
        Copy(Prices, c.NpcPrices);
        Copy(SellList, mind.SellList);
        mind.RunState = RunState;
        mind.Trade = Trade;
        Copy(Flags, mind.Flags);
        c.NpcByeRange = ByeRange;
        mind.IdleSeconds = IdleSeconds;
        for (var i = 0; i < NpcMind.HandlerCount && i < Handlers.Count; i++)
        {
            mind.Handlers[i] = Handlers[i];
        }
        mind.YieldMark = YieldMark;
        c.NpcActionCount = 0;
        foreach (var act in Acts)
        {
            c.NpcActions[c.NpcActionCount++] = act;
        }
        mind.Waits.Clear();
        mind.Waits.TakeEntries(WaitEntries);
        foreach (var (member, kind, resume, ms) in Waits)
        {
            mind.Waits.Add(new ScriptWait { Member = member, Kind = kind, Resume = resume, MsLeft = ms });
        }
    }

    private static void Copy<T>(IReadOnlyList<T> from, T[] to)
    {
        for (var i = 0; i < to.Length && i < from.Count; i++)
        {
            to[i] = from[i];
        }
    }
}
