using System.Reflection;
using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>A creature's whole record, and its body's values, taken over from another: a party member that stays in memory while its world is built again.</summary>
// orig: NewSpokeSegment_ (d6spoke.c): UnloadSpokeSegment_ and LoadSpokeSegment_ leave gMonster's slots 0 to 5 as they were (InitMonsters_ starts
// at slot 6); a world built again copies them whole
public static class CreatureCopy
{
    private const BindingFlags EveryField = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>Every field of <paramref name="from"/> into <paramref name="to"/>; an array's elements into the array <paramref name="to"/> holds, so whatever shares it sees them.</summary>
    public static void Into(Creature to, Creature from)
    {
        foreach (var f in typeof(Creature).GetFields(EveryField))
        {
            var value = f.GetValue(from);
            if (value is Array source && f.GetValue(to) is Array target && target.Length == source.Length && target.GetType() == source.GetType())
            {
                Array.Copy(source, target, source.Length);
                continue;
            }
            f.SetValue(to, value);
        }
    }

    /// <summary>Every value field of <paramref name="from"/>'s body into <paramref name="to"/>: the graphic object the original keeps (only its parts are freed).</summary>
    // orig: NewSpokeSegment_ (d6spoke.c); it frees the body's helmet data and parts, not the object
    public static void BodyInto(WorldObject to, WorldObject from)
    {
        // a body's own values (its place, turn, frame, state): not what it points at (its creature, its grid neighbours, its model's tables)
        foreach (var f in typeof(WorldObject).GetFields(EveryField).Where(f => f.FieldType.IsValueType))
        {
            f.SetValue(to, f.GetValue(from));
        }
    }
}
