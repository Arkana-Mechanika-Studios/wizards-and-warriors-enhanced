using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>What dressing a party member's model asks of the models and the drawing.</summary>
// new: the boundary of MemberCostume; each member names the original's call it stands for
public interface ICostumeSeams : IAppearanceSeams
{
    /// <summary>The member's body, or null where it has none.</summary>
    // orig: _gMonster (monster.c); the record's pointer +4
    WorldObject? BodyOf(int mon);

    /// <summary>Every object hanging on the creature's model is taken off and freed.</summary>
    // orig: FreeMonsterAttachments_ (monster.c); C# (CreatureAttachments.Free)
    void FreeAttachments(int mon);

    /// <summary>An item's own model hangs on a place of the creature's model.</summary>
    // orig: LoadAttachItemObject_ (scenload.c); C# (CreatureAttachments.Hang); called with the item kind's model, the creature, the place and the kind
    void HangItem(int mon, int place, int item);

    /// <summary>The textures of the model in a slot are back as they were read.</summary>
    // orig: Model_ResetTextures_ (model.c) seam: the models; called with the model's pointer +0x68C
    void ResetTextures(int slot);

    /// <summary>The helmet data for the member's model kind and the kind's helmet number is found and kept on the body (its +0x94); where there is some, its slot word is set to 8.</summary>
    /// <returns>The word the helmet data's slot held before, or null where there is no helmet data.</returns>
    // orig: MyPCModel_ (monster.c), GetHelmData_ (scenload.c) seams: the models; the helmet data's word +0x24
    short? FitHelm(WorldObject body, int member, int helm);

    /// <summary>The body's eyes are set to a frame.</summary>
    // orig: TwiddleEyes_ (monster.c) seam: the models
    void Eyes(WorldObject body, int frame);

    /// <summary>An overlay is laid on the model in a slot.</summary>
    // orig: Model_AddOverlay_ (model.c) seam: the models; called with the model's pointer +0x68C
    void AddOverlay(int slot, int overlay);

    /// <summary>The overlays laid on the model in a slot are done: the model's textures are made.</summary>
    // orig: Model_DoneOverlays_ (model.c) seam: the models
    void DoneOverlays(int slot);
}

/// <summary>
/// A party member's model is dressed from what the member wears: its textures reset, the objects that hang on it (head item, helmet, weapon, shield, clothing)
/// hung, which hair groups and eyes show, and the overlays of its look laid in order. Only the models and the objects that hang on the body change: no rule
/// state does.
/// </summary>
// orig: SetPCCostume_ (monster.c); as the original behaves; tests: WW.FunctionTests Logic1AdaptersB2
public sealed class MemberCostume(IReadOnlyList<ItemKind> items, MonsterAppearance appearance, ICostumeSeams seams)
{
    /// <summary>The kind of the item a member's head flag hangs on its head (the kinds a costume reads go up to it).</summary>
    public const int HeadItem = 317;

    private const int FirstWorn = 60, EndWorn = 78;
    private const int HelmPlace = CreatureAttachments.HeadPlace, ShieldPlace = CreatureAttachments.ShieldPlace, HeldPlace = CreatureAttachments.HeldPlace;
    private const int WeaponPlace = CreatureAttachments.WeaponPlace;
    private const byte HeadItemBit = 2;
    private const int HelmBodyPart = 5, BodyParts = 5, Eyes = 5;
    private const int DefaultHairFirst = 2, LikenessBase = 0x1E, MaleBeard = 0x1D, RobedKind = 0x29;

    // the race words the look tells apart (meaning UNCERTAIN beyond their numbers): 0 to 4 have hair groups of their own
    private const int RaceHuman = 0, RaceSecond = 1, RaceFifth = 5, RaceSixth = 6, RaceSeventh = 7, RaceEighth = 8;

    // the order the overlays are laid on: the slots of the five costume bytes
    private static ReadOnlySpan<byte> OverlayOrder => [1, 4, 2, 0, 3];

    /// <summary>Dresses the member's model in <paramref name="slot"/> (the member's own slot, 128 + the member).</summary>
    /// <param name="member">The sheet.</param>
    /// <param name="mon">The member's creature slot.</param>
    /// <param name="slot">The member's model slot.</param>
    // orig: SetPCCostume_ (monster.c); as the original behaves
    // C: an armour's body part above 5 writes the original's own locals; no retail item has one, so it throws here
    public void Dress(PartyMember member, int mon, int slot)
    {
        var overlay = new byte[BodyParts];
        seams.ResetTextures(slot);
        seams.FreeAttachments(mon);
        var body = seams.BodyOf(mon)!;
        var helmed = false;
        int hairShown = 2;
        if ((member.HeadItemFlags & HeadItemBit) != 0)
        {
            seams.HangItem(mon, HelmPlace, HeadItem);
            helmed = Fit(body, mon, items[HeadItem].Reach, ref hairShown);
        }
        for (var i = FirstWorn; i < EndWorn; i++)
        {
            var worn = member.Items[i];
            if (worn.Id == 0 || (worn.Flags & InventoryItem.Equipped) == 0)
            {
                continue;
            }
            var kind = items[worn.Id];
            switch (kind.Category)
            {
                case ItemKind.Armor when kind.WeaponKind == HelmBodyPart:
                    if (!helmed && (kind.Flags & ItemKind.Enchanted) != 0)
                    {
                        seams.HangItem(mon, HelmPlace, worn.Id);
                        helmed = Fit(body, mon, kind.Reach, ref hairShown);
                    }
                    break;
                case ItemKind.Armor:
                    overlay[kind.WeaponKind is >= 0 and < BodyParts ? kind.WeaponKind : throw new InvalidOperationException($"armour body part {kind.WeaponKind}")] = (byte)kind.Costume;
                    break;
                case ItemKind.Weapon when (kind.Flags & ItemKind.Enchanted) != 0:
                    if ((kind.Flags & ItemKind.Thrusts) != 0)
                    {
                        seams.HangItem(mon, HeldPlace, worn.Id);
                    }
                    else if (member.Ready[0] == i)
                    {
                        seams.HangItem(mon, WeaponPlace, worn.Id);
                    }
                    break;
                case ItemKind.Shield when (kind.Flags & ItemKind.Enchanted) != 0:
                    seams.HangItem(mon, ShieldPlace, worn.Id);
                    break;
                case ItemKind.Clothing when (kind.Flags & ItemKind.Enchanted) != 0:
                    seams.HangItem(mon, HeldPlace, worn.Id);
                    break;
            }
        }
        if (member.WisdomTest == 0)
        {
            Look(member, body, slot, overlay, helmed, hairShown);
        }
        seams.DoneOverlays(slot);
    }

    // the helmet's data is fitted to the body; where there is some, the member's own hair group shown with it is the data's old word
    private bool Fit(WorldObject body, int mon, int helm, ref int hairShown)
    {
        if (seams.FitHelm(body, mon, helm) is { } old)
        {
            hairShown = old;
        }
        return true;
    }

    // the eyes, the hair groups, the likeness's overlays, then the costume bytes' overlays in order
    private void Look(PartyMember member, WorldObject body, int slot, byte[] overlay, bool helmed, int helmHair)
    {
        seams.Eyes(body, Eyes);
        var race = member.Race;
        if (race is >= RaceHuman and <= 4)
        {
            if (overlay[2] != 0)
            {
                appearance.Hair(body, 1);
            }
            else if (helmed)
            {
                appearance.Hair(body, member.LikenessMark != 0 ? 1 : helmHair);
            }
            else if (race == RaceSecond && member.Sex == RaceSecond)
            {
                appearance.Hair(body, (member.LikenessMark == 0 ? 1 : 0) + DefaultHairFirst);
            }
            else
            {
                appearance.Hair(body, member.LikenessMark != 0 ? 2 : 4);
            }
        }
        else if (race is RaceSeventh or RaceSixth or RaceEighth)
        {
            if (helmed)
            {
                appearance.Hair(body, 0);
                appearance.Hair(body, helmHair);
            }
            else
            {
                appearance.Hair(body, 4);
                if (race == RaceSeventh)
                {
                    seams.HidePolygons(body, 3, true);
                }
            }
        }
        Likeness(member, slot);
        if (overlay[4] == 0 && race is >= RaceHuman and <= 4 or RaceSeventh)
        {
            overlay[4] = 1;
        }
        if (overlay[0] == 0 && (member.Sex == 1 || race == RaceSeventh) && race is >= RaceHuman and <= 4 or RaceSeventh)
        {
            overlay[0] = MaleBeard;
        }
        if (overlay[0] == 0 && race == RaceFifth)
        {
            overlay[0] = RobedKind;
        }
        foreach (var order in OverlayOrder)
        {
            if (overlay[order] != 0)
            {
                seams.AddOverlay(slot, overlay[order]);
            }
        }
    }

    // the likeness's own overlay: a human's likeness 7 and 8 first lay the base one, and a woman's (or 8) then its own
    private void Likeness(PartyMember member, int slot)
    {
        var likeness = member.Likeness;
        if (member.Race == RaceHuman)
        {
            if (likeness is 7 or 8)
            {
                seams.AddOverlay(slot, LikenessBase);
                if (member.Sex == 1 || likeness == 8)
                {
                    seams.AddOverlay(slot, (byte)(likeness + LikenessBase));
                }
            }
            else if (likeness > 0)
            {
                seams.AddOverlay(slot, (byte)(likeness + LikenessBase));
            }
        }
        else if (likeness > 0)
        {
            seams.AddOverlay(slot, (byte)(likeness + LikenessBase));
        }
    }
}
