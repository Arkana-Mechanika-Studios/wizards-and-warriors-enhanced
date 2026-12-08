using WW.Core;
using WW.Core.Atmosphere;
using WW.Core.Camera;
using WW.HostApi;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>The weather's storm, its rain and snow, and the sprites our renderer draws them with (the rules' own comparison is the function tests').</summary>
public sealed class WeatherTests
{
    private static readonly WeatherFrame Outdoors = new(1000, 1f / 30f, 12, false, -1);

    private static CameraState Ahead() => new() { Position = new Vec3(1000f, 2000f, 3000f), Orientation = Mat3.Identity, View = Mat3.Identity };

    /// <summary>A clear sky counts the game's seconds once a real second; past its delay a storm starts with two draws and rains from the next frame.</summary>
    [Fact]
    public void AStormStartsWhenItsDelayHasPassed()
    {
        var weather = new Weather { StormDuration = 20 };
        var random = new GameRandom(7);
        Assert.Null(weather.Step(Outdoors, random));
        Assert.Equal(Weather.Clear, weather.Kind);
        Assert.Equal(12, weather.StormTime);
        Assert.Equal(7u, random.Seed);
        Assert.Null(weather.Step(Outdoors, random));
        Assert.Equal(Weather.Storm, weather.Kind);
        var expected = new GameRandom(7);
        var strength = expected.Next(80) + 20;
        _ = expected.Next(1024);
        Assert.Equal(strength, weather.StormMax);
        Assert.Equal(expected.Seed, random.Seed);
        Assert.NotNull(weather.Step(Outdoors with { FrameMs = 16 }, random));
    }

    /// <summary>Under water or in an interior only the water's phase moves.</summary>
    [Fact]
    public void IndoorsTheWeatherStands()
    {
        var weather = new Weather { Kind = Weather.Storm, StormValue = 30, StormMax = 50, StormDuration = 5000 };
        var random = new GameRandom(7);
        Assert.Null(weather.Step(Outdoors with { Area = 2 }, random));
        Assert.Null(weather.Step(Outdoors with { Underwater = true }, random));
        Assert.Equal(128, weather.WaterPhase);
        Assert.Equal(0, weather.StormTime);
        Assert.Equal(7u, random.Seed);
    }

    /// <summary>An event's snow (kind 2) takes the temperature below freezing: the flakes fall, three draws of the C run time's generator each, and no drop is drawn.</summary>
    [Fact]
    public void ForcedSnowDrawsFlakes()
    {
        var weather = new Weather { Kind = Weather.ForcedSnow };
        var crt = new CrtRandom();
        weather.Init(new GameRandom(1), crt.Next);
        weather.Kind = Weather.ForcedSnow;
        var call = weather.Step(Outdoors, new GameRandom(1));
        Assert.Equal(31, weather.Temperature);
        Assert.Equal(new RainCall(100, 10, 128, 31, weather.DropSpeed, weather.DropLength), call);
        var draws = 0;
        weather.Rain.Draw(call, Ahead(), 1f / 30f, 200, new GameRandom(1), () => { draws++; return crt.Next(); });
        Assert.Equal(3 * Rain.FlakeCount, draws);
        Assert.Equal(Rain.FlakeCount, weather.Rain.Flakes.Count);
        Assert.Empty(weather.Rain.Streaks);
        Assert.All(weather.Rain.Flakes, f => Assert.InRange(f.Y, 2000f - 2048f, 2000f + 2048f));
    }

    /// <summary>The storm's rain puts each empty slot's drop in the view at random (three draws) and draws a line for each of the call's drops.</summary>
    [Fact]
    public void RainFillsTheViewWithDrops()
    {
        var rain = new Rain(TrigTables.Game);
        var random = new GameRandom(5);
        rain.Draw(new RainCall(100, 10, 40, 72, 50, 70), Ahead(), 1f / 30f, 200, random, () => 0);
        Assert.Equal(40, rain.Streaks.Count);
        Assert.All(rain.Streaks, s =>
        {
            Assert.InRange(s.HeadX, 100, 539);
            Assert.InRange(s.HeadY, 0, 373);
            Assert.InRange(s.Depth, 0, 23);
            Assert.InRange(s.Shade, 0, Rain.Shades - 1);
        });
        Assert.Empty(rain.Flakes);
        rain.Draw(null, Ahead(), 1f / 30f, 200, random, () => 0);
        Assert.Empty(rain.Streaks);
    }

    /// <summary>A drop's strip stands in front of the view where the original draws its line: its ends project back to the line's ends.</summary>
    [Fact]
    public void ADropsStripFallsWhereTheOriginalDrawsItsLine()
    {
        var camera = Ahead();
        var rain = new Rain(TrigTables.Game);
        rain.SetDrop(0, 300, 100, 8);
        rain.Draw(new RainCall(100, 10, 1, 72, 50, 70), camera, 1f / 30f, 200, new GameRandom(5), () => 0);
        var streak = Assert.Single(rain.Streaks);
        var sprite = Assert.Single(WeatherSprites.Of(rain, camera));
        Assert.Equal(SceneSprite.RainStreak, sprite.Item);
        Assert.Equal(SceneSpriteShape.Strip, sprite.Shape);
        Assert.Equal(streak.Shade, sprite.Frame);
        var (hx, hy) = Rain.Project(Rain.ToView(camera, new Vec3(sprite.Position.X, sprite.Position.Y, sprite.Position.Z)));
        var (tx, ty) = Rain.Project(Rain.ToView(camera, new Vec3(sprite.To.X, sprite.To.Y, sprite.To.Z)));
        Assert.Equal(streak.HeadX, hx, 0.05f);
        Assert.Equal(streak.HeadY, hy, 0.05f);
        Assert.Equal(streak.TailX, tx, 0.05f);
        Assert.Equal(streak.TailY, ty, 0.05f);
    }

    /// <summary>A load goes on with the weather before it: every field and the drops' places.</summary>
    [Fact]
    public void ALoadKeepsTheWeather()
    {
        var before = new Weather { Kind = Weather.Storm, StormValue = 33, StormMax = 60, StormDuration = 9000, StormTime = 4000, WindSpeed = 2.5f };
        before.Rain.SetDrop(3, 200, 50, 7);
        var after = new Weather();
        after.CopyFrom(before);
        Assert.Equal((before.Kind, before.StormValue, before.StormMax, before.StormDuration, before.StormTime, before.WindSpeed),
            (after.Kind, after.StormValue, after.StormMax, after.StormDuration, after.StormTime, after.WindSpeed));
        Assert.Equal((200, 50, 7), after.Rain.Drop(3));
    }
}
