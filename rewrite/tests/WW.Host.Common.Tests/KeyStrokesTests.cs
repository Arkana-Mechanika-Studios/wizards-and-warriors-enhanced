using WW.TestSupport;

namespace WW.Host.Common.Tests;

/// <summary>
/// The keys the game's typed text takes (the name in the creation, the save's description, the map book's notes, the talk's words): the original's own table of
/// characters by virtual key and Shift, read from the game program's data and compared with <see cref="KeyStrokes"/>.
/// </summary>
// new: tests of the keyboard table (menu.c TranslateKey, ProcessKeyStroke_)
public sealed class KeyStrokesTests
{
    // TranslateKey's address in the game program (a table of 256 virtual keys, two bytes each: unshifted, shifted); the program's image base
    private const uint TableAddress = 0x005D5168, ImageBase = 0x400000;

    /// <summary>A name typed with Shift has its capitals; digits, punctuation and spaces are typed as on a US keyboard; Caps Lock flips a letter only.</summary>
    [Fact]
    public void ShiftAndCapsLockPickTheCharacter()
    {
        string Typed(string keys, bool shift = false, bool caps = false) => string.Concat(keys.Select(k => (char)KeyStrokes.Of(k, shift, caps)));
        Assert.Equal("quickmix", Typed("QUICKMIX"));
        Assert.Equal("QUICKMIX", Typed("QUICKMIX", shift: true));
        Assert.Equal("QUICKMIX", Typed("QUICKMIX", caps: true));
        Assert.Equal("quickmix", Typed("QUICKMIX", shift: true, caps: true));
        Assert.Equal("0123456789", Typed("0123456789"));
        Assert.Equal(")!@#$%^&*(", Typed("0123456789", shift: true));
        Assert.Equal("0123456789", Typed("0123456789", caps: true));
        Assert.Equal(";=,-./`[" + (char)0x5C + "]'", string.Concat(new[] { 0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xC0, 0xDB, 0xDC, 0xDD, 0xDE }.Select(k => (char)KeyStrokes.Of(k, false, false))));
        Assert.Equal(":+<_>?~{|}\"", string.Concat(new[] { 0xBA, 0xBB, 0xBC, 0xBD, 0xBE, 0xBF, 0xC0, 0xDB, 0xDC, 0xDD, 0xDE }.Select(k => (char)KeyStrokes.Of(k, true, false))));
        Assert.Equal([8, 12, 13, 27, 32], new[] { 8, 12, 13, 27, 32 }.Select(k => (int)KeyStrokes.Of(k, false, false)));
    }

    /// <summary>Keys the original's table does not have type nothing: the numpad's digits, the arrows, the function keys, a letter's accents.</summary>
    [Fact]
    public void AKeyOutsideTheTableTypesNothing()
    {
        foreach (var key in new[] { 0, 9, 16, 17, 18, 37, 38, 39, 40, 46, 96, 105, 112, 123, 0xE9 })
        {
            Assert.Equal(0, KeyStrokes.Of(key, false, false));
            Assert.Equal(0, KeyStrokes.Of(key, true, true));
        }
    }

    /// <summary>The table in <see cref="KeyStrokes"/> is the game program's: all 256 keys, shifted and not, give the byte the original's table holds.</summary>
    [Fact]
    public void TheTableIsTheOriginalsOwn()
    {
        var exe = TestSettings.ExistingGameFolder() is { } game ? Path.Combine(game, "deep6.exe") : null;
        if (exe is null || !File.Exists(exe))
        {
            TestSettings.NotRun("NOT RUN: the keyboard table's check needs the game program (WW_GAME_DIR)");
            return;
        }
        var table = ReadAt(File.ReadAllBytes(exe), TableAddress - ImageBase, 512);
        for (var key = 0; key < 256; key++)
        {
            // ProcessKeyStroke_: the index is Shift, flipped by Caps Lock for 'A' to 'Z'; here without Caps Lock, and with it
            Assert.Equal(table[key * 2], KeyStrokes.Of(key, false, false));
            Assert.Equal(table[(key * 2) + 1], KeyStrokes.Of(key, true, false));
            var letter = key is >= 'A' and <= 'Z';
            Assert.Equal(table[(key * 2) + (letter ? 1 : 0)], KeyStrokes.Of(key, false, true));
        }
    }

    // bytes at a relative virtual address of a Windows program (its section table maps the address to the file)
    private static byte[] ReadAt(byte[] image, uint rva, int length)
    {
        var peAt = BitConverter.ToInt32(image, 0x3C);
        var sections = BitConverter.ToUInt16(image, peAt + 6);
        var headerSize = BitConverter.ToUInt16(image, peAt + 20);
        for (var i = 0; i < sections; i++)
        {
            var s = peAt + 24 + headerSize + (i * 40);
            var (virtualSize, virtualAddress, rawSize, rawAt) = (BitConverter.ToUInt32(image, s + 8), BitConverter.ToUInt32(image, s + 12), BitConverter.ToUInt32(image, s + 16), BitConverter.ToUInt32(image, s + 20));
            if (rva >= virtualAddress && rva + length <= virtualAddress + Math.Max(virtualSize, rawSize))
            {
                return image[(int)(rawAt + rva - virtualAddress)..(int)(rawAt + rva - virtualAddress + length)];
            }
        }
        throw new InvalidOperationException("the address is in no section");
    }
}
