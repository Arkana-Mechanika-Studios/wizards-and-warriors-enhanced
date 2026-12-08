using WW.Core.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>The graveyard's values: each grave's dead portrait and its name (upper case), keyed by the grave's frame like the inn's roster pictures.</summary>
// orig: DrawPCGrave_ (pccreate.c); UpperAllName_ of the member's name, GetDeadPortraitNum_ for the picture
// tests: GraveyardTests
internal static class GraveyardValues
{
    /// <summary>The values of the open graveyard.</summary>
    public static PanelValues Of(Graveyard graves)
    {
        var texts = new Dictionary<string, string>();
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        foreach (var e in graves.Layout.Elements.Where(e => e.Command == (int)GraveCommand.Grave))
        {
            var key = $"{nameof(GraveCommand.Grave)}@{e.Area.Left},{e.Area.Top}";
            pictures[key + ".portrait"] = [new("dead", graves.Graves[e.Argument].Portrait)];
            // the odd graves have their names below the frame, the even above it
            texts[key + (e.Argument % 2 != 0 ? ".name.below" : ".name.above")] = graves.Graves[e.Argument].Name.ToUpperInvariant();
        }
        return new PanelValues { Texts = texts, Pictures = pictures };
    }
}
