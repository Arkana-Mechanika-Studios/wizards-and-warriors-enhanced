using WW.Core.Screens;
using static WW.Runner.Menus.MultiplayerWords;

namespace WW.Runner.Menus;

/// <summary>
/// The game room's options: the host's choice, the original's defaults (PC Guard, difficulty and frequency at value 1). Every player starts in Valeia
/// (<see cref="StartTown"/>): the room's choice of town is gone (v18d).
/// </summary>
/// <param name="Safeguard">The safeguard (<c>gSafeMode</c>: 3 Safe, 2 Protected, 1 PC Guard, 0 Deathmatch; 6053 to 6050).</param>
/// <param name="Difficulty">The monsters' difficulty (0 easy, 1 normal, 2 hard: the options book's 4022 to 4024).</param>
/// <param name="Encounters">The encounters' frequency (0 seldom, 1 average, 2 often: 4025 to 4027).</param>
/// <param name="Talks">The talks (ours, D17): 0 Original (the world runs on while a player talks), 1 Protect the talker.</param>
/// <param name="TimePhase">The time-phase (ours, D18): 0 Original (real time only, no pause), 1 Shared time-phase with the host's pause.</param>
// orig: DoGameCreation_NoWOL_ (mpconn.c; not written in the project): g_gameOptions, the skull sliders and the town buttons it loads
// new: v19a, Talks and TimePhase (the user, 2026-12-13 and 2026-12-14: host options, the original's way the default)
public sealed record RoomOptions(int Safeguard = 1, int Difficulty = 1, int Encounters = 1, int Talks = RoomOptions.Original, int TimePhase = RoomOptions.Original)
{
    /// <summary>The original's way of a host option of ours (Talks, TimePhase): the default.</summary>
    public const int Original = 0;

    /// <summary>The other choice of a host option of ours: Protect the talker (Talks), Shared time-phase (TimePhase).</summary>
    public const int Ours = 1;

    /// <summary>The talker is protected (D17).</summary>
    public bool ProtectsTalkers => Talks == Ours;

    /// <summary>The time-phase is shared, with the host's pause (D18).</summary>
    public bool SharesTimePhase => TimePhase == Ours;

    /// <summary>The highest value of the difficulty and the frequency.</summary>
    public const int Most = 2;

    /// <summary>
    /// The town every player starts in: Valeia, the village (the shipped town button ICTOWN0, 8750). The room chose among the three towns until v18d; nothing in
    /// a save says which towns its party has reached (a member's home town, <c>pc +0x2764</c>, is only the town it last came back to), so the choice is gone.
    /// </summary>
    // new: v18d (the user, 2026-12-13: a start town limited to the towns reached, else removed)
    public const int StartTown = 0;

    /// <summary>The options with every value inside its range.</summary>
    public RoomOptions Within() =>
        new(Math.Clamp(Safeguard, 0, 3), Math.Clamp(Difficulty, 0, Most), Math.Clamp(Encounters, 0, Most), Math.Clamp(Talks, Original, Ours), Math.Clamp(TimePhase, Original, Ours));
}

/// <summary>A player in the game room: its name, its Ready box and its member's portrait.</summary>
/// <param name="Name">The player's name.</param>
/// <param name="Ready">Its Ready box.</param>
/// <param name="Portrait">The portrait of its roster's first member (<c>PCHEADnn</c>), -1 for a player without one (ours: the room shows each player's face).</param>
// orig: gPlayerIds and g_gameOptions' ready words (+16, six ints) (mpconn.c, MPC_AnyReady_)
public sealed record RoomPlayer(string Name, bool Ready, int Portrait = -1)
{
    /// <summary>The portrait of a roster file's first member (its portrait as the inn shows it), -1 for no roster or an empty one.</summary>
    // new: the room's faces; LevelLoader.PortraitOf reads a record's portrait as LoadPortrait_ does
    public static int PortraitOf(byte[]? roster)
    {
        var file = new WW.Content.Saves.RosterFile(roster);
        return Core.Screens.RosterRules.Listed(file) is [var first, ..] ? Walk.LevelLoader.PortraitOf(file.RecordOf(file.Read(first))) : -1;
    }
}

/// <summary>What every player's game room shows: the session's name, the players (the host's first), the options, the chat's lines, the rules (read-only).</summary>
/// <param name="Session">The session's name.</param>
/// <param name="Players">The players, the host's first.</param>
/// <param name="Options">The host's options.</param>
/// <param name="Chat">The chat box's lines, the newest last ("name> words").</param>
/// <param name="Rules">The rules the session plays (Classic or Fixed and the switches), shown read-only (ours).</param>
/// <param name="RuleMods">The rule mods it plays (each "id version"), shown read-only (ours).</param>
// new: the original's game room kept these in globals on each machine, sent by its pregame messages (network.c's sys_pregame_msg)
public sealed record RoomState(string Session, IReadOnlyList<RoomPlayer> Players, RoomOptions Options, IReadOnlyList<string> Chat, string Rules,
    IReadOnlyList<string> RuleMods)
{
    /// <summary>The chat lines a room keeps.</summary>
    public const int ChatLines = 4;

    /// <summary>Whether a player but the host ticked Ready.</summary>
    // orig: MPC_AnyReady_ (mpconn.c): any player with an id and its ready word
    public bool AnyReady => Players.Skip(1).Any(p => p.Ready);

    /// <summary>Whether every player but the host ticked Ready.</summary>
    public bool AllReady => Players.Skip(1).All(p => p.Ready);
}

/// <summary>What a player does in the game room.</summary>
// new: the original's room acted on its globals and its pregame messages; ours are what a player's room asks the host
public enum RoomActKind
{
    /// <summary>The Ready box ticked or cleared (<see cref="RoomAct.Ready"/>).</summary>
    Ready,
    /// <summary>A line of chat (<see cref="RoomAct.Text"/>).</summary>
    Chat,
    /// <summary>The host's options changed (<see cref="RoomAct.Options"/>).</summary>
    Options,
    /// <summary>The host starts the game.</summary>
    Start,
    /// <summary>The player leaves the room (6007 Exit).</summary>
    Exit,
}

/// <summary>One act of a player in the game room.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Ready">The Ready box's new state.</param>
/// <param name="Text">The chat's words.</param>
/// <param name="Options">The new options.</param>
// new: no original counterpart (see RoomActKind)
public sealed record RoomAct(RoomActKind Kind, bool Ready = false, string Text = "", RoomOptions? Options = null);

/// <summary>
/// The game room's rules, as the host applies them: only the host changes the options (6056), and only while no player is ready (6055); the host starts
/// only when every player is ready (6057); a chat line is "name&gt; words" in every player's box.
/// </summary>
// orig: DoGameCreation_NoWOL_ (mpconn.c; not written in the project): its errors 6055 to 6057, its chat line "%s> %s", MPC_AnyReady_
public static class RoomRules
{
    /// <summary>The error string of an act the rules refuse (6055, 6056, 6057), null when allowed; <paramref name="player"/> 0 is the host.</summary>
    public static int? Refuses(RoomState state, int player, RoomAct act) => act.Kind switch
    {
        RoomActKind.Options when player != 0 => 6056,
        RoomActKind.Options when state.AnyReady => 6055,
        RoomActKind.Start when player != 0 => 6056,
        RoomActKind.Start when !state.AllReady => 6057,
        RoomActKind.Ready when player == 0 => 6056,
        _ => null,
    };

    /// <summary>The room after an allowed act of <paramref name="player"/> (0 the host): its Ready box, its chat line, the options.</summary>
    public static RoomState Apply(RoomState state, int player, RoomAct act)
    {
        if (Refuses(state, player, act) is not null || player < 0 || player >= state.Players.Count)
        {
            return state;
        }
        return act.Kind switch
        {
            RoomActKind.Ready => state with { Players = [.. state.Players.Select((p, i) => i == player ? p with { Ready = act.Ready } : p)] },
            RoomActKind.Chat when act.Text.Trim().Length > 0 => state with { Chat = [.. state.Chat.Append($"{state.Players[player].Name}> {act.Text.Trim()}").TakeLast(RoomState.ChatLines)] },
            RoomActKind.Options when act.Options is { } options => state with { Options = options.Within() },
            _ => state,
        };
    }
}

/// <summary>
/// One player's game room: the players and their Ready boxes, the host's options (the safeguard, the monsters' difficulty and the encounters' frequency), the
/// start town (Valeia, shown), the rules shown read-only, the chat box, Ready, Start and Exit; a tooltip for each option, the town, Ready and Start (<see cref="Tips"/>). A click the rules refuse shows the original's error over the room
/// (6055, 6056, 6057); an allowed one waits in <see cref="TakeActs"/> for the host (the host's own room applies them itself). The original's room pictures are
/// not shipped (<c>wolai/pregame</c>) and its code is not written in the project: its places are ours, in our menus' look (D12).
/// </summary>
// orig: DoGameCreation_NoWOL_ (mpconn.c; not written in the project): the room's texts, pictures (start, exit, the towns, the check box, the
// skull slider) and chat format are named there
public sealed class GameRoom(MultiplayerWords words, int me, RoomState state)
{
    private const byte Backspace = 8, Return = 13, Escape = 27;
    // the longest chat line typed: the original's text box holds 255 characters (and took keys while the line drawn was under 389 pixels wide, a width our
    // fonts do not share); the box's lines are cut at 46 characters at a space, as its chat window cuts them, the newest six shown (they fit the panel); the
    // line typed shows its last 42 characters
    // orig: DoGameCreation_NoWOL_ (mpconn.c; not written in the project): TextBox_Create(256), Font_StrWidth(6, ...) < 389, ChatWindow_Create(46, 20)
    // orig: ChatWindow_AddLine_ (wbutton.c): a line of 46 characters or more cut at its last space before the 46th
    private const int LongestChat = 255, ChatWidth = 46, ShownChatLines = 6, ShownTyped = 42;

    private readonly List<RoomAct> _acts = [];
    private IReadOnlyList<string>? _notice;
    private string _typing = "";

    /// <summary>The room as the host last sent it.</summary>
    public RoomState State { get; private set; } = state;

    /// <summary>This player's place in <see cref="RoomState.Players"/> (0 the host).</summary>
    public int Me { get; set; } = me;

    /// <summary>This player is the host.</summary>
    public bool IsHost => Me == 0;

    /// <summary>The chat line being typed.</summary>
    public string Typing => _typing;

    /// <summary>A warning shown over the room, null while none.</summary>
    public IReadOnlyList<string>? Notice => _notice;

    /// <summary>The room as the host sends it now.</summary>
    public void Update(RoomState room) => State = room;

    /// <summary>Shows a warning over the room (6058 The Host Has Left The Game).</summary>
    public void Warn(IReadOnlyList<string> lines) => _notice = lines;

    /// <summary>The acts allowed since the last call, in order (to the host, or applied by the host's own room).</summary>
    public IReadOnlyList<RoomAct> TakeActs()
    {
        var acts = _acts.ToArray();
        _acts.Clear();
        return acts;
    }

    /// <summary>One turn from a host's pointer (640 x 480) and its buttons: as <see cref="Turn(ScreenPointer, IReadOnlyList{byte})"/>.</summary>
    public void Turn(short x, short y, WW.HostApi.PointerButtons buttons, IReadOnlyList<byte> typed) =>
        Turn(new ScreenPointer(x, y, (ScreenButtons)(byte)buttons), typed);

    /// <summary>The room drawn as one of our menus' frames.</summary>
    public WW.HostApi.ScreenFrame Frame(MenuFrames frames) => frames.Frame(Layout, Set);

    /// <summary>One turn: the keys typed go to the chat line (Return sends it), a click to the room's buttons.</summary>
    public void Turn(ScreenPointer pointer, IReadOnlyList<byte> typed)
    {
        if (_notice is not null)
        {
            if (typed.Count > 0 || (pointer.Clicked && MenuScreens.Pick(Layout, pointer.X, pointer.Y).Command == MenuCommand.Ok))
            {
                _notice = null;
            }
            return;
        }
        foreach (var key in typed)
        {
            if (key == Return)
            {
                Act(new RoomAct(RoomActKind.Chat, Text: _typing));
                _typing = "";
            }
            else if (key == Escape)
            {
                _acts.Add(new RoomAct(RoomActKind.Exit));       // the menu key leaves the room as Exit does
            }
            else if (key == Backspace)
            {
                _typing = _typing.Length > 0 ? _typing[..^1] : _typing;
            }
            else if (key >= 32 && _typing.Length < LongestChat)
            {
                _typing += (char)key;
            }
        }
        if (pointer.Clicked && MenuScreens.Pick(Layout, pointer.X, pointer.Y) is var (command, argument) && command != MenuCommand.None)
        {
            Do(command, argument);
        }
    }

    /// <summary>A command of the room's buttons.</summary>
    public void Do(MenuCommand command, int argument)
    {
        var o = State.Options;
        switch (command)
        {
            case MenuCommand.Ready:
                Act(new RoomAct(RoomActKind.Ready, Ready: !State.Players[Me].Ready));
                break;
            case MenuCommand.Safeguard:
                Act(new RoomAct(RoomActKind.Options, Options: o with { Safeguard = argument }));
                break;
            case MenuCommand.Difficulty when argument != o.Difficulty:
                Act(new RoomAct(RoomActKind.Options, Options: (o with { Difficulty = argument }).Within()));
                break;
            case MenuCommand.Encounters when argument != o.Encounters:
                Act(new RoomAct(RoomActKind.Options, Options: (o with { Encounters = argument }).Within()));
                break;
            case MenuCommand.TalkOption when argument != o.Talks:
                Act(new RoomAct(RoomActKind.Options, Options: (o with { Talks = argument }).Within()));
                break;
            case MenuCommand.TimePhaseOption when argument != o.TimePhase:
                Act(new RoomAct(RoomActKind.Options, Options: (o with { TimePhase = argument }).Within()));
                break;
            case MenuCommand.StartGame:
                Act(new RoomAct(RoomActKind.Start));
                break;
            case MenuCommand.ExitRoom:
                _acts.Add(new RoomAct(RoomActKind.Exit));
                break;
        }
    }

    // an act the rules refuse shows its error; an allowed one goes to the host (the host's own room is applied at once, as the host does a player's)
    private void Act(RoomAct act)
    {
        if (RoomRules.Refuses(State, Me, act) is { } error)
        {
            _notice = words.Lines(error);
            return;
        }
        if (act.Kind == RoomActKind.Chat && act.Text.Trim().Length == 0)
        {
            return;
        }
        _acts.Add(act);
        if (IsHost && act.Kind != RoomActKind.Start)
        {
            State = RoomRules.Apply(State, Me, act);
        }
    }

    /// <summary>
    /// The room's elements: the session's name; the players (6054 Max Players: 6), each with its member's portrait, its name and its state (the host, 6049
    /// Ready, or the shipped NOT READY mark), the six places in two columns; the chat box with its lines and its line typed; in the multiplayer picture's
    /// column the safeguard (6053 to 6050), the start town (Valeia's shipped town button ICTOWN0, not a choice, its name 8750 beside it), the monsters'
    /// difficulty (4022 to 4024) and the encounters' frequency (4025 to 4027) on skull sliders, the rules; in its lower panel the host's choices of ours
    /// (the talks and the time-phase, v19a); Ready (a player's), Start Game (6006, the host's) and Exit (6007), above the place where the wizard's Next stood
    /// (a quick second click on Next leaves nothing). A warning's lines and button instead.
    /// </summary>
    // new: the places are ours (the original's room code is not written in the project and its pictures not shipped, D28)
    public ScreenLayout Layout
    {
        get
        {
            if (_notice is { } notice)
            {
                return SessionNotice.Over(notice, words);
            }
            var elements = new List<ScreenElement> { Text(412, 8, 632, 32, State.Session) };
            Players(elements);
            Chat(elements);
            Options(elements);
            var mods = State.RuleMods.Count == 0 ? words["mp.room.none"] : string.Join(", ", State.RuleMods);
            elements.Add(Text(430, 260, 610, 276, words.Of("mp.room.rules", State.Rules), MultiplayerLook.Line));
            elements.Add(Text(430, 278, 610, 294, words.Of("mp.room.ruleMods", mods), MultiplayerLook.Line));
            HostChoices(elements);
            if (DeviceCheck is not null)
            {
                elements.Add(Text(414, 407, 630, 424, words["mp.key.backup"], MultiplayerLook.Help));
                elements.Add(Text(414, 431, 630, 448, words.Of("mp.key.file", DeviceCheck), MultiplayerLook.Help));
            }
            elements.Add(IsHost
                ? Button(MenuCommand.StartGame, 0, ButtonLeft, ButtonTop, ButtonLeft + 83, ButtonTop + 18, words.Game(6006))
                : Button(MenuCommand.Ready, 0, ButtonLeft, ButtonTop - 1, ButtonLeft + 83, ButtonTop + 19, words.Game(6049), State.Players[Me].Ready));
            elements.Add(Button(MenuCommand.ExitRoom, 0, ButtonLeft + 96, ButtonTop, ButtonLeft + 179, ButtonTop + 18, words.Game(6007)));
            return new ScreenLayout(elements);
        }
    }

    /// <summary>The picture set a skin draws the room over: the room's, or the request box's while a warning shows.</summary>
    public int Set => _notice is null ? MultiplayerLook.RoomSet : MultiplayerLook.NoticeSet;

    /// <summary>Local file suffix only. Keep the private code out of the room and chat.</summary>
    public string? DeviceCheck { get; init; }

    // Start Game or Ready, and Exit: in the column's lower panel, above the wizard's Next (527,408 to 610,426)
    private const int ButtonLeft = 431, ButtonTop = 380;

    // the players' panel: its heading, the six places (two columns of three), each a portrait in its frame, a name and a state; the empty places' frames
    private void Players(List<ScreenElement> elements)
    {
        const int Left = 20, Top = 88, ColumnStep = 192, RowStep = 58, Portrait = 50, PortraitHeight = 55;
        elements.Add(Text(14, 62, 404, 264, "", MultiplayerLook.Panel));
        elements.Add(Text(20, 66, 398, 82, words.Game(6054), MultiplayerLook.Heading));
        for (var i = 0; i < MostPlayers; i++)
        {
            var (x, y) = (Left + (i % 2 * ColumnStep), Top + (i / 2 * RowStep));
            elements.Add(Text(x - 1, y - 1, x + Portrait + 1, y + PortraitHeight + 1, "", MultiplayerLook.PortraitFrame) with { Pressed = i == Me });
            if (i >= State.Players.Count)
            {
                continue;
            }
            var player = State.Players[i];
            elements.Add(new ScreenElement((int)MenuCommand.Player, player.Portrait, new ScreenArea(x, y, x + Portrait, y + PortraitHeight), ScreenElementKind.Portrait));
            elements.Add(Text(x + 58, y + 4, x + 184, y + 22, player.Name, MultiplayerLook.Name));
            elements.Add(i == 0 ? Text(x + 58, y + 28, x + 184, y + 46, words["mp.room.host"], MultiplayerLook.State)
                : player.Ready ? Text(x + 58, y + 28, x + 184, y + 46, words.Game(6049), MultiplayerLook.State)
                : Text(x + 58, y + 26, x + 107, y + 51, "", MultiplayerLook.NotReady));
        }
    }

    // the players a room shows (6054 Max Players: 6)
    private const int MostPlayers = 6;

    // the chat box: its panel, its last lines and the line typed (or the hint)
    private void Chat(List<ScreenElement> elements)
    {
        elements.Add(Text(14, 272, 404, 458, "", MultiplayerLook.Panel));
        var lines = State.Chat.SelectMany(line => Wrap(line, ChatWidth)).TakeLast(ShownChatLines).ToList();
        for (var i = 0; i < lines.Count; i++)
        {
            elements.Add(Text(24, 280 + (i * 22), 394, 300 + (i * 22), lines[i], MultiplayerLook.Line));
        }
        var typed = _typing.Length > ShownTyped ? _typing[^ShownTyped..] : _typing;
        elements.Add(Button(MenuCommand.ChatLine, 0, 22, 426, 396, 450, _typing.Length > 0 ? $"> {typed}_" : words["mp.room.chat"], pressed: true)
            with { Kind = ScreenElementKind.NameBar });
    }

    // the host's options in the column's upper panel: the safeguard's four buttons, the start town (Valeia's button, shown pressed and not clicked) and its
    // name, the two sliders
    private void Options(List<ScreenElement> elements)
    {
        var o = State.Options;
        const int TownLeft = 436;
        elements.Add(Text(424, 72, 616, 86, words["mp.room.safeguard"], MultiplayerLook.Heading));
        int[] safeguards = [3, 2, 1, 0];
        for (var i = 0; i < safeguards.Length; i++)
        {
            var (left, top) = (i % 2 == 0 ? 430 : 526, i < 2 ? 89 : 109);
            elements.Add(Button(MenuCommand.Safeguard, safeguards[i], left, top, left + 83, top + 18, words.Game(6050 + safeguards[i]), o.Safeguard == safeguards[i]));
        }
        elements.Add(Button(MenuCommand.StartTown, RoomOptions.StartTown, TownLeft, 132, TownLeft + 41, 172, "", pressed: true) with { Inert = true });
        elements.Add(Text(482, 136, 616, 150, words["mp.room.town"], MultiplayerLook.Heading));
        elements.Add(Text(482, 154, 616, 170, words.Game(TownNames + RoomOptions.StartTown), MultiplayerLook.Line));
        Slider(elements, 176, words["mp.room.difficulty"], MenuCommand.Difficulty, o.Difficulty, words.Game(4022 + o.Difficulty));
        Slider(elements, 216, words["mp.room.encounters"], MenuCommand.Encounters, o.Encounters, words.Game(4025 + o.Encounters));
    }

    // the host's choices of ours (v19a: D17 and D18) in the column's lower panel, over Start and Exit: the talks (Original, Protect) and the time-phase
    // (Original, Shared), each a heading over its two buttons, the chosen one pressed
    private void HostChoices(List<ScreenElement> elements)
    {
        var o = State.Options;
        elements.Add(Text(430, 306, 513, 320, words["mp.room.talks"], MultiplayerLook.Heading));
        elements.Add(Text(526, 306, 609, 320, words["mp.room.timePhase"], MultiplayerLook.Heading));
        elements.Add(Button(MenuCommand.TalkOption, RoomOptions.Original, 430, 323, 513, 341, words["mp.room.original"], o.Talks == RoomOptions.Original));
        elements.Add(Button(MenuCommand.TalkOption, RoomOptions.Ours, 430, 344, 513, 362, words["mp.room.protect"], o.Talks == RoomOptions.Ours));
        elements.Add(Button(MenuCommand.TimePhaseOption, RoomOptions.Original, 526, 323, 609, 341, words["mp.room.original"], o.TimePhase == RoomOptions.Original));
        elements.Add(Button(MenuCommand.TimePhaseOption, RoomOptions.Ours, 526, 344, 609, 362, words["mp.room.shared"], o.TimePhase == RoomOptions.Ours));
    }

    // the towns' names (8750 Valeia, the village); the options book's "Safemode Override:" (the key's name in the tooltips)
    private const int TownNames = 8750, OverrideKey = 4325;

    /// <summary>The middle of the room's element of <paramref name="command"/> and <paramref name="argument"/> (the screen's pixels): where the tour rests the pointer.</summary>
    // new: v18d (the screen tour's tooltip stops)
    public (short X, short Y) Middle(MenuCommand command, int argument)
    {
        var area = Layout.Elements.First(e => e.Command == (int)command && e.Argument == argument).Area;
        return ((short)((area.Left + area.Right) / 2), (short)((area.Top + area.Bottom) / 2));
    }

    /// <summary>
    /// The room's tooltips (ours, v18d: the original's room has only the names) by element, "Command:argument" as a skin names a command: each safeguard as the
    /// multiplayer design note's table gives it (the override key named as the options book names it, 4325), the start town, the monsters' and encounters'
    /// stops, Ready and Start Game. A host shows one when the pointer rests on its element, as its other screens' tooltips.
    /// </summary>
    // new: v18d (the user, 2026-12-13)
    public IReadOnlyDictionary<string, string> Tips
    {
        get
        {
            var key = words.Game(OverrideKey).Trim().TrimEnd(':').Trim();
            var tips = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [$"{MenuCommand.Safeguard}:3"] = words.Of("mp.tip.safe", key),
                [$"{MenuCommand.Safeguard}:2"] = words.Of("mp.tip.protected", key),
                [$"{MenuCommand.Safeguard}:1"] = words.Of("mp.tip.guard", key),
                [$"{MenuCommand.Safeguard}:0"] = words["mp.tip.deathmatch"],
                [$"{MenuCommand.StartTown}:{RoomOptions.StartTown}"] = words["mp.tip.town"],
                [$"{MenuCommand.Ready}:0"] = words["mp.tip.ready"],
                [$"{MenuCommand.StartGame}:0"] = words["mp.tip.start"],
                [$"{MenuCommand.TalkOption}:{RoomOptions.Original}"] = words["mp.tip.talksOriginal"],
                [$"{MenuCommand.TalkOption}:{RoomOptions.Ours}"] = words["mp.tip.protect"],
                [$"{MenuCommand.TimePhaseOption}:{RoomOptions.Original}"] = words["mp.tip.timeOriginal"],
                [$"{MenuCommand.TimePhaseOption}:{RoomOptions.Ours}"] = words["mp.tip.shared"],
            };
            for (var v = 0; v <= RoomOptions.Most; v++)
            {
                tips[$"{MenuCommand.Difficulty}:{v}"] = words["mp.tip.monsters"];
                tips[$"{MenuCommand.Encounters}:{v}"] = words["mp.tip.encounters"];
            }
            return tips;
        }
    }

    // a skull slider (the original's, ours drawn with the options book's skull): its label and value, its track, and a stop a value at each of its three
    // places, the value's stop pressed (the skull on it)
    private static void Slider(List<ScreenElement> elements, int top, string label, MenuCommand command, int value, string shown)
    {
        elements.Add(Text(430, top, 520, top + 14, label, MultiplayerLook.Heading));
        elements.Add(Text(520, top, 610, top + 14, shown, MultiplayerLook.Line));
        elements.Add(Text(444, top + 26, 596, top + 29, "", MultiplayerLook.Track));
        for (var v = 0; v <= RoomOptions.Most; v++)
        {
            var centre = 446 + (v * 74);
            elements.Add(Button(command, v, centre - 18, top + 17, centre + 18, top + 38, "", v == value));
        }
    }
}
