using System.Security.Cryptography;
using WW.Core.RuleSets;

namespace WW.Content.ExeTables;

/// <summary>
/// Ludmeister's mod v1.1 found by its program: the game folder's <c>deep6.exe</c> is the mod's (by its SHA-256), so the game plays the mod
/// (<see cref="GameMods.Ludmeister"/>). The mod's program is the v1.0 patch's build with code patches (the formulas its switches carry, a no-CD jump and a
/// graphics patch the rewrite has no use for) and two changed tables (<c>_expBase</c>, <c>_skilltable</c>); its headers, section table and every other table
/// the readers use are the GOG build's, so <see cref="ExeImage"/> reads it as the GOG build and its two tables come out as the mod has them.
/// </summary>
// new: not in the original
// 1.0 bridge: removed in 1.1 by the mod format (planned.md "Mods")
public static class LudmeisterBridge
{
    /// <summary>SHA-256 of the mod's <c>deep6.exe</c> (v1.1, 2,304,147 bytes): only this exact file is the mod's; any other change is refused as before.</summary>
    public const string ModSha256 = "497525af39b222e162de0a0b626fc124995d5b7eea4d5d3fe11e0f567778b3a4";

    /// <summary>Whether the file of SHA-256 <paramref name="sha256"/> (lower-case hex) is the mod's program.</summary>
    public static bool IsModExe(string sha256) => sha256 == ModSha256;

    /// <summary>The mod a game folder's <c>deep6.exe</c> (its bytes) says the game plays: Ludmeister's for the mod's program, else none.</summary>
    public static GameMod? ModOf(ReadOnlySpan<byte> exeFile) => IsModExe(Convert.ToHexStringLower(SHA256.HashData(exeFile))) ? GameMods.Ludmeister : null;
}
