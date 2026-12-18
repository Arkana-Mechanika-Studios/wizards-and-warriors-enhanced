using System.Collections.Immutable;
using WW.Core.Creatures;

namespace WW.Runner.Assets;

// new: the unmounted player timeline. Keep stored swings, punches and item uses
// on the model's normal lookup. Only fit a missing sequence with its original timing.
internal readonly record struct PartyClip(int Sequence, int First, int Last, int Action)
{
    internal static readonly ImmutableArray<PartyClip> All =
    [
        new(AnimationChoices.Walk, 103, 122, 103),
        new(AnimationChoices.Run, 139, 154, 139),
        new(AnimationSequences.Wound, 171, 186, 171),
        new(AnimationSequences.Death, 187, 215, 187),
        new(AnimationSequences.DeadDown, 216, 216, 216),
        new(49, 296, 310, 302), new(51, 326, 343, 334), new(54, 344, 363, 351),
        new(59, 364, 382, 371), new(60, 383, 404, 396), new(70, 405, 435, 423),
        new(75, 436, 456, 442), new(85, 457, 471, 461), new(90, 472, 487, 479),
        new(93, 510, 528, 519), new(94, 529, 555, 542),
        new(100, 556, 581, 572), new(102, 582, 599, 585), new(103, 600, 615, 609),
        new(105, 616, 636, 624)
    ];

    internal bool Travel => Sequence is AnimationChoices.Walk or AnimationChoices.Run;
    internal bool Falling => Sequence is AnimationSequences.Death or AnimationSequences.DeadDown;

    // If a known exact match fails verification, leave the original fallback intact.
    internal bool HasSource(string body) => body switch
    {
        "hm" => Travel || Falling || Sequence is AnimationSequences.Wound or 51 or 54 or 59 or 70 or 90 or 100 or 102 or 103,
        "hfrobe" => Travel || Falling || Sequence is AnimationSequences.Wound or 85 or 100 or 102 or 103,
        "dmrobe" => Sequence is AnimationChoices.Walk or AnimationSequences.Wound or 85 or 100 or 102 or 103,
        _ => false
    };
}
