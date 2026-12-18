using System.Globalization;

namespace WW.Runner.Menus;

// new: Campaigns have their own selector. The default adventure stays the ordinary session.
public sealed partial class SessionWizard
{
    private const int CampaignsPerPage = 4;
    private CampaignInfo? _campaign;
    private IReadOnlyList<CampaignInfo> _available = [];
    private int _first;

    /// <summary>Read the local list only when the host opens the campaign picker.</summary>
    public Func<IReadOnlyList<CampaignInfo>>? Campaigns { get; init; }

    private void ChooseAdventure()
    {
        _adventure = null;
        _campaign = null;
        if (_selected == 0) Go(WizardPage.HostPassword);
        else if (_selected == ContinueRow && _saves.Count > 0) Go(WizardPage.Saves);
        else if (Campaigns is not null)
        {
            _available = Campaigns();
            _first = 0;
            Go(WizardPage.Campaigns);
        }
    }

    private void ChooseCampaign()
    {
        if (_selected == 0) _campaign = CampaignInfo.New(Typed.Session);
        else if (_selected <= Math.Min(CampaignsPerPage, _available.Count - _first)) _campaign = _available[_first + _selected - 1];
        else
        {
            _first += CampaignsPerPage;
            if (_first >= _available.Count) _first = 0;
            _selected = 0;
            return;
        }
        Go(WizardPage.HostPassword);
    }

    private List<(string, string)> CampaignEntries()
    {
        var entries = new List<(string, string)> { (_words["mp.campaign.new"], _words["mp.campaign.import"]) };
        foreach (var save in _available.Skip(_first).Take(CampaignsPerPage))
        {
            var label = _words.Of(save.Recovery ? "mp.campaign.backup" : "mp.campaign.resume",
                save.Generation.ToString(CultureInfo.InvariantCulture), save.Name);
            var utc = save.SavedUtc.ToString("u", CultureInfo.InvariantCulture);
            var kind = save.Level is not null ? "mp.campaign.levelDate" : save.Automatic ? "mp.campaign.autoDate" : "mp.campaign.manualDate";
            var date = _words.Of(kind, utc);
            var players = save.Players.Select((name, seat) => save.AtInn(seat) ? _words.Of("mp.campaign.resting", name) : name);
            entries.Add((RowLabel(label), date + "\n" + string.Join(", ", players)));
        }
        if (_available.Count > CampaignsPerPage)
        {
            entries.Add((_words["mp.campaign.more"], _words["mp.campaign.help"]));
        }
        return entries;
    }

    // The wizard has a narrow column. Keep the checkpoint number and the distinguishing
    // end of long session names. The selection, connection and save still use the full name.
    private static string RowLabel(string text) => text.Length <= 24 ? text : text[..15] + "..." + text[^6..];

    private string SessionHelp(SessionLine line)
    {
        if (line.Campaign is not { } offer)
        {
            return _words.Of("mp.wizard.players", string.Join(", ", line.Players)) + "\n" + _words.Game(6102, line.Controller);
        }
        if (offer.Import) return _words["mp.campaign.import"];
        if (offer.Generation == 0) return _words["mp.campaign.rejoin"];
        return _words.Of(offer.Recovery ? "mp.campaign.rollback" : "mp.campaign.return",
            offer.Generation.ToString(CultureInfo.InvariantCulture));
    }
}
