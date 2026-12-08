using System.Globalization;
using System.Text;

namespace WW.Core.Text;

/// <summary>
/// The part of C's <c>sprintf</c> the game's strings use: <c>%s</c>, <c>%d</c>, <c>%c</c>, a width (<c>%2d</c>, <c>%4d</c>) and a zero fill (<c>%02d</c>), and <c>%%</c>.
/// Every conversion in D6STRING.DAT is one of these (counted over the file: 540 %s, 173 %d, 14 %c, 7 %2d, 4 %4d, 4 %02d).
/// </summary>
// orig: sprintf_ (the Watcom C library) as the game calls it; new: only the conversions its strings hold
public static class CFormat
{
    /// <summary>Formats <paramref name="format"/> with <paramref name="args"/> (strings for %s, ints for %d and %c), as sprintf would.</summary>
    public static string Sprintf(string format, params object[] args)
    {
        var sb = new StringBuilder();
        var next = 0;
        for (var i = 0; i < format.Length; i++)
        {
            var c = format[i];
            if (c != '%' || i + 1 >= format.Length)
            {
                sb.Append(c);
                continue;
            }
            i++;
            if (format[i] == '%')
            {
                sb.Append('%');
                continue;
            }
            var zero = format[i] == '0';
            var width = 0;
            while (i < format.Length && char.IsAsciiDigit(format[i]))
            {
                width = width * 10 + (format[i] - '0');
                i++;
            }
            if (i >= format.Length)
            {
                break;
            }
            var arg = next < args.Length ? args[next++] : null;
            var text = format[i] switch
            {
                's' => arg as string ?? string.Empty,
                'd' or 'i' => Number(arg).ToString(CultureInfo.InvariantCulture),
                'c' => ((char)(byte)Number(arg)).ToString(),
                _ => string.Empty,
            };
            if (text.Length < width)
            {
                text = zero && text.StartsWith('-') ? "-" + text[1..].PadLeft(width - 1, '0') : text.PadLeft(width, zero ? '0' : ' ');
            }
            sb.Append(text);
        }
        return sb.ToString();
    }

    // a number argument; anything else (a string where the format wants a number) counts 0 rather than stopping the game: C would print the pointer
    private static int Number(object? arg) => arg switch
    {
        int i => i,
        short s => s,
        byte b => b,
        char c => c,                // C promotes a char argument to an int
        _ => 0,
    };
}
