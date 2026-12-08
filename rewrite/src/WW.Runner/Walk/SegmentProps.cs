using WW.Content.Saves;
using WW.Core.Events;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Runner.Walk;

/// <summary>The switch and trap prop records in a level segment. Ids follow the editor's lists in file order.</summary>
// new: packing and restoring the level prop records
public static class SegmentProps
{
    private static WorldObject? Body(EventWorld world, int id)
    {
        var tag = ObjectRef.Of(world.Ids.TagOrNone(id));
        // Both segment writers mask the tag to its low word before indexing gTerrObj.
        return world.Objects.TerrainObjects.GetValueOrDefault(tag.Index);
    }

    /// <summary>Switches with any saved polygon or a nonzero low frame word. Group zero is omitted.</summary>
    // orig: SegWrite_SwObjData_ (segwrite.c); four writes per qualifying switch
    public static IReadOnlyList<SavedSwitchProp> Switches(EventWorld world)
    {
        var records = new List<SavedSwitchProp>();
        foreach (var sw in world.Switches.Skip(1))
        {
            if (Body(world, sw.ObjectId) is not { } body)
            {
                continue;
            }
            var groups = new byte[4];
            var count = Math.Min(groups.Length, body.PolygonGroups.Length);
            for (var i = 1; i < count; i++)
            {
                groups[i] = body.PolygonGroups[i];
            }
            var flag = (short)(groups.Any(g => g != 0) ? 1 : 0);
            var frame = unchecked((short)body.Frame);
            if (frame != 0 || flag != 0)
            {
                records.Add(new(sw.ObjectId, flag, frame, groups));
            }
        }
        return records;
    }

    /// <summary>Trap props with a nonzero low frame word or a hidden lid.</summary>
    // orig: SegWrite_TrObjData_ (segwrite.c); three writes per qualifying trap
    public static IReadOnlyList<SavedTrapProp> Traps(EventWorld world, IEnumerable<Core.Items.Trap> traps)
    {
        var records = new List<SavedTrapProp>();
        foreach (var trap in traps)
        {
            if (Body(world, trap.ObjectId) is not { } body)
            {
                continue;
            }
            var hidden = body.PolygonGroups.ElementAtOrDefault(1) == 0 ? 1 : 0;
            var frame = unchecked((short)body.Frame);
            if (frame != 0 || hidden != 0)
            {
                records.Add(new(trap.ObjectId, frame, hidden));
            }
        }
        return records;
    }

    /// <summary>Applies the level's switch defaults, then the saved switch records followed by the trap records.</summary>
    // orig: LoadSwitches_ (events.c), SegRead_SwObjData_ and SegRead_TrObjData_ (segwrite.c)
    public static void Restore(EventWorld world, SegmentEvents saved)
    {
        foreach (var sw in world.Switches.Skip(1))
        {
            if (!sw.InitiallyOn || sw.ObjectId == 0 || !ObjectRef.Of(world.Ids.TagOrNone(sw.ObjectId)).IsProp || Body(world, sw.ObjectId) is not { } prop)
            {
                continue;
            }
            if ((sw.Flags & 1) != 0 && prop.Sequences.Count > 0)
            {
                prop.Frame = prop.Sequences[0].Last;
            }
            if ((sw.Flags & 8) != 0)
            {
                prop.SetPolygonGroup(1, 1);
            }
        }
        foreach (var sw in saved.SwitchProps)
        {
            if (Body(world, sw.ObjectId) is { } body)
            {
                body.Frame = sw.Frame;
                for (var i = 1; sw.HidesPolygons != 0 && i < sw.Hidden.Count; i++)
                {
                    if (sw.Hidden[i] != 0)
                    {
                        body.SetPolygonGroup(i, 1);
                    }
                }
            }
        }
        foreach (var trap in saved.TrapProps)
        {
            if (Body(world, trap.ObjectId) is { } body)
            {
                body.Frame = trap.Frame;
                if (trap.Hidden != 0)
                {
                    body.SetPolygonGroup(1, 0);
                }
            }
        }
    }
}
