namespace WW.Content.Records;

/// <summary>
/// The misspelt names of the game's data, spelt right in both modes where the game shows them (text only: no rule reads a name; the record readers
/// stay the files' bytes). Each fix applies only when the data still holds the original's fault, read by the original's exact text: the misspelt
/// name, and for the gem also the other gem's name (164 must still read "Amethyst Gem"), so a modified data file that fixed a name its own way keeps
/// its own names. Register note "cdmod typos" and 8.N1 (the gem's
/// witness).
/// </summary>
// new: not in the original, whose loads read the names as the files hold them
// orig: LoadItems_ (deep6.c)
public static class NameFixes
{
    // item 163's model is the yellow gem (gem-yellow.MDL, icon i_ylwgem) and 164's the purple one (gem-purple.MDL, i_prpgem), both named "Amethyst Gem" by the
    // data: the purple one keeps the amethyst's name and the yellow one is the topaz. The fault is two records named alike, so it holds only while 164 still
    // reads "Amethyst Gem" (a mod that renamed 164 "Topaz Gem" and kept 163 the amethyst has no fault left: renaming 163 would give two Topaz Gems)
    private static ItemNameFix? ItemFix(int id) => id switch
    {
        163 => new("Amethyst Gem", "Topaz Gem", 164, "Amethyst Gem"),
        816 => new("Crused Rapier -1", "Cursed Rapier -1"),
        _ => null,
    };

    private static (string Misspelt, string Right)? MonsterFix(int id) => id switch
    {
        214 => ("Venemous Bat", "Venomous Bat"),
        223 => ("Moat Pirahna", "Moat Piranha"),
        _ => null,
    };

    /// <summary>Item kind <paramref name="id"/>'s name as the file holds it (<paramref name="nameOf"/> reads any kind's), spelt right when the data still
    /// holds the original's fault.</summary>
    public static string Item(int id, Func<int, string> nameOf)
    {
        var name = nameOf(id);
        return ItemFix(id) is { } f && name == f.Misspelt && (f.WitnessId == 0 || nameOf(f.WitnessId) == f.Witness) ? f.Right : name;
    }

    /// <summary>Monster kind <paramref name="id"/>'s name as read, spelt right when it is the original's misspelt name.</summary>
    public static string Monster(int id, string name) => MonsterFix(id) is { } f && name == f.Misspelt ? f.Right : name;

    /// <summary>An item kind's name field (zero-padded bytes, as an instance copies it) spelt right when the data still holds the original's fault
    /// (<see cref="Item"/>; <paramref name="nameOf"/> reads the other kinds' names as the file holds them).</summary>
    public static void ItemNameBytes(int id, Span<byte> field, Func<int, string> nameOf)
    {
        var end = field.IndexOf((byte)0);
        if (end < 0)
        {
            return;
        }
        var read = System.Text.Encoding.Latin1.GetString(field[..end]);
        var right = Item(id, i => i == id ? read : nameOf(i));
        if (right == read)
        {
            return;
        }
        field.Clear();
        System.Text.Encoding.Latin1.GetBytes(right).CopyTo(field);
    }

    // new: one item name fix: the original's misspelt text, the right one, and when the fault needs a second record (WitnessId above 0) that record's text
    private sealed record ItemNameFix(string Misspelt, string Right, int WitnessId = 0, string Witness = "");
}
