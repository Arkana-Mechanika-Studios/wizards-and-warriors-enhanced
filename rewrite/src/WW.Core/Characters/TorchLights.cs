using WW.Core.Fight;

namespace WW.Core.Characters;

/// <summary>The torch radius and brightness stored for each party slot.</summary>
// orig: _gPCTorchLight, _gPCTorchBrite (d6glob.c)
public sealed class TorchLights(int[] radius, int[] brightness)
{
    /// <summary>The radius for each slot.</summary>
    public int[] Radius { get; } = radius;

    /// <summary>The brightness for each slot.</summary>
    public int[] Brightness { get; } = brightness;

    /// <summary>The unlit party at the start of a game.</summary>
    public TorchLights() : this(new int[Party.Size], new int[Party.Size]) { }

    /// <summary>A separate copy for a new world or save.</summary>
    public TorchLights Copy() => new([.. Radius], [.. Brightness]);

    /// <summary>Burn one charge from the held torch and update the light for this minute.</summary>
    // orig: DrainTorches_ (d6spoke.c); NetMsg_TORCHLIGHT_ has no recipient in single play
    public void Drain(int member, InventoryItem held, short category, Action empty, Action reweigh)
    {
        if (held.Id != 0 && category == ItemKind.Clothing)
        {
            if (held.Charges > 1)
            {
                if (Radius[member] < 1000 || Brightness[member] != 3000)
                {
                    Radius[member] = 1000;
                    Brightness[member] = 3000;
                }
                held.Charges--;
                reweigh();
                return;
            }
            empty();
        }
        if (Radius[member] != 0)
        {
            Radius[member] = 0;
            Brightness[member] = 0;
        }
    }
}
