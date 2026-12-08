namespace WW.Core.Scripts;

/// <summary>
/// The text of a member's answer to an NPC's question, as the dialog window shows it and times it: the member's name in colour 10, ": ", the answer in
/// colour 1 with "$N" written as the member's name, then "..." unless it ends a sentence. The words' first letters are raised as <c>UpperCaseName_</c> raises them.
/// The time the window shows it is counted from this text's length, so each byte counts.
/// </summary>
// orig: PCReplyMsg_, DecodeString_ (npc.c), UpperCaseName_ (langutil.c), SetDialogStringColor_ (dialog.c);
// as the original behaves; tests: fq_cs_specs_replay7 (Replay7Adapters)
public static class NpcReplyText
{
    /// <summary>Emits each line of the NPC's response with its speaker and colour codes. A dollar quotes the next byte, and $N inserts the member's name.</summary>
    // orig: ResponseMsg_ (npc.c); the caller queues each line before the next one is formed
    public static void Response(byte[] npc, byte[] member, byte[] script, Action<byte[]> display)
    {
        var input = UntilZero(script);
        if (input.IsEmpty)
        {
            return;
        }
        byte[] prefix = [7, .. UntilZero(npc), .. Separator, AnswerColour];
        var line = new List<byte>(prefix);
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (c == Dollar)
            {
                if (++i == input.Length)
                {
                    break;
                }
                if (input[i] == NameCode)
                {
                    line.AddRange(UntilZero(member));
                    continue;
                }
                line.Add(input[i]);
            }
            else if (c == (byte)'@')
            {
                display([.. line]);
                line.Clear();
                line.AddRange(prefix);
            }
            else
            {
                line.Add(c);
            }
        }
        display([.. line]);
    }

    /// <summary>The colour codes the reply is written in: the name's, then the answer's.</summary>
    public const byte NameColour = 10, AnswerColour = 1;

    private const byte Dollar = (byte)'$', NameCode = (byte)'N', Apostrophe = (byte)'\'';
    // orig: PCReplyMsg_ (npc.c); its literals ": " and "..."
    private static ReadOnlySpan<byte> Separator => ": "u8;
    private static ReadOnlySpan<byte> Trailing => "..."u8;

    /// <summary>
    /// The reply's bytes (no terminator) for the member named <paramref name="name"/> choosing the answer <paramref name="answer"/> (the NPC's string, raw).
    /// </summary>
    // orig: PCReplyMsg_ (npc.c); as the original behaves: the colour, MyName_, ": ", the colour, UpperCaseName_ over the whole, DecodeString_ of the answer
    // appended, then "..." unless the last byte is '.', '?' or '!'
    public static byte[] Reply(byte[] name, byte[] answer)
    {
        var text = new List<byte>(name.Length + answer.Length + 8);
        AddColour(text, NameColour);
        text.AddRange(UntilZero(name));
        text.AddRange(Separator);
        AddColour(text, AnswerColour);
        var bytes = text.ToArray();
        UpperCaseName(bytes);
        text = [.. bytes, .. Decode(answer, name)];
        if (text.Count > 0 && text[^1] is not ((byte)'.' or (byte)'?' or (byte)'!'))
        {
            text.AddRange(Trailing);
        }
        return [.. text];
    }

    /// <summary>The member's said line as the dialog window gets it: the member's colour, its name, ": ", the text's colour, then the text.</summary>
    // orig: NPCTalkFromPC_ (npc.c); as the original behaves: SetDialogStringColor_(10), MyName_(_PCNUM), ": ", SetDialogStringColor_(1), the text
    public static byte[] Said(byte[] name, byte[] text)
    {
        var line = new List<byte>(name.Length + text.Length + 4);
        AddColour(line, NameColour);
        line.AddRange(UntilZero(name));
        line.AddRange(Separator);
        AddColour(line, AnswerColour);
        line.AddRange(UntilZero(text));
        return [.. line];
    }

    /// <summary>
    /// The NPC's string as it is shown: "$N" becomes <paramref name="name"/> (what is written so far is cut there and the name appended to it), another "$x"
    /// becomes x; it ends at its first 0 byte.
    /// </summary>
    // orig: DecodeString_ (npc.c); as the original behaves: eax the out buffer, edx the string, ebx the member (MyName_)
    // C: the name is appended with strcat at the place written so far; a "$" last in the string copies its 0 and the original reads on past the string's
    // end, which the C# does not (it ends there; out of the domain)
    public static byte[] Decode(byte[] text, byte[] name)
    {
        var o = new List<byte>(text.Length);
        for (var i = 0; i < text.Length && text[i] != 0; i++)
        {
            var c = text[i];
            if (c == Dollar)
            {
                i++;
                c = i < text.Length ? text[i] : (byte)0;
                if (c == NameCode)
                {
                    o.AddRange(UntilZero(name));
                    continue;
                }
                if (c == 0)
                {
                    break;
                }
            }
            o.Add(c);
        }
        return [.. o];
    }

    /// <summary>
    /// Each word's first letter is raised, in place, up to the first 0 byte: a lower-case letter is raised when it comes first or after a byte that is neither a
    /// letter nor an apostrophe; the first byte, letter or not, uses up the start.
    /// </summary>
    // orig: UpperCaseName_ (langutil.c); as the original behaves
    public static void UpperCaseName(byte[] text)
    {
        var length = Array.IndexOf(text, (byte)0);
        length = length < 0 ? text.Length : length;
        var raise = true;
        for (var i = 0; i < length; i++)
        {
            var c = text[i];
            if (raise)
            {
                raise = false;
                if (c is >= (byte)'a' and <= (byte)'z')
                {
                    text[i] = (byte)(c - 0x20);
                }
            }
            else if (c is not (>= (byte)'A' and <= (byte)'Z') and not (>= (byte)'a' and <= (byte)'z') and not Apostrophe)
            {
                raise = true;
            }
        }
    }

    // orig: SetDialogStringColor_ (dialog.c); as the original behaves: the code is appended to the string (and a new 0 after it)
    private static void AddColour(List<byte> text, byte colour) => text.Add(colour);

    private static ReadOnlySpan<byte> UntilZero(byte[] s)
    {
        var end = Array.IndexOf(s, (byte)0);
        return end < 0 ? s : s.AsSpan(0, end);
    }
}
