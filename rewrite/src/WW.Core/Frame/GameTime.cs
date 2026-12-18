using WW.Core.Creatures;
using WW.Core.PartyMovement;

namespace WW.Core.Frame;

/// <summary>
/// How much game time a frame passes (<c>gRampUpSubtract</c>): the creatures' action clocks, their afflictions and their waits count it. Outside a fight it is
/// the frame's milliseconds times <c>UserPhaseMult</c> / 10,000, and every free member's action wait ends; in a fight (the ramp) time jumps to the nearest
/// action clock of a living creature, a requested jump first, and stands still while a member's clock is 0.
/// </summary>
// orig: MonsterUpdate_ (monster.c); as the original behaves, as the original reads it
// orig: InitSpoke_ (d6spoke.c); single play's UserPhaseMult 1,000,000 (0x49742400) and UserPhaseClock 1,000, set as each level starts
public sealed class GameTime(CreatureTable table, PartyMotion motion, CreatureDecisions decisions)
{
    /// <summary>Single play's <c>UserPhaseMult</c> and <c>UserPhaseClock</c>, as <c>InitSpoke_</c> sets them (multiplayer's are 10,000 and 100).</summary>
    public const float SinglePlayMultiplier = 1_000_000f;

    /// <summary>Single play's <c>UserPhaseClock</c>.</summary>
    public const int SinglePlayClock = 1000;

    // orig: MonsterUpdate_ (monster.c); the float 1e-4 and the floats 16.0, 2.0
    private const float PhaseScale = 1e-4f, BudgetScale = 16f, BudgetDouble = 2f;
    private const int ReadyWaitMs = 3000;
    // the unsigned "infinity" the search starts from (0xFFFFFFF0)
    private const uint Soonest = unchecked((uint)-16);
    // the member's record byte (pc +0x2759) that keeps it out of the jump; the member's afflictions 5 and 13 (pc +0x1B4, +0x1D4) do too
    private const byte OutOfTheJump = 3;

    /// <summary>The speed of game time (<c>UserPhaseMult</c>).</summary>
    // orig: _UserPhaseMult (d6glob.c)
    // A world starts in the options' real time (100 squared); the original's single play starts each level turn-based (InitSpoke_: 1,000,000 and the clock
    // at 1,000), where a fight stands still while a member waits for an order: the walk does so too when the settings ask (WalkGame.LevelStarts, the default;
    // user, 2026-12-10), and a replay plays turn-based as the session's game did; the hosts' fight clock key (the original's t) switches
    public float PhaseMultiplier { get; set; } = (float)RealTimeClock * RealTimeClock;

    /// <summary>The phase clock's setting (<c>UserPhaseClock</c>): at 1,000 a fight with no clock running stands still.</summary>
    // orig: _UserPhaseClock (d6glob.c); DIVERGENCE: the options' real time to start (see PhaseMultiplier)
    public int PhaseClock { get; set; } = RealTimeClock;

    /// <summary>Whether the fight's clock is turn-based (the clock at 1,000).</summary>
    public bool TurnBased => PhaseClock == SinglePlayClock;

    /// <summary>The options' phase clock the toggle's real time takes (<c>g_CFGPhaseClock</c>: 100, the medium game options' and the session's).</summary>
    // orig: _g_CFGPhaseClock (config.c); GameOptions_Update_ (config.c) sets it from the fight speed slider (0: 100)
    public int OptionsClock { get; set; } = RealTimeClock;

    /// <summary>The phase clock of the options' slowest fight speed, which the session's options give.</summary>
    public const int RealTimeClock = 100;

    /// <summary>
    /// The fight's clock switched as the <c>t</c> key switches it: from turn-based (the clock at 1,000: a fight stands still while a member waits for an order)
    /// to the options' real time (their clock, the multiplier its square), and back.
    /// </summary>
    // orig: Cmd_TogglePhaseClock_ (cmd.c); as the original behaves, single play's half (the test of gMultiPlayer, gGamePLoc, gCMDOpsDisable and the key mode is the
    // caller's); its ModifyPhaseClock_ is RescaleClocks; its line (QueueCombatMsg_) is written by WalkWorld.TogglePhaseClock
    public void TogglePhaseClock()
    {
        var old = PhaseMultiplier;
        if (PhaseClock != SinglePlayClock)
        {
            PhaseClock = SinglePlayClock;
            PhaseMultiplier = SinglePlayMultiplier;
        }
        else
        {
            PhaseClock = OptionsClock;
            PhaseMultiplier = (float)((double)OptionsClock * OptionsClock);
        }
        RescaleClocks(old);
    }

    /// <summary>The level's start in single play: turn-based, the clock at 1,000 and the multiplier 1,000,000, set as they are (no clock is rescaled).</summary>
    // orig: InitSpoke_ (d6spoke.c); single play's branch: UserPhaseMult and UserPhaseClock stored
    public void StartTurnBased()
    {
        PhaseClock = SinglePlayClock;
        PhaseMultiplier = SinglePlayMultiplier;
    }

    /// <summary>
    /// A level's start in a multiplayer session: real time, the clock at 100 and the multiplier 10,000, the running clocks rescaled (a session starts in the
    /// middle of a level: the creatures' clocks go on at the new speed).
    /// </summary>
    // orig: InitSpoke_ (d6spoke.c); its multiplayer branch: UserPhaseMult 10,000 and UserPhaseClock 100
    public void StartMultiPlayer()
    {
        var old = PhaseMultiplier;
        PhaseClock = RealTimeClock;
        PhaseMultiplier = (float)((double)RealTimeClock * RealTimeClock);
        RescaleClocks(old);
    }

    /// <summary>The creatures' running action clocks rescaled from the speed that was to the one now (<see cref="PhaseMultiplier"/> is already the new one).</summary>
    /// <param name="oldMultiplier">The multiplier before the change.</param>
    // orig: ModifyPhaseClock_ (monster.c); each clock is divided by the old scale and multiplied by the new one, each result kept as a 32-bit word
    public void RescaleClocks(float oldMultiplier)
    {
        var old = (float)((double)oldMultiplier * PhaseScale);
        var now = (float)((double)PhaseScale * PhaseMultiplier);
        if (old == 0f)
        {
            return;
        }
        for (var i = 0; i < table.Count; i++)
        {
            var c = table[i];
            if (c.InUse != 0 && c.PhaseClock != 0)
            {
                c.PhaseClock = unchecked((uint)X87.ChopLowWord(c.PhaseClock / (double)old));
                c.PhaseClock = unchecked((uint)X87.ChopLowWord(c.PhaseClock * (double)now));
            }
        }
    }

    /// <summary>
    /// The options' fight speed taken (the host's settings): its phase clock becomes the options' clock and the running one, real time at
    /// that speed (the multiplier its square), as the options screen sets them in single play.
    /// </summary>
    /// <param name="clock">The options' phase clock, 100 to 1,000 (<see cref="Composition.RuleOptions.PhaseClockOf"/>).</param>
    // orig: GameOptions_Update_ (config.c); as the original behaves
    // g_CFGPhaseClock, then (not multiplayer) UserPhaseMult and UserPhaseClock
    // its ModifyPhaseClock_ (run when gPCStatusFlag is 1, as in a game in play) is RescaleClocks
    public void UseOptionsClock(int clock)
    {
        var old = PhaseMultiplier;
        OptionsClock = clock;
        PhaseClock = clock;
        PhaseMultiplier = (float)((double)clock * clock);
        RescaleClocks(old);
    }

    /// <summary>The game time this frame passes (<c>gRampUpSubtract</c>).</summary>
    // orig: _gRampUpSubtract (monster.c)
    public int RampUpSubtract { get; private set; }

    /// <summary>
    /// The frame's game time, worked out where <c>MonsterUpdate_</c> works it out (after the experience is paid): the party in <paramref name="party"/>'s order,
    /// each member's byte +0x2759 by <paramref name="jumpState"/>.
    /// </summary>
    // orig: MonsterUpdate_ (monster.c); as the original behaves
    // C: outside a fight SetAffli_ is called with the party's index, not the member's slot (the same in single play's order 0 to 5); then InitPCAOPNextOrder_
    // C: sets the turn order anew from the steered member
    public void Run(bool ramping, int frameMs, IReadOnlyList<int> party, Func<int, byte> jumpState, TurnOrder order, int steered)
    {
        if (!ramping)
        {
            for (var p = 0; p < party.Count; p++)
            {
                var m = party[p];
                var c = table[m];
                if (c.DeathState == 0 && c.Afflictions[Affliction.Paralyzed] == 0 && c.Afflictions[Affliction.Asleep] == 0)
                {
                    if (c.Action == CreatureAction.Waiting)
                    {
                        c.ActionArg = 0;
                        c.Action = CreatureAction.Ready;
                        motion.ReadyWait[m] = ReadyWaitMs;
                    }
                    c.PhaseClock = 0;
                    decisions.SetAffliction(p, (int)Affliction.Asleep, 0);
                    decisions.SetAffliction(p, (int)Affliction.Paralyzed, 0);
                }
                // C: fld +0x70, fmul 16.0, fmul 2.0, fstp +0x74 (floats)
                c.MoveBudget = (float)((double)c.WalkSpeed * BudgetScale * BudgetDouble);
            }
            order.Init(steered, party);
            // C: fld UserPhaseMult, fmul 1e-4 (float), fild g_frameMS, fmulp, then the chop to a 64-bit integer, its low word kept
            RampUpSubtract = unchecked((int)(long)((double)PhaseMultiplier * PhaseScale * frameMs));
            return;
        }
        uint soonest;
        if (motion.AutoJumpClock > 0)
        {
            soonest = (uint)motion.AutoJumpClock;
            motion.AutoJumpClock = 0;
        }
        else
        {
            soonest = Soonest;
            foreach (var m in party)
            {
                var c = table[m];
                if (c.InUse != 0 && c.DeathState == 0 && jumpState(m) != OutOfTheJump && c.MemberAfflictions[Affliction.Charmed] == 0
                    && c.MemberAfflictions[Affliction.Insane] == 0 && soonest > c.PhaseClock)
                {
                    soonest = c.PhaseClock;
                }
            }
            for (var mon = CreatureTable.PartySlots; mon < table.Count; mon++)
            {
                var c = table[mon];
                if (c.InUse != 0 && c.DeathState == 0 && c.Action != CreatureAction.Held && c.PhaseClock > 0 && soonest > c.PhaseClock)
                {
                    soonest = c.PhaseClock;
                }
            }
        }
        RampUpSubtract = soonest != 0 ? unchecked((int)soonest) : PhaseClock == SinglePlayClock ? 0 : frameMs;
    }
}
