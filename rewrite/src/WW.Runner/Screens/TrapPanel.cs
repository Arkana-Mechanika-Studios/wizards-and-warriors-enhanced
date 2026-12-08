using WW.Core.Screens;
using WW.Core.Text;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// What the trap screen's panel shows that its layout does not carry: its backdrop, title and the trap's name, the stars of
/// its level, the time bar, the nine devices and the three buttons, as values the skin places. Read only.
/// </summary>
// orig: DisarmTrapReq_, DrawTrapDevices_, SetTRAPField_ (d6spoke.c); as the original behaves
internal static class TrapPanel
{
    // spokestr 116 "Pick Lock" and 107 "Disarm Trap"; gTrapName (9800 + kind: "Lvl %d Lock", "Poison Fang" ...)
    private const int PickLock = 5116, DisarmTrap = 5107, TrapNames = 9800, MostStars = 8;

    // the buttons' pictures by button, up and pressed (TRAPBD, TRAPBB, TRAPBS with 0 or 1)
    private static readonly IReadOnlyList<string> ButtonSets = ["disarm", "bash", "stop"];

    // the devices' pictures by TrapRequest's picture number (DEVNM, DEVTW, DEVGD, DEVDK with the device's number)
    private static readonly IReadOnlyList<string> DeviceSets = ["normal", "twitch", "cleared", "decoy"];

    /// <summary>The panel's values of <paramref name="trap"/> while it is open added to <paramref name="texts"/> and <paramref name="pictures"/>.</summary>
    // C: the stars clamp(level / 3 + 1, 1, 8) leftward from 424; the bar 103 * percent / 100 in green over 68, yellow over 34, else red, on black
    public static void Add(TrapRequest? trap, StringTable? strings, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures)
    {
        if (trap is not { Open: true } || strings is null)
        {
            return;
        }
        pictures["trap.back"] = [new("back", 0)];
        texts["trap.title"] = strings.Text(trap.Kind == 0 ? PickLock : DisarmTrap);
        var name = strings.Text(TrapNames + trap.Kind);
        texts["trap.name"] = trap.Kind == 0 ? name.Replace("%d", trap.Level.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal) : name;
        pictures["trap.stars"] = [.. Enumerable.Repeat(new PanelPicture("star", 0), Math.Clamp(trap.Level / 3 + 1, 1, MostStars))];
        var bar = Math.Clamp(trap.Percent * 103 / 100, 0, 103);
        texts["trap.bar.empty"] = "100";
        texts[bar > 68 ? "trap.bar.high" : bar > 34 ? "trap.bar.middle" : "trap.bar.low"] = trap.Percent.ToString(System.Globalization.CultureInfo.InvariantCulture);
        pictures["trap.devices"] = [.. Enumerable.Range(0, TrapRequest.Devices).Select(d => new PanelPicture(DeviceSets[trap.Device(d)], d))];
        pictures["trap.buttons"] = [.. Enumerable.Range(0, TrapRequest.Buttons).Select(b => new PanelPicture(ButtonSets[b] + (trap.Pressed(b) ? ".down" : ""), 0))];
    }
}
