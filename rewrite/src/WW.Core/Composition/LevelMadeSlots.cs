namespace WW.Core.Composition;

/// <summary>The level's creature slots of what it made and its dropped items' list, as the segment keeps them.</summary>
/// <param name="EncounterIndex"><c>gGenEncIdx</c>: where the encounters' purge looks next.</param>
/// <param name="Encounters"><c>gGenEncSlot</c>: the random encounters' creature slots, -1 none.</param>
/// <param name="FaunaIndex"><c>gFaunaIdx</c>: where the fauna's purge looks next.</param>
/// <param name="Fauna"><c>gFaunaSlot</c>: the fauna's creature slots, -1 none.</param>
/// <param name="Conjured"><c>gConjureSlot</c>: the summoned creatures' slots, -1 none.</param>
/// <param name="ConjureTime"><c>gConjureTime</c>: how long each summoned creature stays, ms (-1 for good).</param>
/// <param name="ConjureTurn"><c>gConjureTurn</c>: the milliseconds between each summoned creature's turns.</param>
/// <param name="WorldItemIndex"><c>gWorldItemIdx</c>: where the dropped items' purge looked last.</param>
/// <param name="WorldItems"><c>WorldItemList</c>: the dropped items' object slots, -1 free.</param>
// orig: SegRead_EventData_ (segwrite.c); gConjureIdx is left out: only InitGenEnc_ and the segment touch it, so the segment carries it as read
public sealed record LevelMadeSlots(int EncounterIndex, IReadOnlyList<short> Encounters, int FaunaIndex, IReadOnlyList<short> Fauna, IReadOnlyList<short> Conjured,
    IReadOnlyList<int> ConjureTime, IReadOnlyList<int> ConjureTurn, int WorldItemIndex, IReadOnlyList<int> WorldItems);
