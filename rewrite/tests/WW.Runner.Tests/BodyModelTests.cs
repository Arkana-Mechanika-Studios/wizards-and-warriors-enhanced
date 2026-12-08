using WW.Content.Models;
using WW.Content.Records;
using WW.Core.Creatures;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The models' animation sets over the retail files: the limits the port takes from the original hold for every body model and template,
/// so the port's throws for a frame past the reader's 4,096 marks or an NPC set past the 256 data sets are never reached by the game's own data.
/// </summary>
public sealed class BodyModelTests
{
    /// <summary>Every body model (members' and creatures') loads with each template's data sets, and no frame is past the reader's marks.</summary>
    [Fact]
    public void EveryRetailBodyModelLoadsWithEveryTemplate()
    {
        if (WalkGameTests.GameFolder() is not { } game)
        {
            return;
        }
        var models = Directory.EnumerateFiles(Path.Combine(game, "models"), "*.mdl", SearchOption.AllDirectories)
            .Where(p => Path.GetFileName(Path.GetDirectoryName(p))!.ToLowerInvariant() is "monster" or "pc")
            .Select(p => ModelReader.Parse(File.ReadAllBytes(p))).ToList();
        Assert.True(models.Count > 50, $"only {models.Count} body models found");
        var templates = MonsterDatabase.Parse(File.ReadAllBytes(Path.Combine(game, "D6MONS.DAT"))).Records;
        foreach (var model in models)
        {
            Assert.NotNull(BodyModel.Load(model, 0, 0, null).Animations);
            new ModelAnimations(FightData.Sequences(model)).Read(new byte[ModelDataSets.SetCount], filtered: false);   // every range's frames marked
        }
        // every template's data sets (its NPC sets index the 256), and its kind's model loaded with them
        foreach (var t in templates)
        {
            var template = BodyModel.Template(t);
            Assert.True(template.NpcSetA is >= 0 and < ModelDataSets.SetCount && template.NpcSetB is >= 0 and < ModelDataSets.SetCount, $"template {t.Id}");
            MonsterModelLoad.DataSets(MonsterModelLoad.Members, template);
        }
    }
}
