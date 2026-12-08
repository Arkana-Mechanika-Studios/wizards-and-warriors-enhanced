using WW.Core.Fight;

namespace WW.Core.Creatures;

/// <summary>
/// A body model's animation sets: its 256 sequences (first frame, last frame, action frame) and which of them are loaded (one bit each). The model is
/// shared by every creature of its kind (<c>gModelPtr</c>), so is this. A sequence is loaded when its range is not 0-0 and the model reader kept all its frames
/// (<see cref="Read"/>); the loader's fix-ups then copy, split and make sequences, each of which counts as loaded (<see cref="MonsterModelLoad"/>).
/// </summary>
// orig: Model_Read_ (model.c) the sequences at model +0x82 and the loaded bits at +0x6D4 (1748)
public sealed class ModelAnimations
{
    /// <summary>The number of sequences a model has.</summary>
    public const int Count = 256;

    // the frames the reader marks (_gFrameBit, 4,096 bytes)
    private const int FrameMarks = 0x1000;

    private readonly AnimationSequence[] _sequences;
    private readonly byte[] _loaded = new byte[Count / 8];

    /// <summary>A model's sequences as read, none loaded yet (fewer than 256 are padded with 0-0 ranges).</summary>
    public ModelAnimations(IReadOnlyList<AnimationSequence> read)
    {
        _sequences = new AnimationSequence[Count];
        for (var i = 0; i < Count && i < read.Count; i++)
        {
            _sequences[i] = read[i];
        }
    }

    /// <summary>A model's sequences with its loaded bits as a reader left them (32 bytes, the model's +1748): a model read elsewhere, or a test's.</summary>
    // new: the state the model reader leaves (the table and the bits), given whole
    public ModelAnimations(IReadOnlyList<AnimationSequence> read, ReadOnlySpan<byte> loadedBits) : this(read) => loadedBits[..(Count / 8)].CopyTo(_loaded);

    /// <summary>The 256 sequences, by number.</summary>
    public IReadOnlyList<AnimationSequence> Sequences => _sequences;

    /// <summary>The loaded bits as the model holds them (model +1748, 32 bytes): sequence n is bit n % 8 of byte n / 8.</summary>
    public ReadOnlySpan<byte> LoadedBits => _loaded;

    /// <summary>Whether sequence <paramref name="seq"/> is loaded.</summary>
    // orig: ASetLoaded_ (asets.c); as the original behaves: model[seq / 8 + 1748] & (1 << seq % 8), C's signed division and remainder
    // C: a sequence outside 0..255 reads the bytes around the bit set (the sequence table's end, the model's next fields); here it is not loaded
    public bool IsLoaded(int seq) => seq >= 0 && seq < Count && (_loaded[seq / 8] & (1 << (seq % 8))) != 0;

    // the bit of sequence seq set (SetStateBit_'s body, inlined by each fix-up)
    // orig: SetStateBit_ (monster.c)
    private void MarkLoaded(int seq) => _loaded[seq / 8] |= (byte)(1 << (seq % 8));

    /// <summary>
    /// The loaded bits <c>Model_Read_</c> sets: each frame of every sequence a wanted data set names is marked (frame 0 always); a sequence is loaded when it is not 0-0
    /// and all frames from its smaller end to its larger are marked. With the filter off every sequence's frames are marked.
    /// </summary>
    /// <param name="dataSets">The data sets the loader asks for (<c>_gDataSetFlag</c>, 256 bytes; non-zero wanted).</param>
    /// <param name="filtered">The reader's third argument (ebx): 1 for a body, which reads only the wanted sets.</param>
    // orig: Model_Read_ (model.c); as the original behaves: _gFrameBit cleared and frame 0 marked, the marking loop
    // over the 256 ranges (unsigned word compares: the loop runs from the smaller end), then the bits cleared and set
    // C: the marks' values (1, or 2 for a set the loader wants at full detail) choose which frames are read at which detail: not the bits' concern, so only
    // C: non-zero is kept here
    // C: a frame of 4,096 or more marks and reads past _gFrameBit (the next globals); here it throws (no retail model has one, tests: ModelAnimationsTests)
    public void Read(ReadOnlySpan<byte> dataSets, bool filtered)
    {
        var marked = new bool[FrameMarks];
        marked[0] = true;
        for (var i = 0; i < Count; i++)
        {
            if (filtered && dataSets[i] == 0)
            {
                continue;
            }
            var (low, high) = Ends(_sequences[i]);
            for (var f = low; f <= high; f++)
            {
                marked[Frame(f)] = true;
            }
        }
        Array.Clear(_loaded);
        for (var i = 0; i < Count; i++)
        {
            var s = _sequences[i];
            if (s.First == 0 && s.Last == 0)
            {
                continue;
            }
            var (low, high) = Ends(s);
            var all = true;
            for (var f = low; f <= high; f++)
            {
                all &= marked[Frame(f)];
            }
            if (all)
            {
                MarkLoaded(i);
            }
        }
    }

    // a range's smaller and larger end (the reader's `first > last` test is unsigned)
    private static (int Low, int High) Ends(AnimationSequence s) => s.First > s.Last ? (s.Last, s.First) : (s.First, s.Last);

    private static int Frame(int f) => f < FrameMarks ? f : throw new InvalidOperationException($"frame {f} is past the reader's {FrameMarks} frame marks");

    /// <summary>Sequence <paramref name="seq"/> becomes a copy of <paramref name="from"/> (its three words) and is loaded.</summary>
    // orig: CopyAnimSeq_ (monster.c); checked against the original: (model eax, seq edx, from ebx), the bit set whether or not `from` is loaded
    public void Copy(int seq, int from)
    {
        _sequences[seq] = _sequences[from];
        MarkLoaded(seq);
    }

    /// <summary>
    /// Sequence <paramref name="seq"/> becomes a part of <paramref name="from"/>: from its first frame plus <paramref name="start"/> (-1 keeps its own first), for
    /// <paramref name="count"/> frames (-1: to <paramref name="from"/>'s last), with no action frame; it is loaded.
    /// </summary>
    // orig: SplitAnimSeq_ (monster.c) as the original behaves: (model eax, seq edx, from ebx, start ecx, count on the stack); word arithmetic
    public void Split(int seq, int from, int start, int count)
    {
        var first = start != -1 ? (ushort)(_sequences[from].First + start) : _sequences[seq].First;
        var last = count == -1 ? _sequences[from].Last : (ushort)(first + count - 1);
        _sequences[seq] = new AnimationSequence(first, last, 0);
        MarkLoaded(seq);
    }

    /// <summary>Sequence <paramref name="seq"/> becomes <paramref name="count"/> frames from <paramref name="from"/>'s first, with no action frame; it is loaded.</summary>
    // orig: MakeAnimSeq_ (monster.c); as the original behaves: (model eax, seq edx, from ebx, count ecx); the last word is first + count - 1
    public void Make(int seq, int from, int count)
    {
        var first = _sequences[from].First;
        _sequences[seq] = new AnimationSequence(first, (ushort)(first + count - 1), 0);
        MarkLoaded(seq);
    }

    /// <summary>One word of a sequence set as the loader's fix-ups set it (the frame of an action, a last frame).</summary>
    // orig: LoadMonsterModel_ (monster.c); its word stores into the table (model +0x82 + seq * 6 + 0, 2 or 4); the bit is not touched
    public void SetWords(int seq, ushort? first = null, ushort? last = null, ushort? action = null)
    {
        var s = _sequences[seq];
        _sequences[seq] = new AnimationSequence(first ?? s.First, last ?? s.Last, action ?? s.Action);
    }
}
