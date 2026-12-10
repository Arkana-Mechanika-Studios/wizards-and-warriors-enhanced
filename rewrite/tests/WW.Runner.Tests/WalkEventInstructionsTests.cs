using WW.Core;
using WW.Core.Events;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk on the user's save: the events' 51 instructions run through the <see cref="EventInstructions"/>,
/// their callees answered by the walk (<c>WalkEventDeedSeams</c>). The save's level has a magic fire (trigger 16, bound areas 11 to 16: MAGICFIRE 3, then
/// MOVETONAV) and ladders (LADDER, trigger 44 on bound area 36 among others). Every check reads the C# state.
/// </summary>
// new: replaces nothing in the original; the walk's check of the events' instructions
public sealed class WalkEventInstructionsTests
{
    private const int FireTrigger = 16;
    internal const int LadderObjectId = 1100025;

    // inside bound area 11, the fire's first box
    internal static readonly float[] AtTheFire = [152600f, 1000f, 263700f, 512f];

    private static void Frames(WalkGame game, ref uint n, int count)
    {
        for (var i = 0; i < count; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        }
    }

    /// <summary>The walk's event machine holds the instructions' table: every one of the 51 opcodes has a handler, so none goes to the stand-in seam.</summary>
    [Fact]
    public void TheMachineHasTheInstructions()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var instructions = game.World.Events!.Instructions;
        int[] ops = [0x12, 0x17, 0x19, 0x1B, 0x1C, 0x1E, 0x26, 0x27, 0x28, 0x29, 0x2A, 0x2C, 0x2D, 0x2E, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x39, 0x3A, 0x3B, 0x3C,
            0x3D, 0x3E, 0x3F, 0x40, 0x41, 0x42, 0x43, 0x44, 0x45, 0x46, 0x47, 0x48, 0x49, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F, 0x50, 0x51, 0x52, 0x53, 0x54, 0x55, 0x56];
        Assert.Equal(51, ops.Length);
        Assert.All(ops, op => Assert.True(instructions.Handles(op), $"opcode {op:X2}"));
        Assert.Equal(32, game.World.Events.DeedState.Fires.Count);
        Assert.Equal(32, game.World.Events.DeedState.Pools.Count);
        Assert.Same(game.World.ReadyModes, game.World.Events.DeedState.ReadyMode);
    }

    /// <summary>
    /// The party stands in the magic fire: <c>InFire_</c>'s C# burns the members at the fire's period (their hit points drop, the fire's line is said, the fire's
    /// flag and timer run), and no instruction is left to the stand-in.
    /// </summary>
    [Fact]
    public void TheMagicFireBurnsThePartyThroughInFire()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, AtTheFire));
        var before = Enumerable.Range(0, 6).Sum(m => game.World.Creatures[m].HitPoints);
        uint n = 0;
        Frames(game, ref n, 120);
        var events = game.World.Events!;
        Assert.Equal(3, events.World.Triggers[FireTrigger].Data[events.World.Code.Signed(events.World.Triggers[FireTrigger].Code + 4)]);
        Assert.True(Enumerable.Range(0, 6).Sum(m => game.World.Creatures[m].HitPoints) < before);
        Assert.Contains(game.World.Messages!.Sent, l => l.StartsWith("Mystic Fire Burns ", StringComparison.Ordinal));
        Assert.Contains(1, events.World.FireFlag);
        Assert.Empty(events.NotDone);
    }

    /// <summary>
    /// The steered member walks up to a ladder object facing it: the ladder's bound area sets off LADDER, and <c>LadderClimb_</c>'s C# makes it take hold (it
    /// floats and touches a ladder) on some frame.
    /// </summary>
    [Fact]
    public void ALadderTakesHoldOfAMemberFacingIt()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var probe = new WalkGame(start);
        var ladder = probe.World.World.TerrainObjects[probe.World.Events!.World.Ids.Slot(LadderObjectId)].Position;
        var game = new WalkGame(LevelLoader.Placed(start, ByTheLadder(ladder)));
        var steered = start.Game.Steered;
        var held = false;
        uint n = 0;
        for (var i = 0; i < 60 && !held; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
            held = (game.World.Creatures[steered].Flags2 & MoveFlags2.Ladder) != 0;
        }
        Assert.True(held);
        Assert.Empty(game.World.Events!.NotDone);
    }

    // 300 units south of the ladder, facing it
    internal static float[] ByTheLadder(Vec3 ladder)
    {
        var x = ladder.X;
        var z = ladder.Z - 300f;
        var heading = CreatureMotion.Heading((int)x, (int)z, (int)ladder.X, (int)ladder.Z);
        return [x, ladder.Y + 1000f, z, heading];
    }
}
