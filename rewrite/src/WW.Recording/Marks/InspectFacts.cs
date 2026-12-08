using System.Globalization;
using WW.Core.World;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Recording.Marks;

/// <summary>
/// What the game knows about the pick under a point of the world: the scene's object or building the renderer found, the game's tag of it and its record.
/// The interface's facts come from the skin (the host adds them); the same pick and the same frame give the same facts in a live run and in a replay.
/// </summary>
// new: not in the original; reads the renderer's pick codes and the game's records for the inspect overlay and the glitch marks
public static class InspectFacts
{
    // whole numbers (a negative zero is a zero), a place as "x 1, y 2, z 3" so that a comma never reads as a decimal point in the game's font
    private static string Num(float v) => (MathF.Round(v) + 0f).ToString("F0", CultureInfo.InvariantCulture);

    private static string Triple(float x, float y, float z) => $"x {Num(x)}, y {Num(y)}, z {Num(z)}";

    /// <summary>The facts of the world's pick <paramref name="pick"/> in the frame's <paramref name="scene"/>.</summary>
    // orig: gTargetId's kind bits (drawTri_, d_span.c; WalkScene.TagOf): the pick's tag names the creature, item, prop or entity
    public static PointFacts Of(WalkGame game, in SceneFrame scene, int pick)
    {
        if (pick == ScenePick.None)
        {
            return PointFacts.Nothing;
        }
        var tag = game.Scene.TagOf(pick);
        var tagText = tag == 0 ? "" : tag.ToString("X8", CultureInfo.InvariantCulture);
        return ScenePick.IsBspModel(pick) ? Building(game, scene, pick, tag, tagText) : Thing(game, scene, pick, tag, tagText);
    }

    // a model of a placed building: its file, the model number and the entity that moves it (a door, a lever)
    private static PointFacts Building(WalkGame game, in SceneFrame scene, int pick, uint tag, string tagText)
    {
        int bsp = ScenePick.BspOf(pick), model = ScenePick.ModelOf(pick);
        var name = bsp < game.BspNames.Count ? game.BspNames[bsp] : "?";
        var place = "";
        foreach (ref readonly var p in scene.PlacementSpan)
        {
            if (p.BspId == bsp)
            {
                place = "origin " + Triple(p.Origin.X, p.Origin.Y, p.Origin.Z);
            }
        }
        var entity = tag == 0 ? "" : $"entity {(tag & ObjectRef.IndexMask).ToString(CultureInfo.InvariantCulture)}, ";
        return new PointFacts(tag == 0 ? "building" : "entity (door, gate or lever)", pick, tagText, name, name + ".bsp (textures .twd, lights .lf and .ls)", "",
            $"{entity}building {bsp}, model {model}", place, "", "");
    }

    // an object of the scene: a creature, an item, a prop or an effect
    private static PointFacts Thing(WalkGame game, in SceneFrame scene, int pick, uint tag, string tagText)
    {
        var found = Find(scene, pick);
        var (file, overlays) = found is { } o && o.ModelId >= 0 && o.ModelId < game.ModelNames.Count ? ModelCostume.Split(game.ModelNames[o.ModelId]) : ("", []);
        var reference = new ObjectRef(tag);
        var kind = tag == 0 ? "effect or part" : reference.IsCreature ? "creature" : reference.IsItem ? "item" : reference.IsProp ? "prop" : "object";
        var place = found is { } at ? Triple(at.Position.X, at.Position.Y, at.Position.Z) : "";
        var light = found is { } lit ? $"light {lit.Light}, point light {lit.PointLight}" : "";
        var record = Record(game, reference, ref place);
        return new PointFacts(kind, pick, tagText, Path.GetFileNameWithoutExtension(file), file, string.Join('.', overlays), record, place, light, "");
    }

    private static SceneObject? Find(in SceneFrame scene, int pick)
    {
        foreach (ref readonly var o in scene.ObjectSpan)
        {
            if (o.Id.Value == pick)
            {
                return o;
            }
        }
        foreach (ref readonly var o in scene.FarObjectSpan)
        {
            if (o.Id.Value == pick)
            {
                return o;
            }
        }
        return null;
    }

    // the game's record of the creature, item or prop: its slot, and what the world keeps of it
    private static string Record(WalkGame game, ObjectRef reference, ref string place)
    {
        var world = game.World.World;
        var slot = reference.Index;
        if (reference.IsCreature && world.CreatureObjects.TryGetValue(slot, out var body))
        {
            place += $", tile {body.TileX} {body.TileZ}";
            return body.Creature is { } c ? $"creature slot {slot}, level {c.Level}, hit points {c.HitPoints}/{c.MaxHitPoints}" : $"creature slot {slot}";
        }
        if ((reference.IsItem || reference.IsProp) && world.TerrainObjects.TryGetValue(slot, out var thing))
        {
            place += $", tile {thing.TileX} {thing.TileZ}";
            return $"{(reference.IsItem ? "item" : "prop")} slot {slot}";
        }
        return reference.Value == 0 ? "" : $"slot {slot}";
    }

    /// <summary>Where the camera and the party are: the level, the eye and the leader's place.</summary>
    public static string Camera(WalkGame game, in SceneFrame scene)
    {
        var eye = scene.Camera.Position;
        var leader = game.Scene.Leader.Position;
        return $"level {scene.Spoke}, eye {Triple(eye.X, eye.Y, eye.Z)}, party at {Triple(leader.X, leader.Y, leader.Z)}";
    }
}
