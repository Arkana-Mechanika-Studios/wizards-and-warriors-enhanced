using WW.Core.Physics;

namespace WW.Core.Tests;

/// <summary>
/// A turning object as the original makes it and as a save keeps it
/// (<c>RObj_Write_</c>, <c>RObj_Read_</c>).
/// </summary>
public sealed class TurningObjectTests
{
    private static readonly TurningModel Model = new("(test)", null!);

    /// <summary>A ship's four profiles start as PhysicsBody_Init_'s cases 0, 2, 1 and 3, at +16, +24, +32 and +40; it turns +1 when aground.</summary>
    [Fact]
    public void AShipStartsItsFourProfiles()
    {
        var t = TurningObject.Make(Model, new WorldObject(), 2);
        Assert.Equal(1, t.TurnDirection);
        Assert.Equal(new MotionProfile(250f, 0f, 0f, -250f, 1f, 1f, 250f), t.Bodies![0].State);
        Assert.Equal(new MotionProfile(10f, 0f, 0f, (float)(-10.0 / 1.5), 1.5f, 1f, 10f), t.Bodies[1].State);
        Assert.Equal(new MotionProfile(3f, 0f, 0f, -1.5f, 2f, 1f, 3f), t.Bodies[2].State);
        Assert.Equal(new MotionProfile(0f, 10f, 0f, (float)(10.0 / 0.75), 0.75f, 1f, 0f), t.Bodies[3].State);
    }

    /// <summary>A wreck (flag 1) has no profiles, turns 0, and a save keeps only its flags.</summary>
    [Fact]
    public void AWreckHasNoProfiles()
    {
        var t = TurningObject.Make(Model, new WorldObject(), 1);
        Assert.Null(t.Bodies);
        Assert.Equal(new SavedTurning(1, null), t.Saved());
    }

    /// <summary>What a save kept is laid over a new ship: the flags, heave, roll, pitch, turn and the first three profiles; the fourth keeps its start.</summary>
    [Fact]
    public void ASavedShipComesBackAsItWasSaved()
    {
        var was = TurningObject.Make(Model, new WorldObject(), 2);
        was.SetPhysics(0.7f);
        was.TurnDirection = -1;
        var saved = was.Saved();
        var now = TurningObject.Make(Model, new WorldObject(), 2);
        now.Restore(saved);
        Assert.Equal(saved, now.Saved());
        Assert.Equal(was.Bodies![1].State, now.Bodies![1].State);
        Assert.Equal(PhysicsBody.Initial(3).State, now.Bodies[3].State);
    }
}
