using WW.Content.Models;

namespace WW.Runner.Walk;

/// <summary>A body model's polygon group count, which bounds the eye polygons a blink can show or hide.</summary>
// orig: TwiddleEyes_ (monster.c); the byte its code reads through the object's model: the first part's group count (+0x68C, +0x88)
public static class ModelEyes
{
    /// <summary>The first part's group count, 0 without a model (no eye polygon can show).</summary>
    public static byte Parts(Model? model) => model is { Parts.Count: > 0 } m ? (byte)m.Parts[0].GroupCount : (byte)0;
}
