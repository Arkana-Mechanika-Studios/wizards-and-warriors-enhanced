using WW.Runner.Menus;
using WW.Runner.Screens;

namespace WW.Net;

// new: Campaign sessions import personal files once. A resumed world belongs entirely to the host.
public sealed partial class SessionFlow
{
    private bool _campaignSession;

    /// <summary>Remains true after the connection closes so the menu cannot open a personal town.</summary>
    public bool InCampaign => _campaignSession;

    /// <summary>The generation this player has saved or heard confirmed by the host.</summary>
    public int CampaignGeneration => Host?.Offer?.Generation ?? Guest?.CampaignGeneration ?? 0;

    private IReadOnlyList<CampaignInfo> ListCampaigns() => _side.Campaigns!.List(error =>
    {
        _side.Log(error);
        Wizard.Warn([_words["mp.campaign.missing"]]);
    }, includeBackups: true);

    private void CampaignChoice(WizardChoice choice)
    {
        try
        {
            var store = _side.Campaigns ?? throw new InvalidDataException("Campaign storage is unavailable.");
            var code = Wizard.TakeRecoveryCode();
            if (choice.Campaign is { } selected)
            {
                HostRoom(choice, null, () => new CampaignRoom(store, selected, _side.Log, code));
            }
            else if (choice.Session?.Campaign is { } offer)
            {
                var login = new CampaignLogin(store, offer.Id, offer.Import, code);
                try { Join(choice, offer.Import ? _side.Roster() : null, login); }
                finally
                {
                    // Only a connected guest owns the sign-in secrets until the challenge arrives.
                    if (Guest is null) login.Dispose();
                }
            }
        }
        catch (Exception error) when (CampaignStore.IsFileError(error))
        {
            _side.Log(error.Message);
            Wizard.Do(MenuCommand.Back, 0);
            Wizard.Warn([_words["mp.campaign.unavailable"]]);
        }
    }

    private SessionRules? HostRulesFor(WizardChoice choice, CampaignRoom? campaign)
    {
        if (campaign?.Saved is { } saved) return new SessionRules(_side.Rules.Build, saved.Rules, []);
        var rules = _side.HostRules?.Invoke(choice.Save) ?? _side.Rules;
        if (campaign is null || rules.RuleMods.Count == 0) return rules;
        Wizard.Do(MenuCommand.Back, 0);
        Wizard.Warn([_words["mp.campaign.mods"]]);
        return null;
    }

    private void OpenRoom(int place, RoomState state, CampaignOffer? offer)
    {
        _room = new GameRoom(_words, place, state)
        {
            DeviceCheck = Host?.DeviceCheck ?? Guest?.Login?.Check,
        };
        if (offer is not { Recovery: true }) return;
        var message = place == 0 ? "mp.campaign.recoverHost" : "mp.campaign.rollback";
        _room.Warn([_words.Of(message, offer.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture))]);
    }

    private void StartCampaign(NetHost host)
    {
        if (!host.CompleteGroup)
        {
            _room!.Warn([_words["mp.campaign.group"]]);
            return;
        }
        try
        {
            var import = host.Offer!.Import;
            var roster = import ? _side.Roster() : null;
            var pouches = import ? _side.TownFiles().GetValueOrDefault(TownGame.PouchFile) : null;
            var game = host.StartCampaign(_side.PlayerSettings?.Invoke() ?? new GameSettings(), roster, pouches);
            _side.PlayCampaign?.Invoke(game);
            Stage = FlowStage.Hosting;
        }
        catch (Exception error) when (!host.Started && error is not OutOfMemoryException)
        {
            _side.Log(error.Message);
            _room!.Warn([_words["mp.campaign.unavailable"]]);
        }
    }
}
