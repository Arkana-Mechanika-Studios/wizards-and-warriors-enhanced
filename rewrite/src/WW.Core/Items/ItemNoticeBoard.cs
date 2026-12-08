namespace WW.Core.Items;

/// <summary>The notice an item box shows in place of the item's lines: set by an identification or a repair, kept two seconds.</summary>
// orig: ItemBoxMessage_ (pcinvent.c), ItemBoxReq_ (pcinvent.c); gItemBoxMessage and gItemBoxMessageTimer
// tests: StatTextTests
public sealed class ItemNoticeBoard
{
    /// <summary>How long a notice stays (ms).</summary>
    public const int ShownMs = 2000, TaughtMs = 4000;

    private int _remaining;

    /// <summary>The notice shown, or null when none is.</summary>
    public ItemNotice? Current { get; private set; }

    /// <summary>The two lines of what an invoked item taught, or null when none is shown.</summary>
    public (string First, string Second)? Taught { get; private set; }

    /// <summary>What an item taught is set: its two lines show for <see cref="TaughtMs"/>, in place of any notice.</summary>
    // orig: InvokeTheItem_ (pcinvent.c); the lines into gItemBoxMessage and +0x100, the timer 4,000
    public void Teach(string first, string second)
    {
        Current = null;
        Taught = (first, second);
        _remaining = TaughtMs;
    }

    /// <summary>A notice is set: it shows for <see cref="ShownMs"/>.</summary>
    // orig: ItemBoxMessage_ (pcinvent.c)
    public void Post(ItemNotice notice)
    {
        Current = notice;
        Taught = null;
        _remaining = ShownMs;
    }

    /// <summary>The time runs down by the frame; the notice goes when it has run out.</summary>
    // orig: ItemBoxReq_ (pcinvent.c); the timer less g_frameMS, zero when it is not above the frame
    public void Tick(int elapsedMs)
    {
        if (_remaining <= 0)
        {
            return;
        }
        if (_remaining > elapsedMs)
        {
            _remaining -= elapsedMs;
            return;
        }
        _remaining = 0;
        Current = null;
        Taught = null;
    }
}
