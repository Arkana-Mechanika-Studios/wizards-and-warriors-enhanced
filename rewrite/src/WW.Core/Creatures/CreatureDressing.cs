namespace WW.Core.Creatures;

/// <summary>What a creature's type record says about its look once it is dressed: the hair bits, the kind bits, the clan and the third overlay word.</summary>
/// <param name="HairFlags">The byte +0x130: 1 hair, 2 a hood's hair.</param>
/// <param name="KindFlags">The byte +0x131: 0x10 it has eyes.</param>
/// <param name="Clan">The word +0x1C: clans 6, 7 and 8 take the helmet's hair the members' way.</param>
/// <param name="HairOverlay">The word +0xB6 (the third overlay): a creature with one shows hair group 1.</param>
// orig: SetMonEquipment_ (monster.c), SegRead_SetMonAttachments_ (segwrite.c); the template fields their last part reads
public readonly record struct CreatureLook(byte HairFlags, byte KindFlags, short Clan, short HairOverlay);

/// <summary>What the dressing's look asks of the drawing: the body's eye and hair groups, one group shown, the helmet's hair word.</summary>
// new: the boundary of CreatureDressing; each member names the original's call
public interface IBodyLookSeams
{
    /// <summary>The body's eye groups show frame <paramref name="frame"/>.</summary>
    // orig: TwiddleEyes_ (monster.c) seam: the body's polygon groups (MonsterAppearance.Eyes)
    void Eyes(int mon, int frame);

    /// <summary>The body's hair groups show style <paramref name="style"/>.</summary>
    // orig: TwiddleHair_ (monster.c) seam: the body's polygon groups (MonsterAppearance.Hair)
    void Hair(int mon, int style);

    /// <summary>One polygon group of the body is shown.</summary>
    // orig: GraphObj_HidePolys_ (graphobj.c) seam: the body's polygon groups; its flag 1
    void ShowGroup(int mon, int group);

    /// <summary>The hair style the helmet's data names for the creature's model (+0x24 of the record), or null when the model has no helmet data.</summary>
    // orig: GetHelmData_ (scenload.c) seam: D6HELM.DAT's record for the model (the template's +0xB0) and the helmet (the item's +0x9C)
    short? HelmHair(int mon, int model, int helm);
}

/// <summary>
/// The last part of a creature's dressing, a made one's and a loaded one's alike: the eyes shut when the type has eyes; then, for a type with hair, the hair
/// style: clans 6 to 8 the helmet's style under a helmet, else style 4 (clan 7 also group 3); a type with a third overlay style 1; under a helmet style 1
/// for a hood, else the helmet's; bare-headed style 2 for a hood, else 4.
/// </summary>
// orig: SetMonEquipment_ (monster.c) to the end
// orig: SegRead_SetMonAttachments_ (segwrite.c) to the end (the same code);
// as the original behaves; tests: fq_cs_specs_replay4 (SetMonEquipment_, Replay4Adapters)
public static class CreatureDressing
{
    /// <summary>The helmet's hair style before a helmet with data is met.</summary>
    public const int BareHelmHair = 2;

    private const int ShutEyes = 5, HelmedHairFirst = 0, PlainHair = 4, HoodHair = 2, OverlayHair = 1, HoodUnderHelm = 1, ClanSevenGroup = 3, ClanSeven = 7;
    private const byte EyesBit = 0x10, HairBit = 1, HoodBit = 2;

    /// <summary>The eyes and the hair of a dressed creature.</summary>
    public static void Look(IBodyLookSeams seams, int mon, CreatureLook look, bool helmed, int helmHair)
    {
        if ((look.KindFlags & EyesBit) != 0)
        {
            seams.Eyes(mon, ShutEyes);
        }
        if ((look.HairFlags & (HairBit | HoodBit)) == 0)
        {
            return;
        }
        var hood = (look.HairFlags & HoodBit) != 0;
        if (look.Clan is 6 or ClanSeven or 8)
        {
            if (helmed)
            {
                seams.Hair(mon, HelmedHairFirst);
                seams.Hair(mon, helmHair);
                return;
            }
            seams.Hair(mon, PlainHair);
            if (look.Clan == ClanSeven)
            {
                seams.ShowGroup(mon, ClanSevenGroup);
            }
        }
        else if (look.HairOverlay != 0)
        {
            seams.Hair(mon, OverlayHair);
        }
        else if (helmed)
        {
            seams.Hair(mon, hood ? HoodUnderHelm : helmHair);
        }
        else
        {
            seams.Hair(mon, hood ? HoodHair : PlainHair);
        }
    }
}
