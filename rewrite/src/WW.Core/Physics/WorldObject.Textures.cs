namespace WW.Core.Physics;

// orig: GraphObj_RandomAnimTextures_, GraphObj_UpdateAnimTextures_ (graphobj.c)
public sealed partial class WorldObject
{
    /// <summary>Per-object frame offsets in the attached animated texture sets (graph object +0x9C).</summary>
    public short[] TexturePhases { get; set; } = [];

    /// <summary>How many frames each of the object's animated texture sets has, in the order of <see cref="TexturePhases"/> (the model's parts list, +0x9A).</summary>
    public IReadOnlyList<int> TextureFrames { get; set; } = [];

    /// <summary>Each animated texture goes on to its next frame, back to the first past the last.</summary>
    // orig: GraphObj_UpdateAnimTextures_ (graphobj.c): ++phase; 0 again when it reaches the set's frame count
    public void StepTextures()
    {
        for (var i = 0; i < TexturePhases.Length && i < TextureFrames.Count; i++)
        {
            var next = (short)(TexturePhases[i] + 1);
            TexturePhases[i] = next >= TextureFrames[i] ? (short)0 : next;
        }
    }
}
