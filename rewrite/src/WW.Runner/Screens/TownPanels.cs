using System.Globalization;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// A town screen's party (<see cref="FrameOutput.Party"/>) as the panels the skin draws: each member's name, portrait, bars and the values the
/// world's panels name (its role's icon and armour, jewel, level mark, life icon), so that the inn, the buildings, the hub and the town's sheet show the
/// town's party as the world's screens show the walk's.
/// </summary>
// new: the host's reading of a town screen's party, and a session's world panels of the players in their towns (v18i, WalkGame.Panels); the names of
// the values are the world's panels' (WW.Runner.Screens.WorldValues)
public static class TownPanels
{
    /// <summary>The panels of <paramref name="party"/>, in its places.</summary>
    public static IReadOnlyList<MemberPanel> Of(in ScreenParty party)
    {
        var panels = new List<MemberPanel>(party.Count);
        foreach (var m in party.MemberSpan)
        {
            var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>
            {
                ["role"] = [new("role", m.Role)],
                ["jewel"] = [new("jewel", m.Jewel)],
                ["status"] = m.LifeIcon > 0 ? [new("static", m.LifeIcon)] : [],
            };
            if (m.LevelUp != 0)
            {
                pictures["levelUp"] = [new("levelup", 0)];
            }
            var texts = new Dictionary<string, string> { ["armour"] = m.Armour.ToString(CultureInfo.InvariantCulture) };
            panels.Add(new MemberPanel(party.NameOf(m).ToString(), m.HitPoints, m.MostHitPoints, false, m.Steered != 0)
            {
                Portrait = m.Portrait, DeadPortrait = m.DeadPortrait, SecondBar = m.SecondBar, SecondBarMost = m.MostSecondBar,
                Values = new PanelValues { Texts = texts, Pictures = pictures },
            });
        }
        return panels;
    }
}
