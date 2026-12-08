namespace WW.Core.Screens;

/// <summary>
/// The combat lines a guildmaster's window shares with its talk: the dialog queue holds the guildmaster's one message on show and the combat lines
/// (<c>QueueCombatMsg_</c>) in the order they came; the head runs. A combat line is written to the window when it starts and is done at the next check, which
/// starts the one behind it. A line the talk says while combat lines wait follows them, as its message does behind them in the queue.
/// </summary>
// orig: CheckDialogQueue_, QueueDialogMsgString_ (dialog.c); a kind 2 message's timer is -1 once started
// new: the guildmaster's share of the dialog queue
internal sealed class GuildCombatLines(List<string> window)
{
    private const int Most = 127;

    // null: the guildmaster's message on show (gShopMsgDialogFlag); else a combat line
    private readonly List<string?> _entries = [];
    private readonly List<string> _held = [];
    private bool _written;

    /// <summary>A combat line is at the head of the queue.</summary>
    public bool Ahead => _entries.Count > 0 && _entries[0] is not null;

    /// <summary>The guildmaster's message is at the head of the queue.</summary>
    public bool ShopAhead => _entries.Count > 0 && _entries[0] is null;

    // the combat lines not yet written
    private int Waiting => _entries.Count(e => e is not null) - (_written ? 1 : 0);

    /// <summary>A combat line is queued (a full queue drops it).</summary>
    // orig: QueueDialogMsgString_ (dialog.c): drops a line when 127 wait
    public void Queue(string line)
    {
        if (_entries.Count < Most)
        {
            _entries.Add(line);
        }
    }

    /// <summary>The guildmaster's message goes into the queue, behind what is there.</summary>
    public void ShopQueued() => _entries.Add(null);

    /// <summary>The guildmaster's message on show is done: it leaves the head.</summary>
    public void ShopDone() => _entries.RemoveAt(0);

    /// <summary>A line the talk says: into the window now, or after the combat lines waiting.</summary>
    public void Said(string line)
    {
        if (Waiting > 0)
        {
            _held.Add(line);
            return;
        }
        window.Add(line);
    }

    /// <summary>The check with a combat line at the head: the one written is dropped, then the head starts.</summary>
    public void Turn()
    {
        if (_written)
        {
            _written = false;
            _entries.RemoveAt(0);
        }
        Start();
    }

    /// <summary>The head starts when it is a combat line: it is written to the window.</summary>
    public void Start()
    {
        if (!Ahead)
        {
            return;
        }
        window.Add(_entries[0]!);
        _written = true;
        if (Waiting == 0)
        {
            window.AddRange(_held);
            _held.Clear();
        }
    }
}
