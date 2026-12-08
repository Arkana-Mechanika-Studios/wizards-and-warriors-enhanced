using WW.Core.World;

namespace WW.Core.Items;

/// <summary>What a box's opening sound calls out to.</summary>
// orig: OpenChestSFX_ (traps.c); its callee
public interface IChestSoundSeams
{
    /// <summary>A sound that follows a prop of the land (type 10), at an offset from it.</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam (eax the sound, edx 10, ebx the slot, ecx the offset)
    void PropSound(int sound, int slot, Vec3 offset);
}

/// <summary>A box opens with its prop type's sound, raised by its model's height, heard to 24,576.</summary>
// orig: OpenChestSFX_ (traps.c); as the original behaves
public sealed class ChestOpenSound(ObjectWorld world, Func<int, short> propSound, IChestSoundSeams seams)
{
    private const float HeardTo = 24576f;      // 0x46C00000

    /// <summary>The sound of the box in terrain slot <paramref name="slot"/>, if the slot holds an object.</summary>
    // C: the offset is a local: 0, the model's float +0x6A0 (copied as a dword), 24,576; the sound is the type record's word +0x30
    public void Open(int slot)
    {
        if (world.TerrainObjects.GetValueOrDefault(slot) is not { } box)
        {
            return;
        }
        seams.PropSound(propSound(slot), slot, new Vec3(0f, box.ModelLift, HeardTo));
    }
}
