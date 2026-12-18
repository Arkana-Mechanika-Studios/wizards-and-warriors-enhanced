using WW.Runner.Menus;

namespace WW.Host.Common;

// new: v18a; the multiplayer's screens on the tour (their words measured and shot in a language pack: the project's design notes)
internal static partial class ScreenTour
{
    private const byte KeyReturn = 13;

    // made-up players and sessions (no network): the tour's pictures show every text of the screens
    private static readonly SessionLine OpenSession = new("10.0.0.2", 47624, "Bo's Game", ["Bo"], "Bo", false, "1.2.0");
    private static readonly SessionLine LockedSession = new("10.0.0.3", 47624, "Cy's Game", ["Cy", "Di", "Ed"], "Cy", true, "1.2.0");

    // made-up saves of the host (v18d: the adventure page and its list of saves, the most the folder holds, with long names and a full party)
    private static HostSave[] TourSaves =>
    [
        new(3, "Before the crypt", "Sat Dec 13 21:05:44 2026", ["Gwen", "Bo", "Cy", "Di", "Ed", "Flo"]),
        new(0, "The Village Of Valeia", "Fri Dec 12 18:30:02 2026", ["Gwen"]),
        new(1, "Ishad N'ha's well", "Thu Dec 11 09:12:57 2026", ["Gwendolyn Long", "Bartholomew"]),
        new(4, "Long name of a save game", "Wed Dec 10 23:59:59 2026", ["Gwen", "Bo"]),
        new(5, "Brimloch Roon", "Tue Dec 09 12:00:00 2026", ["Gwen", "Bo", "Cy"]),
        new(6, "", "Mon Dec 08 07:45:10 2026", ["Gwen"]),
        new(2, "The first save", "Sun Dec 07 20:20:20 2026", ["Gwen", "Bo", "Cy", "Di"]),
    ];

    // rule mods with long names (their lines: name, version, hash) for a refusal's notice (v18h)
    private static string[] ManyMods =>
        [.. Enumerable.Range(1, 12).Select(i => $"a-rather-long-rule-mod-name-number-{i} 1.0.{i} 00ff{i:x2}")];

    // the game room's elements whose tooltips the tour shows (v18d): the host's every safeguard, the start town, a stop of each slider and Start, and (v19a)
    // both choices of the talks and the time-phase; a player's Ready
    private static (MenuCommand Command, int Argument)[] HostTips =>
    [
        (MenuCommand.Safeguard, 3), (MenuCommand.Safeguard, 2), (MenuCommand.Safeguard, 1), (MenuCommand.Safeguard, 0), (MenuCommand.StartTown, 0),
        (MenuCommand.Difficulty, 1), (MenuCommand.Encounters, 1), (MenuCommand.StartGame, 0),
        (MenuCommand.TalkOption, 0), (MenuCommand.TalkOption, 1), (MenuCommand.TimePhaseOption, 0), (MenuCommand.TimePhaseOption, 1),
    ];

    /// <summary>
    /// The multiplayer's screens in the given words (a language pack's game texts and our own; <see cref="MultiplayerWords.English"/>): the wizard's every
    /// page, its searching, its notice that no session is found and a host's refusal; the game room as the host and as a player, with chat and the
    /// options, and its notice; the waiting notices and the session's warnings over the multiplayer picture.
    /// </summary>
    public static IEnumerable<TourStop> Multiplayer(WW.Runner.Assets.IGameFiles files, TourWords? words, MenuLayout layout) =>
        Multiplayer(MultiplayerWords.OfFiles(files, words?.Texts ?? MenuTexts.English, words is null ? null : words.Language.GameWords), layout);

    /// <summary>The multiplayer's screens in <paramref name="words"/> (as above).</summary>
    public static IEnumerable<TourStop> Multiplayer(MultiplayerWords words, MenuLayout layout)
    {
        var frames = new MenuFrames(new MenuScreens(layout));
        var folder = new Dictionary<string, byte[]>();
        foreach (var stop in HostsWizard(words, frames, folder))
        {
            yield return stop;
        }
        var wizard = new SessionWizard(words, n => folder.TryGetValue(n, out var b) ? b : null, (n, b) => folder[n] = b, () => "192.168.1.20");
        TourStop Wizard(string name) => Screen("mp-wizard-" + name, wizard.Frame(frames));
        byte[] Typed(string text) => [.. text.Select(c => (byte)c)];

        // a player's wizard (the name the host's wizard remembered): the address, the search, no session, the list, a session's players, its password, a refusal
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn, KeyReturn]);
        wizard.Do(MenuCommand.Pick, 1);
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        yield return Wizard("address");
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        yield return Wizard("searching");
        wizard.Found([]);
        yield return Wizard("no-sessions");
        wizard.Do(MenuCommand.Ok, 0);
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        wizard.Found([OpenSession, LockedSession]);
        yield return Wizard("sessions");
        wizard.Do(MenuCommand.Pick, 1);
        wizard.Do(MenuCommand.Info, 0);
        yield return Wizard("info");
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        yield return Wizard("join-password");
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [.. Typed("key"), KeyReturn]);
        wizard.BackToSessions();
        wizard.Warn([.. words.Lines(5046, "Gwen"), words.Of("mp.refused.ruleMods", "pouches 1.0", words["mp.room.none"])]);
        yield return Wizard("refused");
        // a refusal for many long rule mods: the notice names fewer and counts the rest (v18h)
        var refusal = words.Lines(5046, "Gwen");
        wizard.Warn([.. refusal, SessionNotice.RuleModsReason(words, refusal, ManyMods, ["pouches-that-hold-items 1.0 0a1b"]).Shown]);
        yield return Wizard("refused-many");

        // the game room: the host's, a player's, a refusal's notice
        var room = new RoomState("Gwen's Game", [new RoomPlayer("Gwen", false, 0), new RoomPlayer("Bo", true, 3), new RoomPlayer("Cy", false, 7)],
            new RoomOptions(), ["Gwen> " + words["mp.room.chat"], "Bo> ...", "Cy> Hello all, ready when you are: one moment, choosing my party!"], "Fixed", ["pouches 1.0"]);
        var host = new GameRoom(words, 0, room);
        yield return Screen("mp-room-host", host.Frame(frames));
        foreach (var (command, argument) in HostTips)
        {
            yield return Tip($"mp-room-tip-{command.ToString().ToLowerInvariant()}-{argument}", host, frames, command, argument);
        }
        // the host's options of ours chosen (v19a: Protect the talker, Shared time-phase)
        yield return Screen("mp-room-host-ours", new GameRoom(words, 0, room with { Options = new RoomOptions(Talks: RoomOptions.Ours, TimePhase: RoomOptions.Ours) })
            .Frame(frames));
        var player = new GameRoom(words, 1, room);
        yield return Screen("mp-room-player", player.Frame(frames));
        yield return Tip("mp-room-tip-ready", player, frames, MenuCommand.Ready, 0);
        host.Warn(words.Lines(6057));
        yield return Screen("mp-room-notice", host.Frame(frames));
        host.Warn([words["mp.notice.badSave"]]);
        yield return Screen("mp-room-bad-save", host.Frame(frames));

        // the waits and the session's end over the multiplayer picture
        yield return Screen("mp-connecting", SessionNotice.Wait(frames, words.Lines(6086)));
        yield return Screen("mp-waiting", SessionNotice.Wait(frames, words.Lines(5033)));
        yield return Screen("mp-ended", SessionNotice.Over(frames, words.Lines(6058), words));
        yield return Screen("mp-cannot-host", SessionNotice.Over(frames, [words.Of("mp.notice.cannotHost", "47624", "Only one usage of each socket address is normally permitted.")],
            words));
    }

    // the host's wizard (its name remembered in folder): the name, the connection, Host or Join, the session's name, the adventure (v18d: a new one, a
    // save, the saves' list), the password; and a host without a save
    private static IEnumerable<TourStop> HostsWizard(MultiplayerWords words, MenuFrames frames, Dictionary<string, byte[]> folder)
    {
        var wizard = new SessionWizard(words, n => folder.TryGetValue(n, out var b) ? b : null, (n, b) => folder[n] = b, () => "192.168.1.20", TourSaves);
        TourStop Wizard(string name) => Screen("mp-wizard-" + name, wizard.Frame(frames));
        byte[] Typed(string text) => [.. text.Select(c => (byte)c)];

        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, Typed("Gwen"));
        yield return Wizard("name");
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        yield return Wizard("connection");
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        yield return Wizard("host-or-join");
        wizard.Do(MenuCommand.Pick, 0);
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        yield return Wizard("session-name");
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        yield return Wizard("adventure");
        wizard.Do(MenuCommand.Pick, 0);
        yield return Wizard("adventure-new");
        wizard.Do(MenuCommand.Pick, 1);
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        yield return Wizard("saves");
        wizard.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn]);
        yield return Wizard("host-password");

        // a host without a save: the adventure page has only New adventure
        var fresh = new SessionWizard(words, _ => null, (_, _) => { }, () => "192.168.1.20");
        fresh.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [.. Typed("Gwen"), KeyReturn, KeyReturn]);
        fresh.Do(MenuCommand.Pick, 0);
        fresh.Turn(0, 0, WW.HostApi.PointerButtons.None, 0, [KeyReturn, KeyReturn]);
        yield return Screen("mp-wizard-adventure-no-save", fresh.Frame(frames));
    }

    // the room with the pointer resting on an element (its middle) and the room's tooltips as the values a skin reads (as the program gives them)
    private static TourStop Tip(string name, GameRoom room, MenuFrames frames, MenuCommand command, int argument)
    {
        var values = new WW.Runner.Walk.PanelValues { Texts = room.Tips.ToDictionary(t => t.Key + Ui.SkinHover.TagSuffix, t => t.Value) };
        return new TourStop(name, room.Frame(frames), null, [], values, room.Middle(command, argument));
    }
}
