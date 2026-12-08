using WW.Core;
using WW.Core.Atmosphere;
using WW.Core.World;
using WW.HostApi;

namespace WW.Runner.Playthrough;

// The playthrough's aim at a thing of the world: where it stands, where the original's main view shows it, and the view turned toward it, so that a click
// lands on it as a player's would (the input script for the original clicks at that point: WW.Runner.Crawl.PlaythroughCrawl).
// new: no original counterpart; the playthrough's player
public sealed partial class PlaythroughScript
{
    // the world's view on the screen (InitStuff_'s: from column 100, 440 by 374) and a margin kept from its edges
    private const float ViewLeft = 100f, ViewRight = 540f, ViewBottom = 374f, ViewMargin = 24f, NearestDepth = 128f;
    // the angle (radians) within which a thing counts as in front, and the most frames a turn toward it takes
    private const double FacingAngle = 0.25;
    private const int MostFacingFrames = 200;
    // how far above its place (its feet, its base) the middle of a creature, a prop and an item lies, roughly: where the click aims
    private const float CreatureLift = 500f, PropLift = 150f, ItemLift = 40f;

    // where a thing stands, by the tag its picture leaves: a door's or a lever's BSP model (its box's middle), a creature, an item or a prop (its middle)
    private Vec3? PlaceOf(uint tag)
    {
        var world = Walk.World;
        if ((tag & ObjectRef.EntityTag) != 0)
        {
            var bsp = (int)((tag >> BspShift) & 0x7FFF);
            if (world.Events?.Doors.TryGetValue(bsp, out var doors) != true)
            {
                return null;
            }
            var entity = doors!.Entities.FirstOrDefault(e => (e.EntityId & 0xFFFF) == (tag & 0xFFFF));
            if (entity is null || entity.Model >= doors.Models.Length)
            {
                return null;
            }
            var box = doors.Models[entity.Model];
            const float BspToWorld = 16f;
            return new Vec3(doors.Origin.X + ((box.Mins.X + box.Maxs.X) / 2f * BspToWorld), doors.Origin.Y + ((box.Mins.Y + box.Maxs.Y) / 2f * BspToWorld),
                doors.Origin.Z + ((box.Mins.Z + box.Maxs.Z) / 2f * BspToWorld));
        }
        var thing = ObjectRef.Of((int)tag);
        if (thing.IsItem)
        {
            return world.ItemObjects.Exists(thing.Index) ? world.ItemObjects.Objects[thing.Index]!.Place with { Y = world.ItemObjects.Objects[thing.Index]!.Place.Y + ItemLift } : null;
        }
        var body = thing.IsCreature ? world.World.CreatureObjects.GetValueOrDefault(thing.Index) : world.World.TerrainObjects.GetValueOrDefault(thing.Index);
        return body is null ? null : body.Position with { Y = body.Position.Y + (thing.IsCreature ? CreatureLift : PropLift) };
    }

    // the point of the original's main view (game pixels) where a place shows, or null when it is behind the viewer or near the view's edges
    // orig: Camera_TransformVert_, Camera_ProjectVert_ (camera.c); C# (Rain.ToView, Rain.Project)
    private (short X, short Y)? ScreenPoint(Vec3 at)
    {
        var v = Rain.ToView(Walk.World.Camera, at);
        if (v.Z < NearestDepth)
        {
            return null;
        }
        var (x, y) = Rain.Project(v);
        return x < ViewLeft + ViewMargin || x > ViewRight - ViewMargin || y < ViewMargin || y > ViewBottom - ViewMargin ? null : ((short)MathF.Round(x), (short)MathF.Round(y));
    }

    // the view's angle to a place (radians, positive to the right)
    private double AngleTo(Vec3 at)
    {
        var v = Rain.ToView(Walk.World.Camera, at);
        return Math.Atan2(v.X, v.Z);
    }

    // the view turned (keypad 4 or 6 held) until the place lies in front and shows in the view
    private IEnumerable<FrameInput> Face(Vec3 at)
    {
        for (var n = 0; Math.Abs(AngleTo(at)) > FacingAngle || ScreenPoint(at) is null; n++)
        {
            if (n >= MostFacingFrames)
            {
                throw Break($"the place {at.X:F0}, {at.Y:F0}, {at.Z:F0} does not show in the view (angle {AngleTo(at):F2})");
            }
            yield return At(_x, _y, PointerButtons.None, held: AngleTo(at) > 0 ? WalkButtons.TurnRight : WalkButtons.TurnLeft);
        }
    }

    // a click on a thing of the world by its pick: the view turned toward it, the pointer on its middle, then a quiet frame
    private IEnumerable<FrameInput> ClickOn(int pick)
    {
        var tag = Walk.Scene.TagOf(pick);
        var at = PlaceOf(tag) ?? throw Break($"the thing of pick {pick} (tag {tag:X8}) has no place");
        foreach (var t in Face(at))
        {
            yield return t;
        }
        var (x, y) = ScreenPoint(at)!.Value;
        yield return At(x, y, PointerButtons.None, held: WalkButtons.Use, pick: pick);
        yield return Idle();
    }
}
