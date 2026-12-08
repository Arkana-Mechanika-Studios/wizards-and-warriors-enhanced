using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>A pose leaves out the polygons of the groups its object does not show (the NPC's hair styles and eye frames), as Part_Draw_ does.</summary>
// new: replaces nothing in the original; test of ModelMesh.Pose's hidden groups and MonsterAppearance's eye and hair groups
public sealed class PolygonGroupPoseTests
{
    private const string Npc = "models/monster/NPCguy.mdl";

    [Fact]
    public void AnNpcDrawsOnlyItsShownHairAndEyes()
    {
        if (TestSettings.GameFolder() is not { } game)
        {
            TestSettings.NotRun("NOT RUN: AnNpcDrawsOnlyItsShownHairAndEyes needs a game folder (WW_GAME_DIR or local/rewrite-game-dir.txt)");
            return;
        }
        var assets = new SceneAssets(new FolderGameFiles(game));
        int Triangles(uint hidden) => assets.PosedModel(Npc, 0, 0, hidden, keep: true).Sum(b => b.Indices.Length) / 3;

        // the body: groups 0 to 8 (hair 1 to 4, eyes 5 to 8); its table shows group 0 only when it is made
        var body = new WorldObject();
        body.CreatePolygonGroups(9, false);
        var appearance = new MonsterAppearance(new CreatureTable(), new WW.Core.Composition.WalkAppearanceSeams(new CreatureTable()));
        appearance.Hair(body, 4);
        appearance.Eyes(body, 5);
        Assert.Equal(new byte[] { 1, 0, 0, 0, 1, 1, 0, 0, 0 }, body.PolygonGroups);

        var all = Triangles(0);
        var dressed = Triangles(HiddenOf(body.PolygonGroups));
        var bare = Triangles(~1u);
        Assert.True(bare < dressed && dressed < all, $"group 0 only {bare}, dressed {dressed}, every group {all}");
    }

    // the groups the table does not show, as WalkScene hands them to the scene
    private static uint HiddenOf(byte[] groups)
    {
        uint hidden = 0;
        for (var g = 0; g < 32; g++)
        {
            hidden |= g >= groups.Length || groups[g] == 0 ? 1u << g : 0;
        }
        return hidden;
    }
}
