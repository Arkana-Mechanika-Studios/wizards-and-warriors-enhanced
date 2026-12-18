using WW.Runner.Menus;

namespace WW.Host.Common;

// A session's menus that do not pause everyone (round R6 of the project's design notes, D29): the host's Escape opens its session menu (Resume, the
// player list, the settings, the quit) while its world runs on for every player, its own member standing; the player list shows every player and kicks one
// with a reason (6009 Kick User, 6010 Ban User). A player's Escape opens its own menu (Resume, Leave the session) while its frames go on. Single play's
// in-game menu pauses as before; the pause for everyone is D18's host pause alone.
// new: no original counterpart (the original's network game had no menu over its world; its way out was the options' quit)
internal sealed partial class MenuHost
{
    private PlayerList? _playerList;        // the host's player list while it shows
    private ListMenu? _guestMenu;           // a player's session menu while it shows
    private bool _worldBehind;              // this turn played a frame of the session behind the host's menus (its sounds and music were the frame's)

    // new: The confirmation belongs to this menu only. Never infer consent from translated text.
    private enum InnChoice { None, Confirm, Requested }
    private InnChoice _innChoice;
    private string? _shownAutoSave;

    private string CampaignStatus(ISessionMenus net) => net.AutomaticSaveNotice ?? (net.Generation == 0
        ? _texts["mp.campaign.unsaved"]
        : _texts.Of("mp.campaign.saved", net.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    private void CheckTownSaveNotice()
    {
        var notice = _net?.AutomaticSaveNotice;
        if (_shownAutoSave == notice) return;
        if (_notice?.Text == _shownAutoSave) _notice = null;
        _shownAutoSave = notice;
        if (notice is null || !HostsASession) return;
        if (_mode == Mode.GameMenu) _list.Notice = notice;
        else Say(notice);
    }

    // the host plays a session's world: its menus run the world on (D29)
    private bool HostsASession => _net is { HostMain: not null } && _session is not null;

    // Keep the world running behind the warning. A failed checkpoint must stop play immediately.
    private void LeaveHostedSession(bool checkpointFailed = false, bool savedCampaign = false)
    {
        if (!checkpointFailed && !_list.ConfirmSessionEnd(_session!.Game.HasUnfinishedGifts, _texts))
        {
            return;
        }
        if (_net!.InCampaign && !savedCampaign && !_list.ConfirmCampaignEnd(_texts)) return;
        if (!_net.Leave())
        {
            _list.Notice = _texts["mp.notice.packFull"];
            return;
        }
        (_pausedUnder, _playerList, _settingsMenu) = (null, null, null);
        Enter(Mode.Multiplayer);
    }

    // the host's session menu over its window (the world, or its town's screens)
    private void OpenSessionMenu(WalkSession session)
    {
        _list = ListMenu.InSession(_texts, MultiplayerWords().Game(8512), _net!.InCampaign);
        if (_net.InCampaign) _list.Notice = CampaignStatus(_net);
        _pausedUnder = session;
        Console.WriteLine($"menu: the session menu opens at frame {session.Played} (the world runs on)");
        Enter(Mode.GameMenu);
    }

    // a frame of the session's world behind the host's menus (its settings too), the host's member standing; false when the walk ended (then left as a walk
    // that ends)
    private bool WorldBehindTheMenus()
    {
        _worldBehind = false;
        if (!HostsASession || _mode is not (Mode.GameMenu or Mode.Settings or Mode.Players) || !ReferenceEquals(_pausedUnder, _session))
        {
            return true;
        }
        var session = _session!;
        session.FollowTheLevel();
        if (session.StepQuiet())
        {
            _worldBehind = true;
            return true;
        }
        Console.WriteLine($"menu: the session's walk ended behind the menus at frame {session.Played}");
        (_pausedUnder, _playerList, _settingsMenu) = (null, null, null);
        EndWalk();
        BackToMenu();
        return false;
    }

    // the host's player list from its session menu
    private void OpenPlayers()
    {
        _playerList = new PlayerList(MultiplayerWords()) { Players = _net!.Players };
        Console.WriteLine("menu: the player list opens");
        Enter(Mode.Players);
    }

    // one turn of the player list: the keys, the reason typed, a click; a kick chosen goes to the session's host; Back to the session menu
    private void PlayersTurn(List<MenuKey> keys, (MenuCommand Command, int Argument)? click)
    {
        var list = _playerList!;
        list.Players = _net!.Players;
        list.Type(TypedTurn().ToArray());
        if (click is { } c)
        {
            list.Click(c.Command, c.Argument);
        }
        keys.ForEach(list.Press);
        if (list.TakeKick() is { } kick)
        {
            Console.WriteLine($"menu: the host kicks seat {kick.Seat}{(kick.Ban ? " and bans it" : "")} ({(kick.Reason.Length > 0 ? kick.Reason : "no reason")})");
            _net.Kick(kick.Seat, kick.Reason, kick.Ban);
        }
        if (list.Closed)
        {
            _playerList = null;
            Enter(Mode.GameMenu);
            return;
        }
        ShowMenu(_frames.Frame(list), list.Asking is null ? "player list" : "kick question", list.Tips);
        Rest();
    }

    // a player's turn while its session menu shows: the menu's keys and clicks, its frames going on under it (no input of the window's to the game); Resume
    // closes it, Leave the session leaves (as the menu key did before R6); false once the play ended (the host lost, a kick): the caller goes back to town
    private bool GuestMenuTurn(ISessionMenus net, ListMenu menu)
    {
        var drawing = net.Drawing ?? _menuDrawing;
        var keys = _window.TakeMenuKeys().Concat(_scriptedKeys.Count > 0 ? [_scriptedKeys.Dequeue()] : []).ToList();
        if (MenuAsked())
        {
            keys.Add(MenuKey.Back);
        }
        var pointer = Pointer(drawing);
        var command = _window.TakeClick() && _frames.Pick(pointer.X, pointer.Y) is { } c ? menu.Click(c.Command) : MenuCommand.None;
        foreach (var key in keys)
        {
            command = command != MenuCommand.None ? command : menu.Press(key);
        }
        if (net.InnPending) command = MenuCommand.None;
        if (command == MenuCommand.StayAtInn)
        {
            if (_innChoice == InnChoice.Confirm)
            {
                _innChoice = InnChoice.Requested;
                net.RequestInn();
            }
            else _innChoice = InnChoice.Confirm;
        }
        else if (command == MenuCommand.Resume)
        {
            Console.WriteLine("menu: the session menu closes");
            _guestMenu = null;
            _window.ForgetInput();
        }
        else if (command == MenuCommand.Leave)
        {
            _guestMenu = null;
            net.Leave();
            return true;
        }
        if (net.InCampaign)
        {
            // Acceptance ends play. A reply that keeps this menu open means the guest can retry.
            menu.Notice = _innChoice switch
            {
                InnChoice.Confirm => _texts["mp.campaign.innConfirm"],
                InnChoice.Requested => _texts[net.InnPending ? "mp.campaign.innPending" : "mp.campaign.innBusy"],
                _ => CampaignStatus(net),
            };
        }
        var layer = _guestMenu is null ? null : MenuLayer(drawing.Skin, _frames.Frame(menu), ListMenu.SessionTips(_texts, net.InCampaign));
        return net.PlayTurn(layer);
    }
}
