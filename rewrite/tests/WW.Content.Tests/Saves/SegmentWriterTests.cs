using WW.Core.Scripts;
using WW.TestSupport;
using System.Text.Json;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Physics;

namespace WW.Content.Tests.Saves;

/// <summary>The segment writer: what it writes reads back as the same segment, by hand-built values and by the fixture save's own segment.</summary>
public sealed class SegmentWriterTests
{
    private const int QueueSlots = 128, TagWords = 5360, BspWords = 16;
    private static readonly JsonSerializerOptions Canonical = new() { IncludeFields = true };

    /// <summary>The canonical text form of a value: its JSON, with the public fields and properties.</summary>
    private static string Text<T>(T value) => JsonSerializer.Serialize(value, Canonical);

    private static SavedSegmentSource? Fixture()
    {
        var path = TestSettings.SaveFile(GameFiles.Directory);
        if (path is null || !File.Exists(path))
        {
            GameFiles.ReportNotRun(nameof(SegmentWriterTests), "the fixture save");
            return null;
        }
        var save = SaveGameReader.Parse(File.ReadAllBytes(path));
        return save.Segment is { } segment ? new SavedSegmentSource(save, segment) : null;
    }

    private sealed record SavedSegmentSource(SaveGame Save, LevelSegment Segment);

    // the fight's fields +0xDA..+0xE8 overlap the reader's last four enchantment times, so a hand-built record keeps them zero
    private static SavedManRecord Man(int seed) => new(
        (short)(10 + seed), (short)(20 + seed), 0, Enumerable.Range(0, 14).Select(i => i * seed).ToArray(), (ushort)(3 + seed), 4, 5, (uint)(600 + seed), 7, 8, 9, 1.5f * seed, 11, 12, 2.5f, 3,
        Enumerable.Range(0, 20).Select(i => i < 16 ? i + seed : 0).ToArray(), 2, 3, -1, 4, 50, 60, 70, 80, 90)
    {
        Fight = new SavedManFight(1, 2, 3, 4, 5, 600, 0, 0, 0, 0, 0, 0, 0, 0, 0, 13, [14, 15, 16], 17),
    };

    // a raft's turning object as RObj_Write_ keeps it: flag 2, so the heave, roll, pitch, turn and three profiles follow
    private static SavedTurning Raft() => new(2, new ShipMotion(1.25f, -2.5f, 0.75f, -1, new(250, 0, 3, -250, 1, 1, 120), new(10, 0, -1, -6.6666665f, 1.5f, -1, 4), new(3, 0, 0.5f, -1.5f, 2, 1, 2)));

    private static SegmentCreature Creature(int slot, int recordId, short mount, SavedTurning? turning) => new(
        slot, recordId, new Vec3(1, 2, 3), new Vec3(4, 5, 6), Enumerable.Range(0, 28).Select(i => (short)(i % 3)).ToArray(), 0x400000, 1, new Vec3(7, 8, 9), Man(slot), new Vec3(10, 11, 12), 13, 14, 15, 16, 17, 18,
        -1, mount, 0x0102, 3, 0.5f, new Vec3(0.1f, 0.2f, 0.3f), 4.5f, new Vec3(-1, -2, -3), turning)
    {
        FightWords = new SegmentFightWords([1, 2, 3, 4, 5], [6, 7, 8, 9], 99, 0x21),
    };

    private static LevelSegment HandBuilt()
    {
        var npc = new SegmentNpc(6, -1, 30, [1, 0, 1, 0, 1, 0], [0, 1, 0, 1, 0, 1], [1, 2, 3, 4, 5, 6], 400)
        {
            ActiveSlot = 2, Number = 77, Purse = 123, Stock = [1, 2, 3, 4, 5, 6, 7, 8], Prices = [10, 20, 30, 40, 50, 60, 70, 80], SellList = [8, 7, 6, 5, 4, 3, 2, 1], RunState = 2, Trade = 1,
            Flags = Enumerable.Range(0, 32).Select(i => (short)i).ToArray(), ByeRange = 500, IdleSeconds = 9, Handlers = Enumerable.Range(0, 16).Select(i => (short)(i * 2)).ToArray(), YieldMark = 5,
            Acts = [new SegmentNpcAct(1, 9, 2, 3, 4, "Hello\0"u8.ToArray()), new SegmentNpcAct(1, 5, 0, 0, 0, null)],
            Waits = [new SegmentNpcWait(2, 1, 3, 1500)],
            WaitEntries = WaitEntries((0, [2, 0, 1, 0, 3, 0, 0xDC, 5, 0, 0]), (3, [1, 0, 1, 0, 9, 0])),
        };
        var triggerData = Enumerable.Range(0, 32).Select(i => i * 3).ToArray();
        var previous = Enumerable.Repeat((short)-1, QueueSlots).ToArray();
        var next = Enumerable.Repeat((short)-1, QueueSlots).ToArray();
        var events = new SegmentEvents(
            [new SavedTrigger(1, 5, 1, 2, 0, triggerData)], [new SavedBoundArea(1, 6, 1, 0x3F, 0)], [new SavedSpecial(1, 7, 1, 2, 0)], [new SavedSwitch(1, -3, 1, 1, 0, 1)],
            [new SavedTrap(0, 1, 2, 3, 4, 5, [1, 2, 3, 4, 5, 6])], Enumerable.Range(0, 64).Select(i => (byte)i).ToArray(), 3, 3, previous, next,
            [new SavedQueuedEvent(3, Enumerable.Range(0, 28).Select(i => (byte)(i + 1)).ToArray(), 1)],
            [new SavedEntity(2, 3, 1.25f, 4, 1)], [new SavedSwitchProp(100005, 1, 2, [0, 1, 0, 1])], [new SavedTrapProp(100006, 3, 1)]);
        return new LevelSegment(2715, 3060,
            [new SegmentObject(2716, 12, true, new Vec3(1, 2, 3), new Vec3(4, 5, 6), 7, 1), new SegmentObject(2717, 13, false, new Vec3(-1, -2, -3), new Vec3(0, 0, 0), 0, 0)],
            8, [new HoldTrigger(7, 640f)], [Creature(6, 21, -1, null), Creature(7, 22, 2, Raft())], [npc])
        {
            BspObjectFirst = Enumerable.Range(0, BspWords).ToArray(), ObjectTags = Enumerable.Range(0, TagWords).Select(i => i * 7).ToArray(), Events = events,
            MessageIds = new SavedMessageIds(10, [.. Enumerable.Range(0, SavedMessageIds.Count).Select(i => i == 4 ? 9 : 0)], [.. Enumerable.Range(0, SavedMessageIds.Count).Select(i => i < 2 ? 114 - i : 0)]),
        };
    }

    // the 16 waiting entries of 18 bytes: zeros but the given entries' first bytes (an entry past the count keeps what was last in it)
    private static byte[] WaitEntries(params (int Entry, byte[] Bytes)[] entries)
    {
        var bytes = new byte[16 * 18];
        foreach (var (entry, set) in entries)
        {
            set.CopyTo(bytes, entry * 18);
        }
        return bytes;
    }

    [Fact]
    public void ACreaturesHeightAndTheMessageIdsAreWrittenWhereTheOriginalReadsThem()
    {
        var segment = HandBuilt() with { Creatures = [Creature(6, 21, -1, null) with { Height = 42f }] };
        var file = SegmentWriter.Write(segment);
        var back = SegmentReader.Parse(file);
        Assert.Equal(42f, back.Creatures[0].Height);
        // the message ids at the queue's start (header word 24): gMsgMDRID, then gMsgID and gMsgIDNPC whole
        var queue = BitConverter.ToInt32(file, 24 * sizeof(int));
        Assert.Equal(10, BitConverter.ToInt32(file, queue));
        Assert.Equal(9, BitConverter.ToInt32(file, queue + sizeof(int) + 4 * sizeof(int)));
        Assert.Equal(113, BitConverter.ToInt32(file, queue + sizeof(int) + 1024 + sizeof(int)));
        // the NPC's waiting entry past its count keeps its bytes
        Assert.Equal(segment.Npcs[0].WaitEntries, back.Npcs[0].WaitEntries);
    }

    [Fact]
    public void TheMessageQueueIsWrittenWithItsTextsAndTheSevenTablesWholeForEachMessage()
    {
        // SegWrite_NPCMSGQueue_: npcMsgIDX, then for each message strlen + 2, the text with its zero and one byte more, and the seven 516-byte tables
        var places = Enumerable.Range(0, NpcMessageQueue.Places).Select(i => new NpcMessage
        {
            Text = i < 2 ? System.Text.Encoding.Latin1.GetBytes(i == 0 ? "Traveler: Hail" : "Bye") : null,
            Npc = 105 + i, Resume = 3 * i, Member = i % 6, Answers = i == 0 ? 2 : 0, Line = i - 1, Response = 40 + i, Id = i == 0 ? 11 : 0,
        }).ToList();
        var segment = HandBuilt() with { MessageIds = HandBuilt().MessageIds! with { Queued = 2, Places = places } };
        var file = SegmentWriter.Write(segment);
        var at = BitConverter.ToInt32(file, 24 * sizeof(int)) + sizeof(int) + 2048;
        Assert.Equal(2, BitConverter.ToInt32(file, at));
        var length = BitConverter.ToInt32(file, at + 4);
        Assert.Equal(places[0].Text!.Length + 2, length);
        Assert.Equal(places[0].Text, file.AsSpan(at + 8, length - 2).ToArray());
        Assert.Equal(0, file[at + 8 + length - 2]);
        var tables = at + 8 + length;
        Assert.Equal(105 + 128, BitConverter.ToInt32(file, tables + 128 * 4));               // npcMsgNPCIDX, its last place
        Assert.Equal(11, BitConverter.ToInt32(file, tables + 6 * 516));                       // npcMsgMSGID[0]
        var back = SegmentReader.Parse(file).MessageIds!;
        Assert.Equal(2, back.Queued);
        Assert.Equal(["Traveler: Hail", "Bye"], back.Places!.Take(2).Select(m => System.Text.Encoding.Latin1.GetString(m.Text!)));
        Assert.All(Enumerable.Range(0, NpcMessageQueue.Places), i => Assert.Equal(
            (places[i].Npc, places[i].Resume, places[i].Member, places[i].Answers, places[i].Line, places[i].Response, places[i].Id),
            (back.Places![i].Npc, back.Places[i].Resume, back.Places[i].Member, back.Places[i].Answers, back.Places[i].Line, back.Places[i].Response, back.Places[i].Id)));
        Assert.Equal(file, SegmentWriter.Write(segment with { MessageIds = back }));
    }

    [Fact]
    public void AHandBuiltSegmentReadsBackEqual()
    {
        var segment = HandBuilt();
        Assert.Equal(Text(segment), Text(SegmentReader.Parse(SegmentWriter.Write(segment))));
    }

    [Fact]
    public void ASegmentWithoutEventsReadsBackWithEmptyBlocks()
    {
        var segment = HandBuilt() with { Creatures = [], HoldTriggers = [], Npcs = [] };
        var plain = new LevelSegment(segment.FirstObject, segment.ObjectCount, segment.Objects, 6, [], [], []) { BspObjectFirst = segment.BspObjectFirst, ObjectTags = segment.ObjectTags };
        var back = SegmentReader.Parse(SegmentWriter.Write(plain));
        Assert.Equal(Text(plain with { Events = back.Events, MessageIds = back.MessageIds }), Text(back));
        Assert.NotNull(back.MessageIds);
        Assert.Equal(0, back.MessageIds.Last);
        Assert.All(back.MessageIds.Ids, i => Assert.Equal(0, i));
        Assert.NotNull(back.Events);
        Assert.Empty(back.Events.Triggers);
        Assert.Empty(back.Events.Queue);
        Assert.Equal(-1, back.Events.QueueHead);
        Assert.Equal(-1, back.Events.QueueTail);
        Assert.All(back.Events.QueueNext, n => Assert.Equal(-1, n));
        Assert.All(back.Events.Occupied, o => Assert.Equal(0, o));
    }

    [Fact]
    public void AManRecordReadsBackEqual()
    {
        var man = Man(4);
        var bytes = SegmentWriter.Write(man);
        Assert.Equal(ManRecordReader.Bytes, bytes.Length);
        Assert.Equal(Text(man), Text(ManRecordReader.Parse(bytes, "test man record")));
    }

    [Fact]
    public void TheFixtureSegmentReadsBackEqualAndWritesTheSameBytes()
    {
        if (Fixture() is not { } fixture)
        {
            return;
        }
        var bytes = SegmentWriter.Write(fixture.Segment);
        var back = SegmentReader.Parse(bytes);
        Assert.Equal(Text(fixture.Segment), Text(back));
        Assert.Equal(bytes, SegmentWriter.Write(back));
    }

    /// <summary>
    /// Every level segment the fixtures hold (each save's archive and adventure archive, and the game folder's starting segment), read and
    /// written again, is the same file byte for byte: the bytes the readers skip are written back as read.
    /// </summary>
    [Fact]
    public void EverySegmentReadAndWrittenAgainIsTheSameFile()
    {
        if (GameFiles.Directory is not { } game)
        {
            GameFiles.ReportNotRun(nameof(EverySegmentReadAndWrittenAgainIsTheSameFile), "the game folder");
            return;
        }
        var segments = new List<(string Name, byte[] Bytes)>();
        var start = Path.Combine(game, GameArchive.SegmentFile(0));
        if (File.Exists(start))
        {
            segments.Add(("the game folder's", File.ReadAllBytes(start)));
        }
        foreach (var path in Directory.GetFiles(Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures")), "*.sav"))
        {
            var save = SaveFile.Parse(File.ReadAllBytes(path));
            foreach (var (which, archive) in new[] { ("archive", save.Archive), ("adventure", save.AdventureArchive) })
            {
                if (archive is null)
                {
                    continue;
                }
                var files = GameArchive.Parse(archive);
                segments.AddRange(Enumerable.Range(0, GameArchive.Segments).Where(s => files.File(GameArchive.SegmentFile(s)) is not null)
                    .Select(s => ($"{Path.GetFileName(path)} {which} {GameArchive.SegmentFile(s)}", files.File(GameArchive.SegmentFile(s))!)));
            }
        }
        Assert.NotEmpty(segments);
        foreach (var (name, bytes) in segments)
        {
            var written = SegmentWriter.Write(SegmentReader.Parse(bytes));
            var first = Enumerable.Range(0, Math.Min(bytes.Length, written.Length)).FirstOrDefault(i => bytes[i] != written[i], -1);
            Assert.True(first < 0 && bytes.Length == written.Length, $"{name}: {written.Length} bytes written of {bytes.Length}, the first difference at {first}");
        }
    }

    [Fact]
    public void AMembersManRecordInTheFixtureReadsBackEqual()
    {
        if (Fixture() is not { } fixture)
        {
            return;
        }
        var men = fixture.Save.Members.Select(m => m.Man).OfType<SavedManRecord>().ToArray();
        Assert.NotEmpty(men);
        foreach (var man in men)
        {
            Assert.Equal(Text(man), Text(ManRecordReader.Parse(SegmentWriter.Write(man), "fixture man record")));
        }
    }
}
