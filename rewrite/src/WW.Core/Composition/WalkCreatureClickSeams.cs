using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Frame;
using WW.Core.Items;
using WW.Core.PartyMovement;
using WW.Core.Sound;

namespace WW.Core.Composition;

/// <summary>The walk's parts a member's click on a creature reaches beyond the clicks' own: the safe mode, the NPCs, the spells, the pointer and the sound.</summary>
/// <param name="Controls">The members' ready modes, data, targets and special operations (<c>gPCReadyMode</c> and the rest).</param>
/// <param name="SafeMode"><c>gSafeMode</c>, as the spells' globals hold it.</param>
/// <param name="MindBits">The NPC numbers' 32 bits (<c>gNpcMBits</c>): bit 31 once the party has turned on the NPC.</param>
/// <param name="Npcs">The NPCs' talk: the replies owed and the members' words.</param>
/// <param name="Lexicon">The members' words picked or typed.</param>
/// <param name="Spells">The spells' rules (<c>GoodBadMagic_</c>, <c>ItemSpell_</c>).</param>
/// <param name="Simulation">The frame's pointer target (<c>gTargetId</c>).</param>
/// <param name="Sounds">The world's sound cues, null silent.</param>
// new: the globals and callees of ProcessAction_ (d6spoke.c) as the walk holds them
public sealed record ClickWorld(PartyControls Controls, Func<int> SafeMode, uint[] MindBits, WalkNpcTalk Npcs, Screens.MemberLexicon Lexicon, SpellRules Spells,
    Simulation Simulation, Func<SoundCues?> Sounds)
{
    /// <summary>A member's own numbered line with a text for its '$' (<see cref="WalkWorld.MemberTalk"/>); null says nothing.</summary>
    public Action<int, int, string>? MemberTalk { get; init; }

    /// <summary>A creature's name as the lines write it (<c>MyName_</c>); null none.</summary>
    public Func<int, string>? Name { get; init; }
}

/// <summary>
/// The walk's answers to a member's click on a creature (<see cref="CreatureClick"/>): each callee with C# of its own is answered by it (the orders, the deeds'
/// messages, the spell order, the talk, the replies, the shop mode's trade, the pointer); the record bytes it sends (pc +0x275D, +0x2760) are the member's own.
/// </summary>
// orig: ProcessAction_ (d6spoke.c); its creature half's callees, where the walk answers them
public sealed class WalkCreatureClickSeams(PartyMotion motion, Party party, CreatureDecisions decisions, PartyOrders orders, SpellOrder spells, DeedRequests deeds,
    ClickWorld world) : ICreatureClickSeams
{
    private const uint TurnedOnBit = 0x80000000;
    private const int NoItem = -1, NoShopItem = -1;

    /// <inheritdoc/>
    public int ReadyMode(int member) => world.Controls.Modes[member];

    /// <inheritdoc/>
    public int ReadyTarget(int member) => world.Controls.Targets[member];

    /// <inheritdoc/>
    public int ReadyData(int member) => world.Controls.Data[member];

    /// <inheritdoc/>
    public int SpecialMode(int member) => world.Controls.SpecialOperations[member];

    /// <inheritdoc/>
    public int SafeMode => world.SafeMode();

    /// <inheritdoc/>
    public bool SafeModeOverride => world.Controls.SafeModeOverride;

    /// <inheritdoc/>
    public bool TurnedOn(int npcKind) => npcKind > 0 && npcKind < world.MindBits.Length && (world.MindBits[npcKind] & TurnedOnBit) != 0;

    /// <inheritdoc/>
    public void TurnOn(int npcKind)
    {
        if (npcKind > 0 && npcKind < world.MindBits.Length)
        {
            world.MindBits[npcKind] |= TurnedOnBit;
        }
    }

    /// <inheritdoc/>
    public (int Kind, int SpellWord) ItemInSlot(int member, int slot) => party[member]?.ItemAt(slot) is { } item ? (item.Id, item.Spell) : (0, 0);

    /// <inheritdoc/>
    public bool Speaks(int member) => (party[member]?.WisdomTest ?? 0) != 0;

    /// <inheritdoc/>
    public (bool Waiting, int Npc) Reply(int member) => world.Npcs.Messages.Replies[member] is var r ? (r.Waiting != 0, r.Npc) : default;

    /// <inheritdoc/>
    public bool WorksOnTheDead(int spell) => world.Spells.WorksOnTheDead(spell);

    /// <inheritdoc/>
    // orig: _gShopItemList, _gShopItemIDX (d6spoke.c)
    public int PickedShopItem => world.Npcs.TradeList.Picked;

    /// <inheritdoc/>
    // the member record's +0x2761: the shop mode's list (0 buy, 1 sell)
    public int TradeByte(int member) => world.Npcs.TradeList.ListKind(member);

    /// <inheritdoc/>
    // orig: GoodBadMagic_ (combat.c); C# (SpellRules.GoodBadMagic)
    public int SpellClass(int spell) => world.Spells.GoodBadMagic(spell);

    /// <inheritdoc/>
    public IItemSpellIndex ItemSpells => world.Spells;

    /// <inheritdoc/>
    // orig: ClearTarget_ (d6spoke.c); C# (Simulation.ClearTarget)
    public void ClearTarget() => world.Simulation.ClearTarget();

    /// <inheritdoc/>
    // orig: PCOrdersMOUNT_ (pcorders.c); C# (PartyOrders.GiveMount)
    public void OrderMount(int member, uint target) => orders.GiveMount(member, target);

    /// <inheritdoc/>
    // orig: PCTalkX_ (pctalk.c) with 0x1F and MyName_ of the creature; C# (WalkWorld.MemberTalk)
    public void SayCannot(int member, int creature) => world.MemberTalk?.Invoke(member, CannotLine, world.Name?.Invoke(creature) ?? "");

    private const int CannotLine = 0x1F;

    /// <inheritdoc/>
    public void Refuse() => world.Sounds()?.Play(InterfaceSounds.Refuse);

    /// <inheritdoc/>
    // orig: AbortReply_ (npc.c); C# (NpcMessages.AbortReply)
    public void AbortReply(int member) => world.Npcs.Messages.AbortReply(member);

    /// <inheritdoc/>
    // orig: Monster_SetTarget_ (monster.c); C# (CreatureDecisions.SetTarget)
    public void SetTarget(int member, int target) => decisions.SetTarget(member, target, 0);

    /// <inheritdoc/>
    // orig: NetMsg_SPELL_, ProcMsgSPELL_ (network.c); C# (SpellOrder.Give)
    public void Cast(int member, int target, int spell) => spells.Give(member, target, spell, party[member]?.SpellDeedFlags ?? 0);

    /// <inheritdoc/>
    public void UseItem(int member, int target, int slot) => deeds.UseItem(member, target, slot);

    /// <inheritdoc/>
    public void Fight(int member, int target) => deeds.Fight(member, target, party[member]?.DeedFlags ?? 0);

    /// <inheritdoc/>
    // orig: PCOrdersLATCHBODY_ (pcorders.c); C# (PartyOrders.GiveLatchBody)
    public void OrderLatchBody(int member, uint target) => orders.GiveLatchBody(member, target);

    /// <inheritdoc/>
    // orig: PCOrdersGIVE_ (pcorders.c); C# (PartyOrders.GiveItem)
    public void OrderGive(int member, uint target, int slot) => orders.GiveItem(member, target, slot);

    /// <inheritdoc/>
    // orig: SendTalk_ (d6spoke.c); C# (WalkNpcTalk.SendTalk, the NPC named)
    public void Talk(int member, int target) => world.Npcs.SendTalk(member, world.Lexicon, target);

    /// <inheritdoc/>
    public void Steal(int member, int target) => deeds.Steal(member, target);

    /// <inheritdoc/>
    // orig: NetMsg_NPCBUYSELL_ (network.c), OpBuySellItem_ (combat.c)
    // NPCBuyItem_ buys the stock entry, NPCSellItem_ sells the pack slot
    public void Trade(int member, int npc, int tradeByte, int item) => world.Npcs.TradeEntry(member, npc, tradeByte, item);

    /// <inheritdoc/>
    public void Special(int member, int target, int kind) => deeds.Special(member, target, kind, party[member]?.SpecialDeedFlags ?? 0);

    /// <inheritdoc/>
    public void Bite(int member, int target) => deeds.Bite(member, target, party[member]?.SpecialDeedFlags ?? 0);

    /// <inheritdoc/>
    public void Hide(int member) => deeds.Hide(member);

    /// <inheritdoc/>
    /// <remarks>The ball's glow and the pointer are the interface's drawing, which reads the ready mode.</remarks>
    // orig: ProcessAction_ (d6spoke.c);: gPCReadyData -1, SetPCReadyMode_ (21, 0, 1), gPartyU and gLexiClear 1
    public void ReadyWeapon(int member)
    {
        world.Controls.Data[member] = NoItem;
        world.Controls.SetReadyMode(member, PartyControls.FightMode, 0, 1);
        motion.PanelDirty[member] = true;
        world.Controls.PanelClear = 1;
    }
}
