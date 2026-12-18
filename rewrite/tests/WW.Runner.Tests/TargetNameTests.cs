using WW.Core;
using WW.Core.Composition;
using WW.Core.World;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>The name at the pointer (DrawTargetName_): an item, a prop, a ship's part, a BSP entity, and a ship's creature, which shows none.</summary>
// orig: DrawTargetName_ (d6spoke.c); GetBspEntityName_ (bentname.c)
public sealed class TargetNameTests
{
    private const int ShipWord = 5007;

    private static (WalkGame Game, WorldValues Values, WalkStart Start)? Open()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return null;
        var game = new WalkGame(start);
        return (game, new WorldValues(game.World, start.Game, _ => 0), start);
    }

    [Fact]
    public void ABspEntityIsNamedByTheGamesTableAndAnUnnamedOneNot()
    {
        if (Open() is not var (game, values, start))
            return;
        var member = game.World.Steered;
        var spoke0Door = 0x80000000u | (4u << 16) | 2;           // the table's row 0: spoke 0, key 400,002
        Assert.Equal("SHAMAN'S DOOR", values.Parchment(member, spoke0Door).Text("target.name"));
        Assert.True(game.World.EntityNamed(spoke0Door));
        var unnamed = 0x80000000u | (4u << 16) | 3;
        Assert.Equal("", values.Parchment(member, unnamed).Text("target.name"));
        Assert.False(game.World.EntityNamed(unnamed));
        Assert.Equal(29, start.Game.EntityNames.Count);
    }

    [Fact]
    public void APropIsNamedWhereItsTypeHasTheNameBitAndAShipPartByTheGamesWord()
    {
        if (Open() is not var (game, values, start))
            return;
        var member = game.World.Steered;
        var named = start.Game.Props.First(p => (p.Value.Kind & 4) != 0);
        Assert.Equal(named.Value.Name.ToUpperInvariant(), values.Parchment(member, ObjectRef.Prop(named.Key).Value).Text("target.name"));
        var plain = start.Game.Props.First(p => (p.Value.Kind & 4) == 0);
        Assert.Equal("", values.Parchment(member, ObjectRef.Prop(plain.Key).Value).Text("target.name"));
        var ship = ObjectRef.ShipPartTag | 0u;
        Assert.Equal(start.Game.Texts!.Strings.Text(ShipWord).ToUpperInvariant(), values.Parchment(member, ship).Text("target.name"));
    }

    [Fact]
    public void AnItemLyingInTheWorldIsNamedByItsKind()
    {
        if (Open() is not var (game, values, start))
            return;
        var member = game.World.Steered;
        const int Kind = 1;
        var made = game.World.ItemObjects.Create(Kind, new Vec3(0, 0, 0), default, false);
        Assert.Equal(start.Game.Texts!.KindNames[Kind].ToUpperInvariant(), values.Parchment(member, ObjectRef.Item(made.Slot).Value).Text("target.name"));
    }

    /// <summary>
    /// An item the level's load filed (the level's own, or one a save's segment brought back) is named by its kind as one made in play is: the original reads the
    /// terrain object's data word. 1.1.2 crashed here (issue #4): the walk's kinds knew only the items made in play, and the name read the kind table at -1.
    /// </summary>
    // orig: DrawTargetName_ (d6spoke.c); the item's name from gTerrObjData[slot]
    [Fact]
    public void AnItemTheLoadFiledIsNamedByItsKind()
    {
        if (Open() is not var (game, values, start))
            return;
        var member = game.World.Steered;
        var objects = game.World.ItemObjects;
        const int Kind = 1;
        // filed as LevelLoad.PlaceObject files a placed item: its tag, the data word its kind
        var slot = objects.Objects.TakeSlot();
        var body = new WW.Core.Physics.WorldObject { ObjectTag = ObjectRef.Item(slot).Value, Visible = 1, TileX = -1 };
        objects.File(body, default, Kind, 0, 0f);
        Assert.Equal(Kind, objects.KindOf(body));
        Assert.Equal(start.Game.Texts!.KindNames[Kind].ToUpperInvariant(), values.Parchment(member, ObjectRef.Item(slot).Value).Text("target.name"));
    }

    /// <summary>A creature whose type's byte +0x131 has 0x40 (a ship) shows no name and no bar; the same creature without the bit shows its name.</summary>
    // orig: DrawTargetName_ (d6spoke.c); the ship's test jumps to the no-target path
    [Trait("Speed", "Slow")]
    [Fact]
    public void AShipsCreatureShowsNoName()
    {
        if (Open() is not var (game, values, _))
            return;
        var member = game.World.Steered;
        var creatures = game.World.Creatures;
        var slot = Enumerable.Range(6, creatures.Count - 6).First(s => creatures[s].InUse != 0 && creatures[s].Type is { } t && (t.KindFlags & 0x40) == 0
            && values.Parchment(member, ObjectRef.Creature(s).Value).Text("target.name") != "");
        var tag = ObjectRef.Creature(slot).Value;
        var type = creatures[slot].Type!;
        creatures[slot].Type = type with { KindFlags = (byte)(type.KindFlags | 0x40) };
        Assert.Equal("", values.Parchment(member, tag).Text("target.name"));
        creatures[slot].Type = type;
        Assert.NotEqual("", values.Parchment(member, tag).Text("target.name"));
    }
}
