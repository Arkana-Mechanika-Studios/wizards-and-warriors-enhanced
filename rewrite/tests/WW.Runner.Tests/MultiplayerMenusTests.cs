using WW.Core.Screens;
using WW.Runner.Menus;

namespace WW.Runner.Tests;

/// <summary>
/// The multiplayer's menus without a network: the wizard's pages in their order by clicks and keys, its
/// remembered entries, the session list and a locked session's password; the game room's rules (the host's options, the players' Ready boxes, Start only
/// when every player is ready, the chat's lines) and its clicks.
/// </summary>
// new: no original counterpart (the original's MPC_DoWizard_ and DoGameCreation_NoWOL_ are not written in the project)
public sealed class MultiplayerMenusTests
{
    private const byte Return = 13, Escape = 27;

    // a click on the element of a command (and argument) in a layout
    private static ScreenPointer On(ScreenLayout layout, MenuCommand command, int argument = 0)
    {
        var field = layout.Fields.First(f => f.Command == (int)command && f.Argument == argument);
        return new ScreenPointer(field.Area.Left + 2, field.Area.Top + 2, ScreenButtons.LeftPressed | ScreenButtons.LeftHeld);
    }

    private static byte[] Keys(string text) => [.. text.Select(c => (byte)c)];

    private static SessionWizard Wizard(Dictionary<string, byte[]> folder, IReadOnlyList<HostSave>? saves = null) =>
        new(MultiplayerWords.English, name => folder.TryGetValue(name, out var bytes) ? bytes : null, (name, bytes) => folder[name] = bytes, () => "192.168.1.20", saves);

    // a host's wizard at the adventure page (v18d): the name, TCP/IP, Host, the session's name
    private static SessionWizard AtTheAdventure(IReadOnlyList<HostSave> saves)
    {
        var wizard = Wizard([], saves);
        wizard.Turn(default, 0, [.. Keys("Gwen"), Return, Return]);
        wizard.Do(MenuCommand.Pick, 0);
        wizard.Turn(default, 0, [Return, Return]);
        Assert.Equal(WizardPage.Adventure, wizard.Page);
        return wizard;
    }

    [Fact]
    public void OnlyTheCampaignHostCanSaveAndAChangedNoticeRequiresFreshQuitConfirmation()
    {
        var words = MenuTexts.English;
        Assert.DoesNotContain(ListMenu.InSession(words, null).Items, item => item.Command == MenuCommand.Save);
        Assert.DoesNotContain(ListMenu.InSession(words, "Players").Items, item => item.Command == MenuCommand.Save);
        var menu = ListMenu.InSession(words, "Players", campaign: true);
        Assert.Contains(menu.Items, item => item.Command == MenuCommand.Save && item.Enabled);
        Assert.Contains(menu.Items, item => item.Command == MenuCommand.SaveAndQuit && item.Enabled);
        Assert.DoesNotContain(ListMenu.InSession(words, null, campaign: true).Items, item => item.Command == MenuCommand.SaveAndQuit);
        Assert.DoesNotContain(ListMenu.InSession(words, "Players").Items, item => item.Command == MenuCommand.SaveAndQuit);
        Assert.False(menu.ConfirmCampaignEnd(words));
        menu.Notice = words["mp.campaign.failed"];
        Assert.False(menu.ConfirmCampaignEnd(words));
        Assert.True(menu.ConfirmCampaignEnd(words));
    }

    [Fact]
    public void TheCampaignPickerWrapsFromAShortLastPage()
    {
        var players = Enumerable.Range(1, 6).Select(i => $"LongPlayerName{i}").ToArray();
        var games = Enumerable.Range(1, 5).Select(i => CampaignInfo.New($"Game {i}") with { Generation = i, Players = players }).ToArray();
        var wizard = new SessionWizard(MultiplayerWords.English, _ => null, (_, _) => { }, () => "", [])
        {
            Campaigns = () => games,
        };
        wizard.Turn(default, 0, [.. Keys("Gwen"), Return, Return, Return, Return]);
        wizard.Do(MenuCommand.Pick, 1);
        wizard.Do(MenuCommand.Next, 0);
        Assert.Equal(WizardPage.Campaigns, wizard.Page);
        wizard.Do(MenuCommand.Pick, 1);
        var layout = wizard.Layout;
        var rowsEnd = layout.Fields.Where(f => f.Command == (int)MenuCommand.Pick).Max(f => f.Area.Bottom);
        foreach (var name in players)
        {
            var line = Assert.Single(layout.Elements, e => e.Text.Contains(name));
            Assert.True(line.Area.Top > rowsEnd);
        }
        wizard.Do(MenuCommand.Pick, 5);
        wizard.Do(MenuCommand.Next, 0);
        Assert.Contains(wizard.Layout.Fields, f => f.Text.Contains("Game 5"));
        wizard.Do(MenuCommand.Pick, 2);
        wizard.Do(MenuCommand.Next, 0);
        Assert.Contains(wizard.Layout.Fields, f => f.Text.Contains("Game 1"));
        wizard.Do(MenuCommand.Pick, 1);
        wizard.Turn(default, 0, [Return, Return]);
        Assert.Equal(games[0], wizard.Choice!.Campaign);
    }

    private static readonly HostSave Newest = new(4, "Before the crypt", "Sat Dec 13 21:05:44 2026", ["Gwen", "Bo"]);
    private static readonly HostSave Older = new(1, "", "Fri Dec 12 18:30:02 2026", ["Cy"]);

    /// <summary>
    /// v18d: the host's adventure page. No save: only New adventure (Next goes on to the password); a save: Continue a save chosen, its list the newest first
    /// with the newest chosen (Next takes it at once), each row the save's name (its date where it has none) and its date and party under the list.
    /// </summary>
    [Fact]
    public void TheHostChoosesANewAdventureOrASaveNewestFirst()
    {
        // no save: only a new adventure
        var fresh = AtTheAdventure([]);
        Assert.Equal(["New adventure"], fresh.Layout.Fields.Where(f => f.Command == (int)MenuCommand.Pick).Select(f => f.Text));
        Assert.Contains(fresh.Layout.Elements, e => e.Text == "Choose the Adventure");
        fresh.Turn(default, 0, [Return]);
        Assert.Equal(WizardPage.HostPassword, fresh.Page);
        fresh.Turn(default, 0, [Return]);
        Assert.Equal(WizardPage.Done, fresh.Page);
        Assert.Null(fresh.Choice!.Save);

        // one save: Continue a save is chosen, Next and Next take it
        var one = AtTheAdventure([Newest]);
        Assert.Equal(["New adventure", "Continue a save"], one.Layout.Fields.Where(f => f.Command == (int)MenuCommand.Pick).Select(f => f.Text));
        Assert.True(one.Layout.Fields.Single(f => f.Command == (int)MenuCommand.Pick && f.Argument == 1).Pressed);
        one.Turn(default, 0, [Return]);
        Assert.Equal(WizardPage.Saves, one.Page);
        one.Turn(default, 0, [Return, Return]);
        Assert.Equal(Newest, one.Choice!.Save);

        // several: the newest first and chosen; another picked; Back to the page and a new adventure instead
        var several = AtTheAdventure([Newest, Older]);
        several.Turn(default, 0, [Return]);
        var rows = several.Layout.Fields.Where(f => f.Command == (int)MenuCommand.Pick).ToList();
        Assert.Equal(["Before the crypt", "Fri Dec 12 18:30:02 2026"], rows.Select(f => f.Text));
        Assert.True(rows[0].Pressed);
        Assert.Contains(several.Layout.Elements, e => e.Text == "Sat Dec 13 21:05:44 2026");      // the chosen save's date and party under the list
        Assert.Contains(several.Layout.Elements, e => e.Text == "Party: Gwen, Bo");
        several.Turn(On(several.Layout, MenuCommand.Pick, 1), 0, []);
        Assert.Contains(several.Layout.Elements, e => e.Text == "Party: Cy");
        several.Turn(default, 0, [Return, Return]);
        Assert.Equal(Older, several.Choice!.Save);

        var back = AtTheAdventure([Newest, Older]);
        back.Turn(default, 0, [Return, Escape]);
        Assert.Equal(WizardPage.Adventure, back.Page);
        back.Turn(On(back.Layout, MenuCommand.Pick, 0), 0, []);
        back.Turn(default, 0, [Return, Return]);
        Assert.Null(back.Choice!.Save);
    }

    /// <summary>v18d: a folder's saves newest first (the host's list); the newest is the main menu's continue, as before.</summary>
    [Fact]
    public void TheFoldersSavesComeNewestFirst()
    {
        var folder = new Walk.MemorySaveFolder(new Dictionary<int, byte[]> { [0] = [1], [3] = [2], [5] = [3] }, new DateTime(2026, 12, 13));
        Assert.Equal([5, 3, 0], folder.NewestFirst());
        folder.Write(0, [4]);
        Assert.Equal([0, 5, 3], folder.NewestFirst());
        Assert.Equal(0, Flow.PlayerFolders.Newest(folder));
        Assert.Null(Flow.PlayerFolders.Newest(new Walk.MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 12, 13))));
    }

    /// <summary>
    /// v18d: the room's tooltips: one for each safeguard (the design note's table, the override key named as the options book names it), the start town, each
    /// stop of the monsters' and encounters' sliders, Ready and Start; every element of those commands has its tooltip. The start town is shown, not chosen.
    /// </summary>
    [Fact]
    public void TheRoomHasATooltipForEveryOptionAndItsTownIsValeia()
    {
        var host = new GameRoom(MultiplayerWords.English, 0, Room(new RoomPlayer("Bo", false)));
        var player = new GameRoom(MultiplayerWords.English, 1, Room(new RoomPlayer("Bo", false)));
        MenuCommand[] tipped = [MenuCommand.Safeguard, MenuCommand.StartTown, MenuCommand.Difficulty, MenuCommand.Encounters, MenuCommand.StartGame, MenuCommand.Ready,
            MenuCommand.TalkOption, MenuCommand.TimePhaseOption];
        foreach (var room in new[] { host, player })
        {
            var elements = room.Layout.Elements.Where(e => tipped.Contains((MenuCommand)e.Command)).ToList();
            Assert.NotEmpty(elements);
            Assert.All(elements, e => Assert.False(string.IsNullOrWhiteSpace(room.Tips.GetValueOrDefault($"{(MenuCommand)e.Command}:{e.Argument}")),
                $"{(MenuCommand)e.Command}:{e.Argument} has no tooltip"));
        }
        Assert.Equal(4, host.Layout.Elements.Count(e => e.Command == (int)MenuCommand.Safeguard));
        Assert.Equal(17, host.Tips.Count);
        Assert.Contains("Safemode Override key held", host.Tips["Safeguard:3"], StringComparison.Ordinal);
        Assert.Contains("even with the Safemode Override key held", host.Tips["Safeguard:2"], StringComparison.Ordinal);
        Assert.Contains("only with the Safemode Override key held", host.Tips["Safeguard:1"], StringComparison.Ordinal);
        Assert.StartsWith("Deathmatch", host.Tips["Safeguard:0"], StringComparison.Ordinal);

        // the start town: Valeia's button and name, not a field (a click there does nothing)
        var town = host.Layout.Elements.Single(e => e.Command == (int)MenuCommand.StartTown);
        Assert.Equal((RoomOptions.StartTown, true, true), (town.Argument, town.Pressed, town.Inert));
        Assert.Contains(host.Layout.Elements, e => e.Text == "The Village Of Valeia");
        Assert.Equal((MenuCommand.None, 0), MenuScreens.Pick(host.Layout, town.Area.Left + 2, town.Area.Top + 2));
    }

    [Fact]
    public void TheWizardHostsAGameThroughItsPagesAndRemembersTheEntries()
    {
        var folder = new Dictionary<string, byte[]>();
        var wizard = Wizard(folder);
        Assert.Equal(WizardPage.Name, wizard.Page);
        wizard.Turn(default, 0, Keys("Gwen"));
        wizard.Turn(On(wizard.Layout, MenuCommand.Next), 0, []);
        Assert.Equal(WizardPage.Connection, wizard.Page);
        Assert.Contains(wizard.Layout.Elements, e => e.Text == "TCP/IP");
        wizard.Turn(default, 0, [Return]);
        Assert.Equal(WizardPage.HostOrJoin, wizard.Page);
        wizard.Turn(On(wizard.Layout, MenuCommand.Pick, 0), 0, []);       // Host
        wizard.Turn(default, 0, [Return]);
        Assert.Equal(WizardPage.SessionName, wizard.Page);
        Assert.Contains(wizard.Layout.Elements, e => e.Text.Contains("Gwen's Game", StringComparison.Ordinal));   // 6093 with the player's name
        Assert.Contains(wizard.Layout.Elements, e => e.Text.Contains("192.168.1.20", StringComparison.Ordinal));  // 6023 with the address
        wizard.Turn(default, 0, [Return]);
        Assert.Equal(WizardPage.Adventure, wizard.Page);                    // no save: a new adventure only (v18d)
        wizard.Turn(default, 0, [Return]);
        Assert.Equal(WizardPage.HostPassword, wizard.Page);
        wizard.Turn(default, 0, [.. Keys("door"), Return]);
        Assert.Equal(WizardPage.Done, wizard.Page);
        Assert.Equal(new WizardChoice("Gwen", true, "Gwen's Game", "door", null), wizard.Choice);
        Assert.Equal("Gwen\n", System.Text.Encoding.Latin1.GetString(folder["MRUName.dat"]));
        Assert.Equal("Gwen's Game\n", System.Text.Encoding.Latin1.GetString(folder["MRUGame.dat"]));

        // the next wizard starts from the remembered name; Escape on the first page leaves it
        var again = Wizard(folder);
        Assert.Contains(again.Layout.Elements, e => e.Text == "Gwen");
        again.Turn(default, 0, [Escape]);
        Assert.Equal(WizardPage.Done, again.Page);
        Assert.Null(again.Choice);
    }

    [Fact]
    public void TheWizardFindsTheSessionsAndJoinsALockedOneWithItsPassword()
    {
        var wizard = Wizard([]);
        wizard.Turn(default, 0, [.. Keys("Ann"), Return, Return]);
        wizard.Turn(On(wizard.Layout, MenuCommand.Pick, 1), 0, []);       // Join
        wizard.Turn(default, 0, [Return]);
        Assert.Equal(WizardPage.Address, wizard.Page);
        wizard.Turn(default, 0, [Return]);                                 // the box empty: the LAN
        Assert.Equal("", wizard.Searching);
        Assert.DoesNotContain(wizard.Layout.Elements, e => e.Command == (int)MenuCommand.Pick);      // the empty address is not kept as a blank row
        wizard.Found([]);
        Assert.Equal(WizardPage.Address, wizard.Page);
        Assert.NotNull(wizard.Notice);                                     // 6096 There Are No Sessions To Join
        wizard.Turn(On(wizard.Layout, MenuCommand.Ok), 0, []);
        Assert.Null(wizard.Notice);
        wizard.Turn(default, 0, [Return]);
        SessionLine open = new("10.0.0.2", 47624, "Bo's Game", ["Bo"], "Bo", false, "b"), locked = new("10.0.0.3", 47624, "Cy's Game", ["Cy", "Di"], "Cy", true, "b");
        wizard.Found([open, locked]);
        Assert.Equal(WizardPage.Sessions, wizard.Page);
        Assert.Same(open, wizard.Chosen);
        Assert.Contains(wizard.Layout.Elements, e => e.Text.Contains("Cy's Game (password)", StringComparison.Ordinal));

        // asked again every three seconds
        Assert.Null(wizard.Searching);
        wizard.Turn(default, 3000, []);
        Assert.Equal("", wizard.Searching);
        wizard.Found([open, locked]);

        // INFO shows the players; Next asks the locked session's password
        wizard.Turn(On(wizard.Layout, MenuCommand.Pick, 1), 0, []);
        wizard.Turn(On(wizard.Layout, MenuCommand.Info), 0, []);
        Assert.Equal(WizardPage.Info, wizard.Page);
        Assert.Contains(wizard.Layout.Elements, e => e.Text.Contains("Di", StringComparison.Ordinal));
        wizard.Turn(default, 0, [Return]);
        Assert.Equal(WizardPage.JoinPassword, wizard.Page);
        wizard.Turn(default, 0, [.. Keys("key"), Return]);
        Assert.Equal(new WizardChoice("Ann", false, "", "key", locked), wizard.Choice);

        // a refusal brings the list back with its lines
        wizard.BackToSessions();
        wizard.Warn(["Network Error", "the password is not the game's"]);
        Assert.Equal(WizardPage.Sessions, wizard.Page);
        Assert.Contains(wizard.Layout.Elements, e => e.Text == "the password is not the game's");
    }

    // a game folder with no string table (the English of the screens' texts)
    private sealed class NoTable : WW.Runner.Assets.IGameFiles
    {
        public bool Exists(string path) => false;
        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }

    [Fact]
    public void APacksWordsForTheGamesTextsComeBeforeTheScreensCutThemIntoLines()
    {
        // a pack giving the whole of 5046 (its ~ kept) and one line of 6058; the screens then fill and cut the pack's words
        string? Pack(string english) => english switch
        {
            "Network Error~%s Unable To Join" => "Netzwerkfehler~%s kann nicht beitreten",
            "The Host Has" => "Der Host hat",
            _ => null,
        };
        var words = MultiplayerWords.OfFiles(new NoTable(), MenuTexts.English, Pack);
        Assert.Equal(["Netzwerkfehler", "Gwen kann nicht beitreten"], words.Lines(5046, "Gwen"));
        Assert.Equal("Der Host hat", words.Lines(6058)[1]);
        Assert.Equal(MultiplayerWords.English.Lines(6020), words.Lines(6020));
    }

    private static RoomState Room(params RoomPlayer[] guests) =>
        new("Gwen's Game", [new RoomPlayer("Gwen", false), .. guests], new RoomOptions(), [], "Fixed", []);

    [Fact]
    public void TheRoomsRulesAreTheOriginals()
    {
        var room = Room(new RoomPlayer("Bo", false));
        Assert.Equal(6056, RoomRules.Refuses(room, 1, new RoomAct(RoomActKind.Options, Options: new RoomOptions(Safeguard: 2))));   // the host's only
        Assert.Equal(6056, RoomRules.Refuses(room, 1, new RoomAct(RoomActKind.Start)));
        Assert.Equal(6057, RoomRules.Refuses(room, 0, new RoomAct(RoomActKind.Start)));                                              // Bo not ready
        Assert.Equal(6056, RoomRules.Refuses(room, 0, new RoomAct(RoomActKind.Ready, Ready: true)));                                // the host has no box
        room = RoomRules.Apply(room, 1, new RoomAct(RoomActKind.Ready, Ready: true));
        Assert.True(room.AllReady);
        Assert.Null(RoomRules.Refuses(room, 0, new RoomAct(RoomActKind.Start)));
        Assert.Equal(6055, RoomRules.Refuses(room, 0, new RoomAct(RoomActKind.Options, Options: new RoomOptions(Difficulty: 2))));  // a player is ready
        Assert.True(Room().AllReady);                                                                                                 // a host alone may start

        // the chat: "name> words", its last four lines
        for (var i = 0; i < 6; i++)
        {
            room = RoomRules.Apply(room, i % 2, new RoomAct(RoomActKind.Chat, Text: $"line {i}"));
        }
        Assert.Equal(["Gwen> line 2", "Bo> line 3", "Gwen> line 4", "Bo> line 5"], room.Chat);
        Assert.Equal(new RoomOptions(3, 0, 2), new RoomOptions(9, -1, 3).Within());
        Assert.Equal(new RoomOptions(Talks: 1, TimePhase: 0), new RoomOptions(Talks: 5, TimePhase: -2).Within());
    }

    [Fact]
    public void TheRoomsClicksAndKeysBecomeActs()
    {
        var host = new GameRoom(MultiplayerWords.English, 0, Room(new RoomPlayer("Bo", false)));
        host.Turn(On(host.Layout, MenuCommand.Safeguard, 0), []);
        host.Turn(On(host.Layout, MenuCommand.Difficulty, 2), []);       // the skull slider's third stop
        Assert.Equal(new RoomOptions(0, 2, 1), host.State.Options);         // the host's own room changes at once
        Assert.Equal(2, host.TakeActs().Count);
        host.Turn(On(host.Layout, MenuCommand.StartGame), []);
        Assert.Empty(host.TakeActs());
        Assert.NotNull(host.Notice);                                        // 6057: Bo is not ready
        host.Turn(default, [Return]);
        Assert.Null(host.Notice);
        Assert.DoesNotContain(host.Layout.Fields, f => f.Command == (int)MenuCommand.Ready);

        var player = new GameRoom(MultiplayerWords.English, 1, Room(new RoomPlayer("Bo", false)));
        Assert.DoesNotContain(player.Layout.Fields, f => f.Command == (int)MenuCommand.StartGame);
        player.Turn(On(player.Layout, MenuCommand.Ready), []);
        player.Turn(default, [.. Keys("hello"), Return]);
        player.Turn(default, [Escape]);
        Assert.Equal([new RoomAct(RoomActKind.Ready, Ready: true), new RoomAct(RoomActKind.Chat, Text: "hello"), new RoomAct(RoomActKind.Exit)], player.TakeActs());
        player.Turn(On(player.Layout, MenuCommand.Safeguard, 3), []);
        Assert.NotNull(player.Notice);                                      // 6056: a player cannot change the options
        Assert.Empty(player.TakeActs());
    }

    /// <summary>
    /// v19a: the host's options of ours, Talks and Time-phase, each a heading over its Original and its other button, the chosen one pressed, Original the
    /// default; a click by the host sets them (an act for the players), a player's is refused (6056); each button has its tooltip; nothing overlaps.
    /// </summary>
    [Fact]
    public void TheHostChoosesTheTalksAndTheTimePhase()
    {
        var host = new GameRoom(MultiplayerWords.English, 0, Room(new RoomPlayer("Bo", false)));
        Assert.Equal((RoomOptions.Original, RoomOptions.Original), (host.State.Options.Talks, host.State.Options.TimePhase));
        Assert.Contains(host.Layout.Elements, e => e.Text == "Talks");
        Assert.Contains(host.Layout.Elements, e => e.Text == "Time-phase");
        foreach (var command in new[] { MenuCommand.TalkOption, MenuCommand.TimePhaseOption })
        {
            var buttons = host.Layout.Elements.Where(e => e.Command == (int)command).OrderBy(e => e.Argument).ToList();
            Assert.Equal([true, false], buttons.Select(b => b.Pressed));
            Assert.Equal("Original", buttons[0].Text);
        }
        host.Turn(On(host.Layout, MenuCommand.TalkOption, RoomOptions.Ours), []);
        host.Turn(On(host.Layout, MenuCommand.TimePhaseOption, RoomOptions.Ours), []);
        Assert.Equal(new RoomOptions(Talks: RoomOptions.Ours, TimePhase: RoomOptions.Ours), host.State.Options);
        Assert.True(host.State.Options.ProtectsTalkers && host.State.Options.SharesTimePhase);
        Assert.Equal(2, host.TakeActs().Count);
        Assert.Equal(["Protect", "Shared"], host.Layout.Elements.Where(e => e.Pressed && e.Command is (int)MenuCommand.TalkOption or (int)MenuCommand.TimePhaseOption)
            .Select(e => e.Text));
        Assert.StartsWith("Protect the talker", host.Tips["TalkOption:1"], StringComparison.Ordinal);
        Assert.StartsWith("Shared time-phase", host.Tips["TimePhaseOption:1"], StringComparison.Ordinal);

        // the right column's elements other than a slider's own (its track under its stops) overlap nothing: the moved town, the rules, the new choices
        var column = host.Layout.Elements.Where(e => e.Area.Left >= 424 && e.Area.Bottom <= 400).ToList();
        foreach (var a in column.Where(e => e.Command is not ((int)MenuCommand.Difficulty or (int)MenuCommand.Encounters) && e.Area.Bottom - e.Area.Top > 4))
        {
            foreach (var b in column.Where(e => !ReferenceEquals(e, a) && e != a))
            {
                Assert.False(a.Area.Left < b.Area.Right && b.Area.Left < a.Area.Right && a.Area.Top < b.Area.Bottom && b.Area.Top < a.Area.Bottom,
                    $"{a.Text}{a.Area} overlaps {b.Text}{b.Area}");
            }
        }

        var player = new GameRoom(MultiplayerWords.English, 1, Room(new RoomPlayer("Bo", false)));
        player.Turn(On(player.Layout, MenuCommand.TimePhaseOption, RoomOptions.Ours), []);
        Assert.NotNull(player.Notice);
        Assert.Empty(player.TakeActs());
    }

    /// <summary>
    /// v18h: a chat line as long as the original's text box takes (more than the 60 characters before) is typed whole, the line typed shows its end, and the
    /// box cuts a long line at a space within 46 characters as the original's chat window does, the newest lines shown (v18g: lines stopped at 16 characters).
    /// </summary>
    [Fact]
    public void ALongChatLineIsTypedWholeAndTheBoxWrapsIt()
    {
        var player = new GameRoom(MultiplayerWords.English, 0, Room(new RoomPlayer("Bo", false)));
        var words = string.Join(' ', Enumerable.Range(1, 30).Select(i => $"word{i}"));
        Assert.True(words.Length > 100);
        player.Turn(default, Keys(words));
        Assert.Contains(player.Layout.Elements, e => e.Text == $"> {words[^42..]}_");
        player.Turn(default, [Return]);
        Assert.Equal([new RoomAct(RoomActKind.Chat, Text: words)], player.TakeActs());
        Assert.Equal($"Gwen> {words}", player.State.Chat[^1]);
        var shown = player.Layout.Elements.Where(e => e.Text.StartsWith("Gwen> ", StringComparison.Ordinal) || e.Text.StartsWith("word", StringComparison.Ordinal))
            .Select(e => e.Text).ToList();
        Assert.True(shown.Count > 1, "the long line is not wrapped");
        Assert.All(shown, line => Assert.True(line.Length <= 46, line));
        Assert.Equal($"Gwen> {words}", string.Join(' ', shown));
    }

    /// <summary>
    /// v17c: nothing in the room is clickable where the wizard's Next stood (a quick second click on Next leaves the room alone); a skull slider's stop sets
    /// its value; each player shows its portrait (none: argument -1).
    /// </summary>
    [Fact]
    public void TheRoomKeepsNextsPlaceEmptyAndItsSlidersSetTheirStop()
    {
        var host = new GameRoom(MultiplayerWords.English, 0, Room(new RoomPlayer("Bo", false, 4)));
        Assert.Equal((MenuCommand.None, 0), MenuScreens.Pick(host.Layout, 568, 417));
        host.Turn(On(host.Layout, MenuCommand.Encounters, 0), []);
        host.Turn(On(host.Layout, MenuCommand.Difficulty, 1), []);           // its stop already: nothing to send
        Assert.Equal(new RoomOptions(1, 1, 0), host.State.Options);
        Assert.Single(host.TakeActs());
        Assert.Equal([-1, 4], host.Layout.Fields.Where(f => f.Command == (int)MenuCommand.Player).Select(f => f.Argument));
    }
}
