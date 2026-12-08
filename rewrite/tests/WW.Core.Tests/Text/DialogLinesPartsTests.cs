using WW.Core.Text;

namespace WW.Core.Tests.Text;

/// <summary>
/// The dialog window's lines keep their colour runs: an NPC's line (colour 7 for the name, 1 for the text) comes back as those two parts, a '~' left out; a
/// line without codes is one part in colour 1.
/// </summary>
// new: tests of DialogLines.Parts (orig: DialogFormatMsg_, DisplayDialogText_, dialog.c)
public sealed class DialogLinesPartsTests
{
    // every character fits: a width test the line never fails
    private static DialogLines Lines() => new((text, start, _) => DialogLines.CLength(text, start));

    private static byte[] C(string s) => [.. System.Text.Encoding.Latin1.GetBytes(s), 0];

    [Fact]
    public void AnNpcsLineKeepsItsNamesColour()
    {
        var lines = Lines();
        lines.Format(C("\u0007Kerielle: \u0001Good ~day"), 0);
        Assert.Equal([(7, "Kerielle: "), (1, "Good day")], lines.Parts(0).Select(p => ((int)p.Colour, p.Text)));
        Assert.Equal("Kerielle: Good day", lines.Text(0));
    }

    [Fact]
    public void APlainLineIsOnePartInColourOne()
    {
        var lines = Lines();
        lines.Format(C("Quickmix strikes"), 0);
        Assert.Equal([(1, "Quickmix strikes")], lines.Parts(0).Select(p => ((int)p.Colour, p.Text)));
    }
}
