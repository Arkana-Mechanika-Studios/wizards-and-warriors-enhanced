using WW.Core.PartyMovement;
using WW.Core.Sound;

namespace WW.Core.Tests.Sound;

/// <summary>The steered member's movement sounds: which loop plays, when it switches, the gasps and the draws of the pant and creak timers.</summary>
public sealed class MovementSoundsTests
{
    private sealed class Bench
    {
        public readonly SoundCues Cues = new();
        public readonly MoveSounds State;
        public readonly WorldSounds Sounds;
        public readonly GameRandom Random = new(1234);
        public readonly MovementSounds Rule;
        public int FrameMs = 16;

        public Bench(int spoke = 0, bool female = false)
        {
            Sounds = new WorldSounds(Cues, (_, _) => new Vec3(0f, 0f, 0f), _ => 1000);
            State = new MoveSounds(MoveSoundStops.On(Sounds.Stage));
            Rule = new MovementSounds(State, Sounds, Random, _ => female, () => FrameMs, spoke);
        }
    }

    private static MovementSoundFacts Facts(int water = 0, float length = 0f, float flat = 0f, bool running = false, bool animal = false, bool ship = false,
        int area = -1, int depth = 0, float waterY = 0f, float feetY = 0f) =>
        new(0, 0, water, waterY, area, length, flat, running, animal, ship, feetY, depth);

    /// <summary>Running on foot loops the run sound (outdoors 689) once, and stops it when the member stops.</summary>
    [Fact]
    public void RunningLoopsTheRunSoundAndStandingStopsIt()
    {
        var b = new Bench();
        b.Rule.Choose(Facts(length: 40f, flat: 40f, running: true));
        var play = b.Cues.Take().Single(c => c.Action == CueAction.Play);
        Assert.Equal((689, true), (play.Sound, play.Looping));
        b.Rule.Choose(Facts(length: 40f, flat: 40f, running: true));
        Assert.DoesNotContain(b.Cues.Take(), c => c.Action == CueAction.Play);
        b.Rule.Choose(Facts());
        var stop = b.Cues.Take().Single(c => c.Action == CueAction.Stop);
        Assert.Equal(play.Voice, stop.Voice);
        Assert.Equal(-1, b.State.Move);
    }

    /// <summary>A step under 16 units makes no step sound; a horse's hooves follow its gait; the loop is the mount's.</summary>
    [Fact]
    public void ASlowStepIsSilentAndAHorseGallops()
    {
        var b = new Bench();
        b.Rule.Choose(Facts(length: 15.9f, flat: 15.9f, running: true));
        Assert.Empty(b.Cues.Take());
        b.Rule.Choose(Facts(length: 20f, animal: true));
        Assert.Equal(677, b.Cues.Take().Single().Sound);
        b.Rule.Choose(Facts(length: 20f, animal: true, running: true));
        var cues = b.Cues.Take();
        Assert.Equal([CueAction.Stop, CueAction.Play], cues.Select(c => c.Action));
        Assert.Equal(678, cues[1].Sound);
    }

    /// <summary>Wading indoors is sound 49, outdoors 683, the second liquid 685; feet far above the surface wade not at all.</summary>
    [Fact]
    public void WadingFollowsTheSurface()
    {
        var b = new Bench();
        b.Rule.Choose(Facts(water: 1, waterY: 0f, feetY: 1512f, depth: 10, area: 3));
        Assert.Equal(49, b.State.NewMove);
        b.Rule.Choose(Facts(water: 1, waterY: 0f, feetY: 1512f, depth: 10, area: -1));
        Assert.Equal(683, b.State.NewMove);
        b.Rule.Choose(Facts(water: 2, waterY: 0f, feetY: 100f, depth: 10));
        Assert.Equal(685, b.State.NewMove);
        b.Rule.Choose(Facts(water: 1, waterY: 0f, feetY: 1512.5f, depth: 10));
        Assert.Equal(-1, b.State.NewMove);
    }

    /// <summary>A swimmer loops sound 684; coming up gasps once (a woman's 665) and then wades.</summary>
    [Fact]
    public void ASwimmerGaspsOnComingUp()
    {
        var b = new Bench(female: true);
        b.Rule.Choose(Facts(water: 1, depth: -5));
        Assert.Equal(684, b.State.Move);
        b.Cues.Take();
        b.Rule.Choose(Facts(water: 1, depth: 5));
        var cues = b.Cues.Take();
        Assert.Contains(cues, c => c.Action == CueAction.Play && c.Sound == 665 && !c.Looping);
        Assert.Equal(683, b.State.Move);
    }

    /// <summary>The pant timer draws 5,000 plus a draw below 5,000 from the game's generator when a run starts, counts down by the frame, and gasps when it runs out.</summary>
    [Fact]
    public void RunningDrawsThePantTimerFromTheGameGenerator()
    {
        var b = new Bench();
        var expect = new GameRandom(1234);
        var first = expect.Next(5000) + 5000;
        b.Rule.Choose(Facts(length: 40f, flat: 40f, running: true));
        Assert.Equal(first, b.State.PantTimer);
        Assert.Equal(expect.Seed, b.Random.Seed);
        b.Rule.Choose(Facts(length: 40f, flat: 40f, running: true));
        Assert.Equal(first - 16, b.State.PantTimer);
        b.State.PantTimer = 10;
        b.Cues.Take();
        b.Rule.Choose(Facts(length: 40f, flat: 40f, running: true));
        Assert.Contains(b.Cues.Take(), c => c.Sound == 662);
        Assert.Equal(expect.Next(5000) + 5000, b.State.PantTimer);
    }

    /// <summary>On the ship's level a swimmer is heard only now and then, 3,500 to 7,000 ms apart.</summary>
    [Fact]
    public void ASwimmerOnTheShipsLevelSoundsNowAndThen()
    {
        var b = new Bench(spoke: 9);
        b.Rule.Choose(Facts(water: 1, depth: -5));
        Assert.Equal(-1, b.State.Move);
        Assert.InRange(b.State.RiggTimer, 3500, 6999);
        b.State.RiggTimer = 1;
        b.Rule.Choose(Facts(water: 1, depth: -5));
        Assert.Contains(b.Cues.Take(), c => c.Sound == 684 && !c.Looping);
    }

    /// <summary>A cart asks for its rolling sound each frame it moves: it starts looping on the creature, stays while asked, and stops when not asked again.</summary>
    [Fact]
    public void TheCartRollsWhileItIsAskedFor()
    {
        var b = new Bench();
        b.Rule.CartFrame();
        Assert.Empty(b.Cues.Take());
        b.Rule.Cart(5, 698);
        b.Rule.CartFrame();
        var play = b.Cues.Take().Single(c => c.Action == CueAction.Play);
        Assert.Equal((698, true), (play.Sound, play.Looping));
        b.Rule.Cart(5, 698);
        b.Rule.CartFrame();
        Assert.DoesNotContain(b.Cues.Take(), c => c.Action == CueAction.Play);
        b.Rule.CartFrame();
        Assert.Equal(play.Voice, b.Cues.Take().Single(c => c.Action == CueAction.Stop).Voice);
    }
}
