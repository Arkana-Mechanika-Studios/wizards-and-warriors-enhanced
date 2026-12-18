namespace WW.Core.Speech;

/// <summary>
/// The speech queue: the lines waiting to be spoken and each speaker's talk bit, which the dialog queue and the NPCs' talking gestures read. A queued line
/// plays its recorded files one segment after the other (file _000, _001, ... for the narrator, the NPCs and the guildmasters; one file for a member); while
/// a segment plays its speaker's bit is 1, between two segments -2, after the last 0; a line with no file at all leaves -1, "time it by its length".
/// </summary>
/// <remarks>
/// Only the speech half is here: <c>CheckSFXQueue_</c> also stops the CD music while an NPC's or a guildmaster's speech plays from the same drive as the
/// music (<c>MP3Play_Stop_</c>, <c>gRestartCDROMTime</c>), which is sound output and not game state (not ported).
/// </remarks>
// orig: CheckSFXQueue_, PlayPCTalk_, ClearSFXQueue_ (soundefx.c); as the original behaves;
// tests: fq_cs_specs_replay5 (Replay5Adapters)
public sealed class SpeechQueue(ISpeechDriver driver, Func<int, short> species, SpeechFolders folders)
{
    /// <summary>The speech kinds (<c>SFXQueueTYPE</c>): an NPC's line, a guildmaster's, the narrator's, a member's.</summary>
    public const short Npc = 0x43, Guildmaster = 0x4B, Narrator = 0x4E, Member = 0x50;

    /// <summary>The talk bits' states (<c>gTalkBit</c>): nothing queued or done, playing, between two segments, no file (time it).</summary>
    public const sbyte Silent = 0, Playing = 1, BetweenSegments = -2, NoFile = -1;

    /// <summary>The narrator's speaker number (<c>gTalkBit[240]</c>).</summary>
    public const int NarratorSpeaker = 240;

    /// <summary>The queue's places (<c>SFXQueueIDX</c> stays below 32).</summary>
    // orig: PlayPCTalk_ (soundefx.c); its test of SFXQueueIDX against 0x20
    public const int Places = 32;

    // orig: _gTalkBit (soundefx.c); 241 bytes: the creatures, then the narrator at 240
    private const int Speakers = NarratorSpeaker + 1;
    // the entries' states (SFXQueueOp): to start (0), a member's file playing (1), between segments (2), a segment playing (3)
    private const short ToStart = 0, OnePlaying = 1, NextSegment = 2, SegmentPlaying = 3;
    // the guildmasters speak as creature 6 and on: their files are numbered from 0
    private const int GuildmasterBase = 6;
    // orig: _LanguagePrefix (soundefx.c); 'E', the image's value
    private const char LanguagePrefix = 'E';
    private const int NoHandle = -1;

    internal readonly Entry[] _entries = new Entry[Places];
    private readonly sbyte[] _talk = new sbyte[Speakers];

    /// <summary>The lines queued (<c>SFXQueueIDX</c>).</summary>
    public int Count { get; internal set; }

    /// <summary>The narrator's speech has reached this segment (<c>gNarratorPageSeg</c>; -1 none).</summary>
    // orig: _gNarratorPageSeg (soundefx.c); -1 at the start
    public int NarratorPage { get; internal set; } = -1;

    /// <summary>The queued line at <paramref name="place"/> (for the tests).</summary>
    public Entry this[int place] => _entries[place];

    /// <summary>The talk bit of <paramref name="who"/> (<c>gTalkBit[who]</c>).</summary>
    public sbyte TalkBit(int who) => _talk[who];

    /// <summary>A member's line has no recording: the bit says "time it" (0xFF), as <c>NpcMsgStartDialog_</c> writes it.</summary>
    // orig: NpcMsgStartDialog_ (npc.c); its store of 0xFF into gTalkBit
    public void TimeIt(int who) => _talk[who] = NoFile;

    /// <summary>The bit is written as the speaker's state (the function tests' set-up and the guild's own writes).</summary>
    public void SetTalkBit(int who, sbyte bit) => _talk[who] = bit;

    /// <summary>
    /// The queue is a session's, shared by every player's dialog window (one speech for the host's world): a line already waiting or playing is not queued again.
    /// </summary>
    public bool Shared { get; set; }

    /// <summary>A line of <paramref name="kind"/> spoken by <paramref name="who"/> is queued, from its first segment; nothing when the queue is full or nobody speaks.</summary>
    // orig: PlayPCTalk_ (soundefx.c); as the original behaves
    public void Queue(int who, short line, short kind)
    {
        if (who == -1 || Count >= Places)
        {
            return;
        }
        // new: in a session each player's window starts the same NPC line; one speech serves them all, as each original machine had its own. Two plays of
        // one speaker's line kept the first from ever stopping (the driver plays one file per speaker), and every window waited on it for good
        if (Shared && _entries.Take(Count).Any(e => e.Speaker == who && e.Line == line && e.Kind == kind))
        {
            return;
        }
        _entries[Count++] = new Entry { Kind = kind, Line = line, Speaker = (short)who, Op = ToStart, Segment = 0, Handle = NoHandle, Instance = 0 };
    }

    /// <summary>Every queued line is let go, every talk bit cleared.</summary>
    // orig: ClearSFXQueue_ (soundefx.c); as the original behaves
    public void Clear()
    {
        for (var i = 0; i < Count; i++)
        {
            if (_entries[i].Op == OnePlaying)
            {
                driver.Close(_entries[i].Handle);
            }
        }
        Count = 0;
        Array.Clear(_talk);
    }

    /// <summary>
    /// The frame's step of the queue: each line not yet playing starts its next segment's file (unless its speaker is already playing one), each playing one is
    /// asked whether it has stopped; a line whose speaker is gone, whose next file is missing or whose member's file has stopped leaves the queue.
    /// </summary>
    // orig: CheckSFXQueue_ (soundefx.c); as the original behaves; its jump table: 0 and 2 start, 1 a member's file, 3 a segment
    public void Check()
    {
        var i = 0;
        while (i < Count)
        {
            ref var e = ref _entries[i];
            var leaves = e.Speaker < 0 || e.Op switch
            {
                ToStart or NextSegment => Start(ref e),
                SegmentPlaying => SegmentDone(ref e),
                OnePlaying => MemberFileDone(ref e),
                _ => false,
            };
            if (!leaves)
            {
                i++;
                continue;
            }
            Count--;
            Array.Copy(_entries, i + 1, _entries, i, Count - i);
        }
    }

    // the next segment's file is looked for; found, it plays and the speaker's bit is 1; missing, the line leaves: -1 if it never played, else 0
    // C: the original formats no name for another kind and tests the stack's buffer as it is; the C# refuses it (every caller queues one of the four)
    private bool Start(ref Entry e)
    {
        if (_talk[e.Speaker] > Silent)
        {
            return false;
        }
        var (path, playingOp) = e.Kind switch
        {
            Narrator => (folders.Narrator + $"000-1611wav/{LanguagePrefix}N{Pad(e.Line, 6)}_{Pad(e.Segment, 3)}.wav", SegmentPlaying),
            Npc => (folders.Speech + NpcFile(species(e.Speaker), 'C', e.Line, e.Segment), SegmentPlaying),
            Guildmaster => (folders.Speech + GuildmasterFile(e.Speaker - GuildmasterBase, e.Line, e.Segment), SegmentPlaying),
            Member => ($"pctalk/wav/pct{Pad(e.Line, 5)}.wav", OnePlaying),
            _ => throw new InvalidOperationException($"speech kind {e.Kind} has no file name"),
        };
        if (e.Kind == Narrator)
        {
            NarratorPage = e.Segment;
        }
        e.Handle = driver.Open(path);
        if (e.Handle < 0)
        {
            if (e.Op == ToStart)
            {
                _talk[e.Speaker] = NoFile;
            }
            else
            {
                _talk[e.Speaker] = Silent;
                if (e.Kind == Narrator)
                {
                    NarratorPage = -1;
                }
            }
            return true;
        }
        e.Op = playingOp;
        _talk[e.Speaker] = Playing;
        e.Instance = driver.Play(e.Handle, e.Kind, e.Speaker);
        return false;
    }

    // the segment has stopped: its file is let go, the bit says "between segments" and the next segment is to start; the narrator's page moves on
    private bool SegmentDone(ref Entry e)
    {
        if (!driver.Stopped(e.Handle, e.Instance))
        {
            return false;
        }
        driver.Close(e.Handle);
        e.Handle = NoHandle;
        e.Instance = 0;
        _talk[e.Speaker] = BetweenSegments;
        e.Segment++;
        e.Op = NextSegment;
        if (e.Kind == Narrator)
        {
            NarratorPage = e.Segment;
        }
        return false;
    }

    // a member's file has stopped: it is let go, the bit is cleared and the line leaves
    private bool MemberFileDone(ref Entry e)
    {
        if (!driver.Stopped(e.Handle, e.Instance))
        {
            return false;
        }
        driver.Close(e.Handle);
        e.Handle = NoHandle;
        _talk[e.Speaker] = Silent;
        return true;
    }

    // C's "%0Nd" (CheckSFXQueue_'s sprintf_ calls, the shorts sign-extended): the width counts the minus sign, so -5 is "-5" for %02d and "-005" for %04d;
    // C#'s D2 would write "-05" (found by the function test: speaker 1 as a guildmaster is -5)
    private static string Pad(int value, int width) => value < 0 ? "-" + (-value).ToString().PadLeft(width - 1, '0') : value.ToString().PadLeft(width, '0');

    // "%03d-1611wav/%c%c%04d%02d_%03d.wav": the folder of the speaker's number, the language, the kind, the line, the segment, the number again
    private static string NpcFile(int number, char kind, short line, short segment) =>
        $"{Pad(number, 3)}-1611wav/{LanguagePrefix}{kind}{Pad(line, 4)}{Pad(segment, 2)}_{Pad(number, 3)}.wav";

    // "K%02d-1611wav/%c%c%04d%02d_%03d.wav": the guildmaster's folder, the language, 'K', the line, the segment, the guildmaster
    private static string GuildmasterFile(int number, short line, short segment) =>
        $"K{Pad(number, 2)}-1611wav/{LanguagePrefix}K{Pad(line, 4)}{Pad(segment, 2)}_{Pad(number, 3)}.wav";

    /// <summary>A queued line (<c>SFXQueueSEG</c>, <c>TYPE</c>, <c>PC</c>, <c>Dup</c>, <c>Op</c>, <c>Handle</c>, <c>LINE</c>).</summary>
    // orig: _SFXQueueSEG, _SFXQueueTYPE, _SFXQueuePC, _SFXQueueDup, _SFXQueueOp
    // orig: _SFXQueueHandle, _SFXQueueLINE (soundefx.c)
    public struct Entry
    {
        /// <summary>The segment playing or next (<c>SFXQueueSEG</c>).</summary>
        public short Segment;
        /// <summary>The kind (<c>SFXQueueTYPE</c>).</summary>
        public short Kind;
        /// <summary>The speaker (<c>SFXQueuePC</c>): a creature, a guildmaster from 6, the narrator 240.</summary>
        public short Speaker;
        /// <summary>The instance playing (<c>SFXQueueDup</c>).</summary>
        public int Instance;
        /// <summary>The state (<c>SFXQueueOp</c>).</summary>
        public short Op;
        /// <summary>The loaded file (<c>SFXQueueHandle</c>), -1 none.</summary>
        public int Handle;
        /// <summary>The line's number (<c>SFXQueueLINE</c>).</summary>
        public short Line;
    }
}

/// <summary>The folders the speech files are read from, relative to the game's folder, each ending in '/': the narrator's and the NPCs' and guildmasters'.</summary>
/// <param name="Narrator">The narrator's folder (path 2, "NARRATOR" in SSPATH.DAT).</param>
/// <param name="Speech">The NPCs' and guildmasters' folder (path 3, "SPEECH").</param>
// orig: LoadPaths_ (deep6.c); gFilePath's paths 2 and 3, "SPEECH/" without SSPATH.DAT
public sealed record SpeechFolders(string Narrator, string Speech)
{
    /// <summary>The folders when SSPATH.DAT names neither.</summary>
    public static SpeechFolders Default { get; } = new("SPEECH/", "SPEECH/");
}
