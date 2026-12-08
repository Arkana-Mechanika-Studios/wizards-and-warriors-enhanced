using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>
/// A terrain object of the level as the item rules read it: where it stands, whether it is an item lying in the
/// world, the prop's box and lock bits, and the instance a dropped item keeps. Drawing, collision and the object lists are not here.
/// </summary>
// orig: _gTerrObj (the object: +8 place, +0x14 turn, +0x73 flags, +0x68 model), _gTerrObjData, _gTerrObjExt (scenload.c)
// orig: _Prop (+0x20 flags)
public sealed class LevelObject(Physics.WorldObject? body = null)
{
    private readonly Physics.WorldObject _body = body ?? new();
    /// <summary>An item's flag in <see cref="ObjectFlags"/>: the object is an item lying in the world.</summary>
    public const byte ItemFlag = 0x40;
    /// <summary>A prop's bit in <see cref="PropFlags"/>: a box whose opening places treasure (a chest or a crate).</summary>
    public const byte BoxProp = 0x10;
    /// <summary>A prop's bit in <see cref="PropFlags"/>: it has a lock that is a switch (opened by a key or a deed).</summary>
    public const byte LockProp = 0x01;
    /// <summary>The extension kind that keeps an instance (<c>ObjExt_Create_(…, 2)</c>).</summary>
    public const int InstanceExtension = 2;

    /// <summary>Where it stands (object +8).</summary>
    public Vec3 Place { get => _body.Position; set => _body.Position = value; }
    /// <summary>Its turn (object +0x14).</summary>
    public Vec3 Turn;
    /// <summary>The object's flag byte +0x73: <see cref="ItemFlag"/>.</summary>
    public byte ObjectFlags;
    /// <summary>The prop's flag byte (<c>Prop[Data]</c> +0x20): <see cref="BoxProp"/>, <see cref="LockProp"/>.</summary>
    public byte PropFlags;
    /// <summary>The float at its model's +0x69C: a crate's treasure falls within it, less 64 (meaning UNCERTAIN: the model's radius).</summary>
    public float ModelReach;
    /// <summary>The float at its model's +0x6A0: the model's height.</summary>
    public float ModelHeight;
    /// <summary>The kind of its extension record (<c>gTerrObjExt[slot]</c> +4), 0 none.</summary>
    public int ExtensionKind;
    /// <summary>The instance an extension of kind 2 keeps (+8, 86 bytes): a dropped item remembers its charges and name.</summary>
    public InventoryItem? Instance;

    /// <summary>Whether it is an item lying in the world.</summary>
    public bool IsItem => (ObjectFlags & ItemFlag) != 0;

    /// <summary>The instance it keeps, when its extension is of the kind that keeps one.</summary>
    public InventoryItem? KeptInstance => ExtensionKind == InstanceExtension ? Instance : null;
}

/// <summary>The level's terrain objects by slot, and the range of slots that are the level's own (the search of <c>WorldItemExists_</c>).</summary>
// orig: _gTerrObj, _gFirstTerrObject, _gTerrObjN (scenload.c)
public sealed class LevelObjects
{
    /// <summary>How many slots the tables have (gTerrObjData's 0x5000 bytes).</summary>
    public const int Capacity = 5120;

    /// <summary>Each slot's data word (<c>gTerrObjData</c>): an item object's kind, a prop's number in <c>Prop</c>. It is read whether or not the slot holds an object.</summary>
    public int[] Data { get; } = new int[Capacity];
    /// <summary>The objects that exist, by slot (a slot not here is <c>gTerrObj[slot] == 0</c>).</summary>
    public Dictionary<int, LevelObject> Slots { get; } = [];
    /// <summary>The first slot searched (<c>gFirstTerrObject</c>).</summary>
    public int First;
    /// <summary>The end of the slots searched (<c>gTerrObjN</c>).</summary>
    public int End;

    /// <summary>The object in a slot, or null.</summary>
    public LevelObject? this[int slot] => Slots.GetValueOrDefault(slot);

    /// <summary>The slot a new terrain object takes: the first empty one from <see cref="First"/> below <see cref="End"/>, else <see cref="End"/>, which grows by one.</summary>
    // orig: CreateItemObject_, AttachToItemObject_ (scenload.c); as the original behaves: the search both make
    // C: the original reports an error (D6Err_) when the end reaches 5,120 and goes on; here it throws
    public int TakeSlot()
    {
        for (var slot = First; slot < End; slot++)
        {
            if (!Slots.ContainsKey(slot))
            {
                return slot;
            }
        }
        if (End + 1 >= Capacity)
        {
            throw new InvalidOperationException($"no free terrain object slot (the tables hold {Capacity})");
        }
        return End++;
    }

    /// <summary>
    /// A loose item object that hung on a model becomes a terrain object: it takes a slot, the slot's data word takes the item kind its tag named, and it is
    /// tagged as the slot's item. Its slot.
    /// </summary>
    // orig: AttachToItemObject_ (scenload.c); as the original behaves
    // C: an object whose tag is not a hanging item's stops the original (D6Err_); the object's extension (+0xA4) moves to the slot's (gTerrObjExt): the caller's
    public int Adopt(Physics.WorldObject loose)
    {
        var slot = TakeSlot();
        Data[slot] = (int)(loose.ObjectTag & World.ObjectRef.IndexMask);
        loose.Flags108 = ItemKind108;
        loose.ObjectTag = World.ObjectRef.Item(slot).Value;
        return slot;
    }

    private const byte ItemKind108 = 3;                 // the word at +0x6C of an item's object
}
