namespace WW.Core.Atmosphere;

/// <summary>What the weather asks the rain to draw this frame: <c>RainDraw_</c>'s arguments.</summary>
/// <param name="Direction">The wind's direction, 0 to 1023 steps of a turn.</param>
/// <param name="Speed">The wind's speed (the drops' sideways speed is 250 times it).</param>
/// <param name="Drops">How many drops (at most 256 are drawn).</param>
/// <param name="Temperature">Degrees Fahrenheit: below 32 it snows.</param>
/// <param name="DropSpeed">How fast the drops fall.</param>
/// <param name="DropLength">How long a drop is.</param>
// orig: RainDraw_ (rain.c); its arguments as HandleWeather_ (atmos.c) passes them
public readonly record struct RainCall(int Direction, int Speed, int Drops, int Temperature, int DropSpeed, int DropLength);

/// <summary>What one frame of the weather reads.</summary>
/// <param name="FrameMs">The frame's real milliseconds (<c>g_frameMS</c>).</param>
/// <param name="FrameSeconds">The frame's seconds (<c>g_sysframetime</c>).</param>
/// <param name="ClockSpeed">Game seconds per real second (<c>gWorldClockSpeed</c>).</param>
/// <param name="Underwater">The camera is under water (<c>gUnderwater</c>).</param>
/// <param name="Area">The interior the camera is in, or -1 outdoors (<c>gBspLevelNum</c>).</param>
// orig: HandleWeather_ (atmos.c); the globals it reads besides its own
public readonly record struct WeatherFrame(int FrameMs, float FrameSeconds, int ClockSpeed, bool Underwater, int Area);

/// <summary>
/// The weather: storms that come every 8 to 24 game hours, build up and die down, the wind they turn, and the rain or snow they bring. Once a real second it steps
/// the storm (drawing from the game's generator); every frame it turns the wind and says what the rain draws. An event can force it on (<see cref="Kind"/> 2: snow,
/// 3: rain at the temperature). Nothing but the rain and the sky's water phase reads it; it is the game's state all the same, kept across loads.
/// </summary>
// orig: InitAtmos_, HandleWeather_ (atmos.c); _gWeather .. _dropLen, _windSpeed, _windMaxSpeed
// as the original behaves; tests: fq_cs_specs_weather1.py (Weather1Adapters)
public sealed class Weather
{
    /// <summary>The clear sky: no storm (<see cref="Kind"/> 0).</summary>
    public const int Clear = 0;

    /// <summary>A storm: the rain of the storm's strength (<see cref="Kind"/> 1).</summary>
    public const int Storm = 1;

    /// <summary>Forced snow (<see cref="Kind"/> 2: the temperature taken to freezing).</summary>
    public const int ForcedSnow = 2;

    /// <summary>Forced rain (<see cref="Kind"/> 3: at the temperature it has).</summary>
    public const int ForcedRain = 3;

    private const int Outdoors = -1;
    private const int TickMs = 1000;                     // the storm steps once a real second
    private const int Turn = 1024, TurnMask = Turn - 1;
    private const int StrengthRange = 80, LeastStrength = 20;
    private const int StormSecondsAtFull = 14400, Percent = 100;
    private const int NextStormRange = 57600, LeastNextStorm = 28800;   // 8 to 24 game hours
    private const int BuildingUp = 1, DyingDown = 2;
    private const int StepRange = 4, FadeRange = 2, LeastWhileDue = 10;
    private const int MostWindVelocity = 64;
    private const int StormDropSpeed = 44;
    private const int Freezing = 32, BelowFreezing = 31;
    private const int ForcedDirection = 100, ForcedSpeed = 10, ForcedDrops = 128;
    private const int WaterPhaseStep = 64;

    // orig: HandleWeather_ (atmos.c); the float and the double
    private const float WindScale = 0.01f;
    private const double WindGain = 1.66;

    /// <summary>The weather's kind (<c>gWeather</c>): <see cref="Clear"/>, <see cref="Storm"/>, <see cref="ForcedSnow"/>, <see cref="ForcedRain"/>; an event writes it.</summary>
    public int Kind;

    /// <summary>Degrees Fahrenheit (<c>gTemperature</c>).</summary>
    public int Temperature = 72;

    /// <summary>The water's wave phase on the screen, 0 to 1023 (<c>gWaterPhase</c>): drawing reads it.</summary>
    public int WaterPhase;

    /// <summary>Real milliseconds to the storm's next step (<c>gWindTimer</c>).</summary>
    public int StepTimer;

    /// <summary>The wind's direction, 0 to 1023 (<c>windDirection</c>).</summary>
    public int WindDirection = ForcedDirection;

    /// <summary>The wind's velocity, 0 to 64 (<c>windVelocity</c>).</summary>
    public int WindVelocity = ForcedSpeed;

    /// <summary>How many drops the storm brings (<c>rainDrops</c>).</summary>
    public int Drops = 64;

    /// <summary>Game seconds the storm has lasted, or since the last (<c>stormTime</c>).</summary>
    public int StormTime;

    /// <summary>The storm's strength now (<c>stormValue</c>).</summary>
    public int StormValue;

    /// <summary>The storm's greatest strength, 20 to 99 (<c>stormMax</c>).</summary>
    public int StormMax;

    /// <summary>The storm's length in game seconds; while clear, the time to the next (<c>stormDur</c>).</summary>
    public int StormDuration;

    /// <summary>The direction the storm turns the wind to, 0 to 1023 (<c>stormDirection</c>).</summary>
    public int StormDirection;

    /// <summary>0 clear, 1 building up, 2 dying down (<c>stormFlag</c>).</summary>
    public int StormPhase;

    /// <summary>How fast the drops fall (<c>dropVel</c>).</summary>
    public int DropSpeed = 48;

    /// <summary>How long a drop is (<c>dropLen</c>).</summary>
    public int DropLength = 64;

    /// <summary>How fast the wind turns (<c>windSpeed</c>).</summary>
    public float WindSpeed;

    /// <summary>The fastest the wind may turn this frame (<c>windMaxSpeed</c>).</summary>
    public float WindMaxSpeed;

    /// <summary>The rain's and the snow's own state (rain.c).</summary>
    public Rain Rain { get; } = new(TrigTables.Game);

    /// <summary>The weather at the program's start: clear, the next storm in 8 to 24 game hours, the stars' draws, the drops cleared and the flakes strewn.</summary>
    // orig: InitAtmos_ (atmos.c), RainInit_ (rain.c)
    // orig: StarsInit_, StarsCreate_, RandomSphericalVector_ (stars.c)
    // the stars' places and colours are our renderer's own (its sky): only their draws are kept, two Random_ and one rand_ a star
    public void Init(GameRandom random, Func<int> crt)
    {
        (Kind, Temperature, StepTimer, WindDirection, WindVelocity, DropSpeed, StormTime, DropLength, StormPhase) = (Clear, 72, 0, ForcedDirection, 5, 48, 0, 64, 0);
        StormDuration = random.Next(NextStormRange) + LeastNextStorm;
        WaterPhase = 0;
        for (var star = 0; star < Stars; star++)
        {
            _ = random.Next(Turn);
            _ = random.Next(Turn);
            _ = crt();
        }
        Rain.Init(crt);
    }

    // the stars: _starLoca's entries
    // orig: StarsCreate_ (stars.c)
    private const int Stars = 1024;

    /// <summary>
    /// One frame: the water's phase; outdoors and not under water, the storm's step once a real second (a storm starts, builds up, dies down, ends; the wind
    /// shifts), the wind's turn and the rain's size; what the rain draws, or null.
    /// </summary>
    // orig: HandleWeather_ (atmos.c); as the original behaves; tests: Weather1Adapters
    // C: the storm steps on its own one-second timer of real time, by gWorldClockSpeed game seconds; the draws are Random_'s, at most five a step
    public RainCall? Step(in WeatherFrame frame, GameRandom random)
    {
        WaterPhase = (WaterPhase + WaterPhaseStep) & TurnMask;
        if (frame.Underwater || frame.Area != Outdoors)
        {
            return null;
        }
        var clock = unchecked(StormTime + frame.ClockSpeed);
        var timer = unchecked(StepTimer - frame.FrameMs);
        if (Kind == Clear)
        {
            if (frame.FrameMs < StepTimer)
            {
                StepTimer = timer;
                return null;
            }
            (StormTime, StepTimer) = (clock, TickMs);
            if (StormTime > StormDuration)
            {
                StartStorm(random);
            }
            return null;
        }
        if (frame.FrameMs < StepTimer)
        {
            StepTimer = timer;
        }
        else
        {
            (StormTime, StepTimer) = (clock, TickMs);
            StepStorm(random);
        }
        TurnWind(frame.FrameSeconds);
        SizeTheRain();
        return RainNow();
    }

    /// <summary>Takes every field of <paramref name="other"/>: the weather goes on across a load (no load sets it).</summary>
    // orig: InitAtmos_ (atmos.c) is called only at the program's start and after a movie (InitStuff_, Card_SetForGame_)
    public void CopyFrom(Weather other)
    {
        (Kind, Temperature, WaterPhase, StepTimer, WindDirection, WindVelocity, Drops) =
            (other.Kind, other.Temperature, other.WaterPhase, other.StepTimer, other.WindDirection, other.WindVelocity, other.Drops);
        (StormTime, StormValue, StormMax, StormDuration, StormDirection, StormPhase) =
            (other.StormTime, other.StormValue, other.StormMax, other.StormDuration, other.StormDirection, other.StormPhase);
        (DropSpeed, DropLength, WindSpeed, WindMaxSpeed) = (other.DropSpeed, other.DropLength, other.WindSpeed, other.WindMaxSpeed);
        Rain.CopyFrom(other.Rain);
    }

    // a storm of random strength and direction; StartStorm_ inlined
    // orig: HandleWeather_ (atmos.c), StartStorm_ (atmos.c)
    private void StartStorm(GameRandom random)
    {
        (Kind, StormPhase, StormTime, StormValue) = (Storm, BuildingUp, 0, 0);
        StormMax = random.Next(StrengthRange) + LeastStrength;
        StormDuration = StormSecondsAtFull * StormMax / Percent;
        StormDirection = random.Next(Turn);
        (WindSpeed, DropSpeed, DropLength) = (1f, StormDropSpeed, 64);
    }

    // the storm's strength steps by -1 to +2 building up (to its greatest; past half its length it dies down), -2 to +1 dying down (at least 10 while due); past its
    // length it fades by 0 or 1 more and ends below 1 (EndStorm_ inlined); then the wind shifts with a chance of the storm's greatest in a hundred
    // orig: HandleWeather_ (atmos.c)
    // C: the wind's shift is drawn in the step that ends the storm too
    private void StepStorm(GameRandom random)
    {
        if (StormPhase == DyingDown)
        {
            StormValue = unchecked(StormValue + random.Next(StepRange) - DyingDown);
            if (StormTime < StormDuration && StormValue < LeastWhileDue)
            {
                StormValue = LeastWhileDue;
            }
        }
        else
        {
            StormValue = unchecked(StormValue + random.Next(StepRange) - 1);
            if (StormValue > StormMax)
            {
                StormValue = StormMax;
            }
            if (StormDuration / 2 < StormTime)
            {
                StormPhase = DyingDown;
            }
        }
        if (StormDuration < StormTime)
        {
            StormValue = unchecked(StormValue - random.Next(FadeRange));
            if (StormValue < 1)
            {
                (StormPhase, StormTime) = (0, 0);
                StormDuration = random.Next(NextStormRange) + LeastNextStorm;
                Kind = Clear;
            }
        }
        if (random.Next(Percent) < StormMax)
        {
            StormDirection = random.Next(Turn);
            WindSpeed = 1f;
        }
    }

    // the wind turns towards (C: away from, by the sign VecAngleDif_ gives) the storm's direction, faster by 66 % a frame up to a limit of the strength squared
    // orig: HandleWeather_ (atmos.c); VecAngleDif_ (deep6.c)
    // C: the limit's and the speed's floors compare the floats' bits as integers; the speed's gain and cap are fcomp (a NaN gains and is not capped)
    private void TurnWind(float frameSeconds)
    {
        var product = unchecked((2 * StormValue + 256) * StormValue);
        WindMaxSpeed = (float)((double)product * frameSeconds * WindScale);
        if (X87.BitsBelow(WindMaxSpeed, 1f))
        {
            WindMaxSpeed = 1f;
        }
        if (X87.BitsBelow(WindSpeed, 1f))
        {
            WindSpeed = 1f;
        }
        if (X87.Below(WindSpeed, WindMaxSpeed))
        {
            WindSpeed = (float)(WindSpeed * WindGain);
        }
        if (X87.Above(WindSpeed, WindMaxSpeed))
        {
            WindSpeed = WindMaxSpeed;
        }
        var turned = PartyMovement.CreatureMotion.AngleDifference(WindDirection, StormDirection) > 0
            ? X87.Chop((double)WindDirection + WindSpeed)
            : X87.Chop((double)WindDirection - WindSpeed);
        WindDirection = turned % Turn;
        if (WindDirection < 0)
        {
            WindDirection += Turn;
        }
    }

    // the wind's velocity, the drops' speed, length and count from the storm's strength
    // orig: HandleWeather_ (atmos.c)
    private void SizeTheRain()
    {
        WindVelocity = Math.Clamp(StormValue, 0, MostWindVelocity);
        DropSpeed = unchecked(StormValue * 16) / Percent + 48;
        DropLength = unchecked(StormValue * 32) / Percent + 64;
        Drops = unchecked(2 * StormValue + WindVelocity);
        if (Drops < 1)
        {
            Drops = 1;
        }
    }

    // a storm rains at freezing or warmer; forced weather draws 128 drops of a fixed wind, the snow first taking the temperature below freezing; any other kind
    // (the storm ended this step, or a value no event should write) draws nothing
    // orig: HandleWeather_ (atmos.c)
    // C: the kind is compared unsigned
    private RainCall? RainNow()
    {
        switch ((uint)Kind)
        {
            case Storm:
                if (Temperature < Freezing)
                {
                    Temperature = Freezing;
                }
                return new RainCall(WindDirection, WindVelocity, Drops, Temperature, DropSpeed, DropLength);
            case ForcedSnow:
            case ForcedRain:
                if (Kind == ForcedSnow && Temperature > BelowFreezing)
                {
                    Temperature = BelowFreezing;
                }
                return new RainCall(ForcedDirection, ForcedSpeed, ForcedDrops, Temperature, DropSpeed, DropLength);
            default:
                return null;
        }
    }
}
