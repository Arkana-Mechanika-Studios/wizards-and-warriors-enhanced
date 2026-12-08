using WW.Core.Characters;

namespace WW.Core.Fight;

/// <summary>The spells' helpers' own seams with the air answered by the C#: a spell that gives air fills the creature's lungs and a member's tanks.</summary>
// new: the composition of the spells' helpers with the air supply; each call stands where the original makes it
public sealed class PortedSpellHelperSeams(ISpellHelperWorldSeams inner, AirSupply air) : ISpellHelperSeams
{
    /// <inheritdoc/>
    public void SoundAt(int sound, Vec3 place) => inner.SoundAt(sound, place);

    /// <inheritdoc/>
    // orig: RefreshAirSupply_ (pccreate.c); C# (AirSupply.Refresh)
    public void RefreshAir(int mon) => air.Refresh(mon);
}
