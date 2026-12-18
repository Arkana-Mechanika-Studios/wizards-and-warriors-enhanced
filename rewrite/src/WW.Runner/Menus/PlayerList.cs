using System.Globalization;
using WW.Core.Screens;
using WW.Runner.Walk;
using static WW.Runner.Menus.MultiplayerWords;

namespace WW.Runner.Menus;

/// <summary>One player of a running session as the host's player list shows it (R6).</summary>
/// <param name="Seat">Its seat's number (0 the host's).</param>
/// <param name="Name">The player's name (the room's).</param>
/// <param name="Character">Its character's name, null before it chose one at its inn.</param>
/// <param name="Place">Where it is: the world, its town, away (dropped or kicked, its seat kept).</param>
/// <param name="PingMs">The connection's round trip in milliseconds (0 for the host's own player, and away).</param>
/// <param name="Banned">The host banned it for the session (it cannot come back).</param>
// new: no original counterpart (Matchmaker Online's lobby listed its users, 6008 to 6010; the game's own session had no list)
public sealed record SessionPlayer(int Seat, string Name, string? Character, SeatPlace Place, int PingMs, bool Banned = false)
{
    /// <summary>The host's own player.</summary>
    public bool IsHost => Seat == 0;
}

/// <summary>
/// The host's player list of a running session and its question before a kick (R6), drawn as our menus' frame over the world, which runs on: each player's
/// name, character, place (in the world, in its town, away, banned) and ping, and for each other player still in the session 6009 Kick User; the question
/// names the player, takes a reason typed (or none) and offers 6009 Kick User, 6010 Ban User and 6028 Cancel. A choice gives the kick to the host
/// (<see cref="TakeKick"/>); Back (or Escape) leaves the list.
/// </summary>
// new: no original counterpart (the texts 6009, 6010 and 6028 are Matchmaker Online's lobby's, 8512 a hub ball's help never shown)
public sealed class PlayerList(MultiplayerWords words)
{
    /// <summary>The most characters of a reason.</summary>
    public const int ReasonLength = 80;

    private const int BackspaceKey = 8, EnterKey = 13, EscapeKey = 27, FirstPrintable = 32, LastPrintable = 255, DeleteKey = 127;
    private const int RowTop = 128, RowStep = 34, RowHeight = 26, HeadTop = 96, Caret = 95;

    // the columns: the player, its character, where it is, its ping, the kick button
    private static ReadOnlySpan<int> Lefts => [20, 166, 326, 456, 536];
    private static ReadOnlySpan<int> Rights => [159, 319, 449, 529, 619];

    private (int Seat, string Reason, bool Ban)? _kick;

    /// <summary>The players as the host last listed them, the host's first.</summary>
    public IReadOnlyList<SessionPlayer> Players { get; set; } = [];

    /// <summary>The player the question before a kick is about, null while the list shows.</summary>
    public SessionPlayer? Asking { get; private set; }

    /// <summary>The reason typed in the question.</summary>
    public string Reason { get; private set; } = "";

    /// <summary>The list was left (Back, Escape).</summary>
    public bool Closed { get; private set; }

    /// <summary>The kick the host chose since the last call (its seat, reason, ban), once: the host's network applies it.</summary>
    public (int Seat, string Reason, bool Ban)? TakeKick()
    {
        var kick = _kick;
        _kick = null;
        return kick;
    }

    /// <summary>A click's command: a row's Kick User asks the question; in it Kick User and Ban User choose, Cancel goes back; the list's Back closes it.</summary>
    public void Click(MenuCommand command, int argument)
    {
        if (Asking is { } asked)
        {
            switch (command)
            {
                case MenuCommand.Kick or MenuCommand.Ban:
                    Choose(asked, command == MenuCommand.Ban);
                    break;
                case MenuCommand.Back:
                    Asking = null;
                    break;
            }
            return;
        }
        if (command == MenuCommand.Kick && Players.FirstOrDefault(p => p.Seat == argument) is { } player && Kickable(player))
        {
            (Asking, Reason) = (player, "");
        }
        else if (command == MenuCommand.Back)
        {
            Closed = true;
        }
    }

    /// <summary>The menus' keys: Back goes back (the question to the list, the list closed).</summary>
    public void Press(MenuKey key)
    {
        if (key == MenuKey.Back)
        {
            Click(MenuCommand.Back, 0);
        }
    }

    /// <summary>The keys typed: in the question a reason's letters (Backspace takes one off, Enter kicks, Escape cancels); in the list Escape goes back.</summary>
    public void Type(IReadOnlyList<byte> typed)
    {
        ArgumentNullException.ThrowIfNull(typed);
        foreach (var key in typed)
        {
            if (Asking is not { } asked)
            {
                if (key == EscapeKey)
                {
                    Closed = true;
                }
                continue;
            }
            switch (key)
            {
                case EscapeKey:
                    Asking = null;
                    break;
                case EnterKey:
                    Choose(asked, ban: false);
                    break;
                case BackspaceKey when Reason.Length > 0:
                    Reason = Reason[..^1];
                    break;
                case >= FirstPrintable and <= LastPrintable when key != DeleteKey && Reason.Length < ReasonLength:
                    Reason += (char)key;
                    break;
            }
        }
    }

    // a player the host may kick: another player in the session, not banned, not away
    private static bool Kickable(SessionPlayer player) => !player.IsHost && !player.Banned && player.Place is not (SeatPlace.Away or SeatPlace.Inn);

    // the kick chosen: the host's network applies it at its next frame; the list again
    private void Choose(SessionPlayer player, bool ban)
    {
        _kick = (player.Seat, Reason.Trim(), ban);
        Asking = null;
    }

    /// <summary>The list or the question as our menus' layout.</summary>
    public ScreenLayout Layout() => Asking is { } asked ? Question(asked) : List();

    /// <summary>The tooltips of the buttons of ours shown, by "Command:argument".</summary>
    public IReadOnlyDictionary<string, string> Tips
    {
        get
        {
            var tips = new Dictionary<string, string>();
            if (Asking is { } asked)
            {
                tips[$"{MenuCommand.Kick}:{asked.Seat}"] = words["mp.tip.kick"];
                tips[$"{MenuCommand.Ban}:{asked.Seat}"] = words["mp.tip.ban"];
                tips[$"{MenuCommand.Back}:0"] = words["mp.tip.cancel"];
                return tips;
            }
            foreach (var player in Players.Where(Kickable))
            {
                tips[$"{MenuCommand.Kick}:{player.Seat}"] = words["mp.tip.kick"];
            }
            return tips;
        }
    }

    // the list: 8512 Current Players over the headings, a row a player, Back under them
    private ScreenLayout List()
    {
        var e = new List<ScreenElement> { Title(words.Game(8512)) };
        string[] heads = [words["mp.players.player"], words["mp.players.character"], words["mp.players.where"], words["mp.players.ping"]];
        for (var c = 0; c < heads.Length; c++)
        {
            e.Add(Cell(c, HeadTop, heads[c]));
        }
        for (var i = 0; i < Players.Count; i++)
        {
            var (p, top) = (Players[i], RowTop + (i * RowStep));
            e.Add(Cell(0, top, p.Name));
            e.Add(Cell(1, top, p.Character ?? words["mp.players.none"]));
            e.Add(Cell(2, top, Where(p)));
            e.Add(Cell(3, top, p.IsHost ? words["mp.room.host"] : p.Place is SeatPlace.Away or SeatPlace.Inn ? "" : words.Of("settings.value.milliseconds", p.PingMs.ToString(CultureInfo.InvariantCulture))));
            if (Kickable(p))
            {
                var (left, right) = (Lefts[4], Rights[4]);
                e.Add(Button(MenuCommand.Kick, p.Seat, left, top, right, top + RowHeight - 1, words.Game(6009)));
            }
        }
        e.Add(Button(MenuCommand.Back, 0, 260, 404, 379, 431, words["mp.wizard.back"]));
        return new ScreenLayout(e);
    }

    // the question: "Kick NAME?", the reason's box with its caret, the three choices, and the line under them
    private ScreenLayout Question(SessionPlayer asked) => new(
    [
        Title(words.Of("mp.kick.title", asked.Name)),
        new ScreenElement((int)MenuCommand.Row, -1, new ScreenArea(80, 170, 559, 199), ScreenElementKind.NameBar, words.Of("mp.kick.reason", Reason + (char)Caret)),
        Button(MenuCommand.Kick, asked.Seat, 70, 250, 229, 281, words.Game(6009)),
        Button(MenuCommand.Ban, asked.Seat, 240, 250, 399, 281, words.Game(6010)),
        Button(MenuCommand.Back, 0, 410, 250, 569, 281, words.Game(6028)),
        new ScreenElement(0, 0, new ScreenArea(20, 440, 619, 459), ScreenElementKind.Text, Reason.Length == 0 ? words["mp.kick.typeReason"] : ""),
    ]);

    // where a player is, as its row says it
    private string Where(SessionPlayer p) => p.Banned ? words["mp.players.banned"] : p.Place switch
    {
        SeatPlace.World => words["mp.players.inWorld"],
        SeatPlace.Inn => words["mp.players.inn"],
        SeatPlace.Town => words["mp.players.inTown"],
        _ => words["mp.players.away"],
    };

    private static ScreenElement Title(string text) => new(0, 0, new ScreenArea(120, 40, 519, 80), ScreenElementKind.Text, text);

    // a cell: a name bar, as the settings' labels are drawn (a click on it does nothing)
    private static ScreenElement Cell(int column, int top, string text) =>
        new((int)MenuCommand.Row, -1, new ScreenArea(Lefts[column], top, Rights[column], top + RowHeight - 1), ScreenElementKind.NameBar, text);
}
