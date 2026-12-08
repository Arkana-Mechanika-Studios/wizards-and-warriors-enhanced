namespace WW.Core.Fight;

/// <summary>
/// The damage numbers shown over a member's picture: each blow's amount is queued (four at most per member), the first shown for a second, and when more wait the
/// first is dropped at once so the numbers go by quickly.
/// </summary>
// orig: AddSplatter_, PopSplatter_, CheckSplatter_ (d6pc.c)
// the numbers are gSplatterD, the lengths gSplatterQ and the time left gSplatterT
public sealed class SplatterQueue
{
    /// <summary>The members the queue is kept for (the party's slots).</summary>
    public const int Members = 6;

    /// <summary>The most numbers waiting for one member.</summary>
    public const int Longest = 4;

    /// <summary>How long the first number stays, in milliseconds.</summary>
    public const int ShownMs = 1000;

    private readonly int[][] _numbers = Enumerable.Range(0, Members).Select(_ => new int[Longest + 1]).ToArray();
    private readonly int[] _count = new int[Members];
    private readonly int[] _timeLeft = new int[Members];

    /// <summary>Queues a number for a member: a full queue drops its first; the only number shown starts its second.</summary>
    // orig: AddSplatter_ (d6pc.c)
    public void Add(int slot, int amount)
    {
        if ((uint)slot >= Members)
        {
            return;
        }
        if (_count[slot] >= Longest)
        {
            Pop(slot);
        }
        _numbers[slot][_count[slot]++] = amount;
        if (_count[slot] == 1)
        {
            _timeLeft[slot] = ShownMs;
        }
    }

    /// <summary>
    /// One drawing of a member's box: the time goes down by the frame's; the number to show over the picture, or null where none waits (a second waiting number
    /// ends the first's time, and an ended one gives the next its own second).
    /// </summary>
    // orig: CheckSplatter_ (d6pc.c)
    public int? Check(int slot, int frameMs)
    {
        if ((uint)slot >= Members || _count[slot] == 0)
        {
            return null;
        }
        if (_count[slot] > 1)
        {
            _timeLeft[slot] = 0;
        }
        if (_timeLeft[slot] > frameMs)
        {
            _timeLeft[slot] -= frameMs;
        }
        else
        {
            Pop(slot);
            if (_count[slot] < 1)
            {
                return null;
            }
            _timeLeft[slot] = ShownMs;
        }
        return _numbers[slot][0];
    }

    // orig: PopSplatter_ (d6pc.c)
    private void Pop(int slot)
    {
        if (_count[slot] > 0)
        {
            _count[slot]--;
            Array.Copy(_numbers[slot], 1, _numbers[slot], 0, _count[slot]);
        }
    }
}
