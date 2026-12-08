using WW.Core.Characters;
using WW.Core.Items;

namespace WW.Core.Composition;

/// <summary>
/// What the item use rules (<see cref="ItemUse"/>) hand on in the walk (the mode balls' use list and the sheet's use of an item): the sheet's redraws and
/// the box's notices are the screen's, the curse lines go to <see cref="Lines"/>, a kill by a curse to the fight's damage (kept as a line here). Each answer is labelled.
/// </summary>
// new: the walk's answers to IItemUseSeams and IItemNoticeSeams
public sealed class WalkItemUse(CharacterSheet sheet) : IItemUseSeams, IItemNoticeSeams
{
    /// <summary>The lines the rules asked for (the kind taught, a curse's line, a notice), for the sheet's text and the tests.</summary>
    public List<string> Lines { get; } = [];

    /// <inheritdoc/>
    public void Taught(int kind, Teaching how) => Lines.Add($"taught {kind}");

    /// <inheritdoc/>
    /// <remarks>The screen redraws from the record: nothing to do.</remarks>
    public void RedrawWornSlot(PartyMember member, int slot)
    {
    }

    /// <summary>A curse's line as the game writes it (the line, the member, its value), set by the walk; null keeps a note only.</summary>
    public Func<CurseLine, int, int, string>? CurseText { get; set; }

    /// <summary>The dialog window's queue for a line (the fight's lines' way), set by the walk.</summary>
    public Action<string>? Show { get; set; }

    /// <inheritdoc/>
    /// <remarks>The line goes to the dialog window as the fight's lines do (<c>CombatMessage_(0, text, 1000, 15)</c>).</remarks>
    public void CurseLine(int member, CurseLine line, int value)
    {
        Lines.Add($"curse {member} {line}");
        if (CurseText?.Invoke(line, member, value) is { Length: > 0 } text)
        {
            Show?.Invoke(text);
        }
    }

    /// <summary>The fight's damage with no attacker, sound or kind (<c>DamageMonster_</c>), set by the walk; null notes the kill only.</summary>
    public Action<int, int>? Hurt { get; set; }

    /// <inheritdoc/>
    // orig: CheckPCItemCurses_ (d6spoke.c): DamageMonster_(member, 1000, -1, buffer, -1, -1); C# (Damage.Hurt)
    public void CurseKills(int member)
    {
        Lines.Add($"curse kills {member}");
        Hurt?.Invoke(member, CurseDamage);
    }

    private const int CurseDamage = 1000;

    /// <inheritdoc/>
    /// <remarks>Single play: no network.</remarks>
    public void TellSheet(int member)
    {
    }

    /// <inheritdoc/>
    // orig: CheckPCItemCurses_ (d6spoke.c): the creature's word at +0x1CC plus two a score
    public void CopyAbilityToCreature(int member, int ability, short score) 
    {
        if (Creatures?.Invoke(member) is { } creature)
        {
            WW.Core.Creatures.CreatureScores.Set(creature, ability, score);
        }
    }

    /// <summary>The creature of a member (its scores), set by the walk; null copies nothing.</summary>
    public Func<int, Physics.Creature>? Creatures { get; set; }

    /// <inheritdoc/>
    public ITraitQueries Traits => sheet;

    /// <inheritdoc/>
    public void Notice(ItemNotice notice) => Lines.Add($"notice {notice}");
}
