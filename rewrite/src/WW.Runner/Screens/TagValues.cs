using System.Globalization;
using WW.Core.Text;

namespace WW.Runner.Screens;

/// <summary>
/// The original's tags of the world's mode balls and the sheet's book tabs (the text its tag box shows when the pointer rests on one), named by the
/// element's command and argument ("Mode:0.tag", "Tab:1.tag"): the skin's tooltip shows them in place of its own names.
/// </summary>
// orig: SetMODEOPField_ (d6spoke.c), SetPcstBookFields_ (pccreate.c)
// their texts: modestr (D6STRING 4600 + ball), the special operations' (4650 + operation), bopstr 193 + tab (8193: INVENTORY, SPELLBOOK ... AUTOMAP)
internal static class TagValues
{
    private const int Modes = 4600, Specials = 4650, Tabs = 8193, Balls = 8, SpecialBall = 6, TabCount = 6;

    /// <summary>The mode balls' tags; the special ball's is its operation's (<paramref name="special"/>), the plain one's without one.</summary>
    public static void AddModes(StringTable s, int special, Dictionary<string, string> texts)
    {
        for (var ball = 0; ball < Balls; ball++)
        {
            texts[$"Mode:{N(ball)}.tag"] = s.Text(ball == SpecialBall && special >= 0 ? Specials + special : Modes + ball);
        }
    }

    /// <summary>The book tabs' tags.</summary>
    public static void AddTabs(StringTable s, Dictionary<string, string> texts)
    {
        for (var tab = 0; tab < TabCount; tab++)
        {
            texts[$"Tab:{N(tab)}.tag"] = s.Text(Tabs + tab);
            texts[$"Book:{N(tab)}.tag"] = s.Text(Tabs + tab);
        }
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
