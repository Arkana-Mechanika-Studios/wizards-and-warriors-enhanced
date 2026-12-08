using WW.Core;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Content.Saves;

/// <summary>Reads the objects, creatures and active NPCs of a level segment (<c>D6SEGnn.GAM</c>). A save carries its current level's segment in its archive.</summary>
// orig: SegRead_Segment_, SegRead_ObjectData_, SegRead_MonsterData_, SegRead_NPCData_ (segwrite.c)
// the layout as the original behaves (SegRead_MonsterData_) and the original; tests: SegmentTests
public static class SegmentReader
{
    private const int HeaderWords = 25;
    private const int ObjectOffsetWord = 6, ObjectCountWord = 7, NpcOffsetWord = 8, NpcCountWord = 9, MonsterOffsetWord = 10, MonsterCountWord = 11, SpokeDataWord = 12;
    private const int MessageQueueWord = 24, MessageIdBytes = 1024, MessageTables = 7, MessageTableBytes = 516;
    private const int BspObjectFirstWords = 16, ObjectTagWords = 5360;
    private const int ObjectExtensionBytes = 168;
    private const int HoldSlots = 32;
    private const int AttachSlots = 28, AttachExtensionBytes = 168;
    private const int ManRecordBytes = ManRecordReader.Bytes, MountRecordBytes = 18;
    private const int EquipmentWords = 5, InventoryWords = 4;
    private const int ActiveNpcTableBytes = 512;
    private const int StockEntries = 8, ScriptFlags = 32, Handlers = 16, UnknownBlockBytes = 224, MostActs = 16, MostWaits = 16, WaitEntryBytes = 18;
    private const byte PropKind = (byte)'P';
    private const uint TurningShip = 2;
    private const int PartyMembers = 6;

    /// <summary>Parses a segment file.</summary>
    public static LevelSegment Parse(ReadOnlyMemory<byte> file)
    {
        var r = new ByteReader(file, "level segment");
        var header = new int[HeaderWords];
        for (var i = 0; i < header.Length; i++)
        {
            header[i] = r.ReadInt32();
        }
        var (first, count, objects, bspFirst, tags) = Objects(r, header[ObjectOffsetWord], header[ObjectCountWord]);
        var bspNext = At(r, header[ObjectOffsetWord] + 2 * sizeof(int)).ReadInt32();
        var (creatureCount, holds, creatures, holdCreatures, holdRadii) = Creatures(r, header[MonsterOffsetWord], header[MonsterCountWord]);
        var npcs = Npcs(r, header[NpcOffsetWord], header[NpcCountWord]);
        var activeNpcs = Words(At(r, header[NpcOffsetWord] + sizeof(int)), ActiveNpcTableBytes / sizeof(int));
        var queue = MessageQueue(At(r, header[MessageQueueWord]));
        var ids = MessageIds(At(r, header[MessageQueueWord]));
        var spoke = At(r, header[SpokeDataWord]).ReadInt32();
        return new LevelSegment(first, count, objects, creatureCount, holds, creatures, npcs)
        {
            BspObjectFirst = bspFirst, ObjectTags = tags, Events = SegmentEventsReader.Parse(file), MessageIds = ids,
            Unread = new SegmentBytes(bspNext, holdCreatures, holdRadii, activeNpcs, queue, spoke),
        };
    }

    // orig: SegRead_ObjectData_ (segwrite.c); the loop's record, as the original behaves
    private static (int First, int Count, SegmentObject[] Objects, int[] BspFirst, int[] Tags) Objects(ByteReader r, int offset, int records)
    {
        r.Seek(offset);
        var count = r.ReadInt32();
        var first = r.ReadInt32();
        r.Skip(sizeof(int));                                    // gBspObjNext
        var bspFirst = Words(r, BspObjectFirstWords);
        var tags = Words(r, ObjectTagWords);
        var objects = new SegmentObject[records];
        for (var i = 0; i < records; i++)
        {
            var index = r.ReadInt32();
            var kindNumber = r.ReadInt32();
            var kind = r.ReadByte();
            var position = Vector(r);
            var angles = Vector(r);
            var frame = r.ReadInt32();
            var visible = r.ReadByte();
            var extension = r.ReadInt32();
            var extended = extension != 0 ? r.ReadBytes(ObjectExtensionBytes) : [];
            objects[i] = new SegmentObject(index, kindNumber, kind == PropKind, position, angles, frame, visible) { Extension = (extension, extended) };
        }
        return (first, count, objects, bspFirst, tags);
    }

    private static int[] Words(ByteReader r, int n)
    {
        var a = new int[n];
        for (var i = 0; i < n; i++)
        {
            a[i] = r.ReadInt32();
        }
        return a;
    }

    // orig: SegRead_MonsterData_ (segwrite.c); as the original behaves: the order of its freads
    private static (int Count, HoldTrigger[] Holds, SegmentCreature[] Creatures, int[] HoldCreatures, float[] HoldRadii) Creatures(ByteReader r, int offset, int records)
    {
        r.Seek(offset);
        var holdCount = r.ReadInt32();
        var holdCreatures = new int[HoldSlots];
        var holdRadii = new float[HoldSlots];
        for (var i = 0; i < HoldSlots; i++)
        {
            holdCreatures[i] = r.ReadInt32();
        }
        for (var i = 0; i < HoldSlots; i++)
        {
            holdRadii[i] = r.ReadSingle();
        }
        var holds = Enumerable.Range(0, Math.Clamp(holdCount, 0, HoldSlots)).Select(i => new HoldTrigger(holdCreatures[i], holdRadii[i])).ToArray();
        var creatureCount = r.ReadInt32();
        var creatures = new SegmentCreature[records];
        for (var i = 0; i < records; i++)
        {
            creatures[i] = Creature(r);
        }
        return (creatureCount, holds, creatures, holdCreatures, holdRadii);
    }

    // orig: SegRead_MonsterData_ (segwrite.c); as the original behaves: one creature's block, each fread in its order
    private static SegmentCreature Creature(ByteReader r)
    {
        var slot = r.ReadInt32();
        var recordId = r.ReadInt16();
        r.Skip(1);                                       // +0x278: the "man" record has it again
        var position = Vector(r);
        var angles = Vector(r);
        var attached = new short[AttachSlots];
        for (var i = 0; i < AttachSlots; i++)
        {
            attached[i] = r.ReadInt16();
        }
        var flags = r.ReadBytes(AttachSlots);
        var extensions = r.ReadBytes(flags.Count(f => f != 0) * AttachExtensionBytes);
        var shadow = r.ReadInt32();                      // the object's shadow texture (+0x7E): -1 clears it
        var equipment = Shorts(r, EquipmentWords);       // +0x126 (8 bytes), then +0x12E
        var aiFlags = r.ReadInt32();
        var visible = (byte)r.ReadInt32();
        var inventory = Shorts(r, InventoryWords);       // +0x130
        var goal = Vector(r);
        var manBytes = r.ReadBytes(ManRecordBytes);
        var man = ManRecordReader.Parse(manBytes, "segment man record");
        var lastStep = Vector(r);
        var height = r.ReadSingle();                     // +0x5C
        var distance = r.ReadInt32();
        var locked = r.ReadInt32();
        var targetFlag = r.ReadInt32();
        var target = r.ReadInt32();
        var spell = r.ReadInt32();
        var item = r.ReadInt32();
        var thrown = r.ReadInt32();                      // +0xFC
        var damagers = r.ReadByte();                     // +0x272
        var riding = r.ReadInt16();
        var mount = r.ReadInt16();
        var mountRecord = mount != -1 ? r.ReadBytes(MountRecordBytes) : null;
        var moveFlags = r.ReadUInt16();
        var state = r.ReadByte();
        var fall = r.ReadSingle();
        var impulse = Vector(r);
        var impulseSpeed = r.ReadSingle();
        var offset = Vector(r);
        var word294 = r.ReadInt32();                     // +0x294
        var turning = r.ReadInt32() != 0 ? TurningObject(r) : null;
        return new SegmentCreature(slot, recordId, position, angles, attached, aiFlags, visible, goal, man, lastStep, distance, locked, targetFlag, target, spell, item, riding, mount, moveFlags, state, fall, impulse, impulseSpeed, offset, turning)
        {
            FightWords = new SegmentFightWords(equipment, inventory, thrown, damagers),
            Shadow = shadow,
            Height = height,
            Unread = new SegmentCreatureBytes(flags, extensions, manBytes, mountRecord, word294),
        };
    }

    // orig: RObj_Read_ (rotobj.c); as the original behaves: the flags, then with flag 2 the heave, a profile, the roll, a profile, the pitch, a profile, the turn
    private static SavedTurning TurningObject(ByteReader r)
    {
        var flags = r.ReadUInt32();
        if ((flags & TurningShip) == 0)
        {
            return new SavedTurning(flags, null);
        }
        var heave = r.ReadSingle();
        var first = Profile(r);
        var roll = r.ReadSingle();
        var second = Profile(r);
        var pitch = r.ReadSingle();
        var third = Profile(r);
        return new SavedTurning(flags, new ShipMotion(heave, roll, pitch, r.ReadInt32(), first, second, third));
    }

    // orig: RObj_Read_ (rotobj.c); one PHYSBODY's 28 bytes
    private static MotionProfile Profile(ByteReader r) =>
        new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    // orig: SegRead_NPCMSGQueue_ (segwrite.c); gMsgMDRID, the two 1024-byte tables, npcMsgIDX, then each message's length, text and seven 516-byte
    // tables; kept as its bytes (no rule reads it)
    private static byte[] MessageQueue(ByteReader r)
    {
        var start = r.Position;
        r.Skip(sizeof(int) + 2 * MessageIdBytes);
        var messages = r.ReadInt32();
        for (var i = 0; i < messages; i++)
        {
            r.Skip(r.ReadInt32() + MessageTables * MessageTableBytes);
        }
        var length = r.Position - start;
        r.Seek(start);
        return r.ReadBytes(length);
    }

    // orig: SegRead_NPCMSGQueue_ (segwrite.c); gMsgMDRID and the two 1024-byte tables at the queue's start, then npcMsgIDX and each message's
    // length, text (its zero and one byte more) and the seven tables whole, which the last message's read leaves
    private static SavedMessageIds MessageIds(ByteReader r)
    {
        var last = r.ReadInt32();
        var ids = new SavedMessageIds(last, Words(r, SavedMessageIds.Count), Words(r, SavedMessageIds.Count));
        var queued = r.ReadInt32();
        if (queued <= 0)
        {
            return ids with { Queued = queued };
        }
        var texts = new byte[queued][];
        var tails = new byte[queued];
        int[][] tables = [];
        for (var i = 0; i < queued; i++)
        {
            var text = r.ReadBytes(r.ReadInt32());
            var zero = Array.IndexOf(text, (byte)0);
            texts[i] = zero >= 0 ? text[..zero] : text;
            tails[i] = text.Length > 0 ? text[^1] : (byte)0;
            tables = [.. Enumerable.Range(0, MessageTables).Select(_ => Words(r, NpcMessageQueue.Places))];
        }
        var places = Enumerable.Range(0, NpcMessageQueue.Places).Select(p => new NpcMessage
        {
            Text = p < queued ? texts[p] : null, TextTail = p < queued ? tails[p] : (byte)0, Npc = tables[0][p], Resume = tables[1][p], Member = tables[2][p], Answers = tables[3][p], Line = tables[4][p],
            Response = tables[5][p], Id = tables[6][p],
        });
        return ids with { Queued = queued, Places = [.. places] };
    }

    private static ByteReader At(ByteReader r, int offset)
    {
        r.Seek(offset);
        return r;
    }

    // orig: SegRead_NPCData_ (segwrite.c); as the original behaves; the record's script half too
    private static SegmentNpc[] Npcs(ByteReader r, int offset, int records)
    {
        r.Seek(offset);
        r.Skip(sizeof(int) + ActiveNpcTableBytes);
        var npcs = new SegmentNpc[records];
        for (var i = 0; i < records; i++)
        {
            var slot = r.ReadInt32();                    // the slot in the active list
            var creature = r.ReadInt32();
            var id = r.ReadInt32();                      // the NPC's number
            var purse = r.ReadInt32();                   // +32
            var stock = Shorts(r, StockEntries);         // +108
            var prices = new int[StockEntries];          // +124
            for (var k = 0; k < StockEntries; k++)
            {
                prices[k] = r.ReadInt32();
            }
            var sellList = Shorts(r, StockEntries);      // +156
            var runState = r.ReadByte();                 // +100
            var talking = (sbyte)r.ReadByte();           // +101
            var trade = r.ReadByte();                    // +102
            var flags = Shorts(r, ScriptFlags);          // +36
            var greeted = r.ReadBytes(PartyMembers);     // +196
            var busy = r.ReadInt32();                    // +192
            var busyFor = r.ReadBytes(PartyMembers);     // +202
            var wait = new int[PartyMembers];            // +208
            for (var k = 0; k < PartyMembers; k++)
            {
                wait[k] = r.ReadInt32();
            }
            var range = r.ReadInt32();                   // +232
            var byeRange = r.ReadInt32();                // +236
            var idle = r.ReadInt32();                    // +240
            var handlers = Shorts(r, Handlers);          // +254
            var yieldMark = r.ReadInt32();               // +288
            var unread = r.ReadBytes(UnknownBlockBytes); // +292: 224 bytes no rule of the walk reads (meaning UNCERTAIN)
            var acts = QueuedActions(r);                 // +516, +520
            var entries = r.Position + sizeof(int);
            var waits = Waits(r);                        // +744, +748
            var waitBytes = At(r, entries).ReadBytes(MostWaits * WaitEntryBytes);
            npcs[i] = new SegmentNpc(creature, talking, busy, greeted, busyFor, wait, range)
            {
                ActiveSlot = slot, Number = id, Purse = purse, Stock = stock, Prices = prices, SellList = sellList, RunState = runState, Trade = trade, Flags = flags,
                ByeRange = byeRange, IdleSeconds = idle, Handlers = handlers, YieldMark = yieldMark, Acts = acts, Waits = waits, Unread292 = unread, WaitEntries = waitBytes,
            };
        }
        return npcs;
    }

    // orig: SegRead_NPCData_ (segwrite.c); the queue of pending actions (+516 the count, +520 the 14-byte entries): five words, then a text's length and
    // the text (only a talk owns one)
    private static SegmentNpcAct[] QueuedActions(ByteReader r)
    {
        var count = r.ReadInt32();
        if (count is < 0 or > MostActs)
        {
            throw r.Fail($"NPC act count {count} is not 0 to {MostActs}");
        }
        var acts = new SegmentNpcAct[count];
        for (var i = 0; i < count; i++)
        {
            var words = Shorts(r, 5);
            var length = r.ReadInt32();
            acts[i] = new SegmentNpcAct(words[0], words[1], words[2], words[3], words[4], length > 0 ? r.ReadBytes(length) : null);
        }
        return acts;
    }

    // orig: SegRead_NPCData_ (segwrite.c); the waiting runs: the count (+744), then all 16 entries of 18 bytes (+748): the member +0, the kind +2,
    // the resume +4, the milliseconds +6 (the rest no rule reads)
    private static SegmentNpcWait[] Waits(ByteReader r)
    {
        var count = r.ReadInt32();
        if (count is < 0 or > MostWaits)
        {
            throw r.Fail($"NPC wait count {count} is not 0 to {MostWaits}");
        }
        var waits = new SegmentNpcWait[MostWaits];
        for (var i = 0; i < MostWaits; i++)
        {
            waits[i] = new SegmentNpcWait(r.ReadInt16(), r.ReadInt16(), r.ReadInt16(), r.ReadInt32());
            r.Skip(WaitEntryBytes - 10);
        }
        return waits[..count];
    }

    private static short[] Shorts(ByteReader r, int count)
    {
        var values = new short[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = r.ReadInt16();
        }
        return values;
    }

    private static Vec3 Vector(ByteReader r) => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
}
