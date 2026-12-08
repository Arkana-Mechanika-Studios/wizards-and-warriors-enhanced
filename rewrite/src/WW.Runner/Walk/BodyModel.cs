using WW.Content.Models;
using WW.Content.Records;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Runner.Walk;

/// <summary>
/// What a body's model load keeps for the walk: its animation sets (the sequences after the loader's fix-ups and the loaded bits) and its attach points, both
/// chosen by the same data sets. The original loads a model once per kind (per member slot for a member), for the first body that asks.
/// </summary>
/// <param name="Animations">The animation sets; null without a model.</param>
/// <param name="Attachments">The attach points; null without a model.</param>
/// <param name="FrameMotion">The frames' moves and turns; null without a model.</param>
// orig: LoadMonsterGFX_, LoadMonsterModel_ (monster.c)
// new: the model read once, its parts the core's, BodyAttachments' and the frames' motion
public sealed record BodyModel(ModelAnimations? Animations, ModelAttachments? Attachments, ModelFrameMotion? FrameMotion)
{
    /// <summary>The model of kind <paramref name="kind"/> loaded for body <paramref name="mon"/> with its template (null: a member, which has none).</summary>
    // orig: LoadMonsterModel_ (monster.c); C# (MonsterModelLoad): the data sets, the read with ebx 1 (the filter on), the fix-ups
    public static BodyModel Load(Model? model, int mon, int kind, ModelTemplate? template)
    {
        if (model is null)
        {
            return new BodyModel(null, null, null);
        }
        var animations = MonsterModelLoad.Load(mon, kind, template, FightData.Sequences(model));
        return new BodyModel(animations, BodyAttachments.Of(model, MonsterModelLoad.DataSets(mon, template).Sets.Points), Motion(model));
    }

    /// <summary>The model read for body <paramref name="mon"/> by the reader alone, with the data sets of its defaults (a member's at full detail), no fix-ups after.</summary>
    // orig: PCMChangeModel_ (pcmodel.c); C# (MonsterModelLoad.Read): SetModelReadDefaults_ then Model_Read_ with ebx 1
    public static BodyModel Read(Model model, int mon)
    {
        var animations = MonsterModelLoad.Read(mon, FightData.Sequences(model));
        return new BodyModel(animations, BodyAttachments.Of(model, MonsterModelLoad.DataSets(mon, null).Sets.Points), Motion(model));
    }

    /// <summary>The frames' moves and turns: the frame records of the part the model's list starts with, which is the file's last part; null without parts.</summary>
    // orig: Model_Read_ (model.c), GraphObj_ApplyFrameTransforms_ (graphobj.c); model +0x68C, the list's head (each part read is put there)
    // C: part +0x90 holds the 28-byte frame records: +4 the turn, +0x10 the move
    // C: the original keeps every frame's record whatever frames the data sets load (the records are read with the frames); here all are read
    // new: Tools 2: withHeights false leaves the heights out (a screen's model needs only the moves and turns)
    public static ModelFrameMotion? Motion(Model model, bool withHeights = true)
    {
        if (model.Parts.Count == 0)
        {
            return null;
        }
        var frames = model.Parts[^1].Frames;
        return new ModelFrameMotion([.. frames.Select(f => f.Rotation)], [.. frames.Select(f => f.RootMotion)], withHeights ? Heights(model) : null);
    }

    /// <summary>Each frame's height, as <c>CalcModelHeight_</c> gives it for the model and the frame.</summary>
    // orig: CalcModelHeight_ (model.c); C# (Model.Height)
    // C: a part without the frame is skipped after D6Err_ ("Frame# Not Loaded"); the walk loads every frame, and a frame some part lacks keeps 0 here
    private static float[] Heights(Model model) =>
        [.. Enumerable.Range(0, model.FrameCount).Select(f => model.Parts.All(p => f < p.Frames.Count && p.Frames[f].Vertices is not null) ? model.Height(f) : 0f)];

    /// <summary>A D6MONS template's fields the loader reads.</summary>
    // orig: LoadMonsterModel_ (monster.c); the template's words +0xB0, +0x18, +0x84, +0x86 and bytes +0x131, +0x132
    public static ModelTemplate Template(MonsterRecord r) =>
        new(r.Model, r.NpcId, r.NpcAnimationA, r.NpcAnimationB, (byte)r.MovementFlags, (byte)r.SpecialFlags);
}
