using System.Security.Cryptography;

namespace WW.Net;

// new: The device key and the paper code never travel to the host. Each proves possession
// by signing the same fresh challenge and the exact invitation and replacement keys.
internal sealed class CampaignLogin : IDisposable
{
    private readonly CampaignStore _store;
    private readonly Guid _world;
    private string _legacy;
    private readonly byte[] _device;
    private readonly byte[]? _rescue;

    internal CampaignLogin(CampaignStore store, Guid world, bool create, string? code)
    {
        _store = store;
        _world = world;
        if (code is not null)
        {
            _rescue = RecoverySecret(world, code);
            Replacing = PublicKey(_rescue);
        }
        var key = store.DeviceKey(create || code is not null);
        _legacy = CampaignStore.LegacyCredential(key, world);
        // Use a different domain from the old bearer credential, even during an upgrade.
        _device = HMACSHA256.HashData(key.AsSpan(), [.. "Deep7 play"u8, .. world.ToByteArray()]);
        CryptographicOperations.ZeroMemory(key);
        Play = PublicKey(_device);
    }

    internal string Play { get; }
    internal Guid LegacyOwner => CampaignStore.Identity(_legacy);
    internal string? Replacing { get; }
    internal string Check => Fingerprint(Play);
    internal static string Fingerprint(string play) => CampaignStore.Identity(play).ToString("N")[..10].ToUpperInvariant();

    internal SeatKeys Enroll(Guid owner)
    {
        var secret = RecoverySecret(_world, _store.RecoveryCode(_world, Check));
        try { return new SeatKeys(owner, Play, PublicKey(secret)); }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    // Only an unregistered seat in a pre-upgrade world can need the original credential.
    internal byte[] Answer(Hello hello, byte[] challenge)
    {
        var upgrade = Replacing is null && CampaignProof.LegacyOwners(challenge).Contains(LegacyOwner);
        var enroll = hello.Campaign!.Import || upgrade || Replacing is not null;
        var recovery = enroll ? Enroll(Guid.Empty).Recovery : "";
        var body = NetFrame.Written(writer =>
        {
            writer.Write(Messages.Of(hello));
            writer.Write(upgrade ? _legacy : "");
            writer.Write(recovery);
            writer.Write(Replacing ?? "");
        });
        var digest = CampaignProof.Digest(challenge, body);
        var signature = Sign(_device, digest);
        return _rescue is null ? [.. body, .. signature] : [.. body, .. signature, .. Sign(_rescue, digest)];
    }

    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(_device);
        if (_rescue is not null) CryptographicOperations.ZeroMemory(_rescue);
        _legacy = "";
    }

    private static byte[] RecoverySecret(Guid world, string code)
    {
        if (code.Length != 32 || !code.All(char.IsAsciiHexDigit)) throw new InvalidDataException("Invalid recovery code.");
        return HMACSHA256.HashData(Convert.FromHexString(code).AsSpan(), [.. "Deep7 recovery"u8, .. world.ToByteArray()]);
    }

    private static ECDsa Signer(byte[] secret) =>
        ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, D = secret });

    private static string PublicKey(byte[] secret)
    {
        using var key = Signer(secret);
        return Convert.ToHexString(key.ExportSubjectPublicKeyInfo());
    }

    private static byte[] Sign(byte[] secret, byte[] digest)
    {
        using var key = Signer(secret);
        return key.SignHash(digest);
    }
}
