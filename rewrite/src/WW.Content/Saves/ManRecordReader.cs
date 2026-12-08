namespace WW.Content.Saves;

/// <summary>
/// The fight's values of a "man" record (the 302-byte network form of a creature that a save keeps for each member and each creature of the level): the scores a
/// blow and a wound read, the blow's state, and the animation queue the fight's animation steps through.
/// </summary>
/// <param name="Fatigue">+0x200: tiredness.</param>
/// <param name="Accuracy">+0x202: the skill to hit.</param>
/// <param name="Defense">+0x204: the dodge.</param>
/// <param name="ArmorClass">+0x206: the armour worn.</param>
/// <param name="ShieldValue">+0x208: the shield's value.</param>
/// <param name="ActionTime">+0x20C: the time an action takes, in milliseconds.</param>
/// <param name="Might">+0x1BC.</param>
/// <param name="Agility">+0x1BE.</param>
/// <param name="ArmorBonus">+0x1C0.</param>
/// <param name="DamageBonus">+0x1C2.</param>
/// <param name="Threat">+0x1C4.</param>
/// <param name="Quickness">+0x1C6.</param>
/// <param name="Status">+0x1C8.</param>
/// <param name="Status2">+0x1C9.</param>
/// <param name="BlowFlags">+0x1CA.</param>
/// <param name="ActionAnimation">+0x10E: the animation the action plays.</param>
/// <param name="LaterSequences">+0x120: the three sequences queued after the second.</param>
/// <param name="CorpseTurn">+0x6C: the turn a falling body is given.</param>
// orig: LoadNetManToMan_ (network.c); the offsets of its record, as the original behaves
public sealed record SavedManFight(
    short Fatigue, short Accuracy, short Defense, short ArmorClass, short ShieldValue, int ActionTime, short Might, short Agility, short ArmorBonus, short DamageBonus, short Threat,
    short Quickness, byte Status, byte Status2, byte BlowFlags, short ActionAnimation, IReadOnlyList<short> LaterSequences, short CorpseTurn);

/// <summary>Reads a creature's "man" record: what <c>LoadNetManToMan_</c> copies into its slot of the creature table.</summary>
// orig: LoadNetManToMan_ (network.c); as the original behaves (the moving fields, the fight's); tests: SegmentTests, ManRecordReaderTests
public static class ManRecordReader
{
    /// <summary>The record's size in a save.</summary>
    public const int Bytes = 302;

    private const int Afflictions = 14, EnchantTimes = 20, LaterSequenceCount = 3;

    // the record's fields, by LoadNetManToMan_ (network.c)
    private const int HitPoints = 0, MaxHitPoints = 2, Fatigue = 4, Accuracy = 6, Defense = 8, ArmorClass = 0xA, ShieldValue = 0xC, DeathState = 14, ActionTime = 0x10, Affliction = 20,
        EnchantCount = 88, EnchantTime = 154, Might = 0xDA, Agility = 0xDC, ArmorBonus = 0xDE, DamageBonus = 0xE0, Threat = 0xE2, Quickness = 0xE4, Status = 0xE6, Status2 = 0xE7,
        BlowFlags = 0xE8, Action = 234, ActionArg = 236, Gait = 238, ActionAnimation = 0xF0, PhaseClock = 242, ObjectFrame = 246, AnimSeq = 250, AnimSeqBack = 252, LaterSequences = 0xFE,
        RiseLimit = 260, SinkClock = 264, FallStart = 268, CorpseTurn = 0x110, MoveBudget = 274, FadeMode = 278, FadeLevel = 279, FadeDirection = 280, FadeTarget = 281, FadePeriod = 282,
        FadeClock = 284, Breath = 286, BreathMax = 288, Air = 290, AirMax = 294, AirClock = 298;

    /// <summary>Parses one record.</summary>
    public static SavedManRecord Parse(ReadOnlyMemory<byte> record, string what)
    {
        var m = new ByteReader(record, what);
        short Short(int at)
        {
            m.Seek(at);
            return m.ReadInt16();
        }
        int Int(int at)
        {
            m.Seek(at);
            return m.ReadInt32();
        }
        float Float(int at)
        {
            m.Seek(at);
            return m.ReadSingle();
        }
        byte Byte(int at)
        {
            m.Seek(at);
            return m.ReadByte();
        }
        int[] Ints(int at, int count) => [.. Enumerable.Range(0, count).Select(i => Int(at + i * sizeof(int)))];
        short[] Shorts(int at, int count) => [.. Enumerable.Range(0, count).Select(i => Short(at + i * sizeof(short)))];
        var fight = new SavedManFight(
            Short(Fatigue), Short(Accuracy), Short(Defense), Short(ArmorClass), Short(ShieldValue), Int(ActionTime), Short(Might), Short(Agility), Short(ArmorBonus), Short(DamageBonus),
            Short(Threat), Short(Quickness), Byte(Status), Byte(Status2), Byte(BlowFlags), Short(ActionAnimation), Shorts(LaterSequences, LaterSequenceCount), Short(CorpseTurn));
        return new SavedManRecord(
            Short(HitPoints), Short(MaxHitPoints), Short(DeathState), Ints(Affliction, Afflictions), (ushort)Short(Action), Short(ActionArg), Short(Gait), (uint)Int(PhaseClock), Int(ObjectFrame),
            Short(AnimSeq), Short(AnimSeqBack), Float(RiseLimit), Int(SinkClock), Int(FallStart), Float(MoveBudget), Short(EnchantCount), Ints(EnchantTime, EnchantTimes),
            Byte(FadeMode), Byte(FadeLevel), (sbyte)Byte(FadeDirection), Byte(FadeTarget), Short(FadePeriod), Short(FadeClock), Int(Air), Int(AirMax), Int(AirClock))
        {
            Fight = fight,
            Breath = Short(Breath),
            BreathMax = Short(BreathMax),
        };
    }
}
