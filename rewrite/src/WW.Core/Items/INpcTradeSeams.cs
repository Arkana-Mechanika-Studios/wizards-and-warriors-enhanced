namespace WW.Core.Items;

/// <summary>Which line a trade writes in the message window.</summary>
// orig: NPCBuyItem_, NPCSellItem_ (npc.c); their sprintf_ formats (the pointers)
public enum TradeLine
{
    /// <summary>The member bought the item for the price.</summary>
    Bought,
    /// <summary>The member sold the item for the price.</summary>
    Sold,
    /// <summary>The NPC does not take the item.</summary>
    NotWanted,
    /// <summary>The NPC does not take a pouch that holds something (switch 2.2.4, Fixed).</summary>
    // new: not in the original
    PouchNotEmpty,
}

/// <summary>What an NPC's trade reaches outside its rules: the town's price, the member's traits, the network's sends (which alone move items and gold), the lines.</summary>
// new: the outside calls of NPCBuyItem_, NPCSellItem_, NPCGiveItem_ and GetNPCSellItemPrice_ (npc.c)
public interface INpcTradeSeams
{
    /// <summary>What a town's shop would pay a member for the item in a pack slot.</summary>
    // orig: GetSaleItemPrice_ (townsmit.c) seam: not ported (eax the record, edx the kind, ebx the slot, ecx 1)
    int SalePrice(int member, int kind, int slot);

    /// <summary>The character sheet's trait tests (<c>HasTrait_</c>, <c>OKHasTrait_</c>).</summary>
    // new: the one service in place of the per-caller HasTrait_ and OKHasTrait_ seams
    Characters.ITraitQueries Traits { get; }

    /// <summary>An act is queued on the NPC's record.</summary>
    // orig: SetNPCAct_ (npc.c); C# (KillBookkeeping.NpcReacts)
    void NpcReacts(int npc, int by, int act, int argument);

    /// <summary>A member's gold changes by an amount (signed).</summary>
    // orig: NetMsg_PCGOLD_ (network.c) seam; the network, and the gold for a local member (it reads eax and edx only)
    void Gold(int member, int amount);

    /// <summary>One item of a kind is given to a member.</summary>
    // orig: NetMsg_GIVEITEMTOPC_ (network.c) seam; the network, and GiveItemToPC_ for a local member (ebx 1, ecx 0 as the buy leaves them)
    void GiveItem(int member, int kind);

    /// <summary>A member's item in a pack slot goes.</summary>
    // orig: NetMsg_ZEROINVITEM_ (network.c); single player: ProcMsgZEROINVITEM_, C# (Inventory)
    void RemoveItem(int member, int slot);

    /// <summary>A stock entry of the NPC (-1: its purse) is sent to the other players, with the entry's kind and price.</summary>
    // orig: NetMsg_NPCINV_ (network.c) seam: the network
    void TellStock(int npc, int entry, int kind, int price);

    /// <summary>A member's attitude to an NPC is sent to the other players.</summary>
    // orig: NetMsg_NPCREGS_ (network.c) seam: the network
    void TellRegisters(int npcNumber, int member);

    /// <summary>The member says it cannot pay.</summary>
    // orig: NetMsg_PCTALK_ (network.c) seam: speech (cry 0x20, an empty text)
    void CannotPay(int member);

    /// <summary>A line in the message window: the member, the item's kind and the price.</summary>
    // orig: sprintf_, MyName_, ItemName_, CombatMessage_ (combat.c) seam: messages
    void Line(TradeLine line, int member, int kind, int price);
}
