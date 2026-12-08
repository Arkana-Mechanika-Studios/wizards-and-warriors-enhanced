using System.Text;

namespace WW.Core.Scripts;

/// <summary>Expands a guild script's reply into displayed lines and looked-up guild keywords.</summary>
// orig: GMResponseMsg_ (guild.c)
public static class GuildReplyText
{
    /// <summary>Display each expanded line and record each as the original behaves keyword in order.</summary>
    // orig: GMResponseMsg_ (guild.c)
    public static void Response(ReadOnlySpan<byte> raw, string member, Lexicon lexicon, Action<string> display, Action<int> key)
    {
        var end = raw.IndexOf((byte)0);
        var text = Encoding.Latin1.GetString(end < 0 ? raw : raw[..end]);
        if (text.Length == 0)
        {
            return;
        }
        var line = new StringBuilder();
        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '@':
                    display(line.ToString());
                    line.Clear();
                    break;
                case '$':
                    if (++i == text.Length)
                    {
                        break;
                    }
                    if (text[i] == 'N')
                    {
                        line.Append(member);
                    }
                    else
                    {
                        line.Append(text[i]);
                    }
                    break;
                case '~':
                    var close = text.IndexOf('~', i + 1);
                    if (close < 0)
                    {
                        throw new ScriptFault("Missing ENDKEY Token '~'");
                    }
                    var word = text[(i + 1)..close].Replace('_', ' ');
                    line.Append(word);
                    var index = lexicon.Find(Encoding.Latin1.GetBytes(word));
                    if (index >= 0)
                    {
                        key(index);
                    }
                    i = close;
                    break;
                default:
                    line.Append(text[i]);
                    break;
            }
        }
        display(line.ToString());
    }
}
