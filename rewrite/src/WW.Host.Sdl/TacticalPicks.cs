using WW.Host.Sdl.Gpu;
using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Sdl;

/// <summary>
/// <c>--tactical-pick overhead|behind|strategic</c>: the tactical pick's check. With the party set down (<c>--place</c>), it finds the nearest
/// creature, item and door of the scene (the fixture save has no item lying in the world: one of the first loot kind a creature carries is dropped beside the party
/// first, as the window tests set up their scenes), aims the tactical view's cursor at each (its middle, projected through the view), and asks the GPU what is under it in that
/// view and in the party's own (classic) view. Strategic mode aims inside the rendered silhouette and clicks only confirmed GPU hits.
/// Then it clicks each one in turn with the tactical pick (<see cref="PickSource.Tactical"/>, a registered difference) and
/// plays on, printing what the rules did: the target the frame's cursor kept, the dialog window's new lines, an item gone from the scene, a door's model moved.
/// </summary>
// new: no original counterpart; a host check of the tactical pick
internal static class TacticalPicks
{
    private const int Width = 1280, Height = 720;
    private const int FramesAfterClick = 150;
    private const uint FrameMs = 33;
    private const uint CreatureTag = 0x20000000, EntityTag = 0x80000000;

    /// <summary>Runs the check from the given tactical mode.</summary>
    public static void Run(WalkGame game, SceneAssets assets, GpuDevice gpu, CameraMode mode)
    {
        using var renderer = new GpuRenderer(gpu, assets, game.ModelNames, game.BspNames);
        var frame = 0u;
        var output = game.Frame(Idle(frame++));
        DropAnItem(game, output.Scene);
        for (; frame < 5; frame++)
        {
            output = game.Frame(Idle(frame));
        }
        var scene = output.Scene;
        var party = ViewPoint.Of(scene.Camera);
        var camera = new DebugCamera();
        camera.Select(mode, party);
        var view = mode == CameraMode.Strategic
            ? new FollowCamera(mode).View(scene, game.LastOverlay, renderer.CameraSpace, default, 0, 0, game.SoloPoseFrame)
            : camera.View(party, default, 0f, 0f);
        var targets = new List<(string Kind, int Code, Vector3 At)>();
        if (Nearest(scene, party.Eye, SceneObjectKind.Creature, scene.PartyCount) is { } creature)
        {
            targets.Add(("creature", ScenePick.Object(creature.Id), Middle(creature)));
        }
        if (Nearest(scene, party.Eye, SceneObjectKind.Item, 0) is { } item)
        {
            targets.Add(("item", ScenePick.Object(item.Id), Middle(item)));
        }
        foreach (var (code, at) in Doors(game, assets, scene, party.Eye))
        {
            targets.Add(("door", code, at));
        }
        var clicks = new List<(string Kind, int Code)>();
        var picture = mode == CameraMode.Strategic ? DrawTargets(game, assets, scene, view) : null;
        foreach (var (kind, code, at) in targets)
        {
            var pixel = picture is null ? Project(view, at) : VisiblePixel(picture, code);
            if (pixel is not { } p)
            {
                Console.WriteLine($"{kind}: {code:X8} at {Show(at)} is not visible in the {mode} view");
                continue;
            }
            var tactical = renderer.Pick(scene, Width, Height, p, view);
            var classic = renderer.Pick(scene, Width, Height, p);
            Console.WriteLine($"{kind}: expected {code:X8} at {Show(at)} pixel {p.X},{p.Y}: tactical {tactical:X8} tag {game.Scene.TagOf(tactical):X8} {(tactical == code ? "HIT" : "MISS")}; classic {classic:X8}");
            if (tactical == code)
            {
                clicks.Add((kind, tactical));
            }
        }
        foreach (var (kind, code) in clicks)
        {
            Click(game, ref frame, kind, code);
        }
    }

    // A small item's model can sit well below the point used to aim at creatures.
    // Choose the pixel independently in software, then check it on the GPU.
    private static Framebuffer DrawTargets(WalkGame game, SceneAssets assets, in SceneFrame scene, ViewPoint view)
    {
        var picture = new Framebuffer(Width, Height);
        using var drawing = new SoftwareDrawing(null, new SceneRenderer(assets, game.ModelNames, game.BspNames), picture);
        drawing.World(scene, game.LastOverlay, view, "", null, pickInView: true);
        return picture;
    }

    internal static (int X, int Y)? VisiblePixel(Framebuffer picture, int code)
    {
        int longest = 0, middle = 0, run = 0;
        for (var i = 0; i < picture.Pick.Length; i++)
        {
            run = picture.Pick[i] == code ? run + 1 : 0;
            if (run > longest)
            {
                longest = run;
                middle = i - run / 2;
            }
            if ((i + 1) % picture.Width == 0)
            {
                run = 0;
            }
        }
        return longest == 0 ? null : (middle % picture.Width, middle / picture.Width);
    }

    // a click with the tactical pick, then the frames after it: what the rules did
    private static void Click(WalkGame game, ref uint frame, string kind, int code)
    {
        var items = Count(game.Frame(Idle(frame++)).Scene, SceneObjectKind.Item);
        var lines = game.LastOverlay.Lines.Count;
        var target = game.Scene.TagOf(code);
        var output = game.Frame(new FrameInput(frame++, FrameMs, (ushort)WalkButtons.Use, 0, 0, code) { PickSource = PickSource.Tactical });
        var kept = WalkChecks.FrameTarget(game);
        var switches = WalkChecks.SwitchesOn(game);
        var moved = new HashSet<(int, int)>();
        for (var i = 0; i < FramesAfterClick; i++)
        {
            output = game.Frame(new FrameInput(frame++, FrameMs, 0, 0, 0, code) { PickSource = PickSource.Tactical });
            foreach (var m in output.Scene.ModelSpan)
            {
                moved.Add((m.BspId, m.Model));
            }
        }
        var newLines = game.LastOverlay.Lines.Skip(Math.Max(0, Math.Min(lines, game.LastOverlay.Lines.Count - 3))).Where(l => l.Trim().Length > 0).ToList();
        var itemsAfter = Count(output.Scene, SceneObjectKind.Item);
        var models = ScenePick.IsBspModel(code) ? string.Join(",", moved.Where(m => m.Item1 == ScenePick.BspOf(code)).Select(m => m.Item2).Order()) : "";
        Console.WriteLine($"click {kind} {code:X8} (tag {target:X8}): the frame's target {kept:X8}; items in the scene {items} -> {itemsAfter}; the building's models moved: [{models}]; switches on {switches} -> {WalkChecks.SwitchesOn(game)}; screen {output.Screen.Kind}; lines: {string.Join(" | ", newLines)}");
    }

    private static FrameInput Idle(uint frame) => new(frame, FrameMs, 0, 0, 0, ScenePick.None);

    // a test's setup: an item of the first loot kind a creature carries, dropped 1,200 units in front of the party's eye (the rules' own drop, WalkChecks.DropLoot)
    private static void DropAnItem(WalkGame game, in SceneFrame scene)
    {
        var eye = ViewPoint.Of(scene.Camera);
        var at = eye.Eye + (Vector3.Normalize(new Vector3(eye.Forward.X, 0, eye.Forward.Z)) * 1200f);
        var (kind, slot) = WalkChecks.DropLoot(game, at.X, at.Y - 600f, at.Z);
        Console.WriteLine($"dropped item kind {kind} at {Show(at)}: slot {slot}");
    }

    private static int Count(in SceneFrame scene, SceneObjectKind kind)
    {
        var n = 0;
        foreach (ref readonly var o in scene.ObjectSpan)
        {
            n += o.Kind == kind && o.Visible ? 1 : 0;
        }
        return n;
    }

    // the nearest visible object of a kind, not hung on another and not one of the party
    private static SceneObject? Nearest(in SceneFrame scene, Vector3 eye, SceneObjectKind kind, int firstId)
    {
        SceneObject? best = null;
        var bestDistance = float.MaxValue;
        foreach (ref readonly var o in scene.ObjectSpan)
        {
            var distance = Vector3.Distance(eye, new Vector3(o.Position.X, o.Position.Y, o.Position.Z));
            if (o.Kind == kind && o.Visible && o.Parent.IsNone && o.Id.Value >= firstId && distance < bestDistance)
            {
                (best, bestDistance) = (o, distance);
            }
        }
        return best;
    }

    // a little above an object's place: its body seen from above
    private static Vector3 Middle(in SceneObject o) => new(o.Position.X, o.Position.Y + 150f, o.Position.Z);

    // the BSP models of the nearest building that an entity moves (doors, gates, levers): their codes and the middle of their faces in the world
    private static List<(int Code, Vector3 At)> Doors(WalkGame game, SceneAssets assets, in SceneFrame scene, Vector3 eye)
    {
        var found = new List<(int Code, Vector3 At, int Bsp, float Distance)>();
        foreach (var placement in scene.PlacementSpan)
        {
            if (assets.Building(game.BspNames[placement.BspId]) is not { } building)
            {
                continue;
            }
            for (var model = 1; model < building.ModelBatches.Count; model++)
            {
                var code = ScenePick.BspModel(placement.BspId, model);
                if ((game.Scene.TagOf(code) & EntityTag) == 0 || Centre(building.ModelBatches[model]) is not { } centre)
                {
                    continue;
                }
                var at = centre + new Vector3(placement.Origin.X, placement.Origin.Y, placement.Origin.Z);
                found.Add((code, at, placement.BspId, Vector3.Distance(eye, at)));
            }
        }
        var nearest = found.OrderBy(f => f.Distance).Select(f => f.Bsp).FirstOrDefault(-1);
        return [.. found.Where(f => f.Bsp == nearest).OrderBy(f => f.Distance).Select(f => (f.Code, f.At))];
    }

    private static Vector3? Centre(IReadOnlyList<MeshBatch> batches)
    {
        var sum = Vector3.Zero;
        var count = 0;
        foreach (var batch in batches)
        {
            for (var at = 0; at < batch.Vertices.Length; at += MeshBatch.Stride)
            {
                sum += new Vector3(batch.Vertices[at], batch.Vertices[at + 1], batch.Vertices[at + 2]);
                count++;
            }
        }
        return count > 0 ? sum / count : null;
    }

    // a point's pixel in the picture drawn from `view`, or null behind it or off it
    private static (int X, int Y)? Project(in ViewPoint view, Vector3 at)
    {
        var c = Vector4.Transform(new Vector4(at, 1), view.ViewProjection(Width / (float)Height));
        if (c.W <= 0)
        {
            return null;
        }
        var (x, y) = ((int)((c.X / c.W + 1) * Width / 2), (int)((1 - (c.Y / c.W)) * Height / 2));
        return x is >= 0 and < Width && y is >= 0 and < Height ? (x, y) : null;
    }

    private static string Show(Vector3 v) => $"{v.X:F0},{v.Y:F0},{v.Z:F0}";
}
