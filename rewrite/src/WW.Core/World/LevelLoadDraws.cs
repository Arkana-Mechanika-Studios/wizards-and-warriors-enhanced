namespace WW.Core.World;

/// <summary>The level's foliage list as its load draws from it.</summary>
/// <param name="Records">The list's records (each draws, foliage or not).</param>
/// <param name="Kinds">The number of tree kinds a record draws among (the swamp's three, else five).</param>
// new: the counts LoadStaticObjects_ (scenload.c) reads from the level's .FOL file and its two kind lists, as plain data
public readonly record struct FoliageDraw(int Records, int Kinds);

/// <summary>
/// The draws a level's load makes from the game's generator before its creatures' and NPCs': the kind of each foliage record's tree, then
/// the first frame of each saved prop's animated textures. The trees' kinds choose the props the world places (their radius and height); the frames are the
/// renderer's. Each draws as the original does, so the generator stands where the original's does when the creatures' and NPCs' draws follow.
/// </summary>
// orig: LoadSpokeSegment_ (d6spoke.c); its calls of LoadStaticObjects_ and SegRead_Segment_
// orig: SegRead_ObjectData_ (segwrite.c); the props' before the creatures'
public static class LevelLoadDraws
{
    /// <summary>Each foliage record's tree kind, an index into the level's kind list.</summary>
    // orig: LoadStaticObjects_ (scenload.c); as the original behaves: one Random_ of the kinds' count for every record of the list, before its kind is looked at
    public static int[] Foliage(FoliageDraw foliage, GameRandom random)
    {
        var kinds = new int[foliage.Records];
        for (var i = 0; i < kinds.Length; i++)
        {
            kinds[i] = random.Next(foliage.Kinds);
        }
        return kinds;
    }

    /// <summary>The first frame of each animated texture of the saved props (their frame counts in the load's order), drawn.</summary>
    // for a prop whose type has bit 0x40 of +0x20, one Random_ of the texture set's frame count for each animated texture its model's parts list (the loader adds
    // the model's extensions of kind 1 to its first part)
    // orig: SetPropAnt_ (events.c), GraphObj_RandomAnimTextures_ (graphobj.c); as the original behaves
    // orig: LoadPropObject_ (scenload.c), Model_AddAnimTex_ (model.c); the list's entries
    // C: the frames drawn go to the object's texture offsets (+0x9C) (PropTexturePhases)
    public static short[] PropTextures(IReadOnlyList<int> frameCounts, GameRandom random)
    {
        var drawn = new short[frameCounts.Count];
        for (var i = 0; i < drawn.Length; i++)
        {
            drawn[i] = (short)random.Next(frameCounts[i]);
        }
        return drawn;
    }
}
