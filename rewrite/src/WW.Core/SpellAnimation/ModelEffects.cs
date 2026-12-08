using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.SpellAnimation;

/// <summary>
/// The effects drawn as a polygon model on their target: the blessing's cross, the binding circle and its undoing, and the collapse. Each keeps its model on the
/// target while the target is in play and plays the model's frames by the ticks.
/// </summary>
// new: the animate halves of spelleff.c, each method citing its function; as the original behaves; tests: WW.FunctionTests AiAdaptersN
public sealed class ModelEffects(EffectTable effects, CreatureTable creatures, IEffectSeams seams)
{

    // the circle's time on the target once drawn (ms), and how far short of its last frame it stops
    private const int CircleHold = 1000, CircleShort = 3;

    /// <summary>
    /// The blessing's cross swells to 1.1 (by 0.1 a tick), then shrinks (by 0.1) and ends at 0.1; it stands at the target's chest, its model looping.
    /// </summary>
    // orig: BlessCross_Animate_ (spelleff.c); as the original behaves. Only phase 0 does anything
    // C: the scale is compared as the float's double before it is changed
    public void BlessCross(Effect e)
    {
        if (e.Phase != 0)
        {
            return;
        }
        for (var tick = 0; tick < effects.FrameCount; tick++)
        {
            double scale = e.Scale;
            if (e.Extra != 0)
            {
                if (X87.Above(scale, 0.1))
                {
                    e.Scale = (float)(scale + -0.1);
                }
                else
                {
                    e.State = EffectState.Destroy;
                }
            }
            else if (!X87.AboveOrEqual(scale, 1.1))
            {
                e.Scale = (float)(scale + 0.1);
            }
            else
            {
                e.Extra = 1;
            }
        }
        OnChest(e);
        var (first, last) = seams.ModelFrames(EffectModelKind.BlessCross);
        for (var tick = 0; tick < effects.FrameCount; tick++)
        {
            e.Model!.Frame++;
            if (e.Model.Frame >= last)
            {
                e.Model.Frame = first;
            }
        }
    }

    // orig: BlessCross_Animate_, PCollapse_Animate_ (spelleff.c); the effect and its model at the target's chest while it is in play
    private void OnChest(Effect e)
    {
        if (e.Target < 0 || creatures[e.Target].InUse == 0)
        {
            return;
        }
        var c = creatures[e.Target];
        var x = X87.LoadStore(c.Position.X);
        e.Position = new Vec3(x, (float)(c.Height * Creature.ChestShare + X87.LoadStore(c.Position.Y)), X87.LoadStore(c.Position.Z));
        e.Model!.Position = new Vec3(x, e.Position.Y, e.Position.Z);
    }

    // orig: BCircle_Animate_, UnBCircle_Animate_ (spelleff.c); the effect and its model at the target's feet while it is in play
    private void AtFeet(Effect e)
    {
        if (e.Target < 0 || creatures[e.Target].InUse == 0)
        {
            return;
        }
        var p = creatures[e.Target].Position;
        e.Position = new Vec3(X87.LoadStore(p.X), X87.LoadStore(p.Y), X87.LoadStore(p.Z));
        e.Model!.Position = e.Position;
    }

    /// <summary>The binding circle draws itself (its model's frames up to three short of the last), then holds for a second and ends.</summary>
    // orig: BCircle_Animate_ (spelleff.c); as the original behaves
    public void Circle(Effect e)
    {
        if (e.Phase == 0)
        {
            AtFeet(e);
            var last = seams.ModelFrames(EffectModelKind.Circle).Last;
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                e.Model!.Frame++;
                if (last - CircleShort <= e.Model.Frame)
                {
                    e.Model.Frame--;
                    e.Phase = 1;
                    e.Word44 = CircleHold;
                    return;
                }
            }
        }
        else if (e.Phase == 1)
        {
            AtFeet(e);
            e.Word44 -= effects.FrameMs;
            if (e.Word44 < 0)
            {
                e.State = EffectState.Destroy;
            }
        }
    }

    /// <summary>The circle undone: its model's frames run back to the first, then it ends.</summary>
    // orig: UnBCircle_Animate_ (spelleff.c); as the original behaves
    public void Uncircle(Effect e)
    {
        if (e.Phase == 0)
        {
            AtFeet(e);
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                e.Model!.Frame--;
                if (e.Model.Frame <= 0)
                {
                    e.Model.Frame++;
                    e.Phase = 1;
                    return;
                }
            }
        }
        else if (e.Phase == 1)
        {
            e.State = EffectState.Destroy;
        }
    }

    /// <summary>
    /// The collapse brightens to 1 (by 0.05 a tick), then fades (by 0.05) to 0.1 at the target's chest, playing its model's frames once; then it ends.
    /// </summary>
    // orig: PCollapse_Animate_ (spelleff.c); as the original behaves
    // C: the fading size is compared before its store is rounded; the brightening's cap is tested on its bits
    public void Collapse(Effect e)
    {
        if (e.Phase == 0)
        {
            OnChest(e);
            var last = seams.ModelFrames(EffectModelKind.Collapse).Last;
            for (var tick = 0; tick < effects.FrameCount; tick++)
            {
                if (e.Extra != 0)
                {
                    var size = e.Size + -0.05;
                    e.Size = (float)size;
                    if (!X87.AboveOrEqual(size, 0.1))
                    {
                        e.Size = 0.1f;
                    }
                }
                else
                {
                    e.Size = (float)(e.Size + 0.05);
                    if (!X87.BitsBelow(e.Size, 1f))
                    {
                        e.Size = 1f;
                        e.Extra = 1;
                    }
                }
                e.Model!.Frame++;
                if (last <= e.Model.Frame)
                {
                    e.Model.Frame--;
                    e.Phase = 1;
                }
            }
        }
        else if (e.Phase == 1)
        {
            e.Model!.Position = e.Position;
            e.State = EffectState.Destroy;
        }
    }
}
