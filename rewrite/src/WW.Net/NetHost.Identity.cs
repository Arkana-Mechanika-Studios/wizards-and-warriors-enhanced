using WW.Runner.Menus;

namespace WW.Net;

// new: Verify each campaign connection once. A request to change a guest's identity
// waits outside the lobby until the host explicitly approves it.
public sealed partial class NetHost
{
    private readonly Dictionary<INetPeer, byte[]> _challenges = [];

    // new: The confirmation uses the saved owner, never the name typed by the applicant.
    private sealed record Replacement(INetPeer Peer, Hello Hello, string Recovery);
    private Replacement? _pending;

    internal IReadOnlyList<string>? Approval
    {
        get
        {
            if (_pending is not { } request || _campaign?.Saved is not { } saved) return null;
            var seat = saved.Seat(request.Hello.Verified!.Owner);
            var name = saved.Info.Players[seat];
            return [Words.Of("mp.key.replace", (seat + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), name[..Math.Min(15, name.Length)]),
                Words.Of("mp.key.compare", CampaignLogin.Fingerprint(request.Hello.Token)), Words["mp.key.invalidate"]];
        }
    }

    private void Challenge(INetPeer peer)
    {
        if (_campaign is null || _ending) return;
        var challenge = _campaign.Challenge();
        _challenges[peer] = challenge;
        peer.Send(challenge, Delivery.Ordered);
    }

    private void ForgetChallenge(INetPeer peer)
    {
        _challenges.Remove(peer);
        if (_pending?.Peer == peer) _pending = null;
    }

    private void Authenticate(INetPeer peer, Hello hello, BinaryReader reader, byte[] packet)
    {
        if (_campaign is null || hello.Protocol != Messages.Protocol)
        {
            Welcome(peer, hello);
            return;
        }

        try
        {
            if (MatchesOffer(hello) && CheckBasics(hello) == Refusal.None &&
                _challenges.Remove(peer, out var challenge) &&
                CampaignProof.Verify(hello.Token, reader, challenge, packet) is { } proof &&
                _campaign.Identify(proof) is { } verified)
            {
                hello = hello with { Verified = verified };
                if (proof.Replacing.Length > 0)
                {
                    if (_pending is null && CheckGreeting(hello) == Refusal.None)
                    {
                        _pending = new Replacement(peer, hello, proof.Replacing);
                        return;
                    }
                    hello = hello with { Verified = null };
                }
            }
        }
        catch (Exception error) when (CampaignStore.IsFileError(error) || error is FormatException or ArgumentException)
        {
            // A malformed signature, missing access file or failed upgrade closes only this connection.
            _campaign.Log("Campaign identity verification failed.");
        }
        Welcome(peer, hello);
    }

    internal bool AnswerRecovery(bool accept)
    {
        if (_pending is not { } request) return false;
        _pending = null;
        var hello = request.Hello;
        if (accept && !Started && CheckGreeting(hello) == Refusal.None)
        {
            try
            {
                _campaign!.Approve(hello.Verified!, request.Recovery);
                Welcome(request.Peer, hello);
                return true;
            }
            catch (Exception error) when (CampaignStore.IsFileError(error))
            {
                _campaign!.Log("Campaign identity replacement failed.");
            }
        }
        Welcome(request.Peer, hello with { Verified = null });
        return false;
    }
}
