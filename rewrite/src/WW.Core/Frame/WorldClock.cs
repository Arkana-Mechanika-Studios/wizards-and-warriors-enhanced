namespace WW.Core.Frame;

/// <summary>
/// The world's clock: game seconds, the time of day as hhmm, the moon and the hour bell. Game time passes at <see cref="Speed"/> game seconds per real second, the remainder of real
/// milliseconds kept for the next call. It is the pump's work, not the world frame's: <see cref="PumpTick"/> is what <c>CheckW95Msg_</c> does with it.
/// </summary>
// orig: UpdateWorldClock_ (wclock.c), SetWorldClock_ (wclock.c), SetWorldTime_ (wclock.c)
// orig: SetWorldClockSpeed_ (wclock.c)
// as the original behaves; tests: WorldMoveOracleTests
public sealed class WorldClock
{
    private const uint MsPerSecond = 1000;
    private const uint SecondsPerMinute = 60;
    private const uint MinutesPerHour = 60;
    private const uint HoursPerDay = 24;
    private const uint MinutesPerDay = 1440;
    private const uint HhmmHour = 100;
    private const uint DdhhmmDay = 10000;
    private const double MoonPerMinute = 0.033898305;
    private const int MoonSteps = 1440;

    /// <summary>Game seconds per real second (<c>gWorldClockSpeed</c>).</summary>
    public int Speed = 12;

    /// <summary>Game seconds since day 0 (<c>gWorldClockTime</c>).</summary>
    public uint Seconds;

    /// <summary>Real milliseconds not yet turned into game seconds (<c>gWorldClockAccum</c>).</summary>
    public uint RemainderMs;

    /// <summary>The time of day, hours times 100 plus minutes (<c>gWorldClock</c>).</summary>
    public uint Hhmm;

    /// <summary>The whole hours the last update saw, days included (<c>gWorldClockBellHour</c>).</summary>
    public uint BellHour = uint.MaxValue;

    /// <summary>The hour changed since the bell last looked (<c>gNewHour</c>): <see cref="Simulation"/> reads and clears it outdoors.</summary>
    public short NewHour;

    /// <summary>The moon's place, 0 to 1439 (<c>gMoonOrbit</c>).</summary>
    public int MoonOrbit;

    /// <summary>The game seconds the last update added (<c>gWorldClockSecondsElapsed</c>), read by the party's "nothing worn" clock.</summary>
    public int SecondsElapsed;

    /// <summary>The pump's turns so far (the music is pumped as many times: <c>CheckW95Msg_</c> pumps both).</summary>
    public long Pumps { get; private set; }

    /// <summary>One turn of the pump: the clock runs only on the machine that keeps the time and only while the status flag says the world runs.</summary>
    /// <param name="frameMs">The frame's real milliseconds (<c>g_frameMS</c>).</param>
    /// <param name="statusFlag"><c>gPCStatusFlag</c>.</param>
    /// <param name="net">The network role.</param>
    // orig: CheckW95Msg_ (d6win95.c); its test, as the original behaves
    public void PumpTick(int frameMs, int statusFlag, NetRole net)
    {
        Pumps++;
        if (net.KeepsTime && statusFlag == 1)
        {
            Update(frameMs);
        }
    }

    /// <summary>Adds a frame's real milliseconds and works out the time of day, the moon and the bell.</summary>
    // orig: UpdateWorldClock_ (wclock.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the sum and the product are unsigned 32 bits; the time spent is 1000 * seconds / speed, a signed division, so rounding down leaves a little more real time than was used
    public void Update(int ms)
    {
        unchecked
        {
            var total = (uint)ms + RemainderMs;
            var seconds = total * (uint)Speed / MsPerSecond;
            Seconds += seconds;
            total -= (uint)((int)(seconds * MsPerSecond) / Speed);
            var minutes = Seconds / SecondsPerMinute;
            var hours = minutes / MinutesPerHour;
            MoonOrbit = X87.Chop(minutes * MoonPerMinute) % MoonSteps;
            if (hours != BellHour)
            {
                BellHour = hours;
                NewHour = 1;
            }
            Hhmm = hours % HoursPerDay * HhmmHour + Seconds / SecondsPerMinute % MinutesPerHour;
            SecondsElapsed = (int)seconds;
            RemainderMs = total;
        }
    }

    /// <summary>Takes every field of <paramref name="other"/>: the clock goes on across a load that does not set it (a segment change).</summary>
    // new: the one clock the original keeps (wclock.c's globals), carried into a world built again
    public void CopyFrom(WorldClock other)
    {
        (Speed, Seconds, RemainderMs, Hhmm, BellHour, NewHour, MoonOrbit, SecondsElapsed, Pumps) =
            (other.Speed, other.Seconds, other.RemainderMs, other.Hhmm, other.BellHour, other.NewHour, other.MoonOrbit, other.SecondsElapsed, other.Pumps);
    }

    /// <summary>Sets the clock to a number of game seconds, and the bell to ring at the next look.</summary>
    // orig: SetWorldClock_ (wclock.c); as the original behaves; tests: WorldMoveOracleTests
    public void SetSeconds(uint seconds)
    {
        Seconds = seconds;
        RemainderMs = 0;
        BellHour = uint.MaxValue;
        Update(0);
    }

    /// <summary>Sets the clock to a time written as days * 10000 + hours * 100 + minutes.</summary>
    // orig: SetWorldTime_ (wclock.c); as the original behaves; tests: WorldMoveOracleTests
    public void SetDayHourMinute(uint ddhhmm)
    {
        unchecked
        {
            var days = ddhhmm / DdhhmmDay;
            var hours = ddhhmm / HhmmHour % HhmmHour;
            var minutes = ddhhmm % HhmmHour;
            RemainderMs = 0;
            Seconds = (days * MinutesPerDay + hours * MinutesPerHour + minutes) * SecondsPerMinute;
            BellHour = uint.MaxValue;
            Update(0);
        }
    }
}
