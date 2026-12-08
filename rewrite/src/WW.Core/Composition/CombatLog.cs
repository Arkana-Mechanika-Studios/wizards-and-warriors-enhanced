using WW.Core.Fight;

namespace WW.Core.Composition;

/// <summary>
/// The walk's fight log: every line goes to the game's messages (<see cref="WalkMessages"/>), or nowhere where the game's texts are missing; the fight's last
/// 64 lines are kept for the walk's tests and its summary.
/// </summary>
// new: the walk's one ICombatLog, handed to every rule's seams
public sealed class CombatLog(ICombatLog? messages) : ICombatLog
{
    private const int MostReports = 64;

    private readonly Queue<FightReport> _reports = new();

    /// <summary>The fight's last lines (at most 64), oldest first: who struck whom, deaths.</summary>
    public IReadOnlyCollection<FightReport> Reports => _reports;

    /// <inheritdoc/>
    public void Report(in FightReport report)
    {
        messages?.Report(report);
        if (_reports.Count == MostReports)
        {
            _reports.Dequeue();
        }
        _reports.Enqueue(report);
    }

    /// <inheritdoc/>
    public void Report(in DeedReport report) => messages?.Report(report);

    /// <inheritdoc/>
    public void Report(in SpellReport report) => messages?.Report(report);

    /// <inheritdoc/>
    public void UseReport(int mon, int item, int slot, UseLine line) => messages?.UseReport(mon, item, slot, line);

    /// <inheritdoc/>
    public void SpecialDeedReport(int mon, int deed, SpecialDeedLine line) => messages?.SpecialDeedReport(mon, deed, line);

    /// <inheritdoc/>
    public void SmashReport(int attacker, int slot) => messages?.SmashReport(attacker, slot);

    /// <inheritdoc/>
    public void CastReport(int mon, int target, CastLine line, int spell) => messages?.CastReport(mon, target, line, spell);

    /// <inheritdoc/>
    public void ShowMessages() => messages?.ShowMessages();
}
