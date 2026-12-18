using System.Text;

namespace WW.Runner.Mods;

/// <summary>A rule mod's content as a session's greeting names it.</summary>
// new: no original counterpart; the rule mods' content hashes of a session's greeting
public static class ModContentHash
{
    /// <summary>
    /// The first 16 hex digits of the SHA-256 of the mod's content, in a fixed order: its rule lines, its data changes, its pictures' and models' names and
    /// bytes.
    /// </summary>
    public static string ContentHash(this InstalledMod mod)
    {
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        void Add(string text) => hash.AppendData(Encoding.UTF8.GetBytes(text + "\n"));
        foreach (var line in mod.RuleLines().Order(StringComparer.Ordinal))
        {
            Add(line);
        }
        foreach (var change in mod.Content.Changes)
        {
            Add(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{change.Table} {change.Record} {change.Field} {change.Value}"));
        }
        foreach (var (name, bytes) in mod.Content.Assets.OrderBy(a => a.Key, StringComparer.Ordinal))
        {
            Add(name);
            hash.AppendData(bytes());
        }
        return Convert.ToHexString(hash.GetHashAndReset())[..16].ToLowerInvariant();
    }
}
