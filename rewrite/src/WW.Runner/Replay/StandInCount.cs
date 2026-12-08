using System.Text;

namespace WW.Runner.Replay;

/// <summary>The walk's stand-in methods a run reached, counted by type: the number to count down.</summary>
// new: the join of StandInMembers (generated from the labels) with the methods a host saw reached
public static class StandInCount
{
    /// <summary>The labelled methods <paramref name="reached"/> says ran, by type.</summary>
    public static IReadOnlyList<(string Type, int Reached, int Labelled)> ByType(Func<string, string, bool> reached) =>
        [.. StandInMembers.All.GroupBy(m => m.Type).Select(g => (g.Key, g.Count(m => reached(m.Type, m.Method)), g.Count())).OrderByDescending(t => t.Item2).ThenBy(t => t.Key)];

    /// <summary>The summary's lines: the total, then each type with a reached stand-in.</summary>
    public static string Summary(Func<string, string, bool> reached)
    {
        var types = ByType(reached);
        var text = new StringBuilder();
        text.AppendLine($"stand-ins on the path: {types.Sum(t => t.Reached)} of {StandInMembers.All.Count} methods labelled STAND-IN were reached (by type: reached of labelled)");
        foreach (var (type, n, of) in types.Where(t => t.Reached > 0))
        {
            text.AppendLine($"  {type[(type.LastIndexOf('.') + 1)..]}: {n} of {of}");
        }
        return text.ToString();
    }

    /// <summary>The reached stand-in methods' names, for a report.</summary>
    public static IEnumerable<string> Names(Func<string, string, bool> reached) =>
        StandInMembers.All.Where(m => reached(m.Type, m.Method)).Select(m => $"{m.Type[(m.Type.LastIndexOf('.') + 1)..]}.{m.Method}");
}
