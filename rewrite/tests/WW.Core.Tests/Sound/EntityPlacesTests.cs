using WW.Core.Collision;
using WW.Core.Events;
using WW.Core.Sound;

namespace WW.Core.Tests.Sound;

/// <summary>An entity's place in the world: the middle of its model's box, in the BSP's units scaled by 16 and moved by the BSP's own place.</summary>
public sealed class EntityPlacesTests
{
    private static BspEntities Bsp() => new(
        [new BspEntity { Type = 1, EntityId = 7, Model = 1 }],
        [.. Enumerable.Repeat((short)-1, 4096).Select((v, i) => i == 7 ? (short)0 : v)],
        [new PlacedModel(default, default, default, false, default, Mat3.Identity, false),
         new PlacedModel(new Vec3(-4f, 0f, 10f), new Vec3(4f, 8f, 14f), default, false, default, Mat3.Identity, true)],
        new Vec3(1000f, 2000f, 3000f));

    /// <summary>The middle is half the size added to the smallest corner; the world's place is that times 16 plus the origin.</summary>
    [Fact]
    public void TheMiddleOfTheModelIsPlacedInTheWorld()
    {
        Assert.Equal(new Vec3(1000f, 2000f + 64f, 3000f + 192f), EntityPlaces.WorldPosition(Bsp(), 7));
    }

    /// <summary>An id with no entity is the point zero, not moved.</summary>
    [Fact]
    public void AnUnknownIdIsTheOrigin()
    {
        Assert.Equal(default, EntityPlaces.WorldPosition(Bsp(), 8));
        Assert.Equal(default, EntityPlaces.WorldPosition(Bsp(), -1));
    }
}

/// <summary>The sounds of an NPC script's change of a member's sheet (MODPC).</summary>
public sealed class NpcChangeSoundsTests
{
    /// <summary>Hit points up and down, no change, an ability or a skill, the poison.</summary>
    [Theory]
    [InlineData(1, 5, 10)]
    [InlineData(1, -5, 62)]
    [InlineData(1, 0, -1)]
    [InlineData(2, 3, 61)]
    [InlineData(5, 11, 61)]
    [InlineData(9, 2, 61)]
    [InlineData(10, 3, 59)]
    [InlineData(11, 3, -1)]
    public void EachChangeHasItsSound(int kind, int value, int sound) => Assert.Equal(sound, NpcChangeSounds.Of(kind, value));
}
