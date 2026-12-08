using WW.Content.Scenes;

namespace WW.Content.Tests.Scenes;

/// <summary>
/// The FULLBRIGHT objects of a recorded scene: the scene file keeps each object's GRAPHOBJ +117 byte whole, its bit 1 the
/// FULLBRIGHT flag Part_Draw_ draws at the brightest light row; the reader gives it as <see cref="SceneFileObject.FullyLit"/>. The flag comes from the prop
/// record (its +33 bit 0x02), so only props have it, and every prop of a model alike. The crypt's and the temple's recordings have them (their sconces); the
/// outdoor session none.
/// </summary>
// new: tests of SceneFileReader's FullyLit; replaces nothing in the original
public sealed class FullBrightObjectTests
{
    [Fact]
    public void OnlyPropsAreFullyLitAndAllOfAModelAlike()
    {
        var scenePath = GameFiles.SceneFile();
        if (string.IsNullOrEmpty(scenePath))
        {
            GameFiles.ReportNotRun(nameof(OnlyPropsAreFullyLitAndAllOfAModelAlike), "the recorded scene (WW_SCENE_FILE)");
            return;
        }
        var objects = SceneFileReader.Parse(File.ReadAllBytes(scenePath)).Frames.SelectMany(f => f.Objects).ToList();
        Assert.All(objects.Where(o => o.FullyLit), o => Assert.Equal(SceneFileObjectKind.Prop, o.Kind));
        var litModels = objects.Where(o => o.FullyLit).Select(o => o.ModelId).ToHashSet();
        Assert.DoesNotContain(objects, o => o.Kind == SceneFileObjectKind.Prop && !o.FullyLit && litModels.Contains(o.ModelId));
    }
}
