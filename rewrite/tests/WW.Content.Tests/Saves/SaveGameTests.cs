using WW.TestSupport;
using WW.Content.Saves;
using WW.Content.Scenes;

namespace WW.Content.Tests.Saves;

/// <summary>The save reader against the user's fixture save, and against the first world frame of a recording made from that save (a scene file, version 2: not the oracle's stream).</summary>
public sealed class SaveGameTests
{
    /// <summary>The fixture save: WW_SAVE_FILE, or the project's study files beside the game copy the project's study files Null when neither is there.</summary>
    private static string? SavePath()
    {
        return TestSettings.SaveFile(GameFiles.Directory);
    }

    [Fact]
    public void AnotherFormatIsRefused()
    {
        var bytes = new byte[84];
        bytes[0] = 7;
        Assert.Throws<ContentFormatException>(() => SaveGameReader.Parse(bytes));
    }

    [Fact]
    public void TheFixtureSaveReadsAsTheGameShowsIt()
    {
        if (SavePath() is not { } path)
        {
            GameFiles.ReportNotRun(nameof(TheFixtureSaveReadsAsTheGameShowsIt), "the fixture save");
            return;
        }
        var save = SaveGameReader.Parse(File.ReadAllBytes(path));
        Assert.Equal("Start 9999 HP", save.Description);
        Assert.Equal(0, save.Spoke);
        Assert.Equal([0, 1, 2, 3, 4, 5], save.PartySlots);
        Assert.Equal(0, save.Steered);
        Assert.Equal(0, save.CameraMan);
        Assert.Equal(26092u, save.WorldClockSeconds);
        Assert.Equal(["Quickmix", "Mix", "Thief", "Pixie", "Roahh", "Drago"], save.Members.Select(m => m.Character.Name));
        foreach (var member in save.Members)
        {
            Assert.Equal(1536f, member.Height);
            Assert.Equal(-1, member.Riding);
            Assert.Equal(-1, member.Mount);
            Assert.False(member.HasTurningObject);
            Assert.InRange(member.Character.Race, 0, 9);
            Assert.True(member.Character.WalkSpeed > 0, $"{member.Character.Name}: walking speed {member.Character.WalkSpeed}");
            Assert.Equal(save.Members[0].Position, member.Position);
        }
        // the members other than the leader are followers of its row, as the save says
        Assert.Equal(0, save.Members[0].AiFlags & 0x200000);
        Assert.All(save.Members.Skip(1), m => Assert.NotEqual(0, m.AiFlags & 0x200000));
    }

    /// <summary>
    /// The camera of a recording's first world frame stands exactly at the save's place, 1,536 units up, with the heading the save gives (the recording's script starts by loading this save).
    /// </summary>
    [Fact]
    public void TheFirstFrameOfARecordingStandsWhereTheSaveSays()
    {
        var scene = GameFiles.SceneFile();
        if (SavePath() is not { } path || string.IsNullOrEmpty(scene) || !File.Exists(scene))
        {
            GameFiles.ReportNotRun(nameof(TheFirstFrameOfARecordingStandsWhereTheSaveSays), "the fixture save and WW_SCENE_FILE");
            return;
        }
        var save = SaveGameReader.Parse(File.ReadAllBytes(path));
        var first = SceneFileReader.Parse(File.ReadAllBytes(scene)).Frames[0];
        var leader = save.Members[save.CameraMan];
        Assert.Equal(leader.Position.X, first.CameraPosition[0]);
        Assert.Equal(leader.Position.Y + 1536f, first.CameraPosition[1]);
        Assert.Equal(leader.Position.Z, first.CameraPosition[2]);
        Assert.Equal(save.Spoke, first.Spoke);
    }
}
