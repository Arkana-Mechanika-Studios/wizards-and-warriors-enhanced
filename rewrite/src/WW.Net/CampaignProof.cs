using System.Security.Cryptography;

namespace WW.Net;

// new: One challenge per connection. A recovery signature binds the replacement device
// and its next recovery key so neither can be substituted on the way to the host.
internal sealed record CampaignProof(string Play, string Legacy, string Recovery, string Replacing)
{
    private const int NonceBytes = 32;
    private const int SignatureBytes = 64;

    internal static byte[] Challenge(IEnumerable<Guid> legacyOwners) =>
        [(byte)MessageKind.CampaignChallenge, .. RandomNumberGenerator.GetBytes(NonceBytes),
            .. legacyOwners.SelectMany(id => id.ToByteArray())];

    internal static IEnumerable<Guid> LegacyOwners(byte[] challenge)
    {
        var extra = challenge.Length - 1 - NonceBytes;
        if (extra < 0 || extra > 5 * 16 || extra % 16 != 0) throw new InvalidDataException("Invalid challenge.");
        for (var offset = 1 + NonceBytes; offset < challenge.Length; offset += 16)
        {
            yield return new Guid(challenge.AsSpan(offset, 16));
        }
    }

    internal static byte[] Digest(byte[] challenge, ReadOnlySpan<byte> body)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData("Deep7 campaign login 1"u8);
        hash.AppendData(challenge);
        hash.AppendData(body);
        return hash.GetHashAndReset();
    }

    internal static CampaignProof? Verify(string play, BinaryReader reader, byte[] challenge, byte[] message)
    {
        var proof = new CampaignProof(play, reader.ReadString(), reader.ReadString(), reader.ReadString());
        var remaining = reader.BaseStream.Length - reader.BaseStream.Position;
        if (remaining != SignatureBytes * (proof.Replacing.Length == 0 ? 1 : 2)) return null;
        var digest = Digest(challenge, message.AsSpan(0, message.Length - (int)remaining));
        if (!ValidKey(play, digest, reader.ReadBytes(SignatureBytes))) return null;
        if (proof.Recovery.Length > 0 && !ValidKey(proof.Recovery)) return null;
        if (proof.Replacing.Length > 0 && !ValidKey(proof.Replacing, digest, reader.ReadBytes(SignatureBytes))) return null;
        return proof;
    }

    // Only the canonical encoding of a P-256 public key is accepted. A different encoding
    // of a retired key must not turn it into a new one.
    internal static bool ValidKey(string text, byte[]? digest = null, byte[]? signature = null)
    {
        if (text.Length != 182 || !text.All(char.IsAsciiHexDigit)) return false;
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromHexString(text), out var used);
        return used == 91 && key.ExportParameters(false).Curve.Oid.Value == ECCurve.NamedCurves.nistP256.Oid.Value &&
            Convert.ToHexString(key.ExportSubjectPublicKeyInfo()) == text &&
            (digest is null || key.VerifyHash(digest, signature!));
    }
}
