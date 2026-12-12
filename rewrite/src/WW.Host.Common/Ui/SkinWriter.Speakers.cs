using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common.Ui;

/// <summary>The skin writer's speakers: the colour of a speaker's name in a dialog line, in English or in the language pack's words.</summary>
// new: split from SkinWriter.cs (its size); no original counterpart beyond SetDialogFontColor_'s colours
internal sealed partial class SkinWriter
{
    // the speakers' colours of the values shown (DialogSpeakers: "speaker:NAME", "speaker:*" for any other name)
    private Dictionary<string, (byte R, byte G, byte B)> _speakers = [];

    // orig: SetDialogFontColor_ (font.c); our renderer's own per-speaker text colours
    // a speaker's name in the language pack's words has the colour of its English name
    public void Speakers(PanelValues values)
    {
        _speakers = values.Texts.Where(t => t.Key.StartsWith(DialogSpeakers.Prefix, StringComparison.Ordinal))
            .ToDictionary(t => t.Key[DialogSpeakers.Prefix.Length..], t => Colours.Of(t.Value));
        foreach (var (name, colour) in Language is null ? [] : _speakers.ToList())
        {
            _speakers.TryAdd(Language?.Overlay.Try(name) ?? name, colour);       // not counted where no key gives it (a member's name)
        }
    }

    // a line said by someone ("NAME: ..."): its "NAME: " part's length and the speaker's colour, or null
    private (int Length, (byte R, byte G, byte B) Colour)? Speaker(string line)
    {
        const int LongestName = 32;
        var colon = line.IndexOf(": ", StringComparison.Ordinal);
        if (_speakers.Count == 0 || colon <= 0 || colon > LongestName)
        {
            return null;
        }
        var name = line[..colon];
        return _speakers.TryGetValue(name, out var colour) ? (colon + 2, colour) : null;
    }
}
