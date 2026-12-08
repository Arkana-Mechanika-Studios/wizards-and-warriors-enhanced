using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>What hanging an item's object on a creature asks of the objects and the models.</summary>
// new: the boundary of CreatureAttachments; each member names the original's calls it stands for
public interface IAttachedObjectSeams
{
    /// <summary>The creature's object, or null where it has none.</summary>
    // orig: _gMonster (monster.c); the record's +4 seam: the objects
    WorldObject? CreatureBody(int mon);

    /// <summary>A loose object of an item model: the model read when first asked, each of its animated textures at a frame drawn.</summary>
    // orig: Model_Read_ (model.c), Model_AddAnimTex_ (model.c), GraphObj_Create_, GraphObj_RandomAnimTextures_ (graphobj.c) seam: the models
    WorldObject MakeObject(int model);

    /// <summary>A loose object of an item model without animated textures: the model read when first asked (a ship's wheel).</summary>
    // orig: Model_Read_ (model.c), GraphObj_Create_ (graphobj.c) seam: the models
    WorldObject MakeBareObject(int model);

    /// <summary>An object is freed.</summary>
    // orig: GraphObj_Free_ (graphobj.c) seam: the objects
    void FreeObject(WorldObject freed);
}

/// <summary>
/// The item objects that hang on a creature's model: its weapon, armour and helmet as it is dressed or restored from a saved level, the weapon in hand when its
/// hands change, and all of them let go. A hanging object is loose (no terrain slot): its tag names its item kind until it falls.
/// </summary>
// orig: LoadAttachItemObject_ (scenload.c), FreeMonsterAttachments_ (monster.c), ResetWeaponAttach_ (combat.c)
// orig: SegRead_SetMonAttachments_ (segwrite.c); as the original behaves; tests: WW.FunctionTests AttachedObjectAdapters
public sealed class CreatureAttachments(IReadOnlyList<ItemKind> items, IAttachedObjectSeams seams)
{
    /// <summary>The kind bit of a hanging item object's tag; its low word is the item kind.</summary>
    public const uint HangingTag = 0x10000000;

    /// <summary>The places the dressing uses: the head, the shield's, the hand of a held thing, the weapon hand.</summary>
    public const int HeadPlace = 8, ShieldPlace = 12, HeldPlace = 13, WeaponPlace = 14;

    /// <summary>The item model of a ship's wheel (<c>LoadShipWheelAttachObject_</c>'s 140).</summary>
    public const int WheelModel = 0x8C;

    private const int ItemModels = 0xF0, SavedPlaces = 28, LastStuckPlace = 6, WheelPlace = 8;
    private const byte NotCarried = 1, ItemObject = 3;

    /// <summary>
    /// An object of an item's model hangs on a creature's attach place, tagged with the item kind; nothing where the creature's model lacks the place.
    /// </summary>
    // orig: LoadAttachItemObject_ (scenload.c); as the original behaves
    // C: a model number of 240 or more reports an error and returns; the object's word at +0x78 is cleared (no C# field reads it)
    public void Load(int model, int mon, int place, int item)
    {
        if (model >= ItemModels || seams.CreatureBody(mon) is not { Attachments: { } points } body || !points.Has(place))
        {
            return;
        }
        var made = seams.MakeObject(model);
        made.ObjectTag = unchecked(HangingTag + (uint)item);
        made.ObjectFlags |= NotCarried;
        made.Flags108 = ItemObject;
        points.Hang(body, place, made);
    }

    /// <summary>A ship's wheel (item model 140) hangs on its attach place 8, tagged as the ship's part.</summary>
    // orig: LoadShipWheelAttachObject_ (scenload.c); as the original behaves
    // C: SetMonEquipment_ and SegRead_SetMonAttachments_ call it for a ship with 140, the body, 8 and the slot; unlike LoadAttachItemObject_ it asks for no valid
    // C: place, adds no animated textures and does not mark the object carried; its tag is the slot plus 0x4000000 (GraphObj_Create_ keeps edx)
    public void HangWheel(int mon)
    {
        if (seams.CreatureBody(mon) is not { Attachments: { } points } body)
        {
            return;
        }
        var made = seams.MakeBareObject(WheelModel);
        made.ObjectTag = ObjectRef.ShipPartTag + (uint)mon;
        made.Flags108 = ItemObject;
        points.Hang(body, WheelPlace, made);
    }

    /// <summary>An item kind's own model (+0x114) hangs on a creature's attach place.</summary>
    // orig: ATQCheck_ (atqlist.c), SetMonEquipment_ (monster.c); their LoadAttachItemObject_ calls with the kind's model
    public void Hang(int mon, int place, int item) => Load(items[item].Model, mon, place, item);

    /// <summary>Every object hanging on a creature's model comes off and is freed.</summary>
    // orig: FreeMonsterAttachments_ (monster.c); as the original behaves: the helmet's data (+0x94) is freed and cleared first, whatever the model's places
    public void Free(int mon)
    {
        if (seams.CreatureBody(mon) is not { } body)
        {
            return;
        }
        body.HelmData = null;
        if (body.Attachments is not { } points)
        {
            return;
        }
        for (var place = 0; place < points.Count; place++)
        {
            if (body.Parts[place] is { } held)
            {
                points.TakeOff(body, place);
                seams.FreeObject(held);
                body.Parts[place] = null;
            }
        }
    }

    /// <summary>Whether nothing hangs on a place of the creature's model (true also where it has no object).</summary>
    // orig: SetMonEquipment_ (monster.c); its test of the object's attached pointer (+0x5C, place 13)
    public bool Empty(int mon, int place) => seams.CreatureBody(mon) is not { } body || place >= body.Parts.Length || body.Parts[place] is null;

    /// <summary>The weapon hand's object is freed and the new weapon's hangs there, when the kind has a model to hang.</summary>
    // orig: ResetWeaponAttach_ (combat.c); as the original behaves
    // C: the hand's place is read whatever the model's count of places; a kind below 0 would read before the item table (here: none)
    public void ResetWeapon(int mon, int item)
    {
        if (seams.CreatureBody(mon) is not { } body)
        {
            return;
        }
        if (WeaponPlace < body.Parts.Length && body.Parts[WeaponPlace] is { } held)
        {
            body.Attachments?.TakeOff(body, WeaponPlace);
            seams.FreeObject(held);
            body.Parts[WeaponPlace] = null;
        }
        if (item > 0 && (items[item].Flags & ItemKind.Enchanted) != 0)
        {
            Hang(mon, WeaponPlace, item);
        }
    }

    /// <summary>
    /// A saved creature's objects hang again: each of the 28 saved places with a kind gets the kind's model; one stuck in the body (places 0 to 6) is
    /// drawn from its first attach point.
    /// </summary>
    // orig: SegRead_SetMonAttachments_ (segwrite.c); as the original behaves: its loop's attaching
    // C: a stuck object whose model has no attach point would stop the original (GraphObj_SetOrigin_'s D6Err_); here it is left as it hangs
    // C: a ship hangs its wheel instead (HangWheel, the caller's); the helmet's data and the hair are CreatureEntry.LookRestored's; the hands' words and the shield
    // C: value it sets first are read from the file after it (the creature's restoring)
    public void Restore(int mon, IReadOnlyList<short> kinds)
    {
        for (var place = 0; place < SavedPlaces && place < kinds.Count; place++)
        {
            int kind = kinds[place];
            if (kind == 0)
            {
                continue;
            }
            Hang(mon, place, kind);
            if (place <= LastStuckPlace && seams.CreatureBody(mon)?.Parts[place] is { Attachments: { } own } stuck)
            {
                own.SetOrigin(stuck, 0);
            }
        }
    }
}
