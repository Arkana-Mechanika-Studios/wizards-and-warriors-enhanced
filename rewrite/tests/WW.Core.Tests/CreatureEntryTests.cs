using System.Collections;
using System.Reflection;
using WW.Core.Physics;

namespace WW.Core.Tests;

/// <summary>
/// The made creature's record: <see cref="Creature.Clear"/> is <c>MonsterEntry_</c>'s memset, so every field must read as zero bytes after
/// it. The fields are found by reflection, so a field added to the creature later and not cleared fails here. The set-up's rules are function-tested
/// (fq_cs_specs_replay4).
/// </summary>
public sealed class CreatureEntryTests
{
    /// <summary>Every public field and settable property of a creature filled with non-zero values reads as zero (or null) after Clear.</summary>
    [Fact]
    public void ClearLeavesEveryFieldZero()
    {
        var c = new Creature();
        Fill(c);
        c.Clear();
        var notZero = Members().Where(m => !IsZero(Value(m, c))).Select(m => m.Name).ToList();
        for (var i = 0; i < c.MemberAfflictions.Length; i++)
        {
            if (c.MemberAfflictions[i] != 0)
            {
                notZero.Add($"MemberAfflictions[{i}]");
            }
        }
        Assert.Empty(notZero);
    }

    // the creature's state: its public instance fields and the properties that hold arrays (the computed views over them are not state)
    private static IEnumerable<MemberInfo> Members() =>
        typeof(Creature).GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>()
            .Concat(typeof(Creature).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.PropertyType.IsArray));

    private static object? Value(MemberInfo m, Creature c) => m is FieldInfo f ? f.GetValue(c) : ((PropertyInfo)m).GetValue(c);

    // every value type field set to a non-zero value, every array's elements too, the references given a value where the type can be made
    private static void Fill(Creature c)
    {
        foreach (var f in typeof(Creature).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            if (NonZero(f.FieldType) is { } v)
            {
                f.SetValue(c, v);
            }
        }
        foreach (var p in typeof(Creature).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.PropertyType.IsArray))
        {
            var array = (Array)p.GetValue(c)!;
            for (var i = 0; i < array.Length; i++)
            {
                if (NonZero(array.GetType().GetElementType()!) is { } v)
                {
                    array.SetValue(v, i);
                }
            }
        }
        for (var i = 0; i < c.MemberAfflictions.Length; i++)
        {
            c.MemberAfflictions[i] = 7;
        }
        c.Type = new CreatureType(1, 1, 1, 1, 1);
    }

    private static object? NonZero(Type t) => t switch
    {
        _ when t == typeof(bool) => true,
        _ when t == typeof(Vec3) => new Vec3(1f, 2f, 3f),
        _ when t == typeof(Mat3) => Mat3.Identity,
        _ when t.IsEnum => Enum.ToObject(t, 1),
        _ when t.IsPrimitive => Convert.ChangeType(1, t),
        _ when t.IsValueType && Nullable.GetUnderlyingType(t) is null => Activator.CreateInstance(t),
        _ => null,
    };

    private static bool IsZero(object? v) => v switch
    {
        null => true,
        IList list => list.Cast<object?>().All(IsZero),
        Vec3 p => p == default,
        Mat3 m => m == default,
        _ when v.GetType().IsValueType => v.Equals(Activator.CreateInstance(v.GetType())),
        _ => false,
    };
}
