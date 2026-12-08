using WW.Core;
using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.Sound;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>The props' looping sounds on the first level: set as the props load, started when the listener comes within a prop's radius, placed at the prop.</summary>
public sealed class WalkPropSoundsTests
{
    private static WalkStart? Load()
    {
        var game = WalkGameTests.GameFolder();
        var save = string.IsNullOrEmpty(game) ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || save is null || !File.Exists(save))
        {
            if (Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1")
            {
                Assert.Fail("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            }
            return null;
        }
        return LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(save)), new FolderGameFiles(game!)).WithoutSavedReadyModes();
    }

    private const int FountainRecord = 226, FountainSound = 587, FountainRadius = 4096;

    /// <summary>A prop whose record has a sound and a radius fills the table; heard from within the radius it starts looping on a followed voice at its place, and a listener beyond it hears none.</summary>
    [Fact]
    public void APropWithASoundLoopsWhileTheListenerIsNear()
    {
        if (Load() is not { } start)
        {
            return;
        }
        var world = new WalkGame(start).World;
        // the fixture's level has no fountain: the first of its props is given a fountain's record
        var slot = world.World.TerrainObjects.Keys.Order().First();
        var fountain = new StartingProp(FountainRecord, "Fountain", 0, 0, 0, FountainSound, SoundRadius: FountainRadius);
        var table = world.Events!.PropSounds;
        table.Kill();
        world.Events.StartPropSounds(world.World.TerrainObjects, new Dictionary<int, StartingProp> { [slot] = fountain });
        Assert.Equal(1, table.Count);
        var prop = world.World.TerrainObjects[slot];
        // the rule measures from the camera man's creature, the sound's levels from the camera
        var man = world.Creatures[world.CameraMan];
        man.Position = prop.Position with { X = prop.Position.X + FountainRadius + 2000f };
        world.Sounds.Listen(man.Position, Mat3.Identity, 0);
        world.SoundCues.Take();
        table.Frame(world.CameraMan);
        Assert.Empty(world.SoundCues.Take());
        man.Position = prop.Position with { X = prop.Position.X + (FountainRadius / 4f) };
        world.Sounds.Listen(man.Position, Mat3.Identity, 0);
        table.Frame(world.CameraMan);
        var play = world.SoundCues.Take().Single(c => c.Action == CueAction.Play);
        Assert.Equal((FountainSound, true), (play.Sound, play.Looping));
    }
}
