using System.Collections.Concurrent;
using System.Diagnostics.Tracing;

namespace WW.Host.Headless;

/// <summary>
/// The methods the runtime compiles while it listens: each is compiled when it is first called, so the set is the methods a run reached. The replay joins it
/// with the walk's stand-in methods. Start it before anything runs; read it after <see cref="Settle"/>.
/// </summary>
// new: the host's listener of the runtime's JIT events (Microsoft-Windows-DotNETRuntime, MethodLoadVerbose); no original counterpart
internal sealed class CompiledMethods : EventListener
{
    private const string RuntimeSource = "Microsoft-Windows-DotNETRuntime";
    private const EventKeywords JitKeyword = (EventKeywords)0x10;
    private const int SettleMs = 2000;

    // initialised before the base constructor runs, which may already report the runtime's source
    private readonly ConcurrentDictionary<(string Type, string Method), byte> _seen = new();

    private readonly ConcurrentQueue<string> _order = new();

    /// <summary>Every method load (first compilations and the hot methods' recompilations) in order: a hang's loop shows in its last ones.</summary>
    public IReadOnlyCollection<string> Order => _order;

    /// <summary>Whether the runtime compiled this method since the listener started.</summary>
    public bool Reached(string type, string method) => _seen.ContainsKey((type, method));

    /// <summary>Waits for the runtime's events still on their way (they are delivered from a buffer, not at once).</summary>
    public static void Settle() => Thread.Sleep(SettleMs);

    /// <inheritdoc />
    protected override void OnEventSourceCreated(EventSource source)
    {
        if (source.Name == RuntimeSource)
        {
            EnableEvents(source, EventLevel.Verbose, JitKeyword);
        }
    }

    /// <inheritdoc />
    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        if (e.EventName?.StartsWith("MethodLoadVerbose", StringComparison.Ordinal) != true || e.PayloadNames is not { } names || e.Payload is not { } payload)
        {
            return;
        }
        var type = payload[names.IndexOf("MethodNamespace")] as string;
        var method = payload[names.IndexOf("MethodName")] as string;
        if (type is not null && method is not null)
        {
            _seen.TryAdd((type, method), 0);
            _order.Enqueue($"{type}.{method}");
        }
    }
}
