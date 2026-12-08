using WW.Core.Characters;

namespace WW.Core.Scripts;

/// <summary>
/// What the guildmasters' machine calls and does not own: the talk on the screen (messages, replies, the journal), the members' items, gold, traits, spells and
/// levels (C# in Items and Characters, or not yet ported), the town's shop stock, and leaving the building. Each call stands where the original makes it.
/// </summary>
// new: the boundary of GMExecuteCode_, GMEvalExpr_ and GMCodeLoop_ (guild.c)
public interface IGuildScriptSeams
{
    /// <summary>The guildmaster says string <paramref name="text"/>; with <paramref name="replies"/> above 0 it offers that many answers (the first answer's
    /// string is <paramref name="firstAnswer"/>), and a chosen answer comes back as a reply event resuming at <paramref name="resume"/>.</summary>
    // orig: GMResponseMsg_ (guild.c) seam: the talk's text ($N, keywords, @) and the message queue (presentation)
    void Say(int text, int resume, int replies, int firstAnswer);

    /// <summary>The chosen answer is echoed on the screen.</summary>
    // orig: GMPCReplyMsg_ (guild.c) seam: presentation
    void EchoReply(int member, int answer);

    /// <summary>The guild's queued messages are dropped and the reply mode ends.</summary>
    // orig: GMPurgeMsgQueue_ (guild.c) seam: the message queue (presentation)
    void PurgeMessages();

    /// <summary>A member's waiting runs are dropped (an event of type 0: a member leaves; never sent by the shipped game).</summary>
    // orig: PurgeGMLocQ_ (guild.c) seam: dead in the shipped game
    void PurgeWaits(int gm, int member);

    /// <summary>A member's typed talk is answered (an event of type 4; never sent by the shipped game).</summary>
    // orig: ProcessGMTalk_ (guild.c) seam: dead in the shipped game
    void Talk(int eventIndex);

    /// <summary>Whether the member's typed talk matches keyword string <paramref name="text"/> (and, if so, it is answered).</summary>
    // orig: GMExecuteCode_ (guild.c); IFKEY's match with GMFindKey_ and GMTalkFromPC_, seam: the talk (dead in the shipped game)
    bool KeyMatches(int text);

    /// <summary>A journal entry for the member, under the guildmaster's key, with string <paramref name="text"/>.</summary>
    // orig: PCJournalEntry_ (jentry.c) seam: the journal
    void Journal(int member, int key, int text);

    /// <summary>The line that says the member gained experience.</summary>
    // orig: QueueCombatMsg_ (textmsg.c) seam: presentation (the text from the format)
    void ExperienceLine(int member, int amount);

    /// <summary>The party leaves the building (<c>_gGameState = 2</c>); the script runs on.</summary>
    // orig: GMExecuteCode_ (guild.c); EXIT's write of _gGameState, seam: the town screens
    void LeaveBuilding();

    /// <summary>A shop's stock of an item grows by one (or the item is added with one).</summary>
    // orig: GMExecuteCode_ (guild.c); ADDSHOPITEM's search of _gSmitInfo, seam: the town's shops (out of scope)
    void AddShopItem(int shop, int item);

    /// <summary>An item is given to a member.</summary>
    // orig: GiveItemToPC_ (townsmit.c) seam; C#: Items
    void GiveItem(PartyMember member, int item);

    /// <summary>An item is taken from a member.</summary>
    // orig: TakeItemFromPC_ (townsmit.c) seam; C#: Items
    void TakeItem(PartyMember member, int item);

    /// <summary>A number of units of an item is taken from a member.</summary>
    // orig: TakeQTYFromPC_ (townsmit.c) seam; C#: ItemQuantities
    void TakeQuantity(PartyMember member, int item, int count);

    /// <summary>Gold is given to a member.</summary>
    // orig: GivePCGold_ (townsmit.c) seam; C#: Items
    void GiveGold(PartyMember member, int gold);

    /// <summary>Gold is taken from a member.</summary>
    // orig: TakePCGold_ (townsmit.c) seam; C#: Items
    void TakeGold(PartyMember member, int gold);

    /// <summary>The slot of an item a member carries, below 0 none.</summary>
    // orig: PCHaveItem_ (townsmit.c) seam; C#: Items
    int ItemSlot(PartyMember member, int item);

    /// <summary>How many units of an item a member carries.</summary>
    // orig: PCHaveQTY_ (townsmit.c) seam; C#: ItemQuantities
    int Quantity(PartyMember member, int item);

    /// <summary>Whether a member has a trait.</summary>
    // orig: HasPCTrait_ (pcskill.c) seam; C#: PartyMember.HasTrait
    bool HasTrait(PartyMember member, int trait);

    /// <summary>A member gains a trait.</summary>
    // orig: GivePCTrait_ (pcskill.c) seam: not ported
    void GiveTrait(PartyMember member, int trait);

    /// <summary>A member loses a trait.</summary>
    // orig: TakePCTrait_ (pcskill.c) seam; C#: Levels
    void TakeTrait(PartyMember member, int trait);

    /// <summary>Whether a member knows a spell.</summary>
    // orig: HasSpell_ (pccreate.c) seam; C#: Levels
    bool HasSpell(PartyMember member, int spell);

    /// <summary>A member learns a spell.</summary>
    // orig: LearnSpell_ (pccreate.c) seam; C#: ItemUse
    void LearnSpell(PartyMember member, int spell);

    /// <summary>A member forgets a spell.</summary>
    // orig: ForgetSpell_ (pccreate.c) seam; C#: Levels
    void ForgetSpell(PartyMember member, int spell);

    /// <summary>A member's level in a skill.</summary>
    // orig: XSkillLevel_ (pccreate.c) seam; C#: PartyMember.SkillLevel
    int SkillLevel(PartyMember member, int skill);

    /// <summary>The trait a member's role brings, -1 none.</summary>
    // orig: GetPCRoleTrait_ (pccreate.c) seam; C#: Levels
    int RoleTrait(PartyMember member);

    /// <summary>A member's level and next level's experience are worked out again.</summary>
    // orig: CurrentPCLevel_ (pccreate.c) seam; C#: Levels
    void Relevel(PartyMember member);

    /// <summary>A member drops the items its new role may not use.</summary>
    // orig: RemoveAllRestrictedItems_ (townsmit.c) seam; C# RestrictedItems
    void DropRestricted(PartyMember member, int slot);
}
