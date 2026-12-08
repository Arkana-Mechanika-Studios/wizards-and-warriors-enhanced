using System.Reflection;
using System.Runtime.CompilerServices;

namespace WW.Architecture.Tests;

/// <summary>
/// The thread rules of the frame loop: the game runs on the runner's game thread but never
/// knows it. No game type uses a thread, a task, <c>async</c>, a lock, <c>Interlocked</c>/<c>Volatile</c>, <c>[ThreadStatic]</c> or
/// <c>ThreadLocal</c>; the one type allowed is <c>WW.Runner.GameRunner</c>, the rendezvous itself. Static mutable state is already
/// banned everywhere by <see cref="ArchitectureRulesTests.NoStaticMutableState"/>.
/// </summary>
// new: replaces nothing in the original; the gate
public sealed class FrameLoopRulesTests
{
    /// <summary>The only product type that may touch System.Threading.</summary>
    private const string TheGameThread = "WW.Runner.GameRunner";

    /// <summary>Core, Content and HostApi: no thread use at all, no exception.</summary>
    [Fact]
    public void TheCoreTouchesNoThreads()
    {
        var breaks = Breaks(["WW.Core", "WW.Content", "WW.HostApi"]);
        Assert.True(breaks.Count == 0, "thread use in the core:\n" + string.Join("\n", breaks));
    }

    /// <summary>The runner: only the game thread itself; the prototype screens and everything else are thread-free.</summary>
    [Fact]
    public void GameCodeTouchesNoThreads()
    {
        var breaks = Breaks(["WW.Runner"]).Where(b => !b.StartsWith(TheGameThread + " ", StringComparison.Ordinal)).ToList();
        Assert.True(breaks.Count == 0, "thread use in game code (only " + TheGameThread + " may):\n" + string.Join("\n", breaks));
    }

    /// <summary>The scan sees thread use at all: the game thread is found by it, so the two rules above are not empty by accident.</summary>
    [Fact]
    public void TheScanFindsTheGameThread() =>
        Assert.Contains(Breaks(["WW.Runner"]), b => b.StartsWith(TheGameThread + " -> System.Threading.Thread", StringComparison.Ordinal));

    // Every thread use in the assemblies, as "owner -> target.member" (or "owner: reason" for attributes).
    private static List<string> Breaks(string[] assemblies)
    {
        var breaks = new List<string>();
        foreach (var assembly in assemblies)
        {
            breaks.AddRange(Dependencies.Uses(assembly)
                .Where(u => u.Target.Namespace is { } ns && (ns == "System.Threading" || ns.StartsWith("System.Threading.", StringComparison.Ordinal)))
                .Select(u => u.ToString()));
            foreach (var type in Dependencies.Load(assembly).GetTypes())
            {
                breaks.AddRange(type.GetFields(All).Where(f => f.GetCustomAttribute<ThreadStaticAttribute>() is not null)
                    .Select(f => $"{type.FullName}: [ThreadStatic] {f.Name}"));
                breaks.AddRange(type.GetMethods(All)
                    .Where(m => m.GetCustomAttribute<AsyncStateMachineAttribute>() is not null || m.GetCustomAttribute<AsyncIteratorStateMachineAttribute>() is not null)
                    .Select(m => $"{type.FullName}: async {m.Name}"));
            }
        }
        return breaks.Distinct().Order().ToList();
    }

    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
}
