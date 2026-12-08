using WW.Core.Characters;
using WW.Core.Scripts;
using WW.Core.Composition;

namespace WW.Core.Screens;

/// <summary>What the lexicon's rules read of the party and the NPCs in play: facts, no rules.</summary>
// orig: _gPartyN, _gPartyI, _gBannerLeader, _ActiveNpc, _numActiveNpc (d6glob.c); gMonster +8 and +0x118, the NPC record's +0xB8 and +0xC4 bytes
public interface ILexiconWorld
{
    /// <summary>How many members the party has (<c>gPartyN</c>).</summary>
    int PartyCount { get; }

    /// <summary>The member (its creature slot) at a place of the party (<c>gPartyI</c>).</summary>
    int Member(int place);

    /// <summary>The member's record: its words (pc +0x21A8) and its player (pc +0).</summary>
    PartyMember Record(int member);

    /// <summary>The marching row the member walks in (pc +0x2758).</summary>
    int Row(int member);

    /// <summary>The leader of a marching row (<c>gBannerLeader</c>).</summary>
    int RowLeader(int row);

    /// <summary>The NPCs in play (<c>ActiveNpc</c>), in order.</summary>
    IReadOnlyList<int> ActiveNpcs { get; }

    /// <summary>The creature is in use (gMonster +8).</summary>
    bool InUse(int creature);

    /// <summary>The NPC's keywords (its record's response table, +0xB8), or null where the creature has no NPC record (+0x118).</summary>
    ScriptStrings? Keywords(int npc);

    /// <summary>The NPC talks with the member (its record's byte +0xC4 + member).</summary>
    bool TalksWith(int npc, int member);

    /// <summary>The steered member (<c>gPCaop</c>).</summary>
    int Steered { get; }

    /// <summary>This machine's player (<c>gLocalPlayer</c>): only its members learn a message's keywords here.</summary>
    int LocalPlayer { get; }
}

/// <summary>
/// The talk's lexicon: each member's keywords, the list the talk shows (the member's words the NPCs near can answer), the line the member
/// picked, the page shown, the text typed, and the keywords an NPC's message teaches. The words are the members' records' (<see cref="PartyMember.Words"/>);
/// the rest is the talk's.
/// </summary>
// orig: _PCLexicon (d6glob.c), _gLexiconList, _gLexiconListIDX, _gLexiInKey (npc.c); as the original behaves
// tests: MemberLexiconTests, WW.FunctionTests Screens3Adapters, the replays of the session and the requests tour
public sealed class MemberLexicon(Lexicon keys, ILexiconWorld world, PartyControls controls)
{
    /// <summary>No word: the member picked none.</summary>
    public const int None = -1;

    /// <summary>The lines a page of the list shows.</summary>
    public const int PageLines = 8;

    private const int RefreshBoth = 2;
    private const byte Tilde = (byte)'~', Underscore = (byte)'_', Space = (byte)' ';

    /// <summary>Each member's picked word (<c>_PCLexicon</c> +0), <see cref="None"/> for none.</summary>
    public int[] Selected { get; } = [.. Enumerable.Repeat(None, Party.Size)];

    /// <summary>Each member's dialog scroll in pixels (<c>_PCLexicon</c> +4).</summary>
    public int[] Scroll { get; } = new int[Party.Size];

    /// <summary>Each member's first line shown, an index into <see cref="List"/> (<c>_PCLexicon</c> +8).</summary>
    public int[] First { get; } = new int[Party.Size];

    /// <summary>The list of the moment (<c>gLexiconList</c>): signed words, below 0 a word not yet picked.</summary>
    public List<int> List { get; } = [];

    /// <summary>The text typed in the talk (<c>gLexiInKey</c>): one buffer for every member.</summary>
    public List<byte> Typed { get; } = [];

    /// <summary>The lexicon's keywords.</summary>
    public Lexicon Keys => keys;

    /// <summary>A word's keyword: its number, the sign (new or seen) aside.</summary>
    public static int KeyOf(int word) => word < 0 ? -word : word;

    /// <summary>A word's text (its keyword's, the sign aside).</summary>
    public byte[] Text(int word) => keys.Key(KeyOf(word));

    /// <summary>
    /// The list for a member: its words that an NPC in play can answer (an NPC that talks with a member of its row and has the word among its keywords), in
    /// the member's order and with their signs; every word of the member where none can.
    /// </summary>
    // orig: NpcMakeLexiconList_ (npc.c)
    // as the original behaves. lexiArray marks a word 1 (the member's) then 2 (answerable); FindKey_ finds each response's keyword
    public void MakeList(int member)
    {
        var words = world.Record(member).Words;
        var marks = new Dictionary<int, int>();
        foreach (var w in words)
        {
            marks[KeyOf(w)] = 1;
        }
        foreach (var npc in world.ActiveNpcs)
        {
            if (!world.InUse(npc) || world.Keywords(npc) is not { } responses)
            {
                continue;
            }
            var talks = false;
            for (var place = 0; place < world.PartyCount && !talks; place++)
            {
                var other = world.Member(place);
                talks = world.Row(other) == world.Row(member) && world.TalksWith(npc, other);
            }
            if (!talks)
            {
                continue;
            }
            for (var r = 0; r < responses.Count; r++)
            {
                var key = keys.Find(responses[r]);
                if (key != None && marks.ContainsKey(key))
                {
                    marks[key] = 2;
                }
            }
        }
        List.Clear();
        List.AddRange(words.Where(w => marks[KeyOf(w)] == 2).Select(w => (int)w));
        if (List.Count == 0)
        {
            List.AddRange(words.Select(w => (int)w));
        }
    }

    /// <summary>
    /// The list's lines on the member's page: the list made again, the first line kept on the word it showed (the first page where that word is gone), at
    /// most <see cref="PageLines"/> from there.
    /// </summary>
    // orig: SetLexiButts_ (npc.c); its rules (the lines' drawing and fields are the layout's): as the original behaves
    public IReadOnlyList<int> Lines(int member)
    {
        // C: a first line past the list reads the list's old entry there; the product takes it as none
        var shown = First[member] != 0 && First[member] < List.Count ? KeyOf(List[First[member]]) : None;
        MakeList(member);
        if (shown != None)
        {
            var at = List.FindIndex(w => KeyOf(w) == shown);
            First[member] = at >= 0 ? at : 0;
        }
        var left = List.Count - First[member];
        var count = left < PageLines ? left : PageLines;
        return count > 0 ? List.GetRange(First[member], count) : [];
    }

    /// <summary>The member's list goes a page back (-1) or on (+1), within the list; true when the page changed (the panel is drawn again).</summary>
    // orig: AdvancePCLexicon_ (d6spoke.c); as the original behaves. The page is first / 8 rounded towards 0, and the last page is count / 8
    public bool Advance(int member, int step)
    {
        var page = First[member] / PageLines + step;
        var last = List.Count / PageLines;
        page = page < 0 ? 0 : page > last ? last : page;
        var was = First[member];
        First[member] = page * PageLines;
        if (was == First[member])
        {
            return false;
        }
        controls.PanelRefresh = RefreshBoth;
        return true;
    }

    /// <summary>
    /// A word was picked: in the record of every member of the member's row or player, its first entry of the word is marked seen (made positive), and so is
    /// the list's.
    /// </summary>
    // orig: MarkLexiWord_ (d6spoke.c); as the original behaves. The word is compared by its size; the list's entry is compared with the word as given
    public void Mark(int member, int word)
    {
        var record = world.Record(member);
        for (var place = 0; place < world.PartyCount; place++)
        {
            var other = world.Member(place);
            if (world.Row(other) != world.Row(member) && world.Record(other).Player != record.Player)
            {
                continue;
            }
            var words = world.Record(other).Words;
            var at = words.FindIndex(w => KeyOf(w) == KeyOf(word));
            if (at >= 0)
            {
                words[at] = (short)KeyOf(word);
            }
        }
        var listed = List.FindIndex(w => KeyOf(w) == word);
        if (listed >= 0)
        {
            List[listed] = KeyOf(List[listed]);
        }
    }

    /// <summary>The member said its text or word: nothing typed, nothing picked, the panel drawn again.</summary>
    // orig: SendTalk_ (d6spoke.c); its end: gLexiInKey[0] = 0, gLexiRefresh = 2, _PCLexicon[p] = -1
    public void Said(int member)
    {
        Typed.Clear();
        controls.PanelRefresh = RefreshBoth;
        Selected[member] = None;
    }

    /// <summary>The member's request is cleared: no word picked, nothing typed, the panel drawn again; with <paramref name="toTop"/> the first page.</summary>
    // orig: ClearPCLexiReq_ (d6spoke.c); as the original behaves (its "p ^ p" is 0)
    public void Clear(int member, bool toTop)
    {
        if (toTop)
        {
            First[member] = 0;
        }
        Selected[member] = None;
        controls.PanelRefresh = RefreshBoth;
        Typed.Clear();
    }

    /// <summary>
    /// The keywords marked <c>~like this~</c> in an NPC's message (an underscore is a space) are added to the lexicon of every member the message reaches: the
    /// member, its row, the members of the rows the NPC talks with. A keyword not closed by a second tilde is not taken.
    /// </summary>
    // orig: NpcMsgAddKeys_ (npc.c); as the original behaves. The list of found keys is kept (_addKey, after gNpcMBits)
    public void AddKeys(byte[]? text, int npc, int member)
    {
        if (text is null)
        {
            return;
        }
        var found = new List<int>();
        var i = 0;
        while (i < text.Length && text[i] != 0)
        {
            if (text[i] == Tilde)
            {
                i++;
                var word = new List<byte>();
                while (i < text.Length && text[i] != 0 && text[i] != Tilde)
                {
                    word.Add(text[i] == Underscore ? Space : text[i]);
                    i++;
                }
                var key = keys.Find([.. word]);
                if (key != None)
                {
                    found.Add(key);
                }
                if (i >= text.Length || text[i] == 0)
                {
                    // C: the text ended inside the keyword: its key is taken back, and the loop's step past the end is undone
                    if (found.Count > 0 && key != None)
                    {
                        found.RemoveAt(found.Count - 1);
                    }
                    break;
                }
            }
            i++;
        }
        if (found.Count > 0)
        {
            AddToLinked(npc, member, found);
        }
    }

    /// <summary>The keys go to every member of the party that is this machine's player's and that the message reaches (<see cref="Linked"/>).</summary>
    // orig: LocalAddKeys_ (npc.c); as the original behaves
    public void AddToLinked(int npc, int member, IReadOnlyList<int> found)
    {
        var linked = Linked(npc, member);
        for (var place = 0; place < world.PartyCount; place++)
        {
            var other = world.Member(place);
            if (world.Record(other).Player == world.LocalPlayer && linked[other])
            {
                AddToMember(other, found);
            }
        }
    }

    /// <summary>
    /// The members a message reaches (<c>gNPCLinkFlag</c>): the member; and, when the NPC has its record, every member whose row's leader is the member or
    /// talks with the NPC, the member's row, every member the NPC talks with and its row.
    /// </summary>
    // orig: SetNPCLinkArray_ (npc.c); as the original behaves (gNPCLinkFlag, six flags)
    // C: with nobody (-1) the original compares the rows with the byte before the first member record (pc[-1]); the C# takes it as no row
    public bool[] Linked(int npc, int member)
    {
        var linked = new bool[Party.Size];
        if (member != None)
        {
            linked[member] = true;
        }
        if (npc < 0 || world.Keywords(npc) is null)
        {
            return linked;
        }
        for (var place = 0; place < world.PartyCount; place++)
        {
            var m = world.Member(place);
            var leader = world.RowLeader(world.Row(m));
            if (member == leader || world.TalksWith(npc, leader) || member != None && world.Row(member) == world.Row(m))
            {
                linked[m] = true;
            }
            if (world.TalksWith(npc, m))
            {
                linked[m] = true;
                for (var p = 0; p < world.PartyCount; p++)
                {
                    if (world.Row(world.Member(p)) == world.Row(m))
                    {
                        linked[world.Member(p)] = true;
                    }
                }
            }
        }
        return linked;
    }

    /// <summary>
    /// Each key the member's lexicon lacks (its size compared with the words' sizes) is added as new (below 0); the talk's panel is cleared when the member
    /// talks and is steered, and a new word turns its list to the last page (of the list as it stood).
    /// </summary>
    // orig: LocalAddKeysToPC_ (npc.c); as the original behaves
    // orig: _gLexiClear, _PCLexicon (the panel's, which it writes)
    // A key is compared as given (a key below 0 matches no word) and stored as minus its size (the original's cdq, xor, sub).
    public void AddToMember(int member, IReadOnlyList<int> found)
    {
        var words = world.Record(member).Words;
        var added = false;
        foreach (var key in found)
        {
            // C: no test of the 720 words' end (the next would overwrite the record's following fields); the product stops at 720
            if (!words.Any(w => KeyOf(w) == key) && words.Count < PartyMember.MostWords)
            {
                words.Add((short)-KeyOf(key));
                added = true;
            }
        }
        if (controls.Modes[member] == PartyControls.TalkMode && member == world.Steered)
        {
            controls.PanelClear = 1;
            if (added)
            {
                First[member] = List.Count / PageLines * PageLines;
            }
        }
    }

    /// <summary>
    /// The keyword a typed text means to an NPC: every keyword found in the text (the text's letters, digits and apostrophes kept, the rest made spaces; case
    /// aside), less those the NPC has no response for, the one of most words (the first of equals). Without an NPC the first keyword found. <see cref="None"/>
    /// when none is.
    /// </summary>
    // orig: FindInputKey_, NPCFindLocalKeyword_, stristr_ (npc.c); as the original behaves. stristr_ upper-cases both (255 characters each)
    public int FindTyped(int npc, IReadOnlyList<byte> typed)
    {
        var text = typed.Select(c => c is >= (byte)'A' and <= (byte)'Z' or >= (byte)'a' and <= (byte)'z' or >= (byte)'0' and <= (byte)'9' or (byte)'\'' ? c : Space).ToArray();
        var found = new List<int>();
        for (var k = 0; k < keys.Count; k++)
        {
            if (Contains(text, keys.Key(k)))
            {
                found.Add(k);
            }
        }
        if (found.Count == 0)
        {
            return None;
        }
        if (npc == None)
        {
            return found[0];
        }
        var best = None;
        var mostWords = 0;
        foreach (var k in found)
        {
            if (!Answers(npc, keys.Key(k)))
            {
                continue;
            }
            var count = WordCount(keys.Key(k));
            if (count > mostWords)
            {
                mostWords = count;
                best = k;
            }
        }
        return best;
    }

    // NPCFindLocalKeyword_: the NPC is in use, has its record, and one of its keywords is the text, case aside
    private bool Answers(int npc, byte[] key)
    {
        if (!world.InUse(npc) || world.Keywords(npc) is not { } responses)
        {
            return false;
        }
        for (var r = 0; r < responses.Count; r++)
        {
            if (SameIgnoringCase(responses[r], key))
            {
                return true;
            }
        }
        return false;
    }

    private static bool SameIgnoringCase(byte[] a, byte[] b) => a.Length == b.Length && a.Select(Upper).SequenceEqual(b.Select(Upper));

    // stristr_: both cut to 255 characters and upper-cased, then strstr_
    private static bool Contains(byte[] text, byte[] key)
    {
        var hay = text.Take(255).Select(Upper).ToArray();
        var needle = key.Take(255).Select(Upper).ToArray();
        return hay.AsSpan().IndexOf(needle) >= 0;
    }

    // the words of a keyword: each run of characters that are not spaces
    private static int WordCount(byte[] key)
    {
        var count = 0;
        var inWord = false;
        foreach (var c in key)
        {
            if (c == Space)
            {
                inWord = false;
            }
            else if (!inWord)
            {
                inWord = true;
                count++;
            }
        }
        return count;
    }

    private static byte Upper(byte c) => c is >= (byte)'a' and <= (byte)'z' ? (byte)(c - 0x20) : c;
}
