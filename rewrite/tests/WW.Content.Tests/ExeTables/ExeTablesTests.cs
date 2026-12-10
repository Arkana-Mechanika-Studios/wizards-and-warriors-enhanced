using WW.Content.ExeTables;
using WW.Core;
using WW.Core.Collision;

namespace WW.Content.Tests.ExeTables;

/// <summary>Reads the tables of the player's deep6.exe (game copy) and checks them against the game's own data files and known values.</summary>
// new: replaces nothing in the original; tests the EXE-table readers
public sealed class ExeTablesTests
{
    /// <summary>The placement rows the OpenDeep6SDK documents (decoded there from the same code): spoke, name, then the arguments in call order.</summary>
    private static readonly string[] SdkPlacements =
    [
        "1 CRYPTA 257 143 150 119 -63 0 -50 -68 -61",
        "1 CRYPTB 257 280 100 111 -63 0 -50 -124 -72",
        "2 TEMPLEB 110 290 113 83 -67 -27 -32 -99 -9",
        "2 TEMPLEA 340 290 146 108 19 -5 12 -106 -36",
        "4 SHURU 100 100 69 39 -9 0 -6 -26 -3",
        "5 MINESA 90 120 74 104 -115 54 -31 -84 -117",
        "5 MINESB 290 120 145 181 -115 54 -31 -90 -94",
        "5 MINESC 120 340 91 105 -115 54 -31 -118 -40",
        "5 MINESD 330 400 98 150 -115 54 -31 28 -61",
        "6 OGREA 200 120 162 75 38 16 -39 -92 -32",
        "6 OGREB 400 120 103 80 85 6 17 -6 -7",
        "6 OGREC 200 340 67 97 38 16 -39 -66 -93",
        "7 DRAGONA 150 100 93 73 -47 -2 -5 -26 -25",
        "7 DRAGONB 400 100 82 55 -47 -2 -5 9 -32",
        "7 DRAGONC 150 350 94 67 -47 -2 -5 -9 5",
        "8 LICHA 100 120 78 111 -7 0 -27 -36 -2",
        "8 LICHB 300 120 91 69 -7 0 -27 -42 -2",
        "9 SUNKENA 200 120 150 65 -35 0 -53 -105 -33",
        "9 SUNKENB 200 320 87 81 -35 0 -53 -13 10",
        "10 SHRINEA 200 200 73 180 -19 4 64 -56 -109",
        "12 PYRAMA 150 100 108 74 16 16 4 -32 -7",
        "12 PYRAMB 150 320 119 91 16 16 4 -7 -79",
    ];

    private static GameExeTables? Load()
    {
        var files = GameFiles.Find("deep6.exe");
        return files.Count == 0 ? null : GameExeTables.Read(File.ReadAllBytes(files[0]));
    }

    /// <summary>105 spells, ids a permutation of 1..105, mana and school as the game's spellbook has them.</summary>
    [Fact]
    public void SpellTableHasThe105SpellsOfTheSpellbook()
    {
        var spells = Load()?.Spells;
        if (spells is null)
        {
            return;
        }
        Assert.Equal(105, spells.Count);
        Assert.Equal(Enumerable.Range(1, 105), spells.Select(s => (int)s.Id).Order());
        Assert.Equal(new[] { SpellSchool.None, SpellSchool.Spirit, SpellSchool.Sun, SpellSchool.Moon, SpellSchool.Vine, SpellSchool.Stone, SpellSchool.Fiend },
            spells.Select(s => s.School).Distinct().Order());
        Assert.Equal(2, spells.Count(s => s.School == SpellSchool.None));
        Assert.All(spells, s => Assert.InRange(s.Level, 1, 7));
        Assert.All(spells, s => Assert.Contains((int)s.ManaCost, new[] { 10, 20, 30, 40, 50, 75, 100 }));
        Assert.All(spells, s => Assert.Contains((int)s.CastAnimation, new[] { 100, 102, 103 }));
        // each (school, level, slot) names one spell: the spellbook and the known-spell bits are indexed by it
        var places = spells.Where(s => s.School != SpellSchool.None).Select(s => (s.School, s.Level, s.Slot)).ToList();
        Assert.Equal(places.Count, places.Distinct().Count());
        Assert.All(places, p => Assert.InRange(p.Slot, 1, 32));
    }

    /// <summary>Model names resolve to files of the game: items 239 of 240, props 249 of 250, monsters 121 of 121, extensions 26 named.</summary>
    [Fact]
    public void ModelNamesResolveToFilesOfTheGame()
    {
        var models = Load()?.Models;
        if (models is null)
        {
            return;
        }
        var root = GameFiles.Directory!;
        Assert.Equal(239, models.Items.Count(e => e.FileName.Length > 0 && Exists(root, "models", "item", e.FileName)));
        Assert.Equal(249, models.Props.Count(e => e.FileName.Length > 0 && Exists(root, "models", "prop", e.FileName)));
        Assert.Equal(121, models.Monsters.Select((e, i) =>
            Exists(root, "models", i < ModelNameTables.FirstMonsterModel ? "pc" : "monster", e.Model.FileName)).Count(found => found));
        Assert.All(models.Monsters, e => Assert.Equal(0.5f, e.TextureAnimationRate));
        var named = models.Extensions.Where(e => e.FileName.Length > 0).ToList();
        Assert.Equal(26, named.Count);
        Assert.All(named, e => Assert.True(Exists(root, "efxgfx", "", e.FileName[(e.FileName.LastIndexOf((char)92) + 1)..])));
        Assert.All(models.Items.Concat(models.Props), e => Assert.True(e.FirstExtension < models.Extensions.Count));
    }

    private static bool Exists(string root, string folder, string sub, string file) =>
        File.Exists(Path.Combine(root, folder, sub, file));

    /// <summary>The hull sizes are the documented ones, and the three copies in the EXE are equal (the reader refuses otherwise).</summary>
    [Fact]
    public void ClipHullsAreTheDocumentedBoxes()
    {
        var hulls = Load()?.ClipHulls;
        if (hulls is null)
        {
            return;
        }
        Assert.Equal(new HullBox(default, default), hulls.PointHull);
        Assert.Equal(new HullBox(new Vec3(-32, -4, -32), new Vec3(32, 2, 32)), hulls.StandingHull);
        Assert.Equal(new HullBox(new Vec3(-32, -16, -32), new Vec3(32, 96, 32)), hulls.TallHull);
        Assert.Equal(new HullBox(new Vec3(-8, -8, -8), new Vec3(8, 8, 8)), hulls.MovePadding);
    }

    /// <summary>The 22 dungeon placements decoded from the code equal the SDK's list, and each names a BSP file of the game.</summary>
    [Fact]
    public void DungeonPlacementsMatchTheSdkAndNameRealLevels()
    {
        var placements = Load()?.DungeonPlacements;
        if (placements is null)
        {
            return;
        }
        var rows = placements.OrderBy(p => p.Spoke).ThenBy(p => Array.FindIndex(SdkPlacements, r => r.Split(' ')[1] == p.BspName))
            .Select(p => $"{p.Spoke} {p.BspName} {p.FootprintTileX} {p.FootprintTileY} {p.FootprintTilesWide} {p.FootprintTilesHigh} " +
                         $"{p.ModelTileX} {p.ModelHeightTiles} {p.ModelTileY} {p.BoundsOffsetX} {p.BoundsOffsetY}");
        Assert.Equal(SdkPlacements, rows);
        Assert.All(placements, p => Assert.False(p.Streamed));
        Assert.All(placements, p => Assert.True(File.Exists(Path.Combine(GameFiles.Directory!, p.BspName + ".bsp"))
                                                 || File.Exists(Path.Combine(GameFiles.Directory!, p.BspName + ".bsp")), p.BspName));
        var crypta = placements.Single(p => p.BspName == "CRYPTA");
        Assert.Equal(new Vec3((257 + 63) * 1024f, 0, (143 + 50) * 1024f), crypta.WorldOrigin);
        Assert.Equal((-68 + 257 + 63, -61 + 143 + 50, -68 + 257 + 63 + 150, -61 + 143 + 50 + 119), crypta.StreamingBounds);
    }

    /// <summary>Any other executable is refused with a message that says which part differs and what is supported.</summary>
    [Fact]
    public void AnotherExecutableIsRefusedWithAClearError()
    {
        var wrong = Assert.Throws<ContentFormatException>(() => GameExeTables.Read(new byte[1000]));
        Assert.Contains(ExeImage.SupportedSha256, wrong.Message);
        Assert.StartsWith("deep6.exe: its size (1000 bytes, the GOG build's 2304147) differs", wrong.Message);
        Assert.Contains("Only the GOG build, or a copy of it with only its text and data edited, is supported", wrong.Message);
    }

    /// <summary>
    /// A copy of the player's GOG build with a guildmaster's name changed in DGROUP (as a translation does) is accepted, and the name comes out as its
    /// new bytes; the same copy with one byte changed in the code, the relocations or the debug information after the sections is refused, naming the part.
    /// </summary>
    [Fact]
    public void ACopyEditedOnlyInItsDataIsReadAndAnyOtherChangeIsRefused()
    {
        var files = GameFiles.Find("deep6.exe");
        if (files.Count == 0)
        {
            return;
        }
        const uint FirstGuildmasterName = 0x5ED43C, DgroupStart = 0x5C0000;
        const int DgroupInFile = 0x1A5400; // the GOG build's section table: DGROUP, its file bytes from 0x1A5400
        var original = File.ReadAllBytes(files[0]);
        Assert.Null(ExeImage.Refusal(original));
        var nameAt = (int)(FirstGuildmasterName - DgroupStart) + DgroupInFile;
        var edited = (byte[])original.Clone();
        "Kmufh"u8.CopyTo(edited.AsSpan(nameAt));
        Assert.Null(ExeImage.Refusal(edited));
        Assert.Equal("Kmufh"u8.ToArray(), ExeImage.Open(edited).Bytes(FirstGuildmasterName, 5).ToArray());
        _ = GameExeTables.Read(edited);
        foreach (var (offset, part) in new[] { (0x1000, "the code (BEGTEXT)"), (0x1D9E10, "the relocations (.reloc)"), (original.Length - 1, "the debug information") })
        {
            var broken = (byte[])edited.Clone();
            broken[offset] ^= 1;
            var refused = Assert.Throws<ContentFormatException>(() => ExeImage.Open(broken));
            Assert.StartsWith("deep6.exe: " + part, refused.Message);
            Assert.Contains("is supported", refused.Message);
        }
    }
}
