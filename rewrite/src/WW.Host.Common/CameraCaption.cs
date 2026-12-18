using WW.Fonts;
using WW.Host.Common.Ui;
using WW.Runner.Menus;

namespace WW.Host.Common;

// new: The view belongs to this window. Never send its warning to other players or write it into a replay.
internal static class CameraCaption
{
    internal static string Text(FollowSubject? subject, string debugLabel, MenuTexts texts) => subject switch
    {
        null => debugLabel,
        { Strategy: not null } => texts["menus.notice.strategicCamera"],
        _ => texts["menus.notice.followCamera"],
    };

    internal static void Draw(ICanvas canvas, FollowSubject? subject, string debugLabel, SkinPainter? skin)
    {
        var label = Text(subject, debugLabel, skin?.Texts ?? MenuTexts.English);
        if (label.Length == 0) return;
        if (subject.HasValue && skin?.Placement is not null)
        {
            skin.CameraNotice(canvas, label);
            return;
        }

        // Leave the party panel on the left and the dialogue area below unobstructed.
        var width = label.Length * PixelFont.Advance;
        var left = canvas.Width - width - 8;
        canvas.Shade(left - 4, 0, width + 12, 14, (12, 12, 20));
        canvas.Write(label, left, 4, (240, 200, 60));
    }
}
