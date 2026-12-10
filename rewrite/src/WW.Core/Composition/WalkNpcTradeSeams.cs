using WW.Core.Characters;
using WW.Core.Items;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to what an NPC's trade reaches outside its rules: gold, items given and taken through the party's inventory
/// (single play applies the network's sends here), the member's traits, the act the NPC's script reacts to, and the trade's lines; the town's price (screens
/// 6: <see cref="ShopPrices"/>).
/// </summary>
// new: the composition of INpcTradeSeams over the walk
public sealed class WalkNpcTradeSeams(WalkNpcTalk talk, WalkInventory inventory, Party party) : INpcTradeSeams
{
    /// <summary>An act queued on the NPC's record (<c>SetNPCAct_</c>'s C#: KillBookkeeping.NpcReacts), set by the walk.</summary>
    public Action<int, int, int, int>? React { get; set; }

    /// <summary>Where the trade's lines go (the dialog window), or null.</summary>
    public Action<string>? Show { get; set; }

    /// <inheritdoc/>
    // orig: GetSaleItemPrice_ (townsmit.c) with ecx 1 (a sale); C# ShopPrices
    public int SalePrice(int member, int kind, int slot) =>
        (uint)member < (uint)inventory.Members.Count && inventory.Members[member] is { } pc
            ? new ShopPrices(inventory.Kinds) { GameRules = inventory.Inventory.GameRules }.Price(pc, kind, slot, PriceFor.Sale) : 0;

    /// <inheritdoc/>
    /// <remarks>None until the walk gives the character sheet.</remarks>
    public ITraitQueries Traits { get; set; } = NoTraits.Instance;

    /// <inheritdoc/>
    // orig: SetNPCAct_ (npc.c); C# (KillBookkeeping.NpcReacts)
    public void NpcReacts(int npc, int by, int act, int argument) => React?.Invoke(npc, by, act, argument);

    /// <inheritdoc/>
    // orig: NetMsg_PCGOLD_ (network.c); single play: ProcMsgPCGOLD_, C# (Inventory.ChangeGold)
    public void Gold(int member, int amount) => inventory.Inventory.ChangeGold(member, amount);

    /// <inheritdoc/>
    // orig: NetMsg_GIVEITEMTOPC_ (network.c); single play: GiveItemToPC_'s C# (Inventory.Give, as found)
    // orig: ProcMsgGIVEITEMTOPC_ (network.c); as the original behaves: with no instance (ecx 0) it passes mode 0 (its ecx) to GiveItemToPC_
    // ebx (3, or 1 from the buy) is the message's reason, not the mode: the item's condition and charges are rolled and it is identified only when its kind is known at once
    public void GiveItem(int member, int kind)
    {
        if (party[member] is { } m)
        {
            inventory.Inventory.Give(m, member, kind, ItemSource.Found, null, out _);
        }
    }

    /// <inheritdoc/>
    // orig: NetMsg_ZEROINVITEM_ (network.c); single play: ProcMsgZEROINVITEM_, C# (Inventory.Remove)
    public void RemoveItem(int member, int slot) => inventory.Inventory.Remove(member, slot);

    /// <inheritdoc/>
    /// <remarks>Single play: nobody to tell.</remarks>
    public void TellStock(int npc, int entry, int kind, int price)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Single play: nobody to tell.</remarks>
    public void TellRegisters(int npcNumber, int member)
    {
    }

    /// <summary>A member's own numbered line, with a text for its '$' (empty none), to the dialog window (<see cref="WalkWorld.MemberTalk"/>), set by the walk.</summary>
    public Action<int, int, string>? MemberTalk { get; set; }

    /// <inheritdoc/>
    // orig: NetMsg_PCTALK_ (network.c) with 0x20 and an empty text; C# (WalkWorld.MemberTalk)
    public void CannotPay(int member) => MemberTalk?.Invoke(member, CannotPayLine, "");

    private const int CannotPayLine = 0x20;

    /// <summary>The trade lines' texts (the game's strings), or null where the texts are not loaded.</summary>
    public Func<TradeLine, int, int, int, string>? TradeText { get; set; }

    /// <inheritdoc/>
    // orig: NPCBuyItem_, NPCSellItem_ (npc.c): sprintf_ of combatstr, CombatMessage_ (GameLines.Trade)
    public void Line(TradeLine line, int member, int kind, int price) => Line(TradeText?.Invoke(line, member, kind, price) ?? string.Empty);

    private void Line(string line)
    {
        talk.Lines.Add(line);
        Show?.Invoke(line);
    }
}
