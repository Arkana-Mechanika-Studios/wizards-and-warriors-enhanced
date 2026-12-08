namespace WW.Core.Composition;

/// <summary>The bytes of a prop's type record that a click and a switch read.</summary>
/// <param name="Record">Its record number in D6PROP.DAT (<c>gTerrObjData</c>).</param>
/// <param name="Name">Its name (the record's first bytes).</param>
/// <param name="Kind">Byte +0x20: bit 0 a switch, bit 4 a chest.</param>
/// <param name="Kind2">Byte +0x21: bit 6 smashable, bit 7 a fountain.</param>
/// <param name="MassBits">The word at +0x28 (a float's bits).</param>
/// <param name="Sound">The word at +0x30: its sound, 0 none.</param>
/// <param name="Kind3">Byte +0x22: bit 1 floats, bit 2 a held prop may be lifted over it (DragProp_).</param>
/// <param name="Replacement">The word at +0x2C: the prop record that replaces it when smashed.</param>
/// <param name="Effect">The word at +0x2E: its crate effect, 0 none.</param>
/// <param name="DragIcon">The word at +0x1E: its drag icon's number (<c>gDragIcon</c>), the picture the inspect parchment shows for a trapped box.</param>
/// <param name="SoundRadius">The int at +0x34: how far its looping sound is heard, 0 none.</param>
// orig: _Prop (scenload.c); the fields ProcessAction_, the order givers, HitTheSwitch_ and DragProp_ read
public sealed record StartingProp(int Record, string Name, byte Kind, byte Kind2, uint MassBits, short Sound, byte Kind3 = 0, short Replacement = 0, short Effect = 0,
    short DragIcon = 0, int SoundRadius = 0);

/// <summary>A prop made while the walk runs: its model's file, its object and its type bytes.</summary>
/// <param name="ModelName">The model's file, which the scene draws it with.</param>
/// <param name="Placed">The object as the load places props.</param>
/// <param name="Kind">The prop's type record.</param>
// orig: LoadPropObject_ (scenload.c)
public sealed record NewProp(string ModelName, StartingObject Placed, StartingProp Kind);
