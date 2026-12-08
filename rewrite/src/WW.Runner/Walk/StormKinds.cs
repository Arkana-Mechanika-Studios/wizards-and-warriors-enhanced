namespace WW.Runner.Walk;

/// <summary>The storm records' kinds (a storm record's +0x86C) the drawing of their models and sprites tells apart.</summary>
// orig: StormSpell_Draw_ (spelleff.c); its compares of the kind (+0x86C)
internal static class StormKinds
{
    /// <summary>A fireball, a fire bomb, the ice raven.</summary>
    public const int Fireball = 0, FireBomb = 4, IceRaven = 8;

    /// <summary>The breaths: the second, the first, the third.</summary>
    public const int SecondBreath = 0x18, Breath = 0x19, ThirdBreath = 0x43;

    /// <summary>The fire, rock and ice storms (their falling pieces).</summary>
    public const int FireStorm = 0x3D, RockStorm = 0x3E, IceStorm = 0x3F;

    /// <summary>The clouds and the explosion ring.</summary>
    public const int SecondCloud = 0x44, Cloud = 0x45, Ring = 0x47;

    /// <summary>The ice ball, the rock ball, the viper, the spore cloud.</summary>
    public const int IceBall = 0x49, RockBall = 0x4A, Viper = 0x4D, SporeCloud = 0x60;
}
