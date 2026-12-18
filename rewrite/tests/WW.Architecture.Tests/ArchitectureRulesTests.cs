using System.Reflection;

namespace WW.Architecture.Tests;

/// <summary>
/// The layer rules of the project's design notes on the compiled assemblies. Idea and engine from the
/// Darklands restoration's ArchitectureRulesTests: a rule that is broken today is a known exception with its reason, the test is
/// green and fails on any new break, and an exception that no longer breaks the rule fails too, so the lists only shrink.
/// </summary>
// new: replaces nothing in the original; enforces the rewrite's own rules from the first commit
public sealed class ArchitectureRulesTests
{
    private const string HostApi = "WW.HostApi";
    private const string Core = "WW.Core";
    private const string Content = "WW.Content";
    private const string Runner = "WW.Runner";
    private const string Headless = "WW.Host.Headless";
    private const string Sdl = "WW.Host.Sdl";
    private const string Common = "WW.Host.Common";
    private const string Launcher = "WW.Launcher";
    private const string PixelFont = "WW.PixelFont";
    private const string Recording = "WW.Recording";
    private const string Localization = "WW.Localization";
    private const string WorkshopText = "WW.Workshop.Text";
    private const string Workshop = "WW.Workshop";
    private const string Net = "WW.Net";

    /// <summary>The game and its interface: nothing here knows a host, a device or the file system.</summary>
    private static readonly string[] Pure = [HostApi, Core, Content, Runner, PixelFont];

    /// <summary>What each product assembly may reference among the product assemblies (dependencies point down, section 2.1).</summary>
    private static readonly Dictionary<string, string[]> MayReference = new()
    {
        [HostApi] = [],
        [PixelFont] = [], // the font table of the SDL host (the launcher uses TrueType text now)
        [Core] = [],
        [Content] = [Core],
        [Runner] = [HostApi, Core, Content],
        [Recording] = [HostApi, Runner, Core], // the input recording of a problem report: locks, compression and JSON, so not in the pure layers; only hosts use it; Core for the inspect box's facts (InspectFacts reads the world's records, read only)
        [Net] = [HostApi, Runner], // the multiplayer's network: sockets and threads (LiteNetLib); the frames and the seats it sends are the runner's; only the hosts reference it, and only a session's options reach it
        [Headless] = [HostApi, Runner, Recording, Common, Net], // hosts see only the host interface, the runner and the recording; Common for the files a game folder and its packs give (a report's replay reads the mods as the game does)
        [Localization] = [], // the language packs' texts (Fluent through Linguini, the draw side's overlay): no layer of the game's logic references it, so a pack changes only what is drawn
        [Common] = [HostApi, Runner, Recording, Launcher, PixelFont, Localization, Net], // what every host shares: the interface, the software renderer, settings, report and log; no window library
        [Sdl] = [HostApi, Runner, Recording, Common, Launcher, PixelFont],
        [Launcher] = [Runner], // the launcher knows the settings (WW.Runner) and nothing of a window, a device or the game's files
        [WorkshopText] = [Runner, Common, Localization], // the Workshop's text editor without its window: a pack's texts over the game's English, the program's check and drawing
        [Workshop] = [Runner, Common, Localization, WorkshopText], // the Workshop's window (Avalonia): a program beside the game, never loaded by it
    };

    /// <summary>The framework assemblies the pure layers may reference: no UI, device, network, process or thread libraries.</summary>
    private static readonly HashSet<string> AllowedFramework =
    [
        "System.Runtime", "System.Collections", "System.Linq", "System.Memory", "System.Buffers", "System.Numerics.Vectors",
        "System.Text.Encoding.Extensions", "System.Runtime.Intrinsics", "System.Diagnostics.Debug",
        "System.Collections.Immutable", "System.Runtime.InteropServices",
        "System.Security.Cryptography", // hashing only (SHA-256 of the supported executable): deterministic, no I/O
        "System.IO.Compression", // inflating a mod PNG's pixels in memory (ZLibStream over bytes): deterministic, no I/O
    ];

    /// <summary>The scan sees every use: no member or type token of the product code is left unresolved.</summary>
    [Fact]
    public void EveryTokenOfTheProductCodeResolves()
    {
        foreach (var name in Dependencies.Products)
        {
            _ = Dependencies.Uses(name);
        }
        Assert.Empty(Dependencies.Unresolved);
    }

    [Fact]
    public void EveryProductAssemblyHasARow() =>
        Assert.Equal(Dependencies.Products.Order(), MayReference.Keys.Order());

    [Fact]
    public void EachAssemblyReferencesOnlyTheLayersBelowIt()
    {
        var breaks = Dependencies.Products
            .SelectMany(n => References(n).Where(r => !MayReference[n].Contains(r)).Select(r => $"{n} -> {r}"))
            .ToList();
        Assert.True(breaks.Count == 0, "references against the layers:\n" + string.Join("\n", breaks));
    }

    /// <summary>Nothing references the headless program (or any host).</summary>
    [Fact]
    public void NothingReferencesAHost()
    {
        foreach (var name in Dependencies.Products)
        {
            Assert.DoesNotContain(Headless, References(name));
            Assert.DoesNotContain(Sdl, References(name));
        }
    }

    /// <summary>The Workshop is a program beside the game: no layer of the game (the core, the runner, a host) references it or its model.</summary>
    [Fact]
    public void NothingOfTheGameReferencesTheWorkshop()
    {
        foreach (var name in Dependencies.Products.Where(n => n is not (Workshop or WorkshopText)))
        {
            Assert.DoesNotContain(Workshop, References(name));
            Assert.DoesNotContain(WorkshopText, References(name));
        }
        Assert.DoesNotContain(Workshop, References(WorkshopText));
    }

    /// <summary>
    /// Single play never loads the network: in the hosts only the session's own types use a type of <c>WW.Net</c> or of
    /// LiteNetLib (the command line's <c>MultiplayerHost</c>, the player's window <c>NetPlay</c>, the menus' <c>NetMenus</c>), and no signature another type calls names one, so the
    /// runtime loads them only when a session's option runs.
    /// </summary>
    [Fact]
    public void OnlyASessionsTypesUseTheNetwork()
    {
        string[] sessionTypes = ["WW.Host.Headless.MultiplayerHost", "WW.Host.Common.NetMenus", "WW.Host.Common.NetPlay"];
        var users = new[] { Headless, Common, Sdl }
            .SelectMany(Dependencies.Uses)
            .Where(u => u.Target.Assembly.GetName().Name is Net or "LiteNetLib")
            .Select(u => Dependencies.Outermost(u.Owner).FullName!)
            .Distinct()
            .Order()
            .ToArray();
        Assert.Equal(sessionTypes.Order(), users);
    }

    /// <summary>Platform and host types stay out of the pure layers: only the allowed framework assemblies are referenced.</summary>
    [Fact]
    public void ThePureLayersReferenceOnlyAllowedFrameworkAssemblies()
    {
        var breaks = new List<string>();
        foreach (var name in Pure)
        {
            foreach (var reference in Dependencies.Load(name).GetReferencedAssemblies().Select(a => a.Name ?? ""))
            {
                if (!Dependencies.Products.Contains(reference) && !AllowedFramework.Contains(reference)
                    && !(name == Runner && RunnerThreadAssemblies.Contains(reference)))
                {
                    breaks.Add($"{name} -> {reference}");
                }
            }
        }
        Assert.True(breaks.Count == 0, "platform or host assemblies in the pure layers:\n" + string.Join("\n", breaks));
    }

    /// <summary>No platform call (P/Invoke) anywhere in the pure layers.</summary>
    [Fact]
    public void ThePureLayersCallNoNativeCode()
    {
        var breaks = new List<string>();
        foreach (var name in Pure)
        {
            foreach (var type in AllTypes(name))
            {
                breaks.AddRange(type.GetMethods(AllMembers).Where(m => (m.Attributes & MethodAttributes.PinvokeImpl) != 0)
                    .Select(m => $"{type.FullName}.{m.Name}"));
            }
        }
        Assert.Empty(breaks);
    }

    /// <summary>
    /// The pure layers do no I/O and read no wall clock: no file system, console, System.Random, DateTime.Now, tick counts,
    /// Stopwatch, Guid.NewGuid, Thread.Sleep. Files come in as bytes from the host; time comes in through FrameInput.
    /// </summary>
    [Fact]
    public void ThePureLayersDoNoIoAndReadNoClock() =>
        Check(Owners(Pure, IsIoOrClock), KnownIoOrClock, "I/O or the wall clock in the pure layers");

    /// <summary>The places that do I/O or read the clock today, and why. It only shrinks.</summary>
    private static readonly Dictionary<string, string> KnownIoOrClock = new()
    {
        ["WW.Runner.GameRunner"] = "the game thread and its rendezvous: the one thread of the product, fenced by FrameLoopRulesTests",
        ["WW.Runner.Playthrough.PlaythroughScript"] = "the compiler's iterators of the playthrough's steps read the thread's id to hand out their enumerators: no I/O, no clock",
        ["WW.Core.Characters.LevelUp"] = "the compiler's iterator of Steps (the level-up played step by step) reads the thread's id to hand out its enumerator: no I/O, no clock",
    };

    /// <summary>The thread assemblies the runner's game thread needs (GameRunner only: FrameLoopRulesTests keeps every other type off them).</summary>
    private static readonly HashSet<string> RunnerThreadAssemblies = ["System.Threading", "System.Threading.Thread"];

    /// <summary>
    /// All float maths in the core goes through one class (X87, when it exists); none uses Math or MathF directly. Math's integer overloads of Min, Max,
    /// Abs, Clamp and Sign are allowed anywhere: they round nothing.
    /// </summary>
    [Fact]
    public void TheCoreUsesNoMathOutsideTheX87Door() =>
        Check(Owners([Core], u => u.Target.FullName is "System.Math" or "System.MathF" && u.Owner.FullName != "WW.Core.X87" && !IsIntegerMath(u)),
            new Dictionary<string, string>(), "Math or MathF used outside WW.Core.X87");

    // Math.Min, Max, Abs, Clamp or Sign over integers only
    private static bool IsIntegerMath(Use u) =>
        u.Target == typeof(Math) && u.Member is "Min" or "Max" or "Abs" or "Clamp" or "Sign" && u.Parameters is { Length: > 0 } ps && ps.All(IntegerTypes.Contains);

    private static readonly HashSet<Type> IntegerTypes = [typeof(sbyte), typeof(byte), typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong)];

    /// <summary>The door lets integer Math through and nothing else: an integer overload is allowed, a float one and an integer one of another member are not.</summary>
    [Fact]
    public void TheMathDoorTellsIntegersFromFloats()
    {
        Assert.True(IsIntegerMath(new Use(typeof(object), typeof(Math), "Min", false, [typeof(int), typeof(int)])));
        Assert.False(IsIntegerMath(new Use(typeof(object), typeof(Math), "Min", false, [typeof(float), typeof(float)])));
        Assert.False(IsIntegerMath(new Use(typeof(object), typeof(Math), "Sqrt", false, [typeof(double)])));
        Assert.False(IsIntegerMath(new Use(typeof(object), typeof(Math), "Max", false, null)));
    }

    /// <summary>Raw layouts and byte decoding exist only in Content (and later Persistence): nowhere else sees offsets.</summary>
    [Fact]
    public void RawLayoutsLiveOnlyInContent()
    {
        var breaks = new List<string>();
        foreach (var name in new[] { HostApi, Core, Runner, Headless, Common, Sdl })
        {
            breaks.AddRange(AllTypes(name)
                .Where(t => !t.FullName!.StartsWith("<PrivateImplementationDetails>", StringComparison.Ordinal))       // the compiler's own constant-array holders are not layouts the authors wrote
                .Where(t => t.IsExplicitLayout || t.GetFields(AllMembers).Any(f => f.GetCustomAttribute<System.Runtime.InteropServices.FieldOffsetAttribute>() is not null))
                .Select(t => t.FullName + " has an explicit layout"));
            breaks.AddRange(Owners([name], u => u.Target.FullName is "System.BitConverter" or "System.Runtime.InteropServices.Marshal"
                    or "System.Runtime.InteropServices.MemoryMarshal" or "System.Buffers.Binary.BinaryPrimitives"
                    or "System.Runtime.CompilerServices.Unsafe")
                .Values.Select(u => u.ToString()));
        }
        Assert.True(breaks.Count == 0, "raw byte access outside Content:\n" + string.Join("\n", breaks));
    }

    /// <summary>No static mutable state: a static field is a constant or readonly, and not an array or a mutable collection.</summary>
    [Fact]
    public void NoStaticMutableState()
    {
        var breaks = new List<string>();
        foreach (var name in Dependencies.Products)
        {
            foreach (var type in AllTypes(name).Where(t => !IsCompilerMade(t)))
            {
                foreach (var f in type.GetFields(AllMembers).Where(f => f.IsStatic && !f.IsLiteral))
                {
                    var mutableType = f.FieldType.IsArray
                        || (f.FieldType.IsGenericType && f.FieldType.Namespace == "System.Collections.Generic"
                            && f.FieldType.Name is not ("IReadOnlyList`1" or "IReadOnlyDictionary`2" or "IReadOnlySet`1"));
                    if (!f.IsInitOnly || mutableType)
                    {
                        breaks.Add($"{type.FullName}.{f.Name} : {f.FieldType.Name}");
                    }
                }
            }
        }
        Assert.True(breaks.Count == 0, "static mutable state:\n" + string.Join("\n", breaks));
    }

    /// <summary>HostApi carries plain data only: every public type is an enum or an unmanaged struct (no references), so a C ABI can mirror it.</summary>
    [Fact]
    public void HostApiTypesArePlainBlittableData()
    {
        var isManaged = typeof(System.Runtime.CompilerServices.RuntimeHelpers).GetMethod("IsReferenceOrContainsReferences")!;
        var breaks = new List<string>();
        foreach (var type in Dependencies.Load(HostApi).GetExportedTypes().Where(t => !t.IsEnum))
        {
            if (!type.IsValueType || (bool)isManaged.MakeGenericMethod(type).Invoke(null, null)!)
            {
                breaks.Add(type.FullName!);
            }
        }
        Assert.True(breaks.Count == 0, "not plain blittable data:\n" + string.Join("\n", breaks));
    }

    /// <summary>
    /// HostApi shows named, decoded values: no tag, flag or packed fields passed through from the original, and no doc text that describes
    /// a raw layout ("bits 4..7", "high byte", "0x..." masks). A bit whose meaning is not established stays out of HostApi.
    /// </summary>
    [Fact]
    public void HostApiHasNoRawPackedFields()
    {
        var banned = new[] { "Tag", "Flags", "PhysicsState", "Packed", "Raw", "State", "Loaded" };
        var breaks = new List<string>();
        foreach (var type in Dependencies.Load(HostApi).GetExportedTypes())
        {
            var members = type.GetProperties().Select(p => p.Name).Concat(type.GetFields().Select(f => f.Name))
                .Concat(type.GetConstructors().SelectMany(c => c.GetParameters().Select(p => p.Name ?? "")));
            breaks.AddRange(members.Where(m => banned.Any(b => m.EndsWith(b, StringComparison.Ordinal))).Select(m => type.Name + "." + m + " looks like a raw field"));
        }
        var layoutWords = new System.Text.RegularExpressions.Regex(@"high byte|low byte|low bits|bits? \d|0x[0-9A-Fa-f]{3,}", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(RepoPaths.RewriteRoot, "src", HostApi), "*.cs"))
        {
            foreach (var line in File.ReadLines(file).Where(l => l.TrimStart().StartsWith("///", StringComparison.Ordinal) && layoutWords.IsMatch(l)))
            {
                // a decoded value may say where it came from on the orig: line, never in the API docs
                if (!line.Contains("orig:", StringComparison.Ordinal))
                {
                    breaks.Add(Path.GetFileName(file) + ": " + line.Trim());
                }
            }
        }
        Assert.True(breaks.Count == 0, "raw layout in HostApi:" + Environment.NewLine + string.Join(Environment.NewLine, breaks));
    }

    private const BindingFlags AllMembers =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static IEnumerable<Type> AllTypes(string assembly) => Dependencies.Load(assembly).GetTypes();

    private static bool IsCompilerMade(Type t) =>
        t.Name.StartsWith('<')
        || t.GetCustomAttribute<System.Runtime.CompilerServices.CompilerGeneratedAttribute>() is not null
        || (t.DeclaringType is { } d && IsCompilerMade(d));

    private static IEnumerable<string> References(string name) =>
        Dependencies.Load(name).GetReferencedAssemblies().Select(a => a.Name ?? "").Where(Dependencies.Products.Contains);

    private static readonly HashSet<string> IoTypes =
    [
        "System.IO.File", "System.IO.Directory", "System.IO.FileInfo", "System.IO.DirectoryInfo", "System.IO.FileStream",
        "System.IO.StreamReader", "System.IO.StreamWriter", "System.IO.Path", "System.Console", "System.Random",
        "System.Diagnostics.Stopwatch", "System.Diagnostics.Process", "System.Threading.Thread", "System.Threading.Tasks.Task",
        "System.Environment", "System.Net.Http.HttpClient",
    ];

    private static bool IsIoOrClock(Use use) =>
        use.Target.FullName is { } name
        && (IoTypes.Contains(name)
            || (name is "System.DateTime" or "System.DateTimeOffset" && use.Member is "get_Now" or "get_UtcNow" or "get_Today")
            || (name is "System.Guid" && use.Member is "NewGuid" or "CreateVersion7")); // random ids: found by a planted-violation run

    private static Dictionary<string, Use> Owners(string[] assemblies, Func<Use, bool> breaks)
    {
        var owners = new Dictionary<string, Use>();
        foreach (var assembly in assemblies)
        {
            foreach (var use in Dependencies.Uses(assembly).Where(breaks))
            {
                owners.TryAdd(use.Owner.FullName ?? use.Owner.Name, use);
            }
        }
        return owners;
    }

    private static void Check(Dictionary<string, Use> breaks, Dictionary<string, string> known, string what)
    {
        Assert.All(known.Values, reason => Assert.False(string.IsNullOrWhiteSpace(reason)));
        var found = breaks.Keys.ToList();
        var added = found.Except(known.Keys).Order().Select(k => breaks[k].ToString()).ToList();
        var gone = known.Keys.Except(found).Order().ToList();
        Assert.True(added.Count == 0, $"new {what} (move the work where it belongs, or list it with its reason):\n" + string.Join("\n", added));
        Assert.True(gone.Count == 0, "known exceptions that no longer apply (take them off the list):\n" + string.Join("\n", gone));
    }
}
