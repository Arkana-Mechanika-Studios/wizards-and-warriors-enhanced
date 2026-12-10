using WW.Content.Records;

namespace WW.Content.Tests.Records;

/// <summary>
/// The data's misspelt names are spelt right where the game shows them, in both modes (register note "cdmod typos"): "Crused Rapier -1" (item 816), the second "Amethyst
/// Gem" (item 163, the yellow gem: "Topaz Gem"), "Venemous Bat" (monster 214) and "Moat Pirahna" (monster 223). Other names and a modified file's names stay; a file
/// that already fixed the gems its own way (164 "Topaz Gem", 163 the amethyst, as Ludmeister's mod) is left alone (register 8.N1).
/// </summary>
// new: tests NameFixes over ItemDatabase's and MonsterDatabase's names and through ItemRulesReader (the kinds' name bytes)
public sealed class NameFixesTests
{
    private const int ItemRecordSize = 0x11C;   // D6ITEM.DAT's record; record 0 is the header, so record n starts at n * size

    [Fact]
    public void TheMisspeltItemNamesAreSpeltRight()
    {
        foreach (var path in GameFiles.Find("D6ITEM.DAT"))
        {
            var bytes = File.ReadAllBytes(path);
            var items = ItemDatabase.Parse(bytes);
            string NameOf(int n) => items[n].Name;
            Assert.Equal("Crused Rapier -1", items[816].Name);                 // the record reader stays the file's bytes (the oracle compares them)
            Assert.Equal("Cursed Rapier -1", NameFixes.Item(816, NameOf));
            Assert.Equal("Topaz Gem", NameFixes.Item(163, NameOf));
            Assert.Equal("Amethyst Gem", NameFixes.Item(164, NameOf));
            var kinds = ItemRulesReader.Read(bytes);
            Assert.Equal("Cursed Rapier -1", System.Text.Encoding.Latin1.GetString(kinds[816].Name).TrimEnd('\0'));
            Assert.Equal("Topaz Gem", System.Text.Encoding.Latin1.GetString(kinds[163].Name).TrimEnd('\0'));
            Assert.Equal("Amethyst Gem", System.Text.Encoding.Latin1.GetString(kinds[164].Name).TrimEnd('\0'));
        }
    }

    [Fact]
    public void TheMisspeltMonsterNamesAreSpeltRight()
    {
        foreach (var path in GameFiles.Find("D6MONS.DAT"))
        {
            var monsters = MonsterDatabase.Parse(File.ReadAllBytes(path));
            Assert.Equal("Venemous Bat", monsters[214].Name);
            Assert.Equal("Venomous Bat", NameFixes.Monster(214, monsters[214].Name));
            Assert.Equal("Moat Piranha", NameFixes.Monster(223, monsters[223].Name));
            Assert.Equal("Lagoon Piranha", NameFixes.Monster(172, monsters[172].Name));
        }
    }

    [Fact]
    public void ANameTheFixDoesNotKnowStays()
    {
        Assert.Equal("Rapier", NameFixes.Item(816, _ => "Rapier"));
        Assert.Equal("Moat Pirahna", NameFixes.Monster(222, "Moat Pirahna"));
        var field = new byte[22];
        System.Text.Encoding.Latin1.GetBytes("Crused Rapier -1").CopyTo(field, 0);
        NameFixes.ItemNameBytes(816, field, _ => string.Empty);
        Assert.Equal("Cursed Rapier -1", System.Text.Encoding.Latin1.GetString(field).TrimEnd('\0'));
    }

    // names built in memory: the gems as the original has them (both "Amethyst Gem") and as files that fixed them their own way
    [Theory]
    [InlineData("Amethyst Gem", "Amethyst Gem", "Topaz Gem", "Amethyst Gem")]
    [InlineData("Amethyst Gem", "Topaz Gem", "Amethyst Gem", "Topaz Gem")]
    [InlineData("Topaz Gem", "Amethyst Gem", "Topaz Gem", "Amethyst Gem")]
    public void TheGemIsRenamedOnlyWhileBothGemsReadAmethyst(string held163, string held164, string shown163, string shown164)
    {
        string NameOf(int n) => n switch { 163 => held163, 164 => held164, _ => string.Empty };
        Assert.Equal(shown163, NameFixes.Item(163, NameOf));
        Assert.Equal(shown164, NameFixes.Item(164, NameOf));
        var field = new byte[22];
        System.Text.Encoding.Latin1.GetBytes(held163).CopyTo(field, 0);
        NameFixes.ItemNameBytes(163, field, NameOf);
        Assert.Equal(shown163, System.Text.Encoding.Latin1.GetString(field).TrimEnd('\0'));
    }

    // a whole item file in memory, the plain game's with 164 renamed "Topaz Gem" (as Ludmeister's mod): the kinds keep both names as the file holds them
    [Fact]
    public void AFileThatFixedTheGemsItselfKeepsItsNames()
    {
        foreach (var path in GameFiles.Find("D6ITEM.DAT"))
        {
            var bytes = File.ReadAllBytes(path);
            var at = 164 * ItemRecordSize;
            bytes.AsSpan(at, 22).Clear();
            System.Text.Encoding.Latin1.GetBytes("Topaz Gem").CopyTo(bytes, at);
            Assert.Equal("Topaz Gem", ItemDatabase.Parse(bytes)[164].Name);
            var kinds = ItemRulesReader.Read(bytes);
            Assert.Equal("Amethyst Gem", System.Text.Encoding.Latin1.GetString(kinds[163].Name).TrimEnd('\0'));
            Assert.Equal("Topaz Gem", System.Text.Encoding.Latin1.GetString(kinds[164].Name).TrimEnd('\0'));
        }
    }
}
