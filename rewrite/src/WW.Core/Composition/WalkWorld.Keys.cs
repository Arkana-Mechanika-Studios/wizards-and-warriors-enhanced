using WW.Core.Interface;

namespace WW.Core.Composition;

// new: the world's half of the key commands that change its view: the view distance's keys and the mouse's up-down axis
public sealed partial class WalkWorld
{
    // the sky type that matches no sky: the next sky step sets the sky up afresh (gSkyType -1)
    private const int NoSkyType = -1;

    /// <summary>One turn of the view distance's held keys: a tile nearer or farther, within 8 to 16; a change sets the sky up afresh at the next frame.</summary>
    /// <param name="nearer">The nearer view's key is held.</param>
    /// <param name="farther">The farther view's key is held.</param>
    // orig: Process_RepeatingKeys_ (mouse.c); C# (KeyCommandRules.ViewDistance), then gViewDist, gResetSkyFlag 1 and gSkyType -1
    public void ViewDistanceKeys(bool nearer, bool farther)
    {
        var (distance, reset) = KeyCommandRules.ViewDistance(Sky.ViewDistance, nearer, farther);
        Sky.ViewDistance = distance;
        if (reset)
        {
            ResetSky();
        }
    }

    /// <summary>The sky is set up afresh at the next frame (the view distance changed).</summary>
    // orig: GraphicsOptions_Update_ (config.c) and Process_RepeatingKeys_ (mouse.c): gSkyType -1, gResetSkyFlag 1
    public void ResetSky()
    {
        Simulation.SkyType = NoSkyType;
        Simulation.ResetSkyFlag = true;
    }

    /// <summary>The y-axis key went down or up: what the mouse's up-down motion does switches (tilt or step).</summary>
    // orig: Cmd_ToggleY_ (cmd.c); C# (MouseLook.SwitchUpDownAxis)
    public void SwitchUpDownAxis() => Mouse.SwitchUpDownAxis();
}
