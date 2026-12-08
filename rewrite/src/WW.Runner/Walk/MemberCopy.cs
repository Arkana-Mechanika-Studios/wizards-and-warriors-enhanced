using System.Reflection;
using WW.Core.Characters;

namespace WW.Runner.Walk;

/// <summary>
/// A member's record taken over field by field into another (its arrays copied into the other's, so that what holds them keeps them): the walk's record
/// takes the whole record a level-up ran on.
/// </summary>
// new: no original counterpart (the original has one record a member); the walk keeps a partial record that a save lays over the saved bytes
internal static class MemberCopy
{
    /// <summary>Every public field and property of <paramref name="from"/> into <paramref name="to"/>: arrays element by element, the rest by value.</summary>
    public static void Into(PartyMember from, PartyMember to)
    {
        foreach (var f in typeof(PartyMember).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            Take(f.GetValue(from), f.GetValue(to), v => f.SetValue(to, v), f.IsInitOnly);
        }
        foreach (var p in typeof(PartyMember).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanRead && p.GetIndexParameters().Length == 0))
        {
            Take(p.GetValue(from), p.GetValue(to), v => p.SetValue(to, v), !p.CanWrite);
        }
    }

    private static void Take(object? value, object? into, Action<object?> set, bool readOnly)
    {
        if (value is Array source && into is Array target && source.Length == target.Length && source.Rank == 1)
        {
            if (source.GetType().GetElementType()!.IsValueType || source.GetType().GetElementType() == typeof(string))
            {
                Array.Copy(source, target, source.Length);
            }
            else
            {
                for (var i = 0; i < source.Length; i++)
                {
                    TakeItem(source.GetValue(i), target, i);
                }
            }
        }
        else if (!readOnly)
        {
            set(value);
        }
    }

    // an array of objects (the items): each object's fields copied into the one in place, or the object itself where there is none
    private static void TakeItem(object? value, Array target, int index)
    {
        if (value is null || target.GetValue(index) is not { } held || held.GetType() != value.GetType() || value.GetType().IsValueType)
        {
            target.SetValue(value, index);
            return;
        }
        foreach (var f in value.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Where(f => !f.IsInitOnly))
        {
            f.SetValue(held, f.GetValue(value));
        }
    }
}
