using WW.Core.Text;

namespace WW.Core.Composition;

// new: WalkWorld's wiring of the game's own line texts, the shop mode and the party's order
public sealed partial class WalkWorld
{
    // the item rules' lines take their texts from the game's strings (GameLines)
    private void WireItemTexts(StartingTexts? names)
    {
        if (Messages is not { } messages || names is null)
        {
            return;
        }
        Items.Show = messages.StandIn;
        Items.Name = messages.Text.MyName;
        Items.KindName = kind => kind > 0 && kind < names.KindNames.Count ? names.KindNames[kind] : $"item {kind}";
        Items.TrapText = messages.Say.Trap;
        messages.Say.BoxName = Items.BoxName;
        Items.RateText = messages.Say.Rate;
        Items.GiveText = messages.Say.Give;
        Items.ReceiptText = messages.Say.Receipt;
        Items.AwardText = messages.Say.Award;
        ItemUseLines.Show = line => messages.Send([line]);
        ItemUseLines.CurseText = (line, member, value) => messages.Say.Curse(line, member, value, WornName(member, value));
    }

    // a worn item's name as the member sees it, for the curses' lines (an ability's or a count's line passes no slot: empty)
    // orig: InvName_ (pccreate.c); C# (ItemNames.OfInstance)
    private string WornName(int member, int slot)
    {
        if (Inventory.Members[member] is not { } pc || slot < 0 || slot >= pc.Items.Length || pc.Items[slot] is not { Id: > 0 } item || item.Id >= Inventory.Kinds.Count)
        {
            return "";
        }
        return System.Text.Encoding.Latin1.GetString(WW.Core.Items.ItemNames.Text(WW.Core.Items.ItemNames.OfInstance(item), Inventory.Kinds[item.Id], item));
    }

    // a trade's lines and the shop mode it opens
    // orig: ProcMsgNPCTRADE_ (network.c), InitShopOption_ (d6spoke.c)
    // for an NPC with a record the member's ready mode is the shop mode (data: the NPC)
    // and the members' own lines, the gift to an NPC and the deal's animation (the item rules, the inventory and the NPCs' trade)
    private void WireTrade(WalkNpcSeams npcSeams)
    {
        (Inventory.MemberTalk, Items.MemberTalk, Npcs.TradeSeams.MemberTalk) = (MemberTalk, MemberTalk, MemberTalk);
        (Items.NpcGift, Npcs.Animations) = (Npcs.Give, Items.Animations);
        npcSeams.TradeOpened = (member, npc) =>
        {
            if (_roster[npc].Mind is not null)
            {
                Controls.SetReadyMode(member, Screens.ModeBalls.ShopMode, npc, 1);
                Npcs.TradeListFor(member).Open(member, npc);
            }
        };
        if (Messages is not null && _start.Texts is { } names)
        {
            Npcs.TradeSeams.TradeText = (line, member, kind, price) =>
                Messages.Say.Trade(line, member, (uint)kind < names.KindUnknownNames.Count ? names.KindUnknownNames[kind] : string.Empty, price);
        }
    }

    /// <summary>A member's portrait was dropped on another place: every copy of the party's order the world holds changes the same way.</summary>
    // orig: DragPC_ (d6spoke.c): gPartyI; events read the object world's order directly
    public void ReorderParty(int from, int to)
    {
        foreach (var order in new[] { World.Party, Npcs.Npc.PartyOrder })
        {
            if (from < order.Count && to < order.Count)
            {
                Screens.PartyDrag.Reorder(order, from, to);
            }
        }
    }

    /// <summary>The level starts turn-based as the original's single play starts each level, the fight's copy of the multiplier with it.</summary>
    // orig: InitSpoke_ (d6spoke.c); C# (GameTime.StartTurnBased)
    public void StartTurnBased()
    {
        Time.StartTurnBased();
        Fight.Rules.PhaseMultiplier = Time.PhaseMultiplier;
    }

    /// <summary>The fight's clock switched between turn-based (each level starts so in single play) and real time, as the <c>t</c> key does.</summary>
    // orig: Cmd_TogglePhaseClock_ (cmd.c); C# (GameTime.TogglePhaseClock), the fight's copy of the multiplier set with it
    // C: the caller's test of gMultiPlayer: the key does nothing in a network game (real time only)
    public void TogglePhaseClock()
    {
        if (_net.MultiPlayer)
        {
            return;
        }
        Time.TogglePhaseClock();
        Fight.Rules.PhaseMultiplier = Time.PhaseMultiplier;
        // orig: Cmd_TogglePhaseClock_ (cmd.c): QueueCombatMsg_ of the new mode's line
        Messages?.Send([Messages.Say.PhaseClock(Time.TurnBased)]);
    }
}
