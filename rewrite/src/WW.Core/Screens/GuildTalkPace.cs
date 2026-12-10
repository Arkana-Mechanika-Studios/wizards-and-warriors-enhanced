namespace WW.Core.Screens;

/// <summary>
/// The pace of a guildmaster's lines beyond the original's: the fast-forward the player asks for (both modes), and the Fixed greeting rule (switch 171) that
/// leaves out, during one visit, a line already said to that member and the opening lines of every greeting but the visit's first. A line left out or
/// hurried still lets the script run on, so its quest checks and rewards happen.
/// </summary>
// new: not in the original; v1.00 blocks input while lines wait (CheckBlockInput_), and the CD
// release's clicks purged the queue (H-3), which lost quest checks: the fast-forward only ends each line's time
// BUG 171 (switch, Fixed): GMGreet_ runs the script from its start at every member switch, so the opener and the open quests' reminders repeat for each member
// and again at each switch back, with input blocked meanwhile
internal sealed class GuildTalkPace
{
    private const int SayBytes = 3;                         // SAY's opcode and its string's word
    private int _greetings, _lastResume;
    private bool _greeting;
    private Opening _opening = Opening.Over;
    private readonly HashSet<(int Member, int Text)> _said = [];

    // new: where a greeting's lines stand: before its first, among the opening lines (each SAY right after the one before), or past them
    private enum Opening
    {
        First,
        Going,
        Over,
    }

    /// <summary>The lines are being fast-forwarded: each starts and ends in one turn, without its voice.</summary>
    public bool Hurrying { get; private set; }

    /// <summary>The fast-forward begins; false when it already runs.</summary>
    public bool Hurry() => !Hurrying && (Hurrying = true);

    /// <summary>The fast-forward ends where a question waits for its answer, or once nothing waits (<paramref name="busy"/> false).</summary>
    public void Settle(bool busy) => Hurrying &= busy;

    /// <summary>A member is greeted: the script's lines from its start are the greeting's.</summary>
    public void Greeted()
    {
        _greetings++;
        (_greeting, _opening) = (true, Opening.First);
    }

    /// <summary>A button or an answer: the lines after it are no greeting's.</summary>
    public void Ended() => _greeting = false;

    /// <summary>
    /// Whether a greeting's line is left out (with <paramref name="fixedRule"/> on): never a question or a journal's line; else one said to the member during
    /// this visit, or an opening line (the greeting's first, and each SAY that follows the one before with nothing between: its <paramref name="resume"/>
    /// three bytes on) of a later greeting.
    /// </summary>
    public bool Hides(int member, int text, int replies, int resume, bool journal, bool fixedRule)
    {
        if (!_greeting)
        {
            return false;
        }
        var opening = _opening == Opening.First || (_opening == Opening.Going && resume == _lastResume + SayBytes);
        (_opening, _lastResume) = (opening ? Opening.Going : Opening.Over, resume);
        var told = !_said.Add((member, text));
        return fixedRule && replies == 0 && !journal && (told || (opening && _greetings > 1));
    }
}
