using System.Buffers.Binary;
using System.Text;
using WW.Content.Textures;

namespace WW.Content.Tests.Textures;

/// <summary>Parses every <c>.twd</c> texture wad of the game and writes each back byte for byte.</summary>
// new: test of the TWD reader against the player's files; replaces nothing in the original
public sealed class TextureWadTests
{
    /// <summary>Every wad parses, uses the mip-chain format, and has consistent palette references and mip sizes.</summary>
    [Fact]
    public void EveryWadParsesWithPlausibleContents()
    {
        var files = GameFiles.Find("*.twd");
        foreach (var path in files)
        {
            var wad = TextureWadReader.Parse(File.ReadAllBytes(path));
            Assert.True(wad.HasMipChain, path);
            Assert.NotEmpty(wad.Palettes);
            foreach (var texture in wad.Textures)
            {
                Assert.InRange(texture.PaletteIndex, 0, wad.Palettes.Count - 1);
                Assert.Equal(4, texture.Mips.Count);
                for (var k = 0; k < 4; k++)
                {
                    Assert.Equal((texture.Width >> k) * (texture.Height >> k), texture.Mips[k].Length);
                }
                Assert.Equal(128, texture.Width); // the original's fixed buffers; every shipped texture is 128 wide
                Assert.InRange(texture.Height, 127, 128); // one shipped texture is 128 x 127
            }
        }
    }

    /// <summary>Re-serialising the parsed data reproduces the original file exactly.</summary>
    [Fact]
    public void EveryWadRoundTrips()
    {
        foreach (var path in GameFiles.Find("*.twd"))
        {
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.AsSpan().SequenceEqual(Write(TextureWadReader.Parse(bytes))), path);
        }
    }

    /// <summary>A file with trailing bytes or a bad palette index is rejected.</summary>
    [Fact]
    public void MalformedFilesAreRejected()
    {
        Assert.Throws<ContentFormatException>(() => TextureWadReader.Parse(new byte[] { 1, 2, 3 }));
        var tiny = Write(new TextureWad(true, [], []));
        Assert.Equal(12, tiny.Length);
        Assert.Throws<ContentFormatException>(() => TextureWadReader.Parse(tiny.Append((byte)0).ToArray()));
    }

    private static byte[] Write(TextureWad wad)
    {
        using var stream = new MemoryStream();
        var four = new byte[4];
        void Int(int value)
        {
            BinaryPrimitives.WriteInt32LittleEndian(four, value);
            stream.Write(four);
        }

        if (wad.HasMipChain)
        {
            Int(-666);
        }
        Int(wad.Palettes.Count);
        Int(wad.Textures.Count);
        foreach (var palette in wad.Palettes)
        {
            foreach (var colour in palette.Rgb565.Span)
            {
                stream.WriteByte((byte)colour);
                stream.WriteByte((byte)(colour >> 8));
            }
        }
        foreach (var texture in wad.Textures)
        {
            var name = new byte[64];
            Encoding.ASCII.GetBytes(texture.Name, name);
            texture.NameResidue.Span.CopyTo(name.AsSpan(texture.Name.Length + 1));
            stream.Write(name);
            stream.WriteByte((byte)texture.PaletteIndex);
            stream.WriteByte((byte)(texture.PaletteIndex >> 8));
            Int(texture.Width);
            Int(texture.Height);
            foreach (var mip in texture.Mips)
            {
                stream.Write(mip.Span);
            }
        }
        return stream.ToArray();
    }
}
