using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using WW.Content.Records;
using WW.Core.Fight;

namespace WW.Content.Tests.Records;

/// <summary>
/// The fight's item kinds read from the player's D6ITEM.DAT agree with the other decoder (<see cref="ItemDatabase"/>) on every
/// field both read, the array has the original's 1000 slots, and bad files are refused. Real-file tests report "NOT RUN" without a game.
/// </summary>
// new: replaces nothing in the original; content test for ItemKindReader (orig: LoadItems_, deep6.c)
public sealed class ItemKindReaderTests
{
    private const int RecordSize = 0x11C;

    private static byte[]? ItemFile([CallerMemberName] string test = "")
    {
        var files = GameFiles.Find("D6ITEM.DAT", test: test);
        return files.Count == 0 ? null : File.ReadAllBytes(files[0]);
    }

    private static Dice AsDice(DiceRoll d) => new(d.Count, d.Sides, d.Bonus);

    [Fact]
    public void RealFileFillsOneThousandSlotsWithSlotZeroEmpty()
    {
        if (ItemFile() is not { } file)
        {
            return;
        }
        var count = BinaryPrimitives.ReadInt32LittleEndian(file);
        var kinds = ItemKindReader.Read(file);
        Assert.Equal(ItemKindReader.Slots, kinds.Count);
        Assert.Equal(count, ItemDatabase.Parse(file).Records.Count);
        AssertEmpty(kinds[0]);
        for (var i = count + 1; i < kinds.Count; i++)
        {
            AssertEmpty(kinds[i]);
        }
    }

    [Fact]
    public void RealFileKindsAgreeWithItemDatabaseOnEveryFieldBothRead()
    {
        if (ItemFile() is not { } file)
        {
            return;
        }
        var kinds = ItemKindReader.Read(file);
        var table = ItemDatabase.Parse(file);
        for (var id = 1; id <= table.Records.Count; id++)
        {
            var k = kinds[id];
            var r = table[id];
            var at = $"item {id}";
            Assert.True((short)r.Type == k.Category, $"{at} category");
            Assert.True(r.Subtype == k.WeaponKind, $"{at} weapon kind");
            Assert.True(r.UseMode == k.Provokes, $"{at} provokes / use mode");
            Assert.True(AsDice(r.Durability) == k.Durability, $"{at} durability");
            Assert.True((ushort)r.Flags == (ushort)k.Flags, $"{at} flags");
            Assert.True(r.Range == k.Reach, $"{at} reach");
            Assert.True(r.MinimumRange == k.MinimumReach, $"{at} minimum reach");
            Assert.True(r.MinimumStrength == k.StrengthNeeded, $"{at} strength needed");
            Assert.True(r.AttackFlags == k.StyleA, $"{at} style A");
            Assert.True(r.AttackFlags2 == k.StyleB, $"{at} style B");
            Assert.True(AsDice(r.Damage) == k.Damage, $"{at} damage");
            Assert.True(r.Enchantment == k.Heft, $"{at} heft");
            Assert.True(r.HitBonus == k.HitBonus, $"{at} hit bonus");
            Assert.True(r.Toughness == k.Toughness, $"{at} toughness");
            Assert.True(r.Skill == k.Skill, $"{at} skill");
            Assert.Equal(4, k.Specials.Count);
            for (var e = 0; e < 4; e++)
            {
                var s = r.SpecialAttacks[e];
                Assert.True(new WeaponSpecial(s.Type, s.ChancePercent, s.DurationRandom, s.DurationBase) == k.Specials[e], $"{at} special {e}");
            }
        }
    }

    [Fact]
    public void RealFileParryIsTheShortAtOffset0xBC()
    {
        // ItemRecord has no parry field (+0xBC is inside its DamageExtra); compare against the raw bytes instead.
        if (ItemFile() is not { } file)
        {
            return;
        }
        var kinds = ItemKindReader.Read(file);
        var count = BinaryPrimitives.ReadInt32LittleEndian(file);
        for (var id = 1; id <= count; id++)
        {
            Assert.Equal(BinaryPrimitives.ReadInt16LittleEndian(file.AsSpan(id * RecordSize + 0xBC)), kinds[id].Parry);
        }
    }

    [Fact]
    public void RealFileFirstItemIsACloseWeapon()
    {
        if (ItemFile() is not { } file)
        {
            return;
        }
        var kinds = ItemKindReader.Read(file);
        Assert.Equal(ItemKind.Weapon, kinds[1].Category);
        Assert.Equal(ItemKind.CloseWeapon, kinds[1].WeaponKind);
    }

    [Fact]
    public void SyntheticFileIsPaddedToTheSlotsAndKeepsRecordOffsets()
    {
        var file = new byte[3 * RecordSize];
        BinaryPrimitives.WriteInt32LittleEndian(file, 2);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(1 * RecordSize + 0x2C), 1);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(1 * RecordSize + 0xB4), 6);
        file[2 * RecordSize + 0xC0] = 7;
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(2 * RecordSize + 0xC0 + 8 * 3 + 4), -5);
        var kinds = ItemKindReader.Read(file);
        Assert.Equal(ItemKindReader.Slots, kinds.Count);
        AssertEmpty(kinds[0]);
        Assert.Equal(1, kinds[1].Category);
        Assert.Equal(6, kinds[1].Damage.Sides);
        Assert.Equal(7, kinds[2].Specials[0].Kind);
        Assert.Equal(-5, kinds[2].Specials[3].Bonus);
        AssertEmpty(kinds[3]);
        AssertEmpty(kinds[ItemKindReader.Slots - 1]);
    }

    [Fact]
    public void CountOfZeroGivesOnlyEmptyKinds()
    {
        var kinds = ItemKindReader.Read(new byte[4]);
        Assert.Equal(ItemKindReader.Slots, kinds.Count);
        Assert.All(kinds, AssertEmpty);
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(5000)]
    [InlineData(-1)]
    public void CountOutsideTheSlotsIsRefused(int count)
    {
        var file = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(file, count);
        Assert.Throws<ContentFormatException>(() => ItemKindReader.Read(file));
    }

    [Fact]
    public void ShortFilesAreRefused()
    {
        Assert.Throws<ContentFormatException>(() => ItemKindReader.Read(new byte[2]));
        var file = new byte[2 * RecordSize + 10];
        BinaryPrimitives.WriteInt32LittleEndian(file, 2);
        Assert.Throws<ContentFormatException>(() => ItemKindReader.Read(file));
    }

    private static void AssertEmpty(ItemKind k)
    {
        Assert.Equal(0, k.Category);
        Assert.Equal(0, k.WeaponKind);
        Assert.Equal(0, k.Provokes);
        Assert.Equal(default, k.Durability);
        Assert.Equal(0, k.Flags);
        Assert.Equal(0, k.Reach);
        Assert.Equal(0, k.MinimumReach);
        Assert.Equal(0, k.StrengthNeeded);
        Assert.Equal(0, k.StyleA);
        Assert.Equal(0, k.StyleB);
        Assert.Equal(default, k.Damage);
        Assert.Equal(0, k.Parry);
        Assert.Equal(0, k.Heft);
        Assert.Equal(0, k.HitBonus);
        Assert.Equal(0, k.Toughness);
        Assert.Equal(0, k.Skill);
        Assert.All(k.Specials, s => Assert.Equal(default, s));
    }
}
