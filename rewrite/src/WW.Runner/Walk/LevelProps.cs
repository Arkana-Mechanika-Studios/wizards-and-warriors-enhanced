using WW.Core.Composition;
using WW.Core.Physics;

namespace WW.Runner.Walk;

/// <summary>
/// The level's props and items placed in the world as the load places them, their saved switch state put back, and their sequences and texture cycles started.
/// This is rule state (the props are bodies the rules collide with and the events move), so it is made with the world, not by the scene that draws it.
/// </summary>
// orig: LoadStaticObjects_, LoadPropObject_ (scenload.c); the trees are placed first, then the saved objects
// new: the walk's single place for the load's props (the scene reads the bodies, in this order, by <see cref="WalkWorld.PlacedProps"/>)
public static class LevelProps
{
    /// <summary>Places the props, restores their saved state and starts their animations; the bodies are left on <see cref="WalkWorld.PlacedProps"/>.</summary>
    public static void Place(WalkWorld world, WalkStart start)
    {
        var bodies = new List<WorldObject>();
        foreach (var tree in start.Foliage)
        {
            if (tree.ByKind[world.FoliageKinds[tree.Record]] is { } scenic)
            {
                bodies.Add(world.Load.PlaceObject(scenic.Placed));
            }
        }
        bodies.AddRange(start.Objects.Select(scenic => world.Load.PlaceObject(scenic.Placed)));
        world.PlacedProps = bodies;
        if (world.Events is not { } events)
        {
            return;
        }
        if (start.Save?.Segment?.Events is { } saved)
        {
            SegmentProps.Restore(events.World, saved);
        }
        // LoadPropObject_ starts each prop's sequences and texture cycles as it loads it
        WalkPropAnimations.Start(world.World.TerrainObjects, start.Game.Props, events.DeedState, start.Game.FreshEntries is not null);
        // and sets its looping sound
        events.StartPropSounds(world.World.TerrainObjects, start.Game.Props);
    }
}
