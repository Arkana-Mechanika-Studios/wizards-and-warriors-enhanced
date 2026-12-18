using WW.Core.World;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: no original counterpart; a check of the scene the walk builds (issue #4: a slot drawn with two models, a body with another kind's)
public sealed unsafe partial class WalkScene
{
    /// <summary>
    /// What is wrong with the creatures of a scene this walk built (<paramref name="frame"/>, the last <see cref="Build"/>'s): a creature slot drawn more than once
    /// (two models on one body), or a creature outside the party drawn with a model other than its current kind's. Empty when every creature is drawn once with
    /// its own kind's model. Members are left out (their dressed looks are their own models).
    /// </summary>
    public IReadOnlyList<string> CreatureProblems(in SceneFrame frame)
    {
        var drawn = new Dictionary<int, List<string>>();
        Gather(frame.ObjectSpan, drawn);
        Gather(frame.FarObjectSpan, drawn);
        var problems = new List<string>();
        foreach (var (slot, models) in drawn.OrderBy(d => d.Key))
        {
            if (models.Count > 1)
            {
                problems.Add($"creature {slot} drawn {models.Count} times: {string.Join(", ", models)}");
            }
            if (slot < _partyCount || !_world.World.CreatureObjects.TryGetValue(slot, out var body) || body.Creature is not { } c)
            {
                continue;
            }
            var own = _creatureModelOf(c.Kind);
            foreach (var model in models.Where(m => own.Length > 0 && !string.Equals(m, own, StringComparison.OrdinalIgnoreCase)))
            {
                problems.Add($"creature {slot} of kind {c.Kind} drawn as {model}, its kind's model is {own}");
            }
        }
        return problems;
    }

    // the creatures' bodies of a span (not what hangs on them), by the slot each picks
    private void Gather(ReadOnlySpan<SceneObject> objects, Dictionary<int, List<string>> drawn)
    {
        foreach (ref readonly var o in objects)
        {
            if (o.Kind != SceneObjectKind.Creature || !o.Parent.IsNone || new ObjectRef(TagOf(o.Id.Value)) is not { IsCreature: true } tag)
            {
                continue;
            }
            if (!drawn.TryGetValue(tag.Index, out var models))
            {
                drawn[tag.Index] = models = [];
            }
            models.Add((uint)o.ModelId < (uint)_names.Count ? _names[o.ModelId] : $"model {o.ModelId}");
        }
    }
}
