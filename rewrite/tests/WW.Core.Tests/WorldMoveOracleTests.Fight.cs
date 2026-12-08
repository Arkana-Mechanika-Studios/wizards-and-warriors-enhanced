using WW.Content.Records;
using WW.Content.Tests;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Physics;

namespace WW.Core.Tests;

/// <summary>
/// The fight is wired into the turns and the frame. Stream version 16 (turnoracle.c): the turns' calls of the fight and the frame's ATQCheck_ and
/// CheckATQAnimObjects_ run the C# <see cref="Fight.Fight"/>; each call the original's fight made to code that is not C# is an R_MSEAM numbered from
/// <see cref="FirstFightCallee"/> (FightCallees.g.cs) with the seed at its call; the fight's memory outside the table's fields comes as words in the
/// change lists (<see cref="MemAt"/>, <see cref="MemWord"/>). The words code that is not C# wrote are taken into the C#'s fight; the images are compared field by field.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private const byte FirstFightCallee = 100, MemAt = 253, MemWord = 254, WiredEnd = 99;

    // the callees with no C# seam: presentation and the item objects' geometry; what they write and draw is taken, their order is not the C#'s to keep
    private static readonly HashSet<string> FreeCallees =
    [
        "MyName_", "sprintf_", "ItemName_", "AttackString_", "D6Debug_", "CombatMessage_", "OutputRDMsg_", "OutputFightMsg_", "NetMsg_COMBMSG_", "AddOList_", "AddWorldItemList_",
        "AttachToItemObject_", "GraphObj_CalcAttachBase_", "GraphObj_CalcCollBase_", "Terrain_MoveObject_", "Vec3_AddVec3_", "Vec3_MulMat3_", "VecBaseToDestDirMat_", "ObjExt_Create_",
        "NetMsg_NEWATTACH_",
        // the missile's flight's vector and matrix helpers (the C# computes them inside: MissileGeometry, MissileBody.Turn) and two text helpers
        "VecAngle_", "VecAngleDif_", "Vec3_SubVec3Copy_", "Vec3_MulScalarCopy_", "Vec3_AddVec3Copy_", "VectorInverse_", "VectorScale_", "CrossProduct_", "Mat3_Identity_",
        "Mat3_RotateY_", "Mat3_RotateZ_", "Mat3_RotateX_", "LPrefixString_", "GetMonRecName_",
        // the script machines' presentation and the heap's free (the C# keeps the texts itself)
        "SetDialogStringColor_", "_nfree_",
    ];

    /// <summary>The original's memory as the stream told it, a page at a time.</summary>
    private sealed class FightMemory
    {
        private readonly Dictionary<uint, byte[]> _pages = [];

        public void Word(uint at, uint value)
        {
            for (var i = 0u; i < 4; i++)
            {
                Page(at + i)[(at + i) & 0xFFF] = (byte)(value >> (int)(8 * i));
            }
        }

        private byte[] Page(uint at)
        {
            if (!_pages.TryGetValue(at >> 12, out var p))
            {
                _pages[at >> 12] = p = new byte[4096];
            }
            return p;
        }

        public byte U8(uint at) => _pages.TryGetValue(at >> 12, out var p) ? p[at & 0xFFF] : (byte)0;
        public uint Read(uint at, int size) => size == 1 ? U8(at) : size == 2 ? (uint)(U8(at) | U8(at + 1) << 8) : (uint)(U8(at) | U8(at + 1) << 8 | U8(at + 2) << 16 | U8(at + 3) << 24);
    }

    /// <summary>One field of the fight's state: where the original keeps it, its size, and the C#'s side.</summary>
    private sealed record MemField(string Name, uint At, int Size, Func<uint> Get, Action<uint> Set);

    private sealed partial class Replay : IFightSeams, IAttackQueueDeeds
    {
        private readonly FightMemory _fmem = new();
        private Fight.Fight? _fight;
        private FightTurnSeams? _fightTurn;
        private List<MemField>? _fightFields;
        private readonly Dictionary<uint, List<MemField>> _fieldsByWord = [];
        private uint _memAt;
        private readonly Dictionary<WorldObject, (uint Parts, uint Model)> _bodySeen = [];
        private readonly Dictionary<uint, AnimationSequence[]> _models = [];
        public long FightCalls, FightCalleesTaken, FightDifferences, FirstFightDifference = -1;

        private Fight.Fight Fight => _fight ??= MakeFight();
        // with the deeds (FightDeeds), as the game composes them
        private FightTurnSeams FightTurn => _fightTurn ??= new FightTurnSeams(this, () => Fight, () => Deeds);
        private FightSounds? _sounds;

        private Fight.Fight MakeFight()
        {
            for (var s = 0; s < Party.Size; s++)
            {
                _partyRecords[s] ??= new PartyMember();
            }
            uint[] Table(uint at, int n) => [.. Enumerable.Range(0, n).Select(i => _fmem.Read(at + 4 * (uint)i, 4))];
            var sounds = _sounds = new FightSounds([.. Table(0x5D92AC, 10).Select(v => (int)v)], [.. Table(0x5D92E0, 3).Select(v => (int)v)], [.. Table(0x5D92D4, 3).Select(v => (int)v)],
                [.. Table(0x5D9300, 3).Select(v => (int)v)], [.. Table(0x5D930C, 9).Select(v => (int)v)]);
            // the fight's seams answered by the deeds' C# where it has them (PortedFightSeams, PortedQueueDeeds); the kill bytes are the world states'
            var fight = new Fight.Fight(_table, _world, _partyRecords, _motion, ItemKinds.Value, sounds, Decisions, _walkRandom, new PortedFightSeams(this, () => Deeds),
                new PortedQueueDeeds(this, () => Deeds), _worldStates);
            _fight = fight;
            _fightFields = BuildFightFields(fight);
            foreach (var f in _fightFields)
            {
                f.Set(_fmem.Read(f.At, f.Size));
            }
            _ = Deeds;
            return fight;
        }

        // the item kinds: D6ITEM.DAT of the game copy, read as the original loads it (LoadItems_: kind 0 is zeros, kind i the file's record i); 284 bytes a kind
        private static readonly Lazy<IReadOnlyList<ItemKind>> ItemKinds = new(() =>
        {
            var path = (GameFiles.Directory is { } dir && File.Exists(Path.Combine(dir, "D6ITEM.DAT")) ? Path.Combine(dir, "D6ITEM.DAT") : null) ?? throw new Mismatch("harness: no D6ITEM.DAT in the game copy");
            return [Kind(new byte[284]), .. ItemDatabase.Parse(File.ReadAllBytes(path)).Records.Select(r => Kind(r.RecordBytes.ToArray()))];
        });

        private static ItemKind Kind(byte[] k)
        {
            short I16(int at) => BitConverter.ToInt16(k, at);
            int I32(int at) => BitConverter.ToInt32(k, at);
            Dice D(int at) => new(I32(at), I32(at + 4), I32(at + 8));
            // every field the deeds and the item rules read, as the function tests' ItemAdapters.ReadKind (the fight's first list lacked AmmunitionKind:
            // an archer's bow seemed to fit no arrow)
            return new ItemKind
            {
                Name = k[..InventoryItem.NameSize], UnknownName = k[0x16..(0x16 + InventoryItem.NameSize)],
                Category = I16(0x2C), WeaponKind = I16(0x2E), Icon = I16(0x30), Weight = I16(0x32), InvokeKind = k[0x34], InvokeParameter = k[0x35], InvokeConsumes = I16(0x36),
                Provokes = k[0x3C], Durability = D(0x4C), Price = I32(0x58), Spell = I16(0x5C), Charges = D(0x60), Restrictions = BitConverter.ToUInt32(k, 0x70), Cursed = k[0x74],
                CurseEffect = k[0x75], CurseTicks = I16(0x76), Flags = I16(0x98), Reach = I32(0x9C), MinimumReach = I32(0xA0), StrengthNeeded = I16(0xA8), AmmunitionKind = I16(0xAA),
                StyleA = k[0xAC], StyleB = k[0xAD], Damage = D(0xB0), Parry = I16(0xBC), Guard = I16(0xBE),
                Specials = [.. Enumerable.Range(0, 4).Select(e => new WeaponSpecial(k[0xC0 + 8 * e], k[0xC1 + 8 * e], BitConverter.ToInt16(k, 0xC2 + 8 * e), BitConverter.ToInt32(k, 0xC4 + 8 * e)))],
                Resistances = k[0xF0..(0xF0 + InventoryItem.ResistanceCount)], Heft = I16(0x104), HitBonus = I16(0x106), Penalty = I16(0x108), ArmorClass = I16(0x10A),
                Regeneration = I16(0x10C), Toughness = I16(0x110), Costume = I16(0x112), Model = I16(0x114), Skill = I16(0x118),
            };
        }

        // ---- the fight's fields in the original's memory ----

        private static uint U(short v) => (ushort)v;

        private List<MemField> BuildFightFields(Fight.Fight fight)
        {
            var list = new List<MemField>();
            void Add(string name, uint at, int size, Func<uint> get, Action<uint> set) => list.Add(new MemField(name, at, size, get, set));
            void S16(string name, uint at, Func<short> get, Action<short> set) => Add(name, at, 2, () => U(get()), v => set((short)v));
            void I32(string name, uint at, Func<int> get, Action<int> set) => Add(name, at, 4, () => (uint)get(), v => set((int)v));
            void B8(string name, uint at, Func<byte> get, Action<byte> set) => Add(name, at, 1, () => get(), v => set((byte)v));
            // a creature's fight fields beyond the table's (FightState of the function tests reads the same)
            for (var s = 0; s < CreatureTable.Slots; s++)
            {
                var c = _table[s];
                var r = 0x628370u + (uint)s * 0x2A8;
                var who = $"slot {s} ";
                S16(who + "CorpseTurn", r + 0x6C, () => c.CorpseTurn, v => c.CorpseTurn = v);
                I32(who + "ThrownWord", r + 0xFC, () => c.ThrownWord, v => c.ThrownWord = v);
                S16(who + "ActionAnimation", r + 0x10E, () => c.ActionAnimation, v => c.ActionAnimation = v);
                for (var i = 0; i < c.LaterSequences.Length; i++)
                {
                    var k = i;
                    S16(who + $"LaterSequences[{k}]", r + 0x120 + 2 * (uint)k, () => c.LaterSequences[k], v => c.LaterSequences[k] = v);
                }
                for (var i = 0; i < c.Equipment.Length; i++)
                {
                    var k = i;
                    S16(who + $"Equipment[{k}]", r + 0x126 + 2 * (uint)k, () => c.Equipment[k], v => c.Equipment[k] = v);
                }
                S16(who + "Might", r + 0x1BC, () => c.Might, v => c.Might = v);
                S16(who + "Agility", r + 0x1BE, () => c.Agility, v => c.Agility = v);
                S16(who + "ArmorBonus", r + 0x1C0, () => c.ArmorBonus, v => c.ArmorBonus = v);
                S16(who + "DamageBonus", r + 0x1C2, () => c.DamageBonus, v => c.DamageBonus = v);
                S16(who + "Quickness", r + 0x1C6, () => c.Quickness, v => c.Quickness = v);
                B8(who + "Status", r + 0x1C8, () => c.Status, v => c.Status = v);
                B8(who + "Status2", r + 0x1C9, () => c.Status2, v => c.Status2 = v);
                B8(who + "BlowFlags", r + 0x1CA, () => c.BlowFlags, v => c.BlowFlags = v);
                S16(who + "Strength", r + 0x1CC, () => c.Strength, v => c.Strength = v);
                S16(who + "Composure", r + 0x1D8, () => c.Composure, v => c.Composure = v);
                for (var i = 0; i < c.Resistances.Length; i++)
                {
                    var k = i;
                    if (k != 13)        // the 14th is the table's Skill field
                    {
                        S16(who + $"Resistances[{k}]", r + 0x1DC + 2 * (uint)k, () => c.Resistances[k], v => c.Resistances[k] = v);
                    }
                }
                S16(who + "Fatigue", r + 0x200, () => c.Fatigue, v => c.Fatigue = v);
                S16(who + "Accuracy", r + 0x202, () => c.Accuracy, v => c.Accuracy = v);
                S16(who + "Defense", r + 0x204, () => c.Defense, v => c.Defense = v);
                S16(who + "ArmorClass", r + 0x206, () => c.ArmorClass, v => c.ArmorClass = v);
                S16(who + "ShieldValue", r + 0x208, () => c.ShieldValue, v => c.ShieldValue = v);
                I32(who + "ActionTime", r + 0x20C, () => c.ActionTime, v => c.ActionTime = v);
                I32(who + "ExtraActionTime", r + 0x210, () => c.ExtraActionTime, v => c.ExtraActionTime = v);
                I32(who + "ExperienceValue", r + 0x258, () => c.ExperienceValue, v => c.ExperienceValue = v);
                B8(who + "Damagers", r + 0x272, () => c.Damagers, v => c.Damagers = v);
                if (s < Party.Size)
                {
                    var pc = 0x6500F0u + (uint)s * 0x27F8;
                    I32(who + "Player", pc, () => c.Player, v => c.Player = v);
                }
            }
            // the party's records
            for (var s = 0; s < Party.Size; s++)
            {
                var p = _partyRecords[s]!;
                var pc = 0x6500F0u + (uint)s * 0x27F8;
                var who = $"member {s} ";
                S16(who + "LifeState", pc + 0x19C, () => p.Petrified, v => p.Petrified = v);
                S16(who + "Sex", pc + 0x18, () => p.Sex, v => p.Sex = v);
                S16(who + "ClassCode", pc + 0x1C, () => p.ClassCode, v => p.ClassCode = v);
                S16(who + "Race", pc + 26, () => p.Race, v => p.Race = v);
                S16(who + "BodySize", pc + 254, () => p.BodySize, v => p.BodySize = v);
                S16(who + "Willpower", pc + 0xF0, () => p.Willpower, v => p.Willpower = v);
                S16(who + "FatigueLimit", pc + 0x102, () => p.FatigueLimit, v => p.FatigueLimit = v);
                for (var i = 0; i < PartyMember.AbilityCount; i++)
                {
                    var k = i;
                    S16(who + $"Abilities[{k}]", pc + 30 + 2 * (uint)k, () => p.Abilities[k], v => p.Abilities[k] = v);
                }
                for (var i = 0; i < PartyMember.SkillCount; i++)
                {
                    var k = i;
                    S16(who + $"SkillPoints[{k}]", pc + 320 + 2 * (uint)k, () => p.SkillPoints[k], v => p.SkillPoints[k] = v);
                }
                for (var i = 0; i < PartyMember.TraitWordCount; i++)
                {
                    var k = i;
                    Add(who + $"TraitWords[{k}]", pc + 400 + 4 * (uint)k, 4, () => p.TraitWords[k], v => p.TraitWords[k] = v);
                }
                for (var i = 0; i < PartyMember.ReadyCount; i++)
                {
                    var k = i;
                    S16(who + $"Ready[{k}]", pc + 0x1CCC + 2 * (uint)k, () => p.Ready[k], v => p.Ready[k] = v);
                }
                for (var i = -1; i < PartyMember.ItemCount; i++)    // -1: the bytes before the pack, read as an item
                {
                    var it = p.ItemAt(i);
                    var at = (uint)(pc + 0x298 + 0x56 * i);
                    var w = $"{who}item {i} ";
                    S16(w + "Id", at, () => it.Id, v => it.Id = v);
                    S16(w + "Condition", at + 2, () => it.Condition, v => it.Condition = v);
                    B8(w + "Flags", at + 4, () => it.Flags, v => it.Flags = v);
                    I32(w + "Charges", at + 6, () => it.Charges, v => it.Charges = v);
                    I32(w + "Damage.Count", at + 0x22, () => it.Damage.Count, v => it.Damage = it.Damage with { Count = v });
                    I32(w + "Damage.Sides", at + 0x26, () => it.Damage.Sides, v => it.Damage = it.Damage with { Sides = v });
                    I32(w + "Damage.Bonus", at + 0x2A, () => it.Damage.Bonus, v => it.Damage = it.Damage with { Bonus = v });
                    S16(w + "Parry", at + 0x2E, () => it.Parry, v => it.Parry = v);
                    S16(w + "Heft", at + 0x42, () => it.Heft, v => it.Heft = v);
                    S16(w + "HitBonus", at + 0x44, () => it.HitBonus, v => it.HitBonus = v);
                    S16(w + "Toughness", at + 0x4C, () => it.Toughness, v => it.Toughness = v);
                }
                I32(who + "FinalBlows", pc + 0x2784, () => p.FinalBlows, v => p.FinalBlows = v);
                I32(who + "NpcKills", pc + 0x2788, () => p.NpcKills, v => p.NpcKills = v);
                I32(who + "MemberKills", pc + 0x278C, () => p.MemberKills, v => p.MemberKills = v);
                I32(who + "Assists", pc + 0x2790, () => p.Assists, v => p.Assists = v);
                B8(who + "CountFlags", pc + 0x27C4, () => p.CountFlags, v => p.CountFlags = v);
                I32(who + "Kills", pc + 0x27EC, () => p.Kills, v => p.Kills = v);
            }
            // the attack queue
            var q = fight.Queue;
            for (var n = 0; n < AttackQueue.Capacity; n++)
            {
                var i = n;
                var k = 0x927CE0u + 36 * (uint)i;
                I32($"kev {i} creature", k, () => q.KeyEvents[i].Creature, v => q.KeyEvents[i].Creature = v);
                I32($"kev {i} extra", k + 4, () => q.KeyEvents[i].Extra, v => q.KeyEvents[i].Extra = v);
                I32($"kev {i} sequence", k + 8, () => q.KeyEvents[i].Sequence, v => q.KeyEvents[i].Sequence = v);
                I32($"kev {i} delay", k + 0xC, () => q.KeyEvents[i].Delay, v => q.KeyEvents[i].Delay = v);
                I32($"kev {i} seen", k + 0x10, () => q.KeyEvents[i].Seen, v => q.KeyEvents[i].Seen = v);
                I32($"kev {i} kind", k + 0x14, () => q.KeyEvents[i].Kind, v => q.KeyEvents[i].Kind = v);
                I32($"kev {i} item", k + 0x18, () => q.KeyEvents[i].Item, v => q.KeyEvents[i].Item = v);
                I32($"kev {i} part", k + 0x1C, () => q.KeyEvents[i].Part, v => q.KeyEvents[i].Part = v);
                I32($"kev {i} sound", k + 0x20, () => q.KeyEvents[i].Sound, v => q.KeyEvents[i].Sound = v);
                var f = 0x924EE0u + 20 * (uint)i;
                I32($"sfx {i} creature", f, () => q.Sounds[i].Creature, v => q.Sounds[i].Creature = v);
                I32($"sfx {i} sequence", f + 4, () => q.Sounds[i].Sequence, v => q.Sounds[i].Sequence = v);
                I32($"sfx {i} seen", f + 8, () => q.Sounds[i].Seen, v => q.Sounds[i].Seen = v);
                I32($"sfx {i} extra", f + 0xC, () => q.Sounds[i].Extra, v => q.Sounds[i].Extra = v);
                I32($"sfx {i} sound", f + 0x10, () => q.Sounds[i].Sound, v => q.Sounds[i].Sound = v);
                var e = 0x9294E0u + 24 * (uint)i;
                I32($"deed {i} creature", e, () => q.Deeds[i].Creature, v => q.Deeds[i].Creature = v);
                I32($"deed {i} sequence", e + 4, () => q.Deeds[i].Sequence, v => q.Deeds[i].Sequence = v);
                I32($"deed {i} seen", e + 8, () => q.Deeds[i].Seen, v => q.Deeds[i].Seen = v);
                I32($"deed {i} target", e + 0xC, () => q.Deeds[i].Target, v => q.Deeds[i].Target = v);
                I32($"deed {i} kind", e + 0x10, () => q.Deeds[i].Kind, v => q.Deeds[i].Kind = v);
                I32($"deed {i} argument", e + 0x14, () => q.Deeds[i].Argument, v => q.Deeds[i].Argument = v);
                var l = 0x9258E0u + 72 * (uint)i;
                I32($"msl {i} creature", l, () => q.Missiles[i].Creature, v => q.Missiles[i].Creature = v);
                I32($"msl {i} sequence", l + 4, () => q.Missiles[i].Sequence, v => q.Missiles[i].Sequence = v);
                I32($"msl {i} seen", l + 8, () => q.Missiles[i].Seen, v => q.Missiles[i].Seen = v);
                I32($"msl {i} target", l + 0xC, () => q.Missiles[i].Target, v => q.Missiles[i].Target = v);
                I32($"msl {i} hand", l + 0x10, () => q.Missiles[i].Hand, v => q.Missiles[i].Hand = v);
                I32($"msl {i} kind", l + 0x14, () => q.Missiles[i].Kind, v => q.Missiles[i].Kind = v);
                I32($"msl {i} tracking", l + 0x18, () => q.Missiles[i].Tracking, v => q.Missiles[i].Tracking = v);
                I32($"msl {i} thrown", l + 0x1C, () => q.Missiles[i].ThrownWord, v => q.Missiles[i].ThrownWord = v);
                I32($"msl {i} weapon", l + 0x20, () => q.Missiles[i].Weapon, v => q.Missiles[i].Weapon = v);
                I32($"msl {i} ammunition", l + 0x24, () => q.Missiles[i].Ammunition, v => q.Missiles[i].Ammunition = v);
                I32($"msl {i} slot", l + 0x28, () => q.Missiles[i].Slot, v => q.Missiles[i].Slot = v);
                I32($"msl {i} parry", l + 0x2C, () => q.Missiles[i].Parry, v => q.Missiles[i].Parry = v);
                I32($"msl {i} accuracy", l + 0x30, () => q.Missiles[i].AccuracyBonus, v => q.Missiles[i].AccuracyBonus = v);
                I32($"msl {i} heft", l + 0x34, () => q.Missiles[i].Heft, v => q.Missiles[i].Heft = v);
                I32($"msl {i} dice count", l + 0x38, () => q.Missiles[i].DiceCount, v => q.Missiles[i].DiceCount = v);
                I32($"msl {i} dice sides", l + 0x3C, () => q.Missiles[i].DiceSides, v => q.Missiles[i].DiceSides = v);
                I32($"msl {i} dice bonus", l + 0x40, () => q.Missiles[i].DiceBonus, v => q.Missiles[i].DiceBonus = v);
                Add($"msl {i} speed", l + 0x44, 4, () => BitConverter.SingleToUInt32Bits(q.Missiles[i].Speed), v => q.Missiles[i].Speed = BitConverter.UInt32BitsToSingle(v));
                var x = 0x923EE0u + 32 * (uint)i;
                I32($"efx {i} creature", x, () => q.Effects[i].Creature, v => q.Effects[i].Creature = v);
                I32($"efx {i} sequence", x + 4, () => q.Effects[i].Sequence, v => q.Effects[i].Sequence = v);
                I32($"efx {i} seen", x + 8, () => q.Effects[i].Seen, v => q.Effects[i].Seen = v);
                I32($"efx {i} target", x + 0xC, () => q.Effects[i].Target, v => q.Effects[i].Target = v);
                I32($"efx {i} effect", x + 0x10, () => q.Effects[i].Effect, v => q.Effects[i].Effect = v);
                I32($"efx {i} argument", x + 0x14, () => q.Effects[i].Argument, v => q.Effects[i].Argument = v);
                I32($"efx {i} attach", x + 0x18, () => q.Effects[i].Attach, v => q.Effects[i].Attach = v);
                S16($"efx {i} flags", x + 0x1C, () => q.Effects[i].Flags, v => q.Effects[i].Flags = v);
                S16($"efx {i} pad", x + 0x1E, () => q.Effects[i].Pad, v => q.Effects[i].Pad = v);
                var a = 0x928EE0u + 12 * (uint)i;
                Add($"anm {i} object", a, 4, () => AddressOf(q.SceneAnimations[i].Object), v => q.SceneAnimations[i].Object = v == 0 ? null : SceneObject(v));
                S16($"anm {i} pending", a + 4, () => q.SceneAnimations[i].Pending, v => q.SceneAnimations[i].Pending = v);
                S16($"anm {i} sequence", a + 6, () => q.SceneAnimations[i].Sequence, v => q.SceneAnimations[i].Sequence = v);
                I32($"anm {i} time", a + 8, () => q.SceneAnimations[i].Time, v => q.SceneAnimations[i].Time = v);
            }
            I32("kev count", 0x5DA994, () => q.KeyEventCount, v => q.KeyEventCount = v);
            I32("sfx count", 0x5DA998, () => q.SoundCount, v => q.SoundCount = v);
            I32("efx count", 0x5DA99C, () => q.EffectCount, v => q.EffectCount = v);
            I32("msl count", 0x5DA9A0, () => q.MissileCount, v => q.MissileCount = v);
            I32("deed count", 0x5DA9A4, () => q.DeedCount, v => q.DeedCount = v);
            I32("anm count", 0x5DA9A8, () => q.SceneAnimationCount, v => q.SceneAnimationCount = v);
            // the kill's bookkeeping and the fight's flags (gPartyU and gPCLatchProp are the table's globals: PartyMotion)
            var book = fight.Book;
            for (var i = 0; i < Party.Size; i++)
            {
                var k = i;
                I32($"ExperienceOwed[{k}]", 0x6B5308 + 4 * (uint)k, () => book.ExperienceOwed[k], v => book.ExperienceOwed[k] = v);
            }
            for (var i = 0; i < KillBook.NpcStatusCount; i++)
            {
                var k = i;
                S16($"NpcStatus[{k}]", 0x5D9138 + 2 * (uint)k, () => book.NpcStatus[k], v => book.NpcStatus[k] = v);
            }
            I32("LocalPlayer", 0x617980, () => book.LocalPlayer, v => book.LocalPlayer = v);
            var flags = fight.Flags;
            I32("NoMerlin", 0x5D92A0, () => flags.NoMerlin ? 1 : 0, v => flags.NoMerlin = v != 0);
            I32("VampireHeal", 0x5D92A4, () => flags.VampireHeal ? 1 : 0, v => flags.VampireHeal = v != 0);
            I32("VampireDrain", 0x5D92A8, () => flags.VampireDrain ? 1 : 0, v => flags.VampireDrain = v != 0);
            // the world states whole (the kill bytes are 200 on): the quest kills write them, the fight reads them
            var states = flags.WorldStates;
            for (var i = 0; i < states.Length; i++)
            {
                var k = i;
                B8($"WorldStates[{k}]", WorldStateAt + (uint)k, () => states[k], v => states[k] = v);
            }
            I32("gIAnimset", 0x90A0FC, () => fight.Rules.Animation, v => fight.Rules.Animation = v);
            foreach (var f in list)
            {
                IndexField(f);
            }
            return list;
        }

        private void IndexField(MemField f)
        {
            for (var w = f.At & ~3u; w < f.At + (uint)f.Size; w += 4)
            {
                if (!_fieldsByWord.TryGetValue(w, out var fs))
                {
                    _fieldsByWord[w] = fs = [];
                }
                fs.Add(f);
            }
        }

        private WorldObject SceneObject(uint at)
        {
            var o = Mine(at);
            SyncBody(o, at);
            return o;
        }

        // ---- the bodies: frame, lying mark, hands and the model's animations, from the original's memory ----

        private void SyncBodies()
        {
            foreach (var (slot, o) in _world.CreatureObjects)
            {
                if (_addressOf.TryGetValue(o, out var at))
                {
                    SyncBody(o, at);
                }
            }
        }

        // the hands every time (an attach or a drop by code outside the fight writes them); the model when its pointer changes; the frame and the lying mark when the
        // object is new to the fight
        private void SyncBody(WorldObject o, uint at)
        {
            var parts = _fmem.Read(at + 0x5C, 4);
            var model = _fmem.Read(at + 0x68, 4);
            ReadParts(o, parts);
            if (_bodySeen.TryGetValue(o, out var seen) && seen == (parts, model))
            {
                return;
            }
            if (!_bodySeen.ContainsKey(o))
            {
                o.Frame = (int)_fmem.Read(at + 0x20, 4);
                o.ShadowTexture = _fmem.U8(at + 0x7E);
            }
            _bodySeen[o] = (parts, model);
            o.Sequences = model == 0 ? [] : ModelSequences(model);
        }

        // the parts are the objects the registry knows (their light is the registry's): the same objects, by address; the count is the model's, as the registry's
        // journal sets it, else the sixteen the fight's attach points reach
        private void ReadParts(WorldObject o, uint parts)
        {
            if (parts == 0)
            {
                return;
            }
            if (o.Parts.Length == 0)
            {
                o.Parts = new WorldObject?[16];
            }
            for (var i = 0; i < o.Parts.Length; i++)
            {
                var at = _fmem.Read(parts + 4 * (uint)i, 4);
                o.Parts[i] = at == 0 ? null : Mine(at);
            }
        }

        private AnimationSequence[] ModelSequences(uint model)
        {
            if (!_models.TryGetValue(model, out var seqs))
            {
                seqs = new AnimationSequence[256];
                for (var i = 0u; i < 256; i++)
                {
                    seqs[i] = new AnimationSequence((ushort)_fmem.Read(model + 0x82 + 6 * i, 2), (ushort)_fmem.Read(model + 0x84 + 6 * i, 2), (ushort)_fmem.Read(model + 0x86 + 6 * i, 2));
                }
                _models[model] = seqs;
            }
            return seqs;
        }

        /// <summary>A memory word in a change list: into the original's memory; into the C#'s fight when code that is not C# wrote it.</summary>
        private void MemChange(byte slot, uint value, bool fromOutside)
        {
            if (slot == MemAt)
            {
                _memAt = value;
                return;
            }
            _fmem.Word(_memAt, value);
            NoteWord(_memAt, value);
            if (!fromOutside || _fightFields is null)
            {
                return;
            }
            if (_fieldsByWord.TryGetValue(_memAt, out var fields))
            {
                foreach (var f in fields)
                {
                    f.Set(_fmem.Read(f.At, f.Size));
                }
                return;
            }
            // an object's frame or lying mark that code outside the fight set (the walk's animation, drawing)
            if (_own.TryGetValue(_memAt - 0x20, out var o))
            {
                o.Frame = (int)value;
            }
            else if (_own.TryGetValue(_memAt - 0x7C, out o))
            {
                o.ShadowTexture = (byte)(value >> 16);
            }
            else
            {
                ObjectWord(_memAt, value);       // an item object's place, angles, lists, tag (the release, the flight's lists)
            }
        }

        /// <summary>After a call that went wrong: the fight's state is taken whole from the original's memory, as the table is (the difference was counted where it showed).</summary>
        private void TakeFight()
        {
            foreach (var f in _fightFields ?? [])
            {
                f.Set(_fmem.Read(f.At, f.Size));
            }
            foreach (var o in _bodySeen.Keys)
            {
                if (_addressOf.TryGetValue(o, out var at))
                {
                    o.Frame = (int)_fmem.Read(at + 0x20, 4);
                    o.ShadowTexture = _fmem.U8(at + 0x7E);
                }
            }
        }

        /// <summary>The C#'s fight against the original's memory, field by field and the bodies' frames; a difference is counted, named, and the original's value taken.</summary>
        private bool SameFight(string tag)
        {
            if (_fightFields is null)
            {
                return true;
            }
            var ok = true;
            foreach (var f in _fightFields)
            {
                var theirs = _fmem.Read(f.At, f.Size);
                var mine = f.Get();
                if (theirs != mine)
                {
                    ok &= SameI(theirs, mine, "fight: " + f.Name, tag);
                    f.Set(theirs);
                }
            }
            foreach (var (o, (_, _)) in _bodySeen)
            {
                if (_addressOf.TryGetValue(o, out var at) && _own.ContainsKey(at))
                {
                    var frame = (int)_fmem.Read(at + 0x20, 4);
                    if (frame != o.Frame)
                    {
                        ok &= SameI(frame, o.Frame, "fight: body frame", tag);
                        o.Frame = frame;
                    }
                    var lying = _fmem.U8(at + 0x7E);
                    if (lying != o.ShadowTexture)
                    {
                        ok &= SameI(lying, o.ShadowTexture, "fight: body shadow byte", tag);
                        o.ShadowTexture = lying;
                    }
                }
            }
            ok &= SameMissileBodies(tag) == 0;
            if (!ok)
            {
                FightDifferences++;
                FirstFightDifference = FirstFightDifference < 0 ? CurrentFrame : FirstFightDifference;
            }
            return ok;
        }

        // ---- the wired calls ----

        private void BeforeFight()
        {
            var f = Fight;
            f.Rules.PhaseMultiplier = _turnFrame.PhaseMultiplier;
            f.Book.MultiPlayer = _turnFrame.MultiPlayer;
            f.Book.Controller = _turnFrame.Controller;
            SyncBodies();
            FightCalls++;
        }

        // the callees with no C# seam the fight's call left behind, up to the end of a turn's bracket
        private void AfterFight()
        {
            while (AtFightCallee || (_in.Peek == RecordMSeam && _in.Raw(_in.At + 1) == WiredEnd))
            {
                if (_in.Raw(_in.At + 1) == WiredEnd)
                {
                    ReadMSeam();
                    return;
                }
                var name = CalleeNameAt();
                if (!FreeCallees.Contains(name))
                {
                    throw new Mismatch($"fight order: the original called {name}, the C#'s fight had returned");
                }
                Count("fight: free " + name);
                ReadMSeam();
            }
        }

        private void Wired(Action call)
        {
            BeforeFight();
            call();
            AfterFight();
        }

        private T Wired<T>(Func<T> call)
        {
            BeforeFight();
            var result = call();
            AfterFight();
            return result;
        }

        /// <summary>The next call the original's fight made to code that is not C#: its record, its writes taken; the free ones before it are taken too.</summary>
        private (int A, int B, int Result) Callee(string callee, string seam)
        {
            for (;;)
            {
                // what a callee runs that another oracle records (the straight line in Missile_Launch_, a move) comes before the callee's own record
                if (_in.Peek is not (RecordMSeam or RecordFSeam or RecordFBack or RecordFrameEnd or RecordMTurnEnd or RecordCTable or RecordWalk or RecordMarch or RecordOrder or RecordCBuilt or RecordCBuiltEnd))
                {
                    Count("fight: a nested record " + _in.Peek);
                    DispatchOne();
                    continue;
                }
                if (!AtFightCallee)
                {
                    DebugQueue();
                    throw new Mismatch($"fight order: the C# called {seam} ({callee}), the original has record {_in.Peek}" + (_in.Peek is RecordMSeam or RecordFSeam ? " seam " + _in.Raw(_in.At + 1) : "") + $" at {_in.At}");
                }
                var name = CalleeNameAt();
                if (name == callee)
                {
                    FightCalleesTaken++;
                    Count("fight seam " + callee);
                    return ReadMSeam();
                }
                if (!FreeCallees.Contains(name))
                {
                    throw new Mismatch($"fight order: the C# called {seam} ({callee}), the original called {name}");
                }
                Count("fight: free " + name);
                ReadMSeam();
            }
        }

        private int Answer(string callee, string seam, int? a = null, int? b = null)
        {
            var (ra, rb, result) = Callee(callee, seam);
            if (a is { } x)
            {
                MArg(x, ra, seam + " first argument");
            }
            if (b is { } y)
            {
                MArg(y, rb, seam + " second argument");
            }
            return result;
        }

        // WW_FIGHT_DEBUG: the key events and missiles of the C# and of the original's memory, with the creatures' frames
        private void DebugQueue()
        {
            if (Environment.GetEnvironmentVariable("WW_FIGHT_DEBUG") is null || _fight is not { } f)
            {
                return;
            }
            var q = f.Queue;
            Console.WriteLine($"frame {CurrentFrame} C# kev {q.KeyEventCount} msl {q.MissileCount}, original kev {_fmem.Read(0x5DA994, 4)} msl {_fmem.Read(0x5DA9A0, 4)}");
            for (var i = 0; i < Math.Max(q.KeyEventCount, (int)_fmem.Read(0x5DA994, 4)) && i < 8; i++)
            {
                var k = q.KeyEvents[i];
                var at = 0x927CE0u + 36 * (uint)i;
                var mon = k.Creature;
                var body = _world.CreatureObjects.GetValueOrDefault(mon);
                var addr = body is null ? 0 : AddressOf(body);
                Console.WriteLine($"  kev {i}: C# mon {k.Creature} seq {k.Sequence} delay {k.Delay} seen {k.Seen} item {k.Item} sound {k.Sound} | orig mon {_fmem.Read(at, 4)} seq {_fmem.Read(at + 8, 4)} delay {_fmem.Read(at + 12, 4)} seen {_fmem.Read(at + 16, 4)} item {_fmem.Read(at + 24, 4)} sound {(int)_fmem.Read(at + 32, 4)}"
                    + $" | anim C# {_table[mon].AnimSeq} frame C# {body?.Frame} orig {_fmem.Read(addr + 0x20, 4)} first {(body is { Sequences.Count: > 0 } ? body.Sequences[_table[mon].AnimSeq].First : -1)}");
            }
        }

        private bool PeekCallee(string callee) => AtFightCallee && CalleeNameAt() == callee;

        // IFightSeams: each answered by the original's callee, in its order
        void IFightWorldSeams.SceneAnimationTold(WorldObject o, short sequence) => Answer("NetMsg_OBJANIM_", "SceneAnimationTold");
        int IFightWorldSeams.CreatureSound(int mon, int kind) => Answer("GetMonSound_", "CreatureSound", mon, kind);
        void IFightWorldSeams.Sound(int sound, int mon) => Answer("NetMsg_SFX_Ex_", "Sound", sound);
        int IFightSeams.MemberWeaponUnfit(int member, int target, int slot) => Answer("EvaluateWeaponInSlot_", "MemberWeaponUnfit", member);
        void IFightSeams.MemberReadyWeapons(int member, int target) => Answer("EquipWeaponInRange_", "MemberReadyWeapons", member, target);
        int IFightSeams.CreatureWeaponUnfit(int mon, int target, int item) => Answer("MONEvaluateWeaponInSlot_", "CreatureWeaponUnfit", mon);
        void IFightSeams.CreatureReadyWeapons(int mon, int target) => Answer("MONEquipWeaponInRange_", "CreatureReadyWeapons", mon, target);
        ITraitQueries IFightSeams.Traits => new TraitAnswers((mon, trait) => Answer("HasTrait_", "HasTrait", mon, trait) != 0,
            (mon, trait) => Answer("OKHasTrait_", "TraitUsable", mon, trait) != 0);
        void IFightSeams.NpcReacts(int npc, int by, int act, int argument) => Answer("SetNPCAct_", "NpcReacts");
        int IFightSeams.ClassLevel(int member, int cls) => Answer("ClassExpLevel_", "ClassLevel");
        bool IFightSeams.WeaponReaches(int attacker, int defender, int weapon) => Answer("CombatWeaponRange_", "WeaponReaches", attacker, defender) != 0;
        int IFightSeams.Encumbrance(int member) => Answer("EncumberClass_", "Encumbrance");
        void IFightSeams.RevealFromShadow(int mon, int by) => Answer("RevealFromShadow_", "RevealFromShadow", mon);
        void IFightWorldSeams.BreakItem(int member, int slot) => Answer("NetMsg_ZEROINVITEM_", "BreakItem");
        void IFightWorldSeams.StateTold(int mon) => Answer("NetMsg_PMAN_", "StateTold", mon);
        void IFightWorldSeams.SkillTold(int member, int skill) => Answer("NetMsg_TALENT_", "SkillTold");
        void IFightWorldSeams.Splatter(int member, int amount) => Answer("AddSplatter_", "Splatter", member);
        void IFightWorldSeams.CombatEffect(int attacker, int victim, int effect, int argument) => Answer("CombatEffect_", "CombatEffect", attacker);
        void IFightSeams.Dismount(int rider, int mount, int a, int b) => Answer("DismountRider_", "Dismount");
        void IFightWorldSeams.LatchTold(int member) => Answer("NetMsg_PCLATCH_", "LatchTold");
        void IFightWorldSeams.ScoreTold(int member) => Answer("NetMsg_PCGAMEREG_", "ScoreTold");
        void IFightSeams.QuestKill(int victim) => Answer("QuestKillTest_", "QuestKill", victim);
        void IFightSeams.PowerKill(int killer, int victim) => Answer("EPowerKillTest_", "PowerKill");
        void IFightWorldSeams.DropTreasure(int treasure, int mon) => Answer("AddMonTreasure_", "DropTreasure");
        void IFightSeams.NpcLeavesAll(int mon) => Answer("NpcLeaveAll_", "NpcLeavesAll", mon);
        IGround IFightWorldSeams.Ground => new GroundAnswers((at, _) => at with { Y = BitConverter.Int32BitsToSingle(Answer("D6_AdjustBase_", "GroundBelow")) });
        void IFightWorldSeams.MemberWoundSound(int member, int hurt) => Answer("PlayPCWoundSFX_", "MemberWoundSound", member);
        int IFightWorldSeams.PlayerIndex(int player) => Answer("PlayerIndex_", "PlayerIndex");
        void IFightSeams.Heal(int mon, int amount) => Answer("HealMonster_", "Heal", mon);
        void IFightSeams.Disable(int mon, int ms) => Answer("MonsterDisable_", "Disable", mon);
        // whether the effect wrote its line is not recorded (its answer is a line, not eax): taken as no line; no recorded state has needed it (fight-history.md "Wiring")
        bool IFightSeams.Petrify(int mon, int by, int how)
        {
            Answer("StoneMonster_", "Petrify", mon);
            return false;
        }

        void IFightSeams.DrainMana(int mon, int percent) => Answer("ManaDrain_", "DrainMana", mon);

        (SlayLine First, SlayLine Second) IFightSeams.Slay(int mon, int by, int how)
        {
            Answer("SlayMonster_", "Slay", mon);
            return (SlayLine.None, SlayLine.None);
        }

        void IFightWorldSeams.RegrowItem(int mon) => Answer("RegrowAttachItem_", "RegrowItem", mon);

        // IAttackQueueDeeds: the effects a fired entry starts; the blow is the C#'s (Fight.LandBlow)
        void IAttackQueueEffectSeams.AttachItem(int mon, int item, int part) => Answer("LoadAttachItemObject_", "AttachItem");
        void IAttackQueueEffectSeams.Sound(int sound, int mon) => Answer("NetMsg_SFX_Ex_", "Sound", sound);
        void IAttackQueueDeeds.SpellHits(int spell, int caster, int target, int at) => Answer("SpellCollide_", "SpellHits", spell);
        bool IAttackQueueEffectSeams.LandBlow(int attacker, int defender, int mode) => throw new InvalidOperationException("harness: the blow is the C#'s");
        void IAttackQueueEffectSeams.ShowMessage() => Count("fight: message shown");
        void IAttackQueueDeeds.Steal(int thief, int victim) => Answer("ExecSteal_", "Steal", thief, victim);
        void IAttackQueueDeeds.Smash(int attacker, int victim) => Answer("ExecSmash_", "Smash", attacker, victim);

        void IAttackQueueEffectSeams.DropFromHand(int mon, int part)
        {
            Answer("GraphObj_UnAttachObject_", "DropFromHand");
            if (PeekCallee("NetMsg_DETACHITEM_"))
            {
                Answer("NetMsg_DETACHITEM_", "DropFromHand");
            }
        }

        void IAttackQueueEffectSeams.ReleaseMissile(int mon, int part, in MissileEvent missile) => Answer("GraphObj_UnAttachObject_", "ReleaseMissile");
        void IAttackQueueEffectSeams.MissileReleased(int mon) => Answer("NetMsg_DETACHITEM_", "MissileReleased");
        void IAttackQueueEffectSeams.DepleteMemberCharges(int member, int slot, int weapon, int item) => Answer("DepletePCCharges_", "DepleteMemberCharges");
        void IAttackQueueEffectSeams.DepleteCreatureCharges(int mon, int item) => Answer("DepleteMONCharges_", "DepleteCreatureCharges");
        void IAttackQueueEffectSeams.LaunchMissile(int mon, in MissileEvent missile, WorldObject? held) => Answer("Missile_Launch_", "LaunchMissile");
        bool IAttackQueueEffectSeams.HasAttach(int mon, int attach) => Answer("GraphObj_ValidAttach_", "HasAttach") != 0;
        void IAttackQueueEffectSeams.StartEffect(in EffectEvent effect, int attach) => Answer("NetMsg_EFX_", "StartEffect");
    }
}
