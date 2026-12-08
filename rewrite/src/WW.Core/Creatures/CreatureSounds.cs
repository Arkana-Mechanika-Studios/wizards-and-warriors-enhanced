using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>A creature's sound of a kind: one of its voice record's sounds of that kind, picked at random (the pick draws a number).</summary>
// orig: GetMonSound_ (combat.c); as the original behaves; tests: WW.FunctionTests SoundAdapters
public static class CreatureSounds
{
    /// <summary>
    /// The sound number a creature makes for a kind of sound, 0 for none: with no voice record, or none of the kind, nothing is drawn; else one of the kind's
    /// sounds is picked by one draw of the generator.
    /// </summary>
    // orig: GetMonSound_ (combat.c)
    // as the original behaves (eax the creature, edx the kind; Random_(count), then the word at the entry's sounds plus twice the draw)
    // C: the original tests the creature's kind record for null; a creature here has a voice exactly when it has a kind (WalkWorld.PlaceCreature).
    // C: a count above the three sounds of an entry reads the next entry's words; the game's D6MONSND.DAT has none (counts 0 to 3, RecordDatabaseTests), so it is refused
    public static int Pick(Creature creature, int kind, GameRandom random)
    {
        if (creature.Voice is not { } voice || kind < 0 || kind >= voice.Kinds.Count || voice.Kinds[kind].Count == 0)
        {
            return 0;
        }
        var sounds = voice.Kinds[kind];
        var pick = random.Next(sounds.Count);
        return pick < sounds.Numbers.Count ? sounds.Numbers[pick] : throw new InvalidOperationException($"sound kind {kind} counts {sounds.Count} sounds, the record holds {sounds.Numbers.Count}");
    }

    /// <summary>A creature's sound of a kind is picked (<paramref name="pick"/>) and, when there is one (any but 0), played at the creature.</summary>
    // orig: PlayMonSound_ (combat.c); as the original behaves: GetMonSound_ (eax the creature, edx the kind), then NetMsg_SFX_Ex_
    // (the sound, type 1, the creature, no offset) when it answered other than 0
    public static void Play(int creature, int kind, Func<int, int, int> pick, Action<int, int> play)
    {
        var sound = pick(creature, kind);
        if (sound != 0)
        {
            play(sound, creature);
        }
    }

    /// <summary>
    /// The sound a party member cries when hurt (<paramref name="hurt"/>) or struck at: when hurt, one time in two one of its sex's three pain cries (a second draw);
    /// else its race's and sex's cry (races below 5 have one per sex), or its race's own, the next one when hurt.
    /// </summary>
    // orig: PlayPCWoundSFX_ (combat.c); as the original behaves: eax the member, edx the flag; Random_(2) only with the flag, Random_(3) after a 0;
    // the sound numbers 0x294 + 3 x sex + the draw, 0x276 + 4 x race + 2 x sex below race 5, 0x280 + 2 x race from 5; NetMsg_SFX_Ex_ plays it (sound, not here); tests: fq_cs_specs_replay7 (Replay7Adapters)
    // C: the caller tests the member's slot (0 to 5) and that it is in use; the C# takes the member's record
    // C: the pain cries are numbered by the sex word (+0x18), not the race: the original reads the same word, +0x18, for both the 3 x term and the 2 x sex term (function test)
    // C: the cry past the pain draw is the base plus the flag: edx still holds the flag (1 when hurt) at the final add, the second of the pair
    public static int MemberWound(Characters.PartyMember member, bool hurt, GameRandom random)
    {
        const int PainCries = 0x294, SexCries = 0x276, RaceCries = 0x280, PainCount = 3, SexedRaces = 5;
        if (hurt && random.Next(2) == 0)
        {
            return PainCries + PainCount * member.Sex + random.Next(PainCount);
        }
        var cry = member.Race < SexedRaces ? SexCries + 4 * member.Race + 2 * member.Sex : RaceCries + 2 * member.Race;
        return hurt ? cry + 1 : cry;
    }
}
