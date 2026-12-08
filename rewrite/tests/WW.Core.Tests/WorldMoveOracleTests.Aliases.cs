using WW.Content.Tests;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Tests;

/// <summary>
/// The alias check: two C# fields that the recording test maps onto the same bytes of the original's memory must be one state in the C#,
/// as they are one in the original, unless the split is declared here with its reason. Three errors of this class were found only by recordings (
/// <c>Creature.WeaponReach</c>, a cache the original lacks, and <c>FightFlags.KillFlags</c> apart from the world states; a member's affliction words
/// 14 and 15 apart from its mana), because a function test compares one object's view of the bytes, never both.
/// </summary>
// new: a lint over the recording test's field lists (WorldMoveOracleTests.CreatureFields.cs, .Fight.cs, .Deeds.cs); replaces nothing in the original
public sealed partial class WorldMoveOracleTests
{
    /// <summary>
    /// The splits kept on purpose, by the two fields' names with their slot and index numbers as '#', each with its reason. A split not listed fails the check.
    /// </summary>
    private static readonly Dictionary<string, string> DeclaredSplits = new()
    {
    };

    [Fact]
    public void NoTwoCSharpFieldsKeepTheSameOriginalBytesApart()
    {
        if (GameFiles.Directory is null)
        {
            Assert.True(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") != "1", "NOT RUN: no game folder (the fight's fields need the item kinds and the spells)");
            return;
        }
        var report = new Replay([], false, long.MaxValue).FieldAliases();
        var undeclared = report.Splits.Where(s => !DeclaredSplits.ContainsKey(s.Key)).Select(s => $"{s.Key}   e.g. {s.Value}").ToList();
        var stale = DeclaredSplits.Keys.Where(k => !report.Splits.ContainsKey(k)).ToList();
        Assert.True(undeclared.Count == 0 && stale.Count == 0,
            $"{report.Pairs} overlapping pairs: {report.Shared} one state, {report.Splits.Count} kinds of split, {report.Unprobed} not probed\n"
            + (undeclared.Count > 0 ? "C# fields that keep the same original bytes apart (make them one state, or declare the split):\n" + string.Join("\n", undeclared) + "\n" : "")
            + (stale.Count > 0 ? "declared splits that no longer occur:\n" + string.Join("\n", stale) : ""));
    }

    /// <summary>What the alias check found.</summary>
    /// <param name="Pairs">Pairs of fields whose original bytes overlap.</param>
    /// <param name="Shared">Pairs that are one state in the C# (a write through one is read through the other).</param>
    /// <param name="Unprobed">Pairs neither of whose fields holds a write (a field over a missing object).</param>
    /// <param name="Splits">The kinds of pair kept apart, by name, each with its first pair.</param>
    private sealed record AliasReport(int Pairs, int Shared, int Unprobed, IReadOnlyDictionary<string, string> Splits);

    /// <summary>One field as the check sees it: the space its bytes are in (0 the original's address space, else a record a creature points at), where, and how to read and write it.</summary>
    private sealed record Place(string Name, long Space, uint At, int Size, Func<uint> Get, Action<uint> Set);

    private sealed partial class Replay
    {
        private const uint CreatureRecords = 0x628370, CreatureRecordSize = 0x2A8, MemberRecords = 0x6500F0, MemberRecordSize = 0x27F8;
        private const byte MonsterBase = 0, MemberBase = 6, ComputedBase = 7;

        /// <summary>Every field the recording test maps, by where its bytes are; each overlapping pair is probed (a write through one, read through the other).</summary>
        public AliasReport FieldAliases()
        {
            _ = Deeds;                                    // builds the fight and its deeds, and their field lists
            _ = Scripts;                                  // and the script machines' (their globals; the NPC records need a recording)
            var places = new List<Place>();
            for (var slot = 0; slot < CreatureTable.Slots; slot++)
            {
                var s = slot;
                var c = _table[s];
                var o = new WorldObject { Creature = c };    // a stand-in object, so that the object's fields hold a write
                for (var i = 0; i < SlotFields.Length; i++)
                {
                    var (bas, offset, size) = SlotFieldPlaces[i];
                    if (bas == ComputedBase || (bas == MemberBase && s >= Characters.Party.Size))
                    {
                        continue;
                    }
                    var f = SlotFields[i];
                    var (space, at) = bas switch
                    {
                        MonsterBase => (0L, CreatureRecords + (uint)s * CreatureRecordSize + offset),
                        MemberBase => (0L, MemberRecords + (uint)s * MemberRecordSize + offset),
                        _ => (1L + bas * CreatureTable.Slots + s, (uint)offset),
                    };
                    places.Add(new Place($"slot {s} {f.Name}", space, at, size, () => f.Get(s, c, o), v => f.Set(s, c, o, v)));
                }
            }
            for (var i = 0; i < GlobalFields.Length; i++)
            {
                var f = GlobalFields[i];
                places.Add(new Place(f.Name, 0, GlobalFieldPlaces[i].Address, GlobalFieldPlaces[i].Size, f.Get, f.Set));
            }
            places.AddRange(_fightFields!.Select(f => new Place(f.Name, 0, f.At, f.Size, f.Get, f.Set)));
            return Probe(places);
        }

        private static AliasReport Probe(List<Place> places)
        {
            var sorted = places.OrderBy(p => p.Space).ThenBy(p => p.At).ToList();
            int pairs = 0, shared = 0, unprobed = 0;
            var splits = new SortedDictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < sorted.Count; i++)
            {
                var a = sorted[i];
                for (var j = i + 1; j < sorted.Count && sorted[j].Space == a.Space && sorted[j].At < a.At + a.Size; j++)
                {
                    var b = sorted[j];
                    pairs++;
                    switch (OneState(a, b) ?? OneState(b, a))
                    {
                        case true: shared++; break;
                        case false: splits.TryAdd(Kind(a.Name) + "  |  " + Kind(b.Name), $"{a.Name} at 0x{a.At:X} ({a.Size}), {b.Name} at 0x{b.At:X} ({b.Size})"); break;
                        default: unprobed++; break;
                    }
                }
            }
            return new AliasReport(pairs, shared, unprobed, splits);
        }

        // true: a write through `a` is read through `b`; false: it is not; null: `a` does not hold a write (nothing behind it)
        private static bool? OneState(Place a, Place b)
        {
            var mask = a.Size switch { 1 => 0x01u, 2 => 0x0101u, _ => 0x01010101u };    // bit 0 of every byte: whichever bytes overlap, they change
            uint a0 = a.Get(), b0 = b.Get();
            a.Set(a0 ^ mask);
            var held = a.Get() != a0;
            var seen = b.Get() != b0;
            a.Set(a0);
            if (b.Get() != b0)
            {
                b.Set(b0);
            }
            return held ? seen : null;
        }

        // a field's kind: its name with the slot, member and index numbers as '#'
        private static string Kind(string name) => System.Text.RegularExpressions.Regex.Replace(name, @"\d+", "#");
    }
}
