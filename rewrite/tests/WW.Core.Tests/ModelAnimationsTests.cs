using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Tests;

/// <summary>
/// The models' animation sets: the reader's loaded bits, the fix-ups' copy, split and make, and the loader's rules for a one-sequence critter.
/// The loader and the choosers are function-tested against the original (fq_cs_specs_replay6); the session's 105 to 113 models were compared with the original's
/// tables byte for byte. These name the rules a reader would check first.
/// </summary>
public sealed class ModelAnimationsTests
{
    private static ModelAnimations Model(params (int Seq, ushort First, ushort Last)[] ranges)
    {
        var read = new AnimationSequence[ModelAnimations.Count];
        foreach (var (seq, first, last) in ranges)
        {
            read[seq] = new AnimationSequence(first, last, 0);
        }
        return new ModelAnimations(read);
    }

    private static byte[] Wanted(params int[] sets)
    {
        var d = new byte[ModelDataSets.SetCount];
        foreach (var s in sets)
        {
            d[s] = 1;
        }
        return d;
    }

    /// <summary>A sequence is loaded when all its frames are a wanted set's (frame 0 always is), whether it is wanted or not; a 0-0 range never is.</summary>
    [Fact]
    public void ASequenceIsLoadedWhenAWantedSetCoversItsFrames()
    {
        var m = Model((1, 0, 7), (2, 3, 5), (3, 6, 9), (4, 12, 10), (5, 0, 0));
        m.Read(Wanted(1, 4), filtered: true);
        Assert.True(m.IsLoaded(1));
        Assert.True(m.IsLoaded(2));                 // not wanted, but its frames are set 1's
        Assert.False(m.IsLoaded(3));                // frames 8 and 9 are no wanted set's
        Assert.True(m.IsLoaded(4));                 // a range given backwards counts from its smaller end
        Assert.False(m.IsLoaded(5));
        Assert.False(m.IsLoaded(0));
    }

    /// <summary>With the filter off (an item's or a prop's read) every range is marked.</summary>
    [Fact]
    public void UnfilteredEveryRangeIsLoaded()
    {
        var m = Model((3, 6, 9), (7, 100, 120));
        m.Read(Wanted(), filtered: false);
        Assert.True(m.IsLoaded(3) && m.IsLoaded(7));
    }

    /// <summary>The fix-ups: a copy takes the three words, a split a part with no action frame, a make a count of frames; each is loaded, its source or not.</summary>
    [Fact]
    public void CopySplitAndMakeMarkTheSequenceLoaded()
    {
        var m = Model((171, 40, 70));
        m.SetWords(171, action: 55);
        m.Copy(80, 103);
        Assert.True(m.IsLoaded(80));
        Assert.Equal(default, m.Sequences[80]);
        m.Split(172, 171, 5, 15);
        Assert.Equal(new AnimationSequence(45, 59, 0), m.Sequences[172]);
        m.Split(173, 171, 20, -1);
        Assert.Equal(new AnimationSequence(60, 70, 0), m.Sequences[173]);
        m.Split(171, 171, -1, 5);
        Assert.Equal(new AnimationSequence(40, 44, 0), m.Sequences[171]);
        m.Make(168, 171, 1);
        Assert.Equal(new AnimationSequence(40, 40, 0), m.Sequences[168]);
        Assert.True(m.IsLoaded(172) && m.IsLoaded(173) && m.IsLoaded(171) && m.IsLoaded(168));
    }

    /// <summary>A one-sequence critter (template flag +0x132 0x10) reads sets 0, 6, 25 and 26 only, and every move becomes its one sequence.</summary>
    [Fact]
    public void AOneSequenceCritterMovesWithItsOnlySequence()
    {
        var template = new ModelTemplate(Model: 83, NpcId: 0, NpcSetA: 0, NpcSetB: 0, MovementFlags: 1, SpecialFlags: 0x10);
        var (sets, flier) = MonsterModelLoad.DataSets(107, template);
        Assert.False(flier);
        Assert.Equal([0, 6, 25, 26], Enumerable.Range(0, ModelDataSets.SetCount).Where(i => sets.Sets[i] != 0));
        var read = new AnimationSequence[ModelAnimations.Count];
        read[0] = new AnimationSequence(0, 7, 0);
        read[1] = new AnimationSequence(8, 12, 0);
        var m = MonsterModelLoad.Load(107, 83, template, read);
        Assert.Equal([0, 6, 11, 20, 25, 26, 50, 85], Enumerable.Range(0, ModelAnimations.Count).Where(m.IsLoaded));
        Assert.Equal(m.Sequences[0], m.Sequences[6]);
        Assert.Equal(new AnimationSequence(1, 1, 0), m.Sequences[26]);
    }

    /// <summary>A member's body (slot below 6) reads five sets at full detail; with no template the per-kind sets are not added.</summary>
    [Fact]
    public void AMemberReadsTheDefaultsAtFullDetail()
    {
        var (sets, flier) = MonsterModelLoad.DataSets(0, null);
        Assert.False(flier);
        Assert.Equal([0, 47, 50, 91, 110], Enumerable.Range(0, ModelDataSets.SetCount).Where(i => sets.Sets[i] == 2));
        Assert.Equal(70, sets.Sets.Count(s => s != 0));
        Assert.Equal([0, 1, 3, 4, 5, 6, 8, 12, 13, 14], Enumerable.Range(0, ModelDataSets.AttachCount).Where(i => sets.Points[i] != 0));
    }
}
