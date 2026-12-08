namespace WW.Host.Common;

/// <summary>
/// The character a key types in the game: the original's table of the 256 virtual keys, each with its unshifted and shifted character (<c>TranslateKey</c>),
/// and the rule that Shift, or Caps Lock for a letter, picks the shifted one (<c>ProcessKeyStroke_</c>). The keys it has are the US layout's: the letters, the
/// digits row, the space, the OEM punctuation keys, Backspace, Enter, Escape and the Clear key (form feed); the numpad's digits and every other key type nothing.
/// </summary>
// orig: ProcessKeyStroke_ (menu.c)
// the table is TranslateKey, read from the reference EXE's data: the game fills no key at run time (the test reads it from the game program)
internal static class KeyStrokes
{
    /// <summary>The virtual-key codes the table names (Windows' <c>VK_*</c>).</summary>
    public const int Back = 0x08, Clear = 0x0C, Return = 0x0D, Escape = 0x1B, Space = 0x20, Semicolon = 0xBA, EqualsSign = 0xBB, Comma = 0xBC, Minus = 0xBD, Period = 0xBE,
        Slash = 0xBF, Grave = 0xC0, OpenBracket = 0xDB, Backslash = 0xDC, CloseBracket = 0xDD, Quote = 0xDE;

    private const string ShiftedDigits = ")!@#$%^&*(";

    /// <summary>
    /// The game's code a key types, or 0 when it types nothing. <paramref name="shift"/> is Shift held; <paramref name="capsLock"/> flips the case of a letter only,
    /// so Shift with Caps Lock on types a small letter.
    /// </summary>
    // orig: ProcessKeyStroke_ (menu.c)
    // the table's index is Shift down, flipped by Caps Lock for the keys 'A' to 'Z'; a key with a zero character is not queued
    public static byte Of(int virtualKey, bool shift, bool capsLock)
    {
        if (virtualKey is >= 'A' and <= 'Z')
        {
            return (byte)(shift != capsLock ? virtualKey : virtualKey + ('a' - 'A'));
        }
        if (virtualKey is >= '0' and <= '9')
        {
            return (byte)(shift ? ShiftedDigits[virtualKey - '0'] : virtualKey);
        }
        var punctuation = virtualKey switch
        {
            Semicolon => ";:", EqualsSign => "=+", Comma => ",<", Minus => "-_", Period => ".>", Slash => "/?", Grave => "`~", OpenBracket => "[{", Backslash => "\\|",
            CloseBracket => "]}", Quote => "'\"", _ => null,
        };
        if (punctuation is not null)
        {
            return (byte)punctuation[shift ? 1 : 0];
        }
        return virtualKey is Back or Clear or Return or Escape or Space ? (byte)virtualKey : (byte)0;
    }
}
