using WW.Core.Screens;
using static WW.Runner.Menus.MultiplayerWords;

namespace WW.Runner.Menus;

/// <summary>A session the wizard's list shows (the LAN's answer, or the host at an address): where it is, its name, its players, its controller.</summary>
/// <param name="Address">The host's address (an IPv4 or IPv6 address, or a name).</param>
/// <param name="Port">Its port.</param>
/// <param name="Name">The session's name ("%s's Game", 6093).</param>
/// <param name="Players">Its players' names, the host's first.</param>
/// <param name="Controller">The controller's name (the host's player).</param>
/// <param name="Locked">It asks for a password.</param>
/// <param name="Build">The host's build (the handshake refuses another).</param>
// new: the original's session list read DirectPlay's enumeration (Network_GetSessions_, gSessionName); the game info's players (GAMEJOININFO, mpconn.c)
public sealed record SessionLine(string Address, int Port, string Name, IReadOnlyList<string> Players, string Controller, bool Locked, string Build)
{
    /// <summary>The shared checkpoint offered by this room, if any.</summary>
    public CampaignOffer? Campaign { get; init; }
}

/// <summary>A save the host may continue in a session, as the load screen shows it: its slot, its name, its date and its party's names.</summary>
/// <param name="Slot">The save's slot (0 to 6).</param>
/// <param name="Name">The save's description (the name the player gave it).</param>
/// <param name="Date">The date written with it.</param>
/// <param name="Party">Its party's names, in order.</param>
// new: v18d (the user, 2026-12-13: the host chooses a new adventure or one of its saves)
public sealed record HostSave(int Slot, string Name, string Date, IReadOnlyList<string> Party)
{
    /// <summary>The saves of <paramref name="folder"/>, newest first, as its load screen shows them (a file that is no save left out).</summary>
    public static IReadOnlyList<HostSave> Of(Flow.IPlayerFolder folder) =>
        [.. folder.NewestFirst().Select(slot => folder.Read(slot) is { } bytes && Content.Saves.SaveSlotReader.Read(bytes) is { } header
            ? new HostSave(slot, header.Description, header.Date, [.. header.Members.Select(m => m.Name)]) : null).OfType<HostSave>()];
}

/// <summary>What the wizard ends with: host a game, or join one.</summary>
/// <param name="PlayerName">The player's name (6017).</param>
/// <param name="Host">Host a game (6083), else join one (6085).</param>
/// <param name="SessionName">The hosted session's name (6092), empty when joining.</param>
/// <param name="Password">The password the host asks for, or the one given to join; empty: none.</param>
/// <param name="Session">The session joined, null when hosting.</param>
// new: the original's wizard left its choices in globals (gSessionName, the player's name, the connection) for DoGameCreation_NoWOL_
public sealed record WizardChoice(string PlayerName, bool Host, string SessionName, string Password, SessionLine? Session)
{
    /// <summary>The save the host's session continues; null: a new adventure (or a player's join).</summary>
    public HostSave? Save { get; init; }

    /// <summary>A new campaign or a specific saved generation chosen by the host.</summary>
    public CampaignInfo? Campaign { get; init; }
}

/// <summary>The wizard's pages, in their order.</summary>
// orig: MPC_DoWizard_ (mpconn.c; its body not written in the project): the name, the connection, host or join, then the session's name or the
// host's address and the session list; the host's adventure and its saves are ours (v18d)
public enum WizardPage
{
    /// <summary>6017 Enter Your Name (remembered in MRUName.dat).</summary>
    Name,
    /// <summary>6016 Choose Connection Type: TCP/IP only (D1 of the design note: modem, serial and IPX are gone).</summary>
    Connection,
    /// <summary>6018 Host or Join a Session?</summary>
    HostOrJoin,
    /// <summary>6092 Enter the Session Name (remembered in MRUGame.dat); 6023 says the local address.</summary>
    SessionName,
    /// <summary>The host's adventure (ours, v18d): a new adventure, or continue a save (only a new one when the host has no save).</summary>
    Adventure,
    /// <summary>New host-owned campaign or a verified checkpoint.</summary>
    Campaigns,
    /// <summary>The host's saves to continue (ours, v18d), newest first, the newest chosen.</summary>
    Saves,
    /// <summary>The host's password (ours: the design note's section 5, an optional password).</summary>
    HostPassword,
    /// <summary>6103 Enter IP Address of Host (remembered in MRUTCPIP.dat); empty: the LAN's list.</summary>
    Address,
    /// <summary>6019 Choose Session to Join: the sessions found, asked again every three seconds.</summary>
    Sessions,
    /// <summary>The chosen session's game info (6112 INFO): its players and its controller (6102).</summary>
    Info,
    /// <summary>The password of a session that asks for one (ours).</summary>
    JoinPassword,
    /// <summary>The wizard is over: <see cref="SessionWizard.Choice"/> holds what it chose, or it was left (Back on the first page).</summary>
    Done,
    /// <summary>A masked, never remembered campaign recovery code.</summary>
    RecoveryCode,
}

/// <summary>
/// The multiplayer's setup wizard (the original's MULTI-PLAYER CONNECT, string 5041): its pages one after another with the original's texts and Next and
/// Back, each page's box remembering the last entries typed (the original's MRU files) or listing what to choose, the help under it. TCP/IP only (D1). The
/// pictures of the original's wizard are not in the shipped game (<c>wolai/mpmain</c>): it is laid out after the original's places (the right column centred
/// at 522, Back at 431,408, Next at 527,408) in our own menus' look (D12). The host finds the sessions (<see cref="Searching"/>, <see cref="Found"/>).
/// </summary>
// orig: MPC_DoWizard_ (not written in the project), DoQueryScreen_, DrawQueryScreen_, DoSelectionScreen_
// orig: DrawSelectionScreen_, DoSessionScreen_, DoGameInfoScreen_, DrawCommonScreenElements_
// orig: GetTCPIPAddress_, LoadMRUEntries_, SaveMRUEntries_, QueryInputString_ (mpconn.c)
public sealed partial class SessionWizard
{
    // the remembered entries' files (the original's, in its folder; ours in the player's folder) and how many each keeps
    private const string NameFile = "MRUName.dat", GameFile = "MRUGame.dat", AddressFile = "MRUTCPIP.dat";
    private const int MostRemembered = 5, LongestEntry = 63, LongestName = 15;
    // QueryInputString_'s keys: backspace, form feed (the box cleared), return, escape
    private const byte Backspace = 8, Clear = 12, Return = 13, Escape = 27;
    // DoSessionScreen_: the list asked again every 300 ticks of MMClockTicks_ (10 ms)
    private const int AskAgainMs = 3000;
    // the places: the right column centred at 522 (DrawTextCentered_, the selection's white box at 430, 180 wide), the help at 233, Back and Next, INFO
    private const int ColumnLeft = 430, ColumnRight = 614, BoxTop = 78, RowStep = 24, HelpTop = 233, HelpWidth = 28, HelpStep = 18;

    // new: the upper panel's foot in the multiplayer picture (MPC.BMP's divider from 297)
    private const int HelpBottom = 292;
    // the title's field, centred at 522 (DrawTextCentered_ sets x - 200 to x + 200; ours within the window's right side)
    private const int TitleLeft = 412, TitleRight = 632;

    private readonly MultiplayerWords _words;
    private readonly Func<string, byte[]?> _read;
    private readonly Action<string, byte[]> _write;
    private readonly Func<string> _localAddress;
    private readonly IReadOnlyList<HostSave> _saves;
    private HostSave? _adventure;
    private readonly Dictionary<WizardPage, List<string>> _remembered = [];
    private readonly Stack<WizardPage> _before = new();
    private string _box = "";
    private int _selected;
    private int _askMs;
    private IReadOnlyList<string>? _notice;

    /// <summary>A wizard over the player's folder (the remembered entries' files) and the machine's own address (shown with the session's name).</summary>
    /// <param name="words">The texts.</param>
    /// <param name="read">A file of the player's folder, null when absent.</param>
    /// <param name="write">Writes a file of the player's folder.</param>
    /// <param name="localAddress">This machine's address on the LAN (6023's %s).</param>
    /// <param name="saves">The host's saves it may continue, newest first (none: only a new adventure).</param>
    public SessionWizard(MultiplayerWords words, Func<string, byte[]?> read, Action<string, byte[]> write, Func<string> localAddress,
        IReadOnlyList<HostSave>? saves = null)
    {
        (_words, _read, _write, _localAddress, _saves) = (words, read, write, localAddress, saves ?? []);
        Open(WizardPage.Name);
    }

    /// <summary>The page shown.</summary>
    public WizardPage Page { get; private set; }

    /// <summary>What the wizard chose once it is <see cref="WizardPage.Done"/>; null when it was left.</summary>
    public WizardChoice? Choice { get; private set; }

    /// <summary>The player's name, the session's name, the password and the address typed so far.</summary>
    public (string Player, string Session, string Password, string Address) Typed { get; private set; } = ("", "", "", "");

    /// <summary>The address whose sessions the host must find now (empty: the LAN's broadcast), null when none is wanted; <see cref="Found"/> answers.</summary>
    public string? Searching { get; private set; }

    /// <summary>The sessions found (the list's entries).</summary>
    public IReadOnlyList<SessionLine> Sessions { get; private set; } = [];

    /// <summary>The session chosen in the list, null before.</summary>
    public SessionLine? Chosen => Page is WizardPage.Sessions or WizardPage.Info or WizardPage.JoinPassword && _chosen < Sessions.Count && _chosen >= 0 ? Sessions[_chosen] : null;

    private int _chosen = -1;

    /// <summary>A warning over the page (a refusal, no session found), null while none; <see cref="MenuCommand.Ok"/> or a key closes it.</summary>
    public IReadOnlyList<string>? Notice => _notice;

    /// <summary>Shows a warning over the page (the host's: a refusal, a host that cannot listen); the page is kept.</summary>
    public void Warn(IReadOnlyList<string> lines) => _notice = lines;

    /// <summary>The sessions the host found at <see cref="Searching"/>: none on the address page gives 6096 There Are No Sessions To Join; else the list.</summary>
    // orig: DoSessionScreen_ (mpconn.c): Network_GetSessions_ and the list made again; the wizard's 6096 when there are none
    public void Found(IReadOnlyList<SessionLine> sessions)
    {
        Searching = null;
        // An outstanding search can finish after the player has already chosen a room.
        if (Page is WizardPage.JoinPassword or WizardPage.Info or WizardPage.RecoveryCode) return;
        var was = Chosen;
        Sessions = [.. sessions.Take(MostSessions)];
        _chosen = was is null ? -1 : Sessions.ToList().FindIndex(s =>
            s.Address == was.Address && s.Port == was.Port && s.Campaign == was.Campaign);
        // Never silently switch between personal play and a campaign, or to a different checkpoint.
        if (_chosen < 0 && Sessions.Count > 0 && (Page == WizardPage.Address ||
            (was is { Campaign: null } && Sessions[0].Campaign is null))) _chosen = 0;
        if (Page == WizardPage.Address)
        {
            if (Sessions.Count == 0)
            {
                _notice = _words.Lines(6096);
                return;
            }
            Go(WizardPage.Sessions);
        }
    }

    // the list's rows that fit above the help (the original's selection screen held 16)
    private const int MostSessions = 6;

    /// <summary>The wizard goes back a page (a join refused: the session list again).</summary>
    public void BackToSessions()
    {
        Choice = null;
        // A refusal ends the entire join attempt. Back from the refreshed list
        // should return to the address, even after several password or key retries.
        do { Back(); }
        while (Page is WizardPage.JoinPassword or WizardPage.Info or WizardPage.RecoveryCode);
    }

    /// <summary>One turn from a host's pointer (640 x 480) and its buttons: as <see cref="Turn(ScreenPointer, int, IReadOnlyList{byte})"/>.</summary>
    public void Turn(short x, short y, WW.HostApi.PointerButtons buttons, int elapsedMs, IReadOnlyList<byte> typed) =>
        Turn(new ScreenPointer(x, y, (ScreenButtons)(byte)buttons), elapsedMs, typed);

    /// <summary>The page drawn as one of our menus' frames.</summary>
    public WW.HostApi.ScreenFrame Frame(MenuFrames frames) => frames.Frame(Layout, Set);

    /// <summary>One turn: the pointer's click, the keys typed, the time passed (the session list asked again every three seconds).</summary>
    public void Turn(ScreenPointer pointer, int elapsedMs, IReadOnlyList<byte> typed)
    {
        if (Page == WizardPage.Done)
        {
            return;
        }
        if (_notice is not null)
        {
            if (typed.Count > 0 || (pointer.Clicked && Pick(pointer).Command == MenuCommand.Ok))
            {
                _notice = null;
            }
            return;
        }
        if (Page == WizardPage.Sessions && Searching is null && (_askMs += elapsedMs) >= AskAgainMs)
        {
            _askMs = 0;
            Searching = Typed.Address;
        }
        foreach (var key in typed)
        {
            Key(key);
        }
        if (pointer.Clicked && Pick(pointer) is var (command, argument) && command != MenuCommand.None)
        {
            Do(command, argument);
        }
    }

    /// <summary>A command of the page: Next, Back, an entry picked, INFO.</summary>
    public void Do(MenuCommand command, int argument)
    {
        switch (command)
        {
            case MenuCommand.LostKey when CanRecover:
                _recovering = true;
                Next();
                break;
            case MenuCommand.Next:
                Next();
                break;
            case MenuCommand.Back:
                Back();
                break;
            case MenuCommand.Pick when IsQuery(Page):
                _box = Remembered(Page).ElementAtOrDefault(argument) ?? _box;
                break;
            case MenuCommand.Pick:
                Select(argument);
                break;
            case MenuCommand.Info when Chosen is not null:
                Go(WizardPage.Info);
                break;
        }
    }

    // a key typed: a query page's box takes it (backspace, form feed clears, return is Next, escape is Back), a list's return is Next and escape Back
    // orig: QueryInputString_ (mpconn.c); keys 8, 12, 13, 27, any other added while the text is shorter than its most
    private void Key(byte key)
    {
        if (key == Return)
        {
            Next();
        }
        else if (key == Escape)
        {
            Back();
        }
        else if (IsQuery(Page) && key == Backspace)
        {
            _box = _box.Length > 0 ? _box[..^1] : _box;
        }
        else if (IsQuery(Page) && key == Clear)
        {
            _box = "";
        }
        else if (IsQuery(Page) && key >= 32 && _box.Length < (Page == WizardPage.Name ? LongestName : LongestEntry))
        {
            _box += (char)key;
        }
    }

    private void Select(int entry)
    {
        var count = Entries().Count;
        if (entry >= 0 && entry < count)
        {
            if (Page == WizardPage.Sessions)
            {
                _chosen = entry;
            }
            else
            {
                _selected = entry;
            }
        }
    }

    // Next: the page's entry kept, the page after it; an empty name, session name or no session chosen goes nowhere
    // orig: DoQueryScreen_ (the box to the caller and SaveMRUEntries_), DoSelectionScreen_ (the selected entry) (mpconn.c)
    private void Next()
    {
        switch (Page)
        {
            case WizardPage.RecoveryCode:
                SubmitRecovery();
                break;
            case WizardPage.Name when _box.Trim().Length > 0:
                Typed = Typed with { Player = Keep(_box.Trim()) };
                Go(WizardPage.Connection);
                break;
            case WizardPage.Connection:
                Go(WizardPage.HostOrJoin);
                break;
            case WizardPage.HostOrJoin:
                Go(_selected == 0 ? WizardPage.SessionName : WizardPage.Address);
                break;
            case WizardPage.SessionName when _box.Trim().Length > 0:
                Typed = Typed with { Session = Keep(_box.Trim()) };
                Go(WizardPage.Adventure);
                break;
            case WizardPage.Adventure:
                ChooseAdventure();
                break;
            case WizardPage.Campaigns:
                ChooseCampaign();
                break;
            case WizardPage.Saves:
                _adventure = _saves[_selected];
                Go(WizardPage.HostPassword);
                break;
            case WizardPage.HostPassword:
                Typed = Typed with { Password = _box };
                Finish(new WizardChoice(Typed.Player, true, Typed.Session, _box, null) { Save = _adventure, Campaign = _campaign });
                break;
            case WizardPage.Address:
                Typed = Typed with { Address = Keep(_box.Trim()) };
                Searching = Typed.Address;          // the host finds the sessions there (or on the LAN), then Found shows them
                break;
            case WizardPage.Sessions or WizardPage.Info when Chosen is { } session:
                if (session.Locked)
                {
                    _chosen = Sessions.ToList().IndexOf(session);
                    Go(WizardPage.JoinPassword);
                }
                else
                {
                    Finish(new WizardChoice(Typed.Player, false, "", "", session));
                }
                break;
            case WizardPage.JoinPassword when Chosen is { } locked:
                Typed = Typed with { Password = _box };
                Finish(new WizardChoice(Typed.Player, false, "", _box, locked));
                break;
        }
    }

    // Back: the page before; the first page's back leaves the wizard
    // orig: ButtonClick_ (mpconn.c) with back: the page's -1
    private void Back()
    {
        CancelRecovery();
        Searching = Page == WizardPage.Sessions ? null : Searching;
        if (_before.Count == 0)
        {
            Page = WizardPage.Done;
            Choice = null;
            return;
        }
        var page = _before.Pop();
        Open(page);
        if (page == WizardPage.Sessions)
        {
            _askMs = AskAgainMs;
        }
    }

    private void Finish(WizardChoice choice)
    {
        if (_recovering)
        {
            _keyChoice = choice;
            Go(WizardPage.RecoveryCode);
            return;
        }
        Choice = choice;
        // A failed attempt returns to the password or list, never an empty recovery form.
        if (Page != WizardPage.RecoveryCode) _before.Push(Page);
        Page = WizardPage.Done;
    }

    private void Go(WizardPage page)
    {
        _before.Push(Page);
        Open(page);
    }

    // a page opened: its box from the remembered entries (the session's name "%s's Game" with the player's name when none), its list's first entry selected
    // (the adventure page's Continue a save when the host has a save: the newest then plays at once, as before v18d)
    // orig: LoadMRUEntries_ (mpconn.c): the box is the newest entry; the session name's default is 6093 with the name
    private void Open(WizardPage page)
    {
        Page = page;
        _selected = page == WizardPage.Adventure && _saves.Count > 0 ? ContinueRow : 0;
        _askMs = 0;
        _box = page switch
        {
            WizardPage.Name => Remembered(page).FirstOrDefault() ?? "",
            WizardPage.SessionName => Remembered(page).FirstOrDefault() ?? _words.Game(6093, Typed.Player),
            WizardPage.Address => Remembered(page).FirstOrDefault() ?? "",
            WizardPage.HostPassword or WizardPage.JoinPassword or WizardPage.RecoveryCode => "",
            _ => _box,
        };
    }

    // the page's remembered entries, read from its file once
    private List<string> Remembered(WizardPage page)
    {
        if (FileOf(page) is not { } name)
        {
            return [];
        }
        if (!_remembered.TryGetValue(page, out var list))
        {
            var text = _read(name) is { } bytes ? System.Text.Encoding.Latin1.GetString(bytes) : "";
            list = [.. text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).Distinct().Take(MostRemembered)];
            _remembered[page] = list;
        }
        return list;
    }

    // an entry kept on top of the page's remembered ones, written to its file (the box first, then the others)
    // orig: SaveMRUEntries_ (mpconn.c): the box written first; the five entries after it
    // an empty box (the address left empty: the LAN) is not kept: the file's read leaves empty lines out, and the list showed it as a blank row (v18a)
    private string Keep(string entry)
    {
        if (entry.Length > 0 && FileOf(Page) is { } name)
        {
            var list = Remembered(Page);
            list.Remove(entry);
            list.Insert(0, entry);
            if (list.Count > MostRemembered)
            {
                list.RemoveAt(MostRemembered);
            }
            _write(name, System.Text.Encoding.Latin1.GetBytes(string.Concat(list.Select(l => l + "\n"))));
        }
        return entry;
    }

    private static string? FileOf(WizardPage page)
    {
        return page switch
        {
            WizardPage.Name => NameFile,
            WizardPage.SessionName => GameFile,
            WizardPage.Address => AddressFile,
            _ => null,
        };
    }

    private static bool IsQuery(WizardPage page) => page is WizardPage.Name or WizardPage.SessionName or WizardPage.HostPassword or WizardPage.Address or WizardPage.JoinPassword or WizardPage.RecoveryCode;

    // the adventure page's row of Continue a save (after New adventure); the saves' rows' height (seven fit above the help)
    private const int ContinueRow = 1, SaveRowStep = 20;

    // a list page's entries and each one's help
    private IReadOnlyList<(string Text, string Help)> Entries()
    {
        return Page switch
        {
            WizardPage.Connection => [(_words.Game(6000), _words.Game(6020))],
            WizardPage.HostOrJoin => [(_words.Game(6082), _words.Game(6083)), (_words.Game(6084), _words.Game(6085))],
            WizardPage.Adventure => [(_words["mp.wizard.newAdventure"], _words["mp.wizard.newAdventureHelp"]),
                .. _saves.Count > 0 ? [(_words["mp.wizard.continueSave"], _words["mp.wizard.continueSaveHelp"])] : Array.Empty<(string, string)>(),
                .. Campaigns is null ? Array.Empty<(string, string)>() : [(_words["mp.campaign.title"], _words["mp.campaign.help"])]],
            WizardPage.Campaigns => CampaignEntries(),
            // each save as the load screen shows it: its name (its date where it has none), then its date and its party under the list
            WizardPage.Saves => [.. _saves.Select(s => (s.Name.Trim().Length > 0 ? s.Name : s.Date, s.Date + "\n" + _words.Of("mp.wizard.party", string.Join(", ", s.Party))))],
            WizardPage.Sessions => [.. Sessions.Select(s => (s.Locked ? _words.Of("mp.wizard.locked", s.Name) : s.Name,
                SessionHelp(s)))],
            _ => [],
        };
    }

    private (string Title, string Help) Words()
    {
        return Page switch
        {
            WizardPage.Name => (_words.Game(6017), ""),
            WizardPage.Connection => (_words.Game(6016), ""),
            WizardPage.HostOrJoin => (_words.Game(6018), ""),
            WizardPage.Adventure => (_words["mp.wizard.adventureTitle"], ""),
            WizardPage.Campaigns => (_words["mp.campaign.title"], ""),
            WizardPage.Saves => (_words["mp.wizard.savesTitle"], ""),
            WizardPage.SessionName => (_words.Game(6092), _localAddress() is { Length: > 0 } local ? _words.Game(6023, local) : _words.Game(6024)),
            WizardPage.HostPassword => (_words["mp.wizard.passwordTitle"], _words["mp.wizard.passwordHost"]),
            WizardPage.Address => (_words.Game(6103), _words["mp.wizard.addressHelp"]),
            WizardPage.Sessions => (_words.Game(6019), ""),
            WizardPage.Info => (Chosen?.Name ?? "", ""),
            WizardPage.RecoveryCode => (_words["mp.key.title"], RecoveryHelp()),
            WizardPage.JoinPassword => (_words["mp.wizard.passwordTitle"], _words["mp.wizard.passwordJoin"]),
            _ => ("", ""),
        };
    }

    /// <summary>
    /// The page's elements: the title over the right column, the box with the remembered entries under it or the list (the selected entry pressed) in its
    /// frame, the help, Back and Next (and INFO on the session list); a warning's lines and its button instead (<see cref="Set"/> says which).
    /// </summary>
    // orig: DrawCommonScreenElements_ (mpconn.c); the title at 522,20; Back's field 431,408 to 514,426, Next's 527,408 to 610,426
    // orig: DrawQueryScreen_ (mpconn.c): the remembered entries from 114 by 14
    // orig: DrawSelectionScreen_ (mpconn.c): the entries from 86 by 14; the help at 233; INFO at 300,350
    // orig: BuildGameInfoScreen_ (mpconn.c): the players by column; the rows are our menus' height (24), the places the original's
    public ScreenLayout Layout
    {
        get
        {
            if (_notice is { } notice)
            {
                return SessionNotice.Over(notice, _words);
            }
            var (title, help) = Words();
            var elements = new List<ScreenElement> { Text(TitleLeft, 8, TitleRight, 32, title) };
            if (IsQuery(Page))
            {
                Query(elements);
            }
            else if (Page == WizardPage.Info && Chosen is { } session)
            {
                elements.Add(Text(ColumnLeft - 2, BoxTop - 2, ColumnRight + 2, BoxTop + (session.Players.Count * RowStep), "", MultiplayerLook.Panel));
                for (var i = 0; i < session.Players.Count; i++)
                {
                    elements.Add(Text(ColumnLeft + 4, BoxTop + (i * RowStep), ColumnRight - 4, BoxTop + (i * RowStep) + RowStep - 2, session.Players[i], MultiplayerLook.Line));
                }
                help = _words.Game(6102, session.Controller);
            }
            else
            {
                help = List(elements) ?? help;
            }
            if (Searching is not null && Page == WizardPage.Address)
            {
                help = _words.Game(6086);
            }
            var lines = Wrap(help, HelpWidth);
            // Leave room for all six player names and the date below a full campaign list.
            var step = HelpStep;
            if (lines.Count > 0 && Page is WizardPage.Campaigns or WizardPage.Sessions)
            {
                var bottom = elements.First(e => e.Kind == ScreenElementKind.Text && e.Argument == MultiplayerLook.Panel).Area.Bottom;
                step = Math.Clamp((HelpBottom - bottom - 2) / lines.Count, 1, HelpStep);
            }
            var helpTop = Math.Min(HelpTop, HelpBottom - (lines.Count * step));
            for (var i = 0; i < lines.Count; i++)
            {
                elements.Add(Text(ColumnLeft, helpTop + (i * step), ColumnRight, helpTop + (i * step) + step - 1, lines[i], MultiplayerLook.Help));
            }
            if (CanRecover) elements.Add(Button(MenuCommand.LostKey, 0, 430, 350, 614, 368, _words["mp.key.lost"]));
            elements.Add(Button(MenuCommand.Back, 0, 431, 408, 514, 426, _words["mp.wizard.back"]));
            elements.Add(Button(MenuCommand.Next, 0, 527, 408, 610, 426, _words["mp.wizard.next"]));
            return new ScreenLayout(elements);
        }
    }

    /// <summary>The picture set a skin draws the page over: the wizard's, or the request box's while a warning shows.</summary>
    public int Set => _notice is null ? MultiplayerLook.WizardSet : MultiplayerLook.NoticeSet;

    private (MenuCommand Command, int Argument) Pick(ScreenPointer pointer) => MenuScreens.Pick(Layout, pointer.X, pointer.Y);
}
