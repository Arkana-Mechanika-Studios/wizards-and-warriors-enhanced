using WW.Content.ExeTables;
using WW.Content.Records;
using Xunit;

namespace WW.Content.Tests.ExeTables;

/// <summary>
/// The EXE's icon table (<c>icondata[]</c>) read from the player's EXE gives every item of the game a picture: each kind's icon (<c>Item</c> +0x30) names a
/// row whose file is in <c>itemicon/</c> (the ready and held item, 48 x 43), and the pack's picture in <c>I99Icon/</c> where the game has one (where it does
/// not, the original scales the large one: ItemIcon_DrawInv99_).
/// </summary>
public sealed class ItemIconNamesTests
{
    [Fact]
    public void EveryItemsIconNamesAPictureOfTheGame()
    {
        var exes = GameFiles.Find("deep6.exe");
        var items = GameFiles.Find("D6ITEM.DAT");
        if (exes.Count == 0 || items.Count == 0)
        {
            return;
        }
        var names = ItemExeTables.IconNames(ExeImage.Open(File.ReadAllBytes(exes[0])));
        Assert.Equal(ItemExeTables.Icons, names.Count);
        Assert.Equal("i_lsword", names[0]);
        Assert.All(names, n => Assert.Matches("^[A-Za-z0-9_]+$", n));
        var kinds = ItemDatabase.Parse(File.ReadAllBytes(items[0])).Records;
        var withoutPack = new List<string>();
        foreach (var kind in kinds.Where(k => k.Name.Length > 0))
        {
            Assert.InRange(kind.Icon, 0, ItemExeTables.Icons - 1);
            var name = names[kind.Icon];
            Assert.True(File.Exists(Path.Combine(GameFiles.Directory!, "itemicon", name + ".bmp")), $"{kind.Name}: itemicon/{name}.bmp is missing");
            if (!File.Exists(Path.Combine(GameFiles.Directory!, "I99Icon", name + ".bmp")))
            {
                withoutPack.Add(name);
            }
        }
        // the shipped game has a pack picture for nearly every icon; the few without are drawn from the large one
        Assert.True(withoutPack.Distinct().Count() < 20, $"no I99Icon picture for {string.Join(", ", withoutPack.Distinct())}");
    }
}
