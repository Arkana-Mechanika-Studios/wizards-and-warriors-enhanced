using WW.Core.Characters;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// A member's change of form in the walk (<c>PolyMorph_</c>, <c>PolymorphMonsterModel_</c>): its body becomes one of its form's model (<c>MyPCModel_</c>: 58 or
/// 59 by sex for the beast, 38 the shade) with that model's sets, the creature stands 1,580 high in the beast's form, its walk goal's height moves by the two
/// models' lifts, its portrait is the beast's; back in its own form it has its own model again. The scene draws the form's model.
/// </summary>
// new: replaces nothing in the original; test of WalkPolymorphSeams over the ported MonsterPolymorph and MonsterModelReplacement
public sealed class MemberPolymorphTests
{
    private const int Member = 0, Beast = 1, Own = 0;
    private const float BeastHeight = 1580f;

    [Fact]
    public void AMemberTakesTheBeastsBodyAndGivesItBack()
    {
        if (Start("fight-game01") is not { } start)
        {
            return;
        }
        var game = new WalkGame(start);
        var world = game.World;
        var record = world.Inventory.Members[Member]!;
        var c = world.Creatures[Member];
        var before = world.World.CreatureObjects[Member];
        var (ownLift, ownGoal, ownPortrait, ownModel) = (before.ModelLift, c.WalkGoal.Y, record.Portrait, MemberForms.Model(record));

        world.Deeds.Lines.Polymorph(Member, Beast);
        var beast = world.World.CreatureObjects[Member];
        Assert.NotSame(before, beast);
        Assert.Same(c, beast.Creature);
        Assert.Equal(Beast, record.WisdomTest);
        Assert.Equal(58 + (record.Sex != 0 ? 1 : 0), MemberForms.Model(record));
        Assert.Equal(BeastHeight, c.Height);
        Assert.NotEqual(ownLift, beast.ModelLift);
        Assert.Equal((float)((double)ownGoal + beast.ModelLift - Math.Truncate(ownLift)), c.WalkGoal.Y);     // the old lift chopped (__CHP)
        Assert.Equal((short)(49 + (record.Sex != 0 ? 1 : 0)), record.Portrait);
        Assert.Equal(ObjectTagOf(Member), beast.ObjectTag);
        Assert.True(beast.Sequences.Count > 0 && beast.Animations is not null, "the beast's model has its sets");
        Assert.Contains("monster", DrawnModel(game), StringComparison.OrdinalIgnoreCase);

        // a few frames in the beast's form
        for (uint f = 1; f <= 5; f++)
        {
            game.Frame(new FrameInput(f, 45, 0, 320, 200, 0));
        }

        world.Deeds.Lines.Polymorph(Member, Own);
        var back = world.World.CreatureObjects[Member];
        Assert.Equal(ownModel, MemberForms.Model(record));
        Assert.Equal(ownLift, back.ModelLift);
        Assert.Equal(ownPortrait, record.Portrait);
        Assert.DoesNotContain("monster", DrawnModel(game), StringComparison.OrdinalIgnoreCase);
    }

    private static uint ObjectTagOf(int member) => WW.Core.World.ObjectRef.Creature(member).Value;

    // the model the scene draws member 0 with
    private static string DrawnModel(WalkGame game)
    {
        var scene = game.Scene.Build(0);
        var body = scene.ObjectSpan.ToArray().First(o => o.Id.Value == Member && o.Kind == SceneObjectKind.Creature);
        return game.Scene.ModelNames[body.ModelId];
    }

    private static WalkStart? Start(string fixture)
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: the change of form needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return null;
        }
        var save = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", fixture + ".sav"));
        return LevelLoader.LoadSave(File.ReadAllBytes(save), new FolderGameFiles(game));
    }
}
