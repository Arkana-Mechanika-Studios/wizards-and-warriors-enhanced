using WW.Core.Composition;
using WW.Core.World;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>The inspect parchment's drag icon of a trapped box (DrawShadedDragIcon_).</summary>
// orig: DrawReadyData_, DrawShadedDragIcon_ (d6spoke.c): the icon of the inspected prop's word +0x1E when the member inspects a trap of a kind
public sealed class InspectIconTests
{
    [Fact]
    public void ATrappedBoxShowsItsDragIconAndAnUntrappedOneNone()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        var game = new WalkGame(start);
        var member = game.World.Steered;
        var (slot, prop) = start.Game.Props.OrderBy(p => p.Key).First(p => p.Value.DragIcon > 0);
        var controls = game.World.Controls;
        controls.Modes[member] = PartyControls.InspectMode;
        controls.InspectTag[member] = ObjectRef.Prop(slot).Word;
        var values = new WorldValues(game.World, start.Game, _ => 0);

        controls.InspectTrap[member] = 2;
        var picture = Assert.Single(values.Parchment(member).PicturesOf("ready.icon"));
        Assert.Equal(("drag", (int)prop.DragIcon), (picture.Set, picture.Number));

        controls.InspectTrap[member] = 0;
        Assert.Empty(values.Parchment(member).PicturesOf("ready.icon"));
    }
}
