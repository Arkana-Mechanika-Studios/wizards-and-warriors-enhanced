using System.Reflection;
using System.Runtime.CompilerServices;
using WW.Core.Characters;

namespace WW.Core.Composition;

/// <summary>
/// Copies of the start's mutable data, so a game never writes its start (part 10's question 2): the members' records and the event tables. Two
/// games built from one start then begin alike. A copy is deep: arrays and objects are copied field by field, strings and delegates are shared.
/// </summary>
// new: the walk's own; the original loads its records from the save each time
public static class StartCopy
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    /// <summary>A member's record, copied.</summary>
    public static PartyMember Member(PartyMember record) => Deep(record);

    /// <summary>The level's event start with its world states and tables copied (the code, the ids, the doors and the queue's records are shared).</summary>
    public static StartingEvents Events(StartingEvents events) => events with
    {
        WorldStates = [.. events.WorldStates],
        Triggers = Deep(events.Triggers),
        BoundAreas = Deep(events.BoundAreas),
        Specials = Deep(events.Specials),
        Switches = Deep(events.Switches),
    };

    /// <summary>A deep copy of an object: every field, arrays element by element; an object or array reached twice is copied once, so what the original
    /// shares stays shared in the copy (a member record's affliction and mana words are one store).</summary>
    public static T Deep<T>(T value) where T : class => (T)Copy(value, new Dictionary<object, object>(ReferenceEqualityComparer.Instance))!;

    private static object? Copy(object? value, Dictionary<object, object> copies)
    {
        if (value is null or string or Delegate)
        {
            return value;
        }
        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum)
        {
            return value;
        }
        if (!type.IsValueType && copies.TryGetValue(value, out var made))
        {
            return made;
        }
        if (value is Array array)
        {
            var copy = Array.CreateInstance(type.GetElementType()!, array.Length);
            copies[value] = copy;
            for (var i = 0; i < array.Length; i++)
            {
                copy.SetValue(Copy(array.GetValue(i), copies), i);
            }
            return copy;
        }
        var target = RuntimeHelpers.GetUninitializedObject(type);
        if (!type.IsValueType)
        {
            copies[value] = target;
        }
        for (var t = type; t is not null && t != typeof(object) && t != typeof(ValueType); t = t.BaseType)
        {
            foreach (var field in t.GetFields(Instance | BindingFlags.DeclaredOnly))
            {
                field.SetValue(target, Copy(field.GetValue(value), copies));
            }
        }
        return target;
    }
}
