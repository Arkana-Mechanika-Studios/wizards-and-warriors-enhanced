using WW.Content.Saves;
using WW.Core.Scripts;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

public sealed class GuildFileTests
{
    private sealed class EmptyGame : IGameFiles
    {
        public bool Exists(string path) => false;
        public byte[] Read(string path) => throw new FileNotFoundException(path);
    }

    [Fact]
    public void GuildPurchasesSurviveTheMemberRecordWithTheOriginalBitOrder()
    {
        var bytes = new byte[MemberRecordBytes.Size];
        bytes[0x27CB] = 0x80;
        bytes[0x27DC] = 0xA5;
        var member = MemberRecordBytes.Read(bytes);
        Assert.Equal(int.MinValue, member.GuildPurchases[0]);
        member.GuildPurchases[4] = 0x10203;
        MemberRecordBytes.Write(member, bytes);
        Assert.Equal(new byte[] { 3, 2, 1, 0, 0xA5 }, bytes[0x27D8..0x27DD]);
        Assert.Equal(member.GuildPurchases, MemberRecordBytes.Read(bytes).GuildPurchases);
    }

    [Fact]
    public void TheLooseFileUsesTwoWordsAndPreservesEveryBit()
    {
        var files = TownFiles.InMemory(new EmptyGame(), () => new GameArchive());
        var flags = new GuildFlags { Warship = 5, Unique = 7 };
        files.ReadGuild(flags);
        Assert.Equal(new byte[8], files.Written[TownFiles.GuildFile]);
        Assert.Equal((0, 0u), (flags.Warship, flags.Unique));
        flags.Warship = -13;
        flags.Unique = 0x80000081;
        files.WriteGuild(flags);
        Assert.Equal(new byte[] { 243, 255, 255, 255, 129, 0, 0, 128 }, files.Written[TownFiles.GuildFile]);
        var next = new GuildFlags();
        files.ReadGuild(next);
        Assert.Equal((-13, 0x80000081u), (next.Warship, next.Unique));
    }

    [Fact]
    public void LoadingTheSaveAppliesItsOuterFlagsAfterRestoringItsArchive()
    {
        var nested = new GameArchive { Warship = 7, UniqueBits = 1 };
        var outer = new SaveFile { Warship = 9, UniqueBits = -3, Archive = nested.Bytes() };
        var working = WorkingFiles.FromSave(outer.Bytes());
        Assert.Equal((9, -3), (working.Files.Warship, working.Files.UniqueBits));
    }

    [Fact]
    public void TheOriginalLooseFileSurvivesReadAndWriteByteForByte()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        var original = town.Files.Read(TownFiles.GuildFile);
        town.SaveGuild();
        Assert.Equal(original, town.ShopFiles.Written[TownFiles.GuildFile]);
        Assert.Equal(town.Party.Guild.Warship, town.Folder.Files.Warship);
    }
}
