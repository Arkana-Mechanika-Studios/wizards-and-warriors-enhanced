using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Net;

// new: resolve each player's controls against the frame used to choose the target.
public sealed partial class NetHost
{
    private FrameOutput[] PlayFrame(WalkGame game, FrameInput host)
    {
        var inputs = new FrameInput[game.Seats.Count];
        var outputs = game.PlaySeats(seat =>
        {
            var input = seat.Leads ? game.CheckTarget(host, seat.TargetRevision)
                : _guests.First(g => g.Seat == seat).Take(host, game);
            inputs[seat.Number] = input;
            return input;
        });
        // The tape replays the accepted controls directly, independent of delivery delays.
        Tape?.Frame(inputs, outputs);
        return outputs;
    }
}
