using WW.HostApi;
using WW.Runner.Menus;

namespace WW.Net;

// new: A replacement waits for a deliberate click from the host. Enter, room chat
// and a click already in progress when the request arrived cannot grant access.
public sealed partial class SessionFlow
{
    private IReadOnlyList<string>? _approval;
    private int _approvalMs;
    private int _connectingMs;

    private bool SignInExpired(NetGuest guest, int elapsed, IReadOnlyList<byte> typed)
    {
        if (!guest.InCampaign || guest.Room is not null || guest.Started) return false;
        _connectingMs += elapsed;
        return typed.Contains((byte)27) || _connectingMs >= (guest.Login?.Replacing is null ? 15000 : 75000);
    }

    private ScreenFrame ConnectingFrame(MenuFrames frames) =>
        Guest?.Login is { Replacing: not null } login
            ? SessionNotice.Wait(frames, [_words["mp.key.wait"], _words.Of("mp.key.compare", login.Check)])
            : SessionNotice.Wait(frames, _words.Lines(6086));

    private bool HandleRecovery(NetHost host, (short X, short Y, PointerButtons Buttons) pointer, int ms, IReadOnlyList<byte> typed)
    {
        if (host.Approval is not { } lines)
        {
            _approval = null;
            return false;
        }
        if (_approval is null || !_approval.SequenceEqual(lines))
        {
            _approval = lines;
            _approvalMs = 0;
            return true;
        }

        _approvalMs += ms;
        var clicked = (pointer.Buttons & PointerButtons.LeftPressed) != 0;
        var button = clicked ? SessionNotice.PickConfirmation(lines, _words, pointer.X, pointer.Y) : MenuCommand.None;
        var cancel = button == MenuCommand.Back || typed.Contains((byte)27) || _approvalMs >= 60000;
        var accept = !cancel && button == MenuCommand.ApproveKey;
        if (!accept && !cancel) return true;
        _approval = null;
        if (!host.AnswerRecovery(accept) && accept) _room!.Warn([_words["mp.key.failed"]]);
        return true;
    }
}
