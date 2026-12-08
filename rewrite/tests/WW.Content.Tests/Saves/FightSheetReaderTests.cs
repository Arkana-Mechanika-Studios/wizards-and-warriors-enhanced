using WW.TestSupport;
using WW.Content.Saves;

namespace WW.Content.Tests.Saves;

/// <summary>The fight's half of the save: a member's character record and man record, a creature's fight words; on built bytes and on the fixture save.</summary>
public sealed class FightSheetReaderTests
{
    private const int RecordBytes = 10232, ItemBytes = 86, ItemsAt = 0x298, Fists = 1, BareRightHand = 56;

    private static string? SavePath()
    {
        return TestSettings.SaveFile(GameFiles.Directory);
    }

    private static void Put16(byte[] b, int at, int v) => BitConverter.TryWriteBytes(b.AsSpan(at, 2), (short)v);

    private static void Put32(byte[] b, int at, int v) => BitConverter.TryWriteBytes(b.AsSpan(at, 4), v);

    [Fact]
    public void TheSheetsFieldsAreReadAtTheirOffsets()
    {
        var r = new byte[RecordBytes];
        Put16(r, 78 + 2 * 13, 40);                 // resistance 13
        Put16(r, 0xF6, 77);
        Put16(r, 0xF0, 12);
        Put16(r, 0x102, 300);
        Put16(r, 0x19C, 3);
        Put32(r, 0x1A0 + 4 * 6, 9);                // affliction 6
        Put16(r, 0x242, 5);                        // the item before the pack
        var item = ItemsAt + ItemBytes * 60;
        Put16(r, item, 196);
        Put16(r, item + 2, 20);
        r[item + 4] = 0x21;
        Put32(r, item + 6, 3);
        Put32(r, item + 0x22, 2);
        Put32(r, item + 0x26, 6);
        Put32(r, item + 0x2A, 1);
        Put16(r, item + 0x2E, 4);
        Put16(r, item + 0x42, 2);
        Put16(r, item + 0x44, 1);
        Put16(r, item + 0x4C, 9);
        Put16(r, 0x1CCC, 60);
        Put16(r, 0x1CCC + 8, -1);
        Put32(r, 0x2784, 7);
        Put32(r, 0x27EC, 11);
        r[0x27C4] = 2;
        r[10076] = 1;
        var s = FightSheetReader.Parse(r);
        Assert.Equal(40, s.Resistances[13]);
        Assert.Equal(77, s.HitPoints);
        Assert.Equal(12, s.Willpower);
        Assert.Equal(300, s.FatigueLimit);
        Assert.Equal(3, s.LifeState);
        Assert.Equal(9, s.Afflictions[6]);
        Assert.Equal(5, s.BeforeItems.Id);
        Assert.Equal(new SavedItem(196, 20, 0x21, 3, new Core.Fight.Dice(2, 6, 1), 4, 2, 1, 9), s.Items[60]);
        Assert.Equal([60, 0, 0, 0, -1], s.Ready);
        Assert.Equal(7, s.FinalBlows);
        Assert.Equal(11, s.Kills);
        Assert.Equal(2, s.CountFlags);
        Assert.Equal(1, s.DeedFlags);
    }

    [Fact]
    public void TheManRecordsFightValuesAreReadAtTheirOffsets()
    {
        var m = new byte[ManRecordReader.Bytes];
        Put16(m, 0, 30);
        Put16(m, 2, 33);
        Put16(m, 4, 5);
        Put16(m, 6, 14);
        Put16(m, 8, 3);
        Put16(m, 0xA, 6);
        Put16(m, 0xC, 2);
        Put32(m, 0x10, 2500);
        Put16(m, 0xDA, -1);
        Put16(m, 0xE4, 2);
        m[0xE6] = 0x20;
        m[0xE7] = 4;
        m[0xE8] = 2;
        Put16(m, 0xF0, 47);
        Put16(m, 0xFE, 25);
        Put16(m, 0x100, 26);
        Put16(m, 0x102, -1);
        Put16(m, 0x110, 64);
        var man = ManRecordReader.Parse(m, "test man record");
        Assert.Equal(30, man.HitPoints);
        Assert.Equal(33, man.MaxHitPoints);
        Assert.Equal(new SavedManFight(5, 14, 3, 6, 2, 2500, -1, 0, 0, 0, 0, 2, 0x20, 4, 2, 47, man.Fight!.LaterSequences, 64), man.Fight);
        Assert.Equal([25, 26, -1], man.Fight.LaterSequences);
    }

    [Fact]
    public void TheFixtureSavesFightDataHangsTogether()
    {
        if (SavePath() is not { } path)
        {
            GameFiles.ReportNotRun(nameof(TheFixtureSavesFightDataHangsTogether), "the fixture save");
            return;
        }
        var save = SaveGameReader.Parse(File.ReadAllBytes(path));
        foreach (var m in save.Members)
        {
            // the test party: bare hands (slot 56 holds the fists), hit points 9,999 on the sheet and in the man record
            Assert.Equal(BareRightHand, m.Sheet!.Ready[0]);
            Assert.Equal(Fists, m.Sheet.Items[BareRightHand].Id);
            Assert.Equal(m.Character.HitPoints, m.Sheet.HitPoints);
            Assert.Equal(m.Sheet.HitPoints, m.Man!.HitPoints);
            Assert.True(m.Man.Fight!.ActionTime > 0, "a member's action takes no time");
        }
        foreach (var c in save.Segment!.Creatures)
        {
            var words = c.FightWords!;
            Assert.Equal(5, words.Equipment.Count);
            Assert.All(words.Equipment, e => Assert.InRange(e, -1, 999));
            Assert.True(c.Man.Fight!.ActionTime >= 0);
        }
    }
}
