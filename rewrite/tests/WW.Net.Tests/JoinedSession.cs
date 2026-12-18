using WW.Runner.Walk;

namespace WW.Net.Tests;

// Keep both endpoints alive for one test and close them even if entering the world fails.
internal sealed class JoinedSession : IDisposable
{
    private Rig? _rig;
    private NetGuest? _guest;

    public List<string> Log { get; } = [];

    public (Rig, NetGuest, WalkSeat)? Join(Rig? rig, Func<INetEndpoint> connect, Func<Rig, Hello, byte[]>? prepareRoster = null)
    {
        if (rig is null)
        {
            return null;
        }
        _rig = rig;
        var hello = rig.Hello("Bo", "bo");
        if (prepareRoster is not null)
        {
            hello = hello with { Roster = prepareRoster(rig, hello) };
        }
        _guest = new NetGuest(connect(), hello) { Log = Log.Add };
        var seat = rig.WelcomeInWorld(_guest);
        rig.Turn(_guest, Rig.Idle());
        _guest.TakeArrived();
        return (rig, _guest, seat);
    }

    public void Dispose()
    {
        _guest?.Dispose();
        _rig?.Dispose();
    }
}
