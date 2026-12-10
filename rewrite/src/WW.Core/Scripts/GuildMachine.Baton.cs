namespace WW.Core.Scripts;

/// <summary>TAKEITEM and the Samurai Baton, by the rules the game plays with.</summary>
// orig: GMExecuteCode_ (guild.c); TAKEITEM
public sealed partial class GuildMachine
{
    private const int SamuraiBaton = 248;

    /// <summary>The rules the game plays with (Classic when none is given): TAKEITEM asks the Samurai Baton's switch (Q12, on in both presets).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    // the Samurai Baton (248) stays with the member the Samurai promotion is given to: GM 6 and GM 13 take it (TAKEITEM 248 before SETROLE 6), and treasure
    // record 77 is its only source, so the original lets one Samurai per game finish the role's quest (switch Q12, data-protecting: given back after the
    // promotion, which is the same as never taken: no other script takes it)
    // orig: GMExecuteCode_ (guild.c); L_0054CC5C TAKEITEM item: TakeItemFromPC_; new: kind 248 is kept by switch Q12
    private void TakeUnlessTheBaton(int item)
    {
        if (item == SamuraiBaton && GameRules.IsOn(RuleSets.RuleSwitches.SamuraiBatonReturned))
        {
            return;
        }
        _seams.TakeItem(Talked, item);
    }
}
