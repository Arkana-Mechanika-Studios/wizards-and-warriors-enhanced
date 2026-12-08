using WW.Core;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Content.Saves;

/// <summary>
/// Writes a level segment (<c>D6SEGnn.GAM</c>), the inverse of <see cref="SegmentReader"/> and <see cref="SegmentEventsReader"/>: every field the readers keep goes to the place and
/// size they read it from; the bytes they skip are written back as they were read, so a segment read and written again is the same file; for
/// a record made in the world (a summoned creature) they are the values the comments name.
/// </summary>
// orig: SegWrite_Segment_, SegWrite_ObjectData_, SegWrite_MonsterData_, SegWrite_NPCData_
// orig: SegWrite_NPCMSGQueue_, SegWrite_EventData_ (segwrite.c)
// tests: SegmentWriterTests
public static class SegmentWriter
{
    private const int HeaderWords = 25;
    private const int SwitchPropOffsetWord = 0, SwitchPropCountWord = 1, TrapPropOffsetWord = 2, TrapPropCountWord = 3, EntityOffsetWord = 4, EntityCountWord = 5;
    private const int ObjectOffsetWord = 6, ObjectCountWord = 7, NpcOffsetWord = 8, NpcCountWord = 9, MonsterOffsetWord = 10, MonsterCountWord = 11, SpokeDataWord = 12, SpokeCountWord = 13;
    private const int TriggerOffsetWord = 14, TriggerCountWord = 15, BoundOffsetWord = 16, BoundCountWord = 17, SpecialOffsetWord = 18, SpecialCountWord = 19;
    private const int SwitchOffsetWord = 20, SwitchCountWord = 21, TrapOffsetWord = 22, TrapCountWord = 23, MessageQueueWord = 24;
    private const int BspObjectFirstWords = 16, ObjectTagWords = 5360;
    private const int HoldSlots = 32;
    private const int AttachSlots = 28;
    private const int EquipmentWords = 5, InventoryWords = 4;
    private const int ActiveNpcSlots = 128;
    private const int StockEntries = 8, ScriptFlags = 32, Handlers = 16, UnknownBlockBytes = 224, MostActs = 16, MostWaits = 16, WaitEntryBytes = 18, PartyMembers = 6;
    private const int MountRecordBytes = 18;
    private const byte PropKind = (byte)'P', ItemKind = (byte)'I';
    private const int TriggerDataWords = 32, TrapRunTimeBytes = 6, HiddenGroups = 4;
    private const int OccupiedBytes = 64, WorldItemBytes = 2048, GenEncounterBytes = 40, FaunaBytes = 20, ConjureSlotWords = 10;
    private const int QueueSlots = 128, QueueRecordBytes = 28;
    private const int MessageQueueIdBytes = 1024;
    private const int Unset = -1;

    // the man record's fields, by LoadManToNetMan_ (network.c): the same offsets ManRecordReader reads
    private const int HitPoints = 0, MaxHitPoints = 2, Fatigue = 4, Accuracy = 6, Defense = 8, ArmorClass = 0xA, ShieldValue = 0xC, DeathState = 14, ActionTime = 0x10, Affliction = 20,
        EnchantCount = 88, EnchantTime = 154, Might = 0xDA, Agility = 0xDC, ArmorBonus = 0xDE, DamageBonus = 0xE0, Threat = 0xE2, Quickness = 0xE4, Status = 0xE6, Status2 = 0xE7,
        BlowFlags = 0xE8, Action = 234, ActionArg = 236, Gait = 238, ActionAnimation = 0xF0, PhaseClock = 242, ObjectFrame = 246, AnimSeq = 250, AnimSeqBack = 252, LaterSequences = 0xFE,
        RiseLimit = 260, SinkClock = 264, FallStart = 268, CorpseTurn = 0x110, MoveBudget = 274, FadeMode = 278, FadeLevel = 279, FadeDirection = 280, FadeTarget = 281, FadePeriod = 282,
        FadeClock = 284, Breath = 286, BreathMax = 288, Air = 290, AirMax = 294, AirClock = 298;

    /// <summary>Writes a segment file: the header, then the blocks in the original's order.</summary>
    // orig: SegWrite_Segment_ (segwrite.c); the header is written first as zeros and rewritten at the end
    public static byte[] Write(LevelSegment segment)
    {
        var header = new int[HeaderWords];
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        Ints(w, new int[HeaderWords], HeaderWords);
        var events = segment.Events ?? EmptyEvents;
        Objects(w, segment, header);
        Creatures(w, segment, header);
        Npcs(w, segment.Npcs, header, segment.Unread?.ActiveNpcs);
        MessageQueue(w, header, segment.MessageIds, segment.Unread?.MessageQueue);
        Block(w, header, EntityOffsetWord, EntityCountWord, events.Entities, e => { w.Write(e.Bsp); w.Write(e.Entity); w.Write(e.Position); w.Write(e.NavPoint); w.Write(e.NavBlocked); });
        Block(w, header, SwitchPropOffsetWord, SwitchPropCountWord, events.SwitchProps, p => { w.Write(p.ObjectId); w.Write(p.HidesPolygons); w.Write(p.Frame); Bytes(w, p.Hidden, HiddenGroups); });
        Block(w, header, TrapPropOffsetWord, TrapPropCountWord, events.TrapProps, p => { w.Write(p.ObjectId); w.Write(p.Frame); w.Write(p.Hidden); });
        EventData(w, events, header, segment.Unread?.SpokeNumber ?? 0);
        w.Flush();
        stream.Position = 0;
        Ints(w, header, HeaderWords);
        w.Flush();
        return stream.ToArray();
    }

    /// <summary>Writes a creature's 302-byte "man" record: each named field at its offset, every other byte zero.</summary>
    // orig: LoadManToNetMan_ (network.c); the inverse of ManRecordReader.Parse
    public static byte[] Write(SavedManRecord man)
    {
        var record = new byte[ManRecordReader.Bytes];
        WriteOver(man, record);
        return record;
    }

    /// <summary>Writes a man record's named fields over a record's bytes, leaving every other byte as it is (a member's record in a save).</summary>
    // orig: LoadManToNetMan_ (network.c); the inverse of ManRecordReader.Parse
    public static void WriteOver(SavedManRecord man, byte[] record)
    {
        using var stream = new MemoryStream(record);
        using var w = new BinaryWriter(stream);
        void At(int offset) => stream.Position = offset;
        At(HitPoints); w.Write(man.HitPoints);
        At(MaxHitPoints); w.Write(man.MaxHitPoints);
        At(DeathState); w.Write(man.DeathState);
        At(Affliction); Ints(w, man.Afflictions, man.Afflictions.Count);
        At(Action); w.Write(man.Action);
        At(ActionArg); w.Write(man.ActionArg);
        At(Gait); w.Write(man.Gait);
        At(PhaseClock); w.Write(man.PhaseClock);
        At(ObjectFrame); w.Write(man.ObjectFrame);
        At(AnimSeq); w.Write(man.AnimSeq);
        At(AnimSeqBack); w.Write(man.AnimSeqBack);
        At(RiseLimit); w.Write(man.RiseLimit);
        At(SinkClock); w.Write(man.SinkClock);
        At(FallStart); w.Write(man.FallStart);
        At(MoveBudget); w.Write(man.MoveBudget);
        At(EnchantCount); w.Write(man.EnchantCount);
        // the reader takes 20 enchantment times from 154, which runs 16 bytes into the fight's fields (+218 on): the fight is written after it, so its values win
        At(EnchantTime); Ints(w, man.EnchantTime, man.EnchantTime.Count);
        At(FadeMode); w.Write(man.FadeMode);
        At(FadeLevel); w.Write(man.FadeLevel);
        At(FadeDirection); w.Write(man.FadeDirection);
        At(FadeTarget); w.Write(man.FadeTarget);
        At(FadePeriod); w.Write(man.FadePeriod);
        At(FadeClock); w.Write(man.FadeClock);
        At(Breath); w.Write(man.Breath);
        At(BreathMax); w.Write(man.BreathMax);
        At(Air); w.Write(man.Air);
        At(AirMax); w.Write(man.AirMax);
        At(AirClock); w.Write(man.AirClock);
        if (man.Fight is { } f)                                  // null: those fields stay zero
        {
            At(Fatigue); w.Write(f.Fatigue);
            At(Accuracy); w.Write(f.Accuracy);
            At(Defense); w.Write(f.Defense);
            At(ArmorClass); w.Write(f.ArmorClass);
            At(ShieldValue); w.Write(f.ShieldValue);
            At(ActionTime); w.Write(f.ActionTime);
            At(Might); w.Write(f.Might);
            At(Agility); w.Write(f.Agility);
            At(ArmorBonus); w.Write(f.ArmorBonus);
            At(DamageBonus); w.Write(f.DamageBonus);
            At(Threat); w.Write(f.Threat);
            At(Quickness); w.Write(f.Quickness);
            At(Status); w.Write(f.Status);
            At(Status2); w.Write(f.Status2);
            At(BlowFlags); w.Write(f.BlowFlags);
            At(ActionAnimation); w.Write(f.ActionAnimation);
            At(LaterSequences); Shorts(w, f.LaterSequences, f.LaterSequences.Count);
            At(CorpseTurn); w.Write(f.CorpseTurn);
        }
        w.Flush();
    }

    private static readonly SegmentEvents EmptyEvents = new([], [], [], [], [], new byte[OccupiedBytes], Unset, Unset, [], [], [], [], [], []);

    // orig: SegWrite_ObjectData_ (segwrite.c)
    private static void Objects(BinaryWriter w, LevelSegment s, int[] header)
    {
        header[ObjectOffsetWord] = (int)w.BaseStream.Position;
        header[ObjectCountWord] = s.Objects.Count;
        w.Write(s.ObjectCount);
        w.Write(s.FirstObject);
        w.Write(s.Unread?.BspObjectNext ?? 0);                   // gBspObjNext: the reader skips it
        Ints(w, s.BspObjectFirst, BspObjectFirstWords);
        Ints(w, s.ObjectTags, ObjectTagWords);
        foreach (var o in s.Objects)
        {
            w.Write(o.Index);
            w.Write(o.RecordId);
            w.Write(o.IsProp ? PropKind : ItemKind);
            Vector(w, o.Position);
            Vector(w, o.Angles);
            w.Write(o.Frame);
            w.Write(o.Visible);
            w.Write(o.Extension?.Word ?? 0);                     // hasExt: with it the 168-byte object extension as read; else none
            w.Write(o.Extension?.Bytes ?? []);
        }
    }

    // orig: SegWrite_MonsterData_ (segwrite.c)
    private static void Creatures(BinaryWriter w, LevelSegment s, int[] header)
    {
        header[MonsterOffsetWord] = (int)w.BaseStream.Position;
        header[MonsterCountWord] = s.Creatures.Count;
        if (s.HoldTriggers.Count > HoldSlots)
        {
            throw new ArgumentException($"{s.HoldTriggers.Count} hold triggers, at most {HoldSlots} fit");
        }
        // the 32 slots whole: the held ones, then past the count the slots as read (the original's stale entries), else 0
        w.Write(s.HoldTriggers.Count);
        for (var i = 0; i < HoldSlots; i++)
        {
            w.Write(i < s.HoldTriggers.Count ? s.HoldTriggers[i].Creature : s.Unread?.HoldCreatures[i] ?? 0);
        }
        for (var i = 0; i < HoldSlots; i++)
        {
            w.Write(i < s.HoldTriggers.Count ? s.HoldTriggers[i].Radius : s.Unread?.HoldRadii[i] ?? 0f);
        }
        w.Write(s.CreatureCount);
        foreach (var c in s.Creatures)
        {
            Creature(w, c);
        }
    }

    // orig: SegWrite_MonsterData_ (segwrite.c); one creature's block, each fwrite in its order
    private static void Creature(BinaryWriter w, SegmentCreature c)
    {
        var fight = c.FightWords;                                // null: equipment and inventory words are written as zeros (not -1)
        var unread = c.Unread;                                   // null (a creature made in the world): the values below
        w.Write(c.Slot);
        w.Write((short)c.RecordId);
        w.Write(c.Man.FadeMode);                                 // +0x278 (632), the man record's FadeMode again
        Vector(w, c.Position);
        Vector(w, c.Angles);
        Shorts(w, c.AttachedItems, AttachSlots);
        w.Write(unread?.AttachFlags ?? new byte[AttachSlots]);   // the 28 attach flags (0: no 168-byte extension blocks follow) and the extensions
        w.Write(unread?.AttachExtensions ?? []);
        w.Write(c.Shadow);                                       // the object's shadow texture (+0x7E, sign-extended)
        Shorts(w, fight?.Equipment ?? Array.Empty<short>(), EquipmentWords);       // +0x126 (8 bytes), then +0x12E
        w.Write(c.AiFlags);
        w.Write((int)c.Visible);
        Shorts(w, fight?.Inventory ?? Array.Empty<short>(), InventoryWords);       // +0x130
        Vector(w, c.WalkGoal);
        w.Write(Man(c.Man, unread?.Man));
        Vector(w, c.LastStep);
        w.Write(c.Height);                                       // +0x5C
        w.Write(c.WalkDistance);
        w.Write(c.LockedTarget);
        w.Write(c.TargetFlag);
        w.Write(c.Target);
        w.Write(c.CurrentSpell);
        w.Write(c.CurrentItem);
        w.Write(fight?.ThrownWord ?? 0);                         // +0xFC
        w.Write(fight?.Damagers ?? (byte)0);                     // +0x272
        w.Write(c.Riding);
        w.Write(c.Mount);
        if (c.Mount != Unset)
        {
            w.Write(c.MountRecord ?? unread?.MountRecord ?? new byte[MountRecordBytes]);   // the mount's record (gPCMount[mount])
        }
        w.Write(c.MoveFlags);
        w.Write(c.PhysicsState);
        w.Write(c.FallTime);
        Vector(w, c.ImpulseDirection);
        w.Write(c.ImpulseSpeed);
        Vector(w, c.Offset);
        w.Write(unread?.Word294 ?? 0);                           // +0x294: skipped by the reader
        w.Write(c.Turning is null ? 0 : 1);
        if (c.Turning is { } t)
        {
            TurningObject(w, t);
        }
    }

    // orig: RObj_Write_ (rotobj.c)
    private static void TurningObject(BinaryWriter w, SavedTurning t)
    {
        w.Write(t.Flags);
        if (t.Ship is not { } m)
        {
            return;
        }
        w.Write(m.Heave);
        Profile(w, m.First);
        w.Write(m.Roll);
        Profile(w, m.Second);
        w.Write(m.Pitch);
        Profile(w, m.Third);
        w.Write(m.TurnDirection);
    }

    // orig: RObj_Write_ (rotobj.c); one PHYSBODY's 28 bytes
    private static void Profile(BinaryWriter w, MotionProfile p)
    {
        foreach (var f in (float[])[p.From, p.To, p.Distance, p.Acceleration, p.Time, p.Direction, p.Speed])
        {
            w.Write(f);
        }
    }

    // a man record: the named fields over the bytes as read, else over zeros
    private static byte[] Man(SavedManRecord man, byte[]? read)
    {
        if (read is not { Length: ManRecordReader.Bytes })
        {
            return Write(man);
        }
        var record = read.ToArray();
        WriteOver(man, record);
        return record;
    }

    // orig: SegWrite_NPCData_ (segwrite.c)
    private static void Npcs(BinaryWriter w, IReadOnlyList<SegmentNpc> npcs, int[] header, int[]? read)
    {
        header[NpcOffsetWord] = (int)w.BaseStream.Position;
        header[NpcCountWord] = npcs.Count;
        w.Write(npcs.Count);                                     // numActiveNpc
        // ActiveNpc: each NPC's creature at its slot, the other slots as read (the original's stale entries), else 0
        var active = read is { Length: ActiveNpcSlots } ? read.ToArray() : new int[ActiveNpcSlots];
        foreach (var n in npcs.Where(n => n.ActiveSlot is >= 0 and < ActiveNpcSlots))
        {
            active[n.ActiveSlot] = n.Creature;
        }
        Ints(w, active, ActiveNpcSlots);
        foreach (var n in npcs)
        {
            w.Write(n.ActiveSlot);
            w.Write(n.Creature);
            w.Write(n.Number);
            w.Write(n.Purse);
            Shorts(w, n.Stock, StockEntries);
            Ints(w, n.Prices, StockEntries);
            Shorts(w, n.SellList, StockEntries);
            w.Write(n.RunState);
            w.Write((byte)n.TalkingTo);
            w.Write(n.Trade);
            Shorts(w, n.Flags, ScriptFlags);
            Bytes(w, n.Greeted, PartyMembers);
            w.Write(n.BusyTime);
            Bytes(w, n.BusyFor, PartyMembers);
            Ints(w, n.Wait, PartyMembers);
            w.Write(n.GreetRange);
            w.Write(n.ByeRange);
            w.Write(n.IdleSeconds);
            Shorts(w, n.Handlers, Handlers);
            w.Write(n.YieldMark);
            w.Write(n.Unread292 ?? new byte[UnknownBlockBytes]); // +292: 224 bytes the reader skips
            Acts(w, n.Acts);
            Waits(w, n.Waits, n.WaitEntries);
        }
    }

    // orig: SegWrite_NPCData_ (segwrite.c); the queued actions: the count, then five words and the text's length and bytes (a talk's text, 0 for none)
    private static void Acts(BinaryWriter w, IReadOnlyList<SegmentNpcAct> acts)
    {
        if (acts.Count > MostActs)
        {
            throw new ArgumentException($"{acts.Count} NPC acts, at most {MostActs} fit");
        }
        w.Write(acts.Count);
        foreach (var a in acts)
        {
            w.Write(a.By);
            w.Write(a.Act);
            w.Write(a.Resume);
            w.Write(a.Argument);
            w.Write(a.Extra);
            w.Write(a.Text?.Length ?? 0);
            if (a.Text is { Length: > 0 })
            {
                w.Write(a.Text);
            }
        }
    }

    // orig: SegWrite_NPCData_ (segwrite.c); the waiting runs: the count, then all 16 entries of 18 bytes (the bytes the reader skips as read, else zero)
    private static void Waits(BinaryWriter w, IReadOnlyList<SegmentNpcWait> waits, byte[]? read)
    {
        if (waits.Count > MostWaits)
        {
            throw new ArgumentException($"{waits.Count} NPC waits, at most {MostWaits} fit");
        }
        w.Write(waits.Count);
        for (var i = 0; i < MostWaits; i++)
        {
            var entry = read is { Length: MostWaits * WaitEntryBytes } ? read.AsSpan(i * WaitEntryBytes, WaitEntryBytes).ToArray() : new byte[WaitEntryBytes];
            if (i < waits.Count)
            {
                var wait = waits[i];
                BitConverter.TryWriteBytes(entry.AsSpan(0), wait.Member);
                BitConverter.TryWriteBytes(entry.AsSpan(2), wait.Kind);
                BitConverter.TryWriteBytes(entry.AsSpan(4), wait.Resume);
                BitConverter.TryWriteBytes(entry.AsSpan(6), wait.MsLeft);
            }
            w.Write(entry);
        }
    }

    // orig: SegWrite_NPCMSGQueue_ (segwrite.c); gMsgMDRID and the two 1024-byte id tables (the segment's ids), then the queue (its places when
    // given, else as read), else an empty queue: gMsgMDRID 0, the two id tables zero, npcMsgIDX 0
    private static void MessageQueue(BinaryWriter w, int[] header, SavedMessageIds? ids, byte[]? read)
    {
        const int IdsBytes = sizeof(int) + MessageQueueIdBytes * 2;
        header[MessageQueueWord] = (int)w.BaseStream.Position;
        if (ids is null)
        {
            w.Write(read is { Length: > 0 } ? read : new byte[IdsBytes + sizeof(int)]);
            return;
        }
        w.Write(ids.Last);
        Ints(w, ids.Ids, SavedMessageIds.Count);
        Ints(w, ids.Npcs, SavedMessageIds.Count);
        if (ids.Places is { } places)
        {
            Messages(w, ids.Queued, places);
            return;
        }
        w.Write(read is { Length: > IdsBytes } ? read.AsSpan(IdsBytes) : new byte[sizeof(int)]);
    }

    // orig: SegWrite_NPCMSGQueue_ (segwrite.c); as the original behaves: npcMsgIDX, then for each message its length (strlen + 2), that many bytes of its text
    // (its zero and the byte after: NpcMessage.TextTail, register 1.5.12) and the seven tables whole, again for each
    private static void Messages(BinaryWriter w, int queued, IReadOnlyList<NpcMessage> places)
    {
        w.Write(queued);
        for (var i = 0; i < queued; i++)
        {
            var text = places[i].Text ?? [];
            w.Write(text.Length + 2);
            w.Write(text);
            w.Write((byte)0);
            w.Write(places[i].TextTail);
            for (var table = 0; table < MessageTables; table++)
            {
                Ints(w, [.. places.Select(m => Field(m, table))], NpcMessageQueue.Places);
            }
        }
    }

    // the seven tables in the order the original writes them: npcMsgNPCIDX, npcMsgNPCMDR, npcMsgPCNUM, npcMsgNPCQA, npcMsgMSGNUM, npcMsgRSPNUM, npcMsgMSGID
    private const int MessageTables = 7;

    private static int Field(NpcMessage m, int table) => table switch
    {
        0 => m.Npc, 1 => m.Resume, 2 => m.Member, 3 => m.Answers, 4 => m.Line, 5 => m.Response, _ => m.Id,
    };

    // orig: SegWrite_EventData_ (segwrite.c); the counted blocks, the spoke data and the queue
    private static void EventData(BinaryWriter w, SegmentEvents e, int[] header, int spoke)
    {
        Counted(w, header, TriggerOffsetWord, TriggerCountWord, e.Triggers, t =>
        {
            w.Write(t.Trigger); w.Write(t.State); w.Write(t.Armed); w.Write(t.LastSeen); w.Write(t.OneShot); Ints(w, t.Data, TriggerDataWords);
        });
        Counted(w, header, BoundOffsetWord, BoundCountWord, e.BoundAreas, b => { w.Write(b.Area); w.Write(b.State); w.Write(b.Armed); w.Write(b.Inside); w.Write(b.OneShot); });
        Counted(w, header, SpecialOffsetWord, SpecialCountWord, e.Specials, p => { w.Write(p.Special); w.Write(p.State); w.Write(p.Armed); w.Write(p.Unknown8); w.Write(p.OneShot); });
        Counted(w, header, SwitchOffsetWord, SwitchCountWord, e.Switches, x => { w.Write(x.Switch); w.Write(x.Target); w.Write(x.Enabled); w.Write(x.On); w.Write(x.OneShot); w.Write(x.Unlocked); });
        Counted(w, header, TrapOffsetWord, TrapCountWord, e.Traps, t =>
        {
            w.Write(t.Trap); w.Write(t.Mask); w.Write(t.Type); w.Write(t.Locked); w.Write(t.Difficulty); w.Write(t.Attempts); Bytes(w, t.RunTime, TrapRunTimeBytes);
        });
        header[SpokeDataWord] = (int)w.BaseStream.Position;
        header[SpokeCountWord] = 1;
        w.Write(spoke);                                          // gSpokeNumber: the reader skips it
        Bytes(w, e.Occupied, OccupiedBytes);
        // gWorldItemIdx and the world items (2048 bytes) as they were read; zeros where none were
        w.Write(e.WorldItems.Count == SegmentEvents.WorldItemBlockBytes ? [.. e.WorldItems] : new byte[SegmentEvents.WorldItemBlockBytes]);
        var s = e.Slots;                                         // the encounters', fauna's and conjured slots
        w.Write(s.EncounterIndex);
        Shorts(w, s.Encounters, GenEncounterBytes / 2, Unset);
        w.Write(s.FaunaIndex);
        Shorts(w, s.Fauna, FaunaBytes / 2, Unset);
        w.Write(s.ConjureIndex);
        Shorts(w, s.Conjured, ConjureSlotWords, Unset);
        foreach (var words in new[] { s.ConjureTime, s.ConjureTurn })
        {
            for (var i = 0; i < ConjureSlotWords; i++)
            {
                w.Write(i < words.Count ? words[i] : 0);
            }
        }
        w.Write(e.QueueHead);
        w.Write(e.QueueTail);
        Shorts(w, e.QueuePrevious, QueueSlots, Unset);
        Shorts(w, e.QueueNext, QueueSlots, Unset);
        foreach (var q in e.Queue)
        {
            w.Write(q.Slot);
            Bytes(w, q.Record, QueueRecordBytes);
            w.Write(q.Trigger);
        }
    }

    /// <summary>A block of records the original counts: the header's offset and count, a count int, then the records.</summary>
    private static void Counted<T>(BinaryWriter w, int[] header, int offsetWord, int countWord, IReadOnlyList<T> records, Action<T> write)
    {
        header[offsetWord] = (int)w.BaseStream.Position;
        header[countWord] = records.Count;
        w.Write(records.Count);
        foreach (var r in records)
        {
            write(r);
        }
    }

    /// <summary>A block of records the original does not count: the header's offset and count, then the records.</summary>
    private static void Block<T>(BinaryWriter w, int[] header, int offsetWord, int countWord, IReadOnlyList<T> records, Action<T> write)
    {
        header[offsetWord] = (int)w.BaseStream.Position;
        header[countWord] = records.Count;
        foreach (var r in records)
        {
            write(r);
        }
    }

    private static void Vector(BinaryWriter w, Vec3 v)
    {
        w.Write(v.X);
        w.Write(v.Y);
        w.Write(v.Z);
    }

    /// <summary>Writes exactly <paramref name="n"/> ints: the values, then zeros when there are fewer.</summary>
    private static void Ints(BinaryWriter w, IReadOnlyList<int> values, int n)
    {
        for (var i = 0; i < n; i++)
        {
            w.Write(i < values.Count ? values[i] : 0);
        }
    }

    /// <summary>Writes exactly <paramref name="n"/> shorts: the values, then <paramref name="fill"/> when there are fewer.</summary>
    private static void Shorts(BinaryWriter w, IReadOnlyList<short> values, int n, short fill = 0)
    {
        for (var i = 0; i < n; i++)
        {
            w.Write(i < values.Count ? values[i] : fill);
        }
    }

    /// <summary>Writes exactly <paramref name="n"/> bytes: the values, then zeros when there are fewer.</summary>
    private static void Bytes(BinaryWriter w, IReadOnlyList<byte> values, int n)
    {
        for (var i = 0; i < n; i++)
        {
            w.Write(i < values.Count ? values[i] : (byte)0);
        }
    }
}
