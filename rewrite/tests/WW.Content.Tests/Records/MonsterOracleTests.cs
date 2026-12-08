using System.Text;
using WW.Content.Models;
using WW.Content.Records;

namespace WW.Content.Tests.Records;

/// <summary>
/// Oracle check of the monster table (<c>semantics/monster.csv</c>): the 680-byte monster slots of the ORIGINAL's memory, taken
/// in a level that has monsters (the saved game's first spoke, about 94 live monsters), against the monster records read from
/// D6MONS.DAT by the rewrite's reader and the rules of <c>InitMONSToMonster_</c>. Fields are found by their NAME in the
/// semantic table, so the table's name-to-place binding is proven together with the values. Heap pointers and values the game
/// writes into the kind record at run time are left out by name (see each test). Reported "NOT RUN" without the dumps or the game.
/// </summary>
// new: replaces nothing in the original; oracle test (study section 3.1, semantic pass 8.3)
public sealed class MonsterOracleTests
{
    private const int SlotSize = 680;
    private const int KindSize = 340;
    private const int FirstNonPartySlot = 6;

    /// <summary>One live slot with its kind record from the file.</summary>
    private sealed record Live(int Slot, byte[] Bytes, MonsterRecord Kind);

    private static List<Live>? LoadLive(string test)
    {
        var slots = OracleDumps.Read("mon", test);
        var kinds = OracleBlocks.Read("kind", test);
        var files = GameFiles.Find("D6MONS.DAT");
        if (slots is null || kinds is null || files.Count == 0)
        {
            return null;
        }
        var table = MonsterDatabase.Parse(File.ReadAllBytes(files[0]));
        var live = new List<Live>();
        for (var slot = FirstNonPartySlot; slot < slots.Length / SlotSize; slot++)
        {
            var bytes = slots.AsSpan(slot * SlotSize, SlotSize).ToArray();
            var pointer = BitConverter.ToUInt32(bytes, 0);
            if (BitConverter.ToInt16(bytes, 8) == 0 || pointer == 0)
            {
                continue;
            }
            var inMemory = kinds.Behind(pointer);
            Assert.NotNull(inMemory);
            var match = table.Records.FirstOrDefault(r => SameKind(r.RecordBytes.Span, inMemory));
            Assert.True(match is not null, $"slot {slot}: the kind record in memory is in no D6MONS.DAT record");
            live.Add(new Live(slot, bytes, match));
        }
        return live;
    }

    /// <summary>
    /// A file record and a record in memory are the same kind when all bytes agree except the 12 the game writes after loading:
    /// +0xA8..+0xAF and +0x150..+0x153 (heap pointers; heap pointers differ in every run, so they are excluded by name here).
    /// </summary>
    private static bool SameKind(ReadOnlySpan<byte> file, ReadOnlySpan<byte> memory) =>
        file.Length == KindSize && memory.Length == KindSize
        && file[..0xA8].SequenceEqual(memory[..0xA8]) && file[0xB0..0x150].SequenceEqual(memory[0xB0..0x150]);

    [Fact]
    public void KindRecordsInMemoryAreTheFileRecordsExceptRuntimePointers()
    {
        var live = LoadLive(nameof(KindRecordsInMemoryAreTheFileRecordsExceptRuntimePointers));
        if (live is null)
        {
            return;
        }
        Assert.True(live.Count >= 90, $"only {live.Count} live monsters in the dump");
        Assert.True(live.Select(l => l.Kind.Id).Distinct().Count() >= 25, "too few different kinds to prove the table");
    }

    [Fact]
    public void CopiedFieldsEqualTheKindRecord()
    {
        var live = LoadLive(nameof(CopiedFieldsEqualTheKindRecord));
        if (live is null)
        {
            return;
        }
        var table = SemanticTable.Load("monster");
        foreach (var (slot, bytes, kind) in live)
        {
            var record = kind.RecordBytes.Span;
            // InitMONSToMonster_: memcpy(+0x1CC, rec+44, 16), memcpy(+0x1DC, rec+76, 32), memcpy(+0x24C, rec+252, 12)
            Assert.True(table.Field(bytes, "abilities").SequenceEqual(record.Slice(44, 16)), $"slot {slot} abilities");
            Assert.True(table.Field(bytes, "resistances").SequenceEqual(record.Slice(76, 32)), $"slot {slot} resistances");
            Assert.True(table.Field(bytes, "mana").SequenceEqual(record.Slice(252, 12)), $"slot {slot} mana");
            Assert.Equal(BitConverter.ToInt16(record.Slice(24, 2)), table.Short(bytes, "npc_id"));
            // UNCERTAIN: the assembly scales this by 4/5 on easy; the memory shows the file value (see monster.notes.md)
            Assert.Equal(BitConverter.ToInt32(record.Slice(156, 4)), table.Int(bytes, "experience_value"));
        }
    }

    /// <summary>Difficulty touches only normal monsters: not harmless things (byte +0x132 bit 0x10) and not NPCs.</summary>
    private static bool IsScaled(MonsterRecord kind) => (kind.RecordBytes.Span[306] & 0x10) == 0 && kind.NpcId == 0;

    /// <summary>Difficulty as the ratings show it: normal monsters are 2 lower on easy, 2 higher on hard (-1, 0, +1).</summary>
    private static int Difficulty(IReadOnlyList<Live> live, SemanticTable table)
    {
        var deltas = live.Where(l => IsScaled(l.Kind)).Select(l => table.Short(l.Bytes, "attack_rating") - l.Kind.Hit).Distinct().ToList();
        Assert.Single(deltas);                      // one difficulty for the whole level
        return deltas[0] / 2;
    }

    [Fact]
    public void RollsAndRatingsFollowInitMonsToMonster()
    {
        var live = LoadLive(nameof(RollsAndRatingsFollowInitMonsToMonster));
        if (live is null)
        {
            return;
        }
        var table = SemanticTable.Load("monster");
        var difficulty = Difficulty(live, table);
        foreach (var (slot, bytes, kind) in live)
        {
            var level = IsScaled(kind) ? difficulty : 0;
            var record = kind.RecordBytes.Span;
            Assert.Equal(kind.Hit + 2 * level, table.Short(bytes, "attack_rating"));
            Assert.Equal(kind.Parry + 2 * level, table.Short(bytes, "dodge_rating"));
            Assert.Equal(kind.Armor + 2 * level, table.Short(bytes, "armor_rating"));
            var ramp = BitConverter.ToInt32(record.Slice(296, 4));
            Assert.Equal(level < 0 ? 4 * ramp / 3 : level > 0 ? 3 * ramp / 4 : ramp, table.Int(bytes, "ramp_time"));
            var hitPointsMax = table.Short(bytes, "hit_points_max");
            Assert.True(PossibleHitPoints(kind, level).Contains(hitPointsMax), $"slot {slot}: {hitPointsMax} hit points is no roll of {kind.HitPoints}");
            Assert.InRange(table.Short(bytes, "hit_points"), 0, hitPointsMax);
            var walk = BitConverter.ToInt32(record.Slice(40, 4)) * (level > 0 ? 4.0f * 0.33333334f : 1.0f);
            Assert.Equal(walk, table.Float(bytes, "walk_speed"));
            Assert.Equal(walk * 16.0f * 2.0f, table.Float(bytes, "run_speed"));
        }
    }

    /// <summary>Every maximum hit point value the rolls of <paramref name="kind"/> can give at <paramref name="level"/> (-1 easy, 1 hard).</summary>
    private static HashSet<int> PossibleHitPoints(MonsterRecord kind, int level)
    {
        var dice = kind.HitPoints;
        var values = new HashSet<int>();
        for (var roll = dice.Minimum; roll <= dice.Maximum; roll++)
        {
            var points = roll;
            if (level < 0 && points > 3 && 3 * points / 4 > 0) { points = 3 * points / 4; }
            else if (level > 0) { points = 3 * points / 2; }
            values.Add(points);
        }
        return values;
    }

    [Fact]
    public void FlagsFollowTheKindRecord()
    {
        var live = LoadLive(nameof(FlagsFollowTheKindRecord));
        if (live is null)
        {
            return;
        }
        var table = SemanticTable.Load("monster");
        foreach (var (_, bytes, kind) in live)
        {
            var flags = (uint)table.Int(bytes, "flags");
            var b = kind.RecordBytes.Span[306];
            Assert.Equal((b & 0x10) != 0, (flags & 0x20000001) == 0x20000001);        // harmless
            Assert.Equal((b & 0x02) != 0, (flags & 0x04000000) != 0);
            Assert.Equal((b & 0x04) != 0, (flags & 0x08000000) != 0);
        }
    }

    [Fact]
    public void HeightIsTheModelsFrameZeroHeightOrAFixedValue()
    {
        var objects = OracleBlocks.Read("gobj", nameof(HeightIsTheModelsFrameZeroHeightOrAFixedValue));
        var models = OracleBlocks.Read("model", nameof(HeightIsTheModelsFrameZeroHeightOrAFixedValue));
        var live = LoadLive(nameof(HeightIsTheModelsFrameZeroHeightOrAFixedValue));
        if (objects is null || models is null || live is null)
        {
            return;
        }
        var table = SemanticTable.Load("monster");
        foreach (var (_, bytes, kind) in live)
        {
            var graphObject = objects.Behind(BitConverter.ToUInt32(bytes, 4));
            Assert.NotNull(graphObject);
            var model = models.Behind(BitConverter.ToUInt32(graphObject, 104));       // GRAPHOBJ +104 = the D6MODEL
            Assert.NotNull(model);
            var type = BitConverter.ToInt16(kind.RecordBytes.Span.Slice(176, 2));
            float expected;
            if (type is 35 or 58 or 59 or 75) { expected = 1400.0f; }
            else if (type == 76) { expected = 256.0f; }
            else
            {
                var path = Encoding.ASCII.GetString(model, 0, Array.IndexOf(model, (byte)0, 0, 128));
                var file = Path.Combine(GameFiles.Directory!, path.Replace('/', Path.DirectorySeparatorChar));
                expected = ModelReader.Parse(File.ReadAllBytes(file)).Height(0);
            }
            Assert.Equal(expected, table.Float(bytes, "height"));
        }
    }
}
