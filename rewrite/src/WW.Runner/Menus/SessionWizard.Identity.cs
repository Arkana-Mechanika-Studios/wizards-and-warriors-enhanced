namespace WW.Runner.Menus;

// new: Only an explicit Lost key selection asks for the private code. Keep it out of
// the remembered names, room password, wizard choice, frames and session log.
public sealed partial class SessionWizard
{
    private bool _recovering;
    private WizardChoice? _keyChoice;
    private string? _code;

    private bool CanRecover => Page switch
    {
        WizardPage.Campaigns => _selected > 0 && _selected <= Math.Min(CampaignsPerPage, _available.Count - _first),
        WizardPage.Sessions => Chosen?.Campaign is { Import: false, Generation: > 0 },
        _ => false,
    };

    private string RecoveryHelp()
    {
        var world = _keyChoice!.Campaign?.Id ?? _keyChoice.Session!.Campaign!.Id;
        return _words.Of(_keyChoice.Host ? "mp.key.host" : "mp.key.guest", world.ToString("N")[..8]);
    }

    private void SubmitRecovery()
    {
        if (_keyChoice is null) return;
        var code = _box.Replace("-", "").Replace(" ", "");
        _box = "";
        if (code.Length != 32 || !code.All(char.IsAsciiHexDigit))
        {
            Warn([_words["mp.key.invalid"]]);
            return;
        }
        var choice = _keyChoice;
        CancelRecovery();
        _code = code;
        Finish(choice);
    }

    private void CancelRecovery()
    {
        _recovering = false;
        _keyChoice = null;
        _code = null;
        if (Page == WizardPage.RecoveryCode) _box = "";
    }

    /// <summary>Hand the code to the local sign-in process once and release it.</summary>
    public string? TakeRecoveryCode()
    {
        var code = _code;
        _code = null;
        return code;
    }
}
