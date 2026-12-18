using System.Reflection;
using WW.Runner.Walk;

namespace WW.Architecture.Tests;

/// <summary>
/// The seat rules of multiplayer round R1: one world, a front per player. A player's front (the world
/// screen's interface, an open sheet, an open question, the screen buffers a frame's screen points into) lives in <see cref="WalkSeat"/>, never in the
/// game beside the world, so a second player's input can reach only that player's screen. The host's own screens (the save screen) stay the game's.
/// </summary>
// new: replaces nothing in the original; the gate of the seats
public sealed class SeatRulesTests
{
    // the types of a player's front: a field of one of these on the game would be one front shared by every player
    private static readonly string[] FrontTypes =
        ["WW.Core.Composition.WalkInterface", "WW.Core.Composition.WalkSheet", "WW.Core.Screens.ButtonRequest", "WW.Runner.Screens.ScreenFrameBuffer"];

    /// <summary>The walk's game holds no player's front of its own: its seats hold them.</summary>
    [Fact]
    public void APlayersFrontLivesInTheSeat()
    {
        var fields = typeof(WalkGame).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Where(f => FrontTypes.Contains(Unwrapped(f.FieldType).FullName)).Select(f => $"{f.Name} : {f.FieldType.Name}").ToList();
        Assert.True(fields.Count == 0, "a player's front on WalkGame instead of WalkSeat:\n" + string.Join("\n", fields));
    }

    /// <summary>The scan sees the seat's front: the seat holds each of the front's types, so the rule above is not empty by accident.</summary>
    [Fact]
    public void TheSeatHoldsTheFront()
    {
        var held = typeof(WalkSeat).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => Unwrapped(f.FieldType).FullName).ToHashSet();
        Assert.All(FrontTypes, t => Assert.Contains(t, held));
    }

    private static Type Unwrapped(Type type) => Nullable.GetUnderlyingType(type) ?? type;
}
