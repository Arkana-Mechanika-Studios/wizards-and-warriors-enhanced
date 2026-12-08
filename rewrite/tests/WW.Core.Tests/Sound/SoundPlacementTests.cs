using WW.Core.Sound;

namespace WW.Core.Tests.Sound;

/// <summary>The sound placement rules on hand-reckoned cases; the original's own code judges them in the function tests (fq_cs_specs_sound1).</summary>
public sealed class SoundPlacementTests
{
    private static readonly SoundListener FacingZ = new(new Vec3(0f, 0f, 0f), new Vec3(0f, 0f, 1f));

    /// <summary>
    /// Headings: +x is a quarter turn (256); +z, -z and -x come out 1, 511 and 769, not 0, 512 and 768: the angle's quarter and half turns times the factor fall
    /// just short of 16,384 and 32,768 and are cut (so on the x87 too: its pi/2 times the double factor rounds to 16,383.999999999995). One point is 0.
    /// </summary>
    [Fact]
    public void HeadingsRunAQuarterTurnPer256()
    {
        Assert.Equal(1, SoundPlacement.Heading(0f, 0f, 0f, 1f));
        Assert.Equal(256, SoundPlacement.Heading(0f, 0f, 1f, 0f));
        Assert.Equal(511, SoundPlacement.Heading(0f, 0f, 0f, -1f));
        Assert.Equal(769, SoundPlacement.Heading(0f, 0f, -1f, 0f));
        Assert.Equal(0, SoundPlacement.Heading(5f, 5f, 5f, 5f));
        Assert.Equal(0, SoundPlacement.Heading(-0f, 0f, 0f, -0f));
    }

    /// <summary>A sound ahead within the near radius is full and centred; at the far radius plus the near one it is silent.</summary>
    [Fact]
    public void VolumeFallsFromTheNearToTheFarRadius()
    {
        Assert.Equal((0, 0), SoundPlacement.Levels(FacingZ, new Vec3(0f, 0f, 1000f), 2048f, 32768f));
        Assert.Equal((0, -5000), SoundPlacement.Levels(FacingZ, new Vec3(0f, 0f, 2048f + 16384f), 2048f, 32768f));
        Assert.Equal((0, -10000), SoundPlacement.Levels(FacingZ, new Vec3(0f, 0f, 2048f + 40000f), 2048f, 32768f));
    }

    /// <summary>
    /// A sound a quarter turn to one side pans about 1,200 that way (facing +z, +x is the right; the heading of +z is 1, so the right is 255 steps: 1,195); one
    /// behind is folded to the front and loses up to 1,200 more (2 steps off straight behind: pan 9, 1,190 quieter).
    /// </summary>
    [Fact]
    public void PanFollowsTheSideAndBehindIsQuieter()
    {
        Assert.Equal((-1200, 0), SoundPlacement.Levels(FacingZ, new Vec3(-1000f, 0f, 0f), 2048f, 32768f));
        Assert.Equal((1195, 0), SoundPlacement.Levels(FacingZ, new Vec3(1000f, 0f, 0f), 2048f, 32768f));
        Assert.Equal((9, -1190), SoundPlacement.Levels(FacingZ, new Vec3(0f, 0f, -1000f), 2048f, 32768f));
    }

    /// <summary>A far radius of zero is a sound of no place (0, 0); one below zero keeps the pan and no fall-off; behind and beyond the far radius it goes below -10,000.</summary>
    [Fact]
    public void TheFarRadiusChoosesTheRule()
    {
        Assert.Equal((0, 0), SoundPlacement.Levels(FacingZ, new Vec3(-50000f, 0f, 0f), 2048f, 0f));
        Assert.Equal((0, 0), SoundPlacement.Levels(FacingZ, new Vec3(-50000f, 0f, 0f), 2048f, -0f));
        Assert.Equal((-1200, 0), SoundPlacement.Levels(FacingZ, new Vec3(-50000f, 0f, 0f), 2048f, -1f));
        Assert.Equal((9, -11190), SoundPlacement.Levels(FacingZ, new Vec3(0f, 0f, -90000f), 2048f, 32768f));
    }
}

/// <summary>The stage of placed sounds: radii and volumes by place, followed sounds levelled each frame until their length ends.</summary>
public sealed class SoundStageTests
{
    private static readonly Mat3 FacingZ = new(1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f);

    /// <summary>A creature's sound is placed at the creature, followed while it sounds, and dropped after its length; a missing creature plays nothing.</summary>
    [Fact]
    public void ACreaturesSoundIsFollowedForItsLength()
    {
        var cues = new SoundCues();
        var creature = new Vec3(0f, 0f, 2048f + 16384f);
        var stage = new SoundStage(cues, (place, obj) => obj == 3 ? creature : null, _ => 500);
        stage.Update(new Vec3(0f, 0f, 0f), FacingZ, 1000);
        var voice = stage.Play(70, SoundPlace.Creature, 3, new Vec3(0f, 0f, 0f));
        Assert.True(voice > 0);
        Assert.Equal(new SoundCue(CueAction.Play, voice, 70, null, -5000, 0, false, CueVolume.Effect), cues.Take().Single());
        Assert.Equal(-1, stage.Play(70, SoundPlace.Creature, 4, new Vec3(0f, 0f, 0f)));
        creature = new Vec3(0f, 0f, 1000f);
        stage.Update(new Vec3(0f, 0f, 0f), FacingZ, 1200);
        Assert.Equal(new SoundCue(CueAction.Level, voice, -1, null, 0, 0, false, CueVolume.Effect), cues.Take().Single());
        stage.Update(new Vec3(0f, 0f, 0f), FacingZ, 1500);
        Assert.Empty(cues.Take());
        Assert.Equal(0, stage.FollowedCount);
    }

    /// <summary>A sound of no place is an interface sound at full volume; an ambient one at a point has the ambient radii; a loop is followed until stopped.</summary>
    [Fact]
    public void PlacesChooseRadiiAndVolumes()
    {
        var cues = new SoundCues();
        var stage = new SoundStage(cues, (_, _) => new Vec3(0f, 0f, 0f), _ => 100);
        stage.Update(new Vec3(0f, 0f, 0f), FacingZ, 0);
        Assert.Equal(0, stage.Play(23, SoundPlace.None, -1, new Vec3(0f, 0f, 0f)));
        Assert.Equal(0, stage.Play(30, SoundPlace.Ambient, -1, new Vec3(0f, 0f, 2048f + 32768f)));
        var loop = stage.Play(677, SoundPlace.Prop, 2, new Vec3(5f, 0f, 5f), looping: true, extra: 4096f);
        var taken = cues.Take();
        Assert.Equal(CueVolume.Interface, taken[0].Heard);
        Assert.Equal((0, 0), (taken[0].Volume, taken[0].Pan));
        Assert.Equal((CueVolume.Ambient, -5000), (taken[1].Heard, taken[1].Volume));
        Assert.True(taken[2].Looping);
        stage.Update(new Vec3(0f, 0f, 0f), FacingZ, 100000);
        Assert.Equal(1, stage.FollowedCount);
        stage.Stop(loop);
        Assert.Equal(0, stage.FollowedCount);
        Assert.Equal(CueAction.Stop, cues.Take().Last().Action);
    }
}
