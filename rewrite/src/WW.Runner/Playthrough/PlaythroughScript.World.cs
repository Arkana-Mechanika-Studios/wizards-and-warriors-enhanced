using WW.Core;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Playthrough;

// The playthrough's steps in the world: level 0 from the gate, the crypt's door, the crypt built fresh and left at once by its lever.
// new: no original counterpart; the playthrough's player
public sealed partial class PlaythroughScript
{
    private const int CryptSpoke = 1, ChamberLever = 1, CryptLever = 21, LevelTurns = 4000, FirstCreature = 6;
    private const int WalkFrames = 90, SettleFrames = 30;
    private const uint EntityTag = 0x80000000;
    private const int PerBsp = 100000, BspShift = 16, MostBsps = 64, MostModels = 512, MostObjects = 40000;


    private const int OuterDoorLever = 6, DoorFrames = 120;
    private const float Near = 400f;

    private WalkGame Walk => _view.Walk ?? throw Break("no walk");


    // the level's number as the events hold it
    private int Spoke => Walk.World.Events?.World.States.Spoke ?? -1;

    // the world: level 0 at the gate's entry, a walk forward; the crypt's chamber; its lever, and the crypt built fresh
    private IEnumerable<FrameInput> TheWorld()
    {
        Begin("level 0");
        foreach (var t in Until(() => _view.Walk is not null, LevelTurns, "the walk"))
        {
            yield return t;
        }
        foreach (var t in Hold(WalkButtons.None, SettleFrames).Concat(Hold(WalkButtons.Forward, WalkFrames)))
        {
            yield return t;
        }
        var leader = Leader();
        Note(Step, $"level {Spoke}, {Walk.World.World.Party.Count} members, walked to {leader.X:F0}, {leader.Z:F0}; level 1 has {(Walk.Folder.Segment(CryptSpoke) is null ? "no segment" : "a segment")}");
        // through the valleys to the crypt's outer door, its lever, the stair down to the chamber
        Begin("the crypt's door");
        foreach (var t in WalkThrough(ToChamber, Near).Concat(ClickSwitch(OuterDoorLever)).Concat(Hold(WalkButtons.None, DoorFrames))
            .Concat(WalkThrough(IntoTheChamber, StairNear)))
        {
            yield return t;
        }
        foreach (var t in Hold(WalkButtons.None, SettleFrames).Concat(ClickSwitch(ChamberLever)).Concat(Until(() => Spoke == CryptSpoke, LevelTurns, "the crypt")))
        {
            yield return t;
        }
        var living = Enumerable.Range(FirstCreature, Math.Max(0, Walk.World.Creatures.Count - FirstCreature)).Count(s => Walk.World.Creatures[s].InUse != 0);
        Note(Step, $"the lever: level {Spoke} entered, {living} creatures in it");
        // the crypt's own lever beside the place the party comes down at, at once (its skeletons come to the entrance: a new party is no match for them):
        // the crypt written and left, the party back in level 0's chamber
        Begin("the crypt");
        foreach (var t in Hold(WalkButtons.None, SettleFrames).Concat(ClickSwitch(CryptLever)).Concat(Until(() => Spoke == 0, LevelTurns, "level 0 from the crypt")))
        {
            yield return t;
        }
        Note(Step, $"the crypt's lever: level {Spoke}");
    }

    private Vec3 Leader() => Walk.World.Creatures[Walk.World.World.Party[0]].Position;

    // a left click one pixel inside an element of the world's interface, then a quiet frame
    private IEnumerable<FrameInput> ClickArea(ScreenArea area)
    {
        yield return At((short)(area.Left + 1), (short)(area.Top + 1), PointerButtons.LeftPressed | PointerButtons.LeftHeld);
        yield return Idle();
    }

    // the distance across the ground (x and z)
    private static float Distance(Vec3 a, Vec3 b) => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));

    // frames with buttons held
    private IEnumerable<FrameInput> Hold(WalkButtons held, int frames)
    {
        for (var n = 0; n < frames; n++)
        {
            yield return At(_x, _y, PointerButtons.None, held: held);
        }
    }

    // a click on a switch of the level: its BSP entity's surface or its prop, found in the scene by the tag the picture leaves
    private IEnumerable<FrameInput> ClickSwitch(int number)
    {
        var sw = Walk.World.Events!.World.Switches[number];
        var tag = sw.IsEntity != 0 ? EntityTag | (uint)((sw.ObjectId / PerBsp) << BspShift) | (uint)(sw.ObjectId % PerBsp) : (uint)Walk.World.Events.World.Ids.Tag(sw.ObjectId);
        var pick = PickOf(tag) ?? throw Break($"switch {number} (tag {tag:X8}) is not in the scene");
        return ClickOn(pick);
    }

    // the pick code whose tag is the given one: the BSP models' surfaces, then the objects
    private int? PickOf(uint tag)
    {
        var scene = Walk.Scene;
        if ((tag & EntityTag) != 0)
        {
            for (var bsp = 0; bsp < MostBsps; bsp++)
            {
                for (var model = 0; model < MostModels; model++)
                {
                    if (scene.TagOf(ScenePick.BspModel(bsp, model)) == tag)
                    {
                        return ScenePick.BspModel(bsp, model);
                    }
                }
            }
            return null;
        }
        for (var p = 0; p < MostObjects; p++)
        {
            if (scene.TagOf(p) == tag)
            {
                return p;
            }
        }
        return null;
    }

}
