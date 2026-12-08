namespace WW.Core.Fight;

/// <summary>
/// The fight's log: where the fight, the deeds and the spells hand the lines they report. One service for every rule that reports; a rule's seam
/// interface hands it out as its <c>Log</c>. The walk's turns each line into the game's message text and queues it for the dialog window, as the original's
/// <c>sprintf_</c> and <c>NetMsg_COMBMSG_</c> pairs do at each site.
/// </summary>
// new: one face of NetMsg_COMBMSG_ (network.c), in place of the per-caller report seams of IFightSeams, IFightDeedSeams, ISpellEffectSeams and ISpellLineSeams
public interface ICombatLog
{
    /// <summary>A line of the fight's rules (an attack, a death, an effect, poison, drowning).</summary>
    // orig: NetMsg_COMBMSG_ (network.c); the line's text (MyName_, ItemName_, AttackString_, sprintf_) is presentation's
    void Report(in FightReport report);

    /// <summary>A line of theft or hiding.</summary>
    // orig: NetMsg_COMBMSG_ (network.c); the line's text (MyName_, sprintf_) is presentation's
    void Report(in DeedReport report);

    /// <summary>A line of a spell reaching its target; it waits until the spell's lines are shown.</summary>
    // orig: NetMsg_COMBMSG_ (network.c); the line's text (MyName_, sprintf_) is presentation's
    void Report(in SpellReport report);

    /// <summary>The use of an item's line: the item, its slot (a member's), and how the use ended.</summary>
    // orig: NetMsg_COMBMSG_ (network.c); the text (ItemName_, MyName_, sprintf_, strcat) is presentation's
    void UseReport(int mon, int item, int slot, UseLine line);

    /// <summary>A special deed's line.</summary>
    // orig: NetMsg_COMBMSG_ (network.c)
    void SpecialDeedReport(int mon, int deed, SpecialDeedLine line);

    /// <summary>A smash's line.</summary>
    // orig: NetMsg_COMBMSG_ (network.c)
    void SmashReport(int attacker, int slot);

    /// <summary>A spell's casting line; <paramref name="spell"/> is the caster's current spell (a row of the spell table, or a creature spell of 1000 and up).</summary>
    // orig: NetMsg_COMBMSG_ (network.c); the text (MyName_, the spell's name, sprintf_, strcat) is FightText.Cast's
    void CastReport(int mon, int target, CastLine line, int spell);

    /// <summary>The spell's waiting lines are shown now (SpellCollide_'s end).</summary>
    // orig: OutputRDMsg_ (combat.c)
    void ShowMessages();
}
