namespace WW.Core.RuleSets;

/// <summary>
/// Where a Call of Home took the party from, for the Fixed rules' return trip (76): the level (<c>gSpokeNumber</c> then) and the place of the member the spell
/// was cast on (its <c>gPortalHome</c>) with its facing. Casting Call of Home in town takes the party back there, once; the next Call of Home replaces it.
/// </summary>
/// <param name="Spoke">The level the party was called home from.</param>
/// <param name="Place">The place and facing the party comes back to.</param>
// new: not in the original, whose gPortalHome and gPortalHRet nothing reads (planned.md, "Call of Home remembers where you were"); kept in GameExtras
public sealed record HomeReturn(int Spoke, Screens.EntryPlace Place);
