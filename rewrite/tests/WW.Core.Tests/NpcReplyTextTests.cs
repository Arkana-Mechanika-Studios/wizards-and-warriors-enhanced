using System.Text;
using WW.Core.Scripts;

namespace WW.Core.Tests;

/// <summary>
/// A member's answer to an NPC's question as the dialog window gets it: its bytes decide how long the window shows it (50 ms a byte
/// and 1 s), so each colour code and the trailing "..." count. The function tests (fq_cs_specs_replay7) compare the rules with the original.
/// </summary>
public sealed class NpcReplyTextTests
{
    private static byte[] B(string s) => Encoding.Latin1.GetBytes(s);

    /// <summary>The session's answer at frame 1,744: "Yes" from Quickmix is 18 bytes, shown 1,900 ms.</summary>
    [Fact]
    public void AnAnswerIsTheNameInItsColourThenTheAnswerAndThreeDots()
    {
        var reply = NpcReplyText.Reply(B("Quickmix"), B("Yes"));
        Assert.Equal(B("\nQuickmix: \u0001Yes..."), reply);
        Assert.Equal(1900, NpcMessages.Time(reply));
    }

    /// <summary>An answer that ends a sentence gets no dots; "$N" is the member's name.</summary>
    [Fact]
    public void ASentenceEndsAsItIsAndDollarNIsTheName()
    {
        Assert.Equal(B("\nAli: \u0001I am Ali!"), NpcReplyText.Reply(B("Ali"), B("I am $N!")));
        Assert.Equal(B("ab"), NpcReplyText.Decode(B("$a$b"), B("x")));
    }

    /// <summary>The first byte uses up the start; after a byte that is no letter nor apostrophe the next letter is raised.</summary>
    [Fact]
    public void EachWordAfterTheFirstByteIsRaised()
    {
        var text = B("ab cd o'neil x-y\0z q");
        NpcReplyText.UpperCaseName(text);
        Assert.Equal(B("Ab Cd O'neil X-Y\0z q"), text);
        var coloured = B("\nquick mix");
        NpcReplyText.UpperCaseName(coloured);
        Assert.Equal(B("\nquick Mix"), coloured);
    }
}
