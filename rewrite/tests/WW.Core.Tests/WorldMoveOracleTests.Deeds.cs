using WW.Content.ExeTables;
using WW.Content.Tests;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Missiles;
using WW.Core.Physics;
using WW.Core.Walking;

namespace WW.Core.Tests;

/// <summary>
/// The deeds, spells and missiles run as the C#'s in the recording (stream version 18). <see cref="FightDeeds"/> is built over the fight with
/// the missiles' parts (the item charges stay the recording's: their <c>Carrier</c> keeps a second copy of member fields until items part 2 moves them onto
/// <see cref="PartyMember"/>); each seam of the deeds, the spells' effects and helpers, the line helpers and the missile's flight is answered by the original's
/// recorded callee (FightCallees.g.cs). A seam the ported C# answers itself never reaches here: it throws.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private sealed partial class Replay : IFightDeedSeams, ISpellEffectSeams, ISpellHelperSeams, ISpellLineSeams, IMissileSeams
    {
        // orig: _WState (events.c), 16 spokes of 256; _gTerrObj, _gTerrObjData (scenload.c); gSpokeNumber
        private const uint WorldStateAt = 0x9692A0, TerrainObjects = 0x9136F8, TerrainRecords = 0x9186F8, SpokeAt = 0x5D27DC;
        private const uint MissilesAt = 0xA4A7D0, MissileSize = 0x78;
        private readonly byte[] _worldStates = new byte[WorldStates.PerSpoke * 16];
        private readonly MissileTable _missiles = new();
        private readonly SpellWorld _spellWorld = new();
        private readonly Dictionary<uint, MissileBody> _missileBodies = [];
        private readonly (uint At, uint Value)[] _lastWords = new (uint, uint)[3];
        private FightDeeds? _deeds;
        private ConjureState? _conjure;     // summoning's state, made with the deeds

        private FightDeeds Deeds => _deeds ??= MakeDeeds();

        // the spells' rows of the game copy's EXE, as the runner reads them (LevelLoader)
        private static readonly Lazy<IReadOnlyList<SpellFacts>> SpellRows = new(() =>
        {
            var exe = GameFiles.Directory is { } dir ? Path.Combine(dir, "deep6.exe") : null;
            if (exe is null || !File.Exists(exe))
            {
                throw new Mismatch("harness: no deep6.exe in the game copy");
            }
            return [.. GameExeTables.Read(File.ReadAllBytes(exe)).Spells.Select(s => new SpellFacts(s.Id, s.Level, s.Flags)
                { School = (sbyte)s.School, CastTimeMs = s.CastTimeMs, ManaCost = s.ManaCost, Targeting = (byte)s.Targeting })];
        });

        private FightDeeds MakeDeeds()
        {
            var fight = Fight;
            if (_deeds is { } made)
            {
                return made;    // making the fight made the deeds (MakeFight asks for them); a second set's fields were listed beside the first's
            }
            var states = new WorldStates(fight.Flags.WorldStates, (int)_fmem.Read(SpokeAt, 4));
            var multi = _fmem.U8(0x5D218F) != 0;
            var rulesHere = !multi || _fmem.U8(0x5D2190) != 0;
            var deeds = new FightDeeds(fight, _table, _world, _partyRecords, ItemKinds.Value, SpellRows.Value, states, _sounds!, Decisions, _motion, _spellWorld, _walkRandom,
                new PortedFightSeams(this, () => Deeds), this, this, new TargetSearch(_world, this, _walkRandom, _targetFacts), this, this,
                new MissileParts(_missiles, TrigTables.Game, rulesHere, this, Collider),
                summons: new SummonParts(() => _levels.Terrain, _conjure = new ConjureState(fight.Flags.Conjured), TrigTables.Game, rulesHere, this));
            _deeds = deeds;
            var fields = new List<MemField>();
            AddDeedFields(fields, fight, deeds);
            foreach (var f in fields)
            {
                f.Set(_fmem.Read(f.At, f.Size));
                IndexField(f);
            }
            _fightFields!.AddRange(fields);
            return deeds;
        }

        /// <summary>The last three memory words a record carried: a vector a callee answered through a pointer comes last (turnoracle.c, fvec_names).</summary>
        private void NoteWord(uint at, uint value)
        {
            _lastWords[0] = _lastWords[1];
            _lastWords[1] = _lastWords[2];
            _lastWords[2] = (at, value);
        }

        private Vec3 AnsweredVector(string callee)
        {
            var (a, b, c) = (_lastWords[0], _lastWords[1], _lastWords[2]);
            if (b.At != a.At + 4 || c.At != a.At + 8)
            {
                throw new Mismatch($"harness: {callee}'s vector is not the record's last three words");
            }
            return new Vec3(BitConverter.UInt32BitsToSingle(a.Value), BitConverter.UInt32BitsToSingle(b.Value), BitConverter.UInt32BitsToSingle(c.Value));
        }

        private (int A, int B, int Result) VectorCallee(string callee, string seam, out Vec3 answer)
        {
            var r = Callee(callee, seam);
            answer = AnsweredVector(callee);
            return r;
        }

        private MissileBody BodyAt(uint at)
        {
            if (!_missileBodies.TryGetValue(at, out var body))
            {
                body = new MissileBody(Mine(at));
                _missileBodies[at] = body;
            }
            return body;
        }

        // an item object's words that code outside the C# wrote (the release into the world, the lists, a created object): into its world object
        private bool ObjectWord(uint at, uint value)
        {
            float F() => BitConverter.UInt32BitsToSingle(value);
            foreach (var off in (ReadOnlySpan<uint>)[0x08, 0x0C, 0x10, 0x14, 0x18, 0x1C, 0x24, 0x28, 0x50, 0x54, 0x58, 0x70, 0x74])
            {
                if (at < off || !_own.TryGetValue(at - off, out var o))
                {
                    continue;
                }
                switch (off)
                {
                    case 0x08: o.Position = o.Position with { X = F() }; break;
                    case 0x0C: o.Position = o.Position with { Y = F() }; break;
                    case 0x10: o.Position = o.Position with { Z = F() }; break;
                    case 0x14: BodyAt(at - off).Pitch = F(); break;
                    case 0x18: o.Heading = F(); break;
                    case 0x1C: BodyAt(at - off).Roll = F(); break;
                    case 0x24: o.TileX = (short)value; o.TileZ = (short)(value >> 16); break;
                    case 0x28: o.Leaf = (short)value; o.LeafInterior = (short)(value >> 16); break;
                    case 0x50: o.CollisionBase = o.CollisionBase with { X = F() }; break;
                    case 0x54: o.CollisionBase = o.CollisionBase with { Y = F() }; break;
                    case 0x58: o.CollisionBase = o.CollisionBase with { Z = F() }; break;
                    case 0x70: o.ObjectTag = value; break;
                    default: o.ObjectFlags = (byte)value; break;
                }
                return true;
            }
            return false;
        }

        // ---- the fields the deeds added ----

        private void AddDeedFields(List<MemField> list, Fight.Fight fight, FightDeeds deeds)
        {
            void Add(string name, uint at, int size, Func<uint> get, Action<uint> set) => list.Add(new MemField(name, at, size, get, set));
            void S16(string name, uint at, Func<short> get, Action<short> set) => Add(name, at, 2, () => U(get()), v => set((short)v));
            void I32(string name, uint at, Func<int> get, Action<int> set) => Add(name, at, 4, () => (uint)get(), v => set((int)v));
            void B8(string name, uint at, Func<byte> get, Action<byte> set) => Add(name, at, 1, () => get(), v => set((byte)v));
            void F32(string name, uint at, Func<float> get, Action<float> set) => Add(name, at, 4, () => BitConverter.SingleToUInt32Bits(get()), v => set(BitConverter.UInt32BitsToSingle(v)));
            void V3(string name, uint at, Func<Vec3> get, Action<Vec3> set)
            {
                F32(name + ".X", at, () => get().X, v => set(get() with { X = v }));
                F32(name + ".Y", at + 4, () => get().Y, v => set(get() with { Y = v }));
                F32(name + ".Z", at + 8, () => get().Z, v => set(get() with { Z = v }));
            }
            for (var s = 0; s < CreatureTable.Slots; s++)
            {
                var c = _table[s];
                var r = 0x628370u + (uint)s * 0x2A8;
                var who = $"slot {s} ";
                S16(who + "Sleight", r + 0x1D2, () => c.Sleight, v => c.Sleight = v);
                for (var i = 0; i < c.Loot.Length; i++)
                {
                    var k = i;
                    S16(who + $"Loot[{k}]", r + 0x130 + 2 * (uint)k, () => c.Loot[k], v => c.Loot[k] = v);
                }
                for (var i = 0; i < 16; i++)    // the C# keeps 17 kinds, the record 16: the 17th is EnchantPower[0]'s word
                {
                    var k = i;
                    S16(who + $"EnchantKinds[{k}]", r + 0x13A + 2 * (uint)k, () => c.EnchantKinds[k], v => c.EnchantKinds[k] = v);
                    S16(who + $"EnchantPower[{k}]", r + 0x15A + 2 * (uint)k, () => c.EnchantPower[k], v => c.EnchantPower[k] = v);
                }
                for (var i = 0; i < c.ManaTail.Length; i++)
                {
                    var k = i;
                    S16(who + $"ManaTail[{k}]", r + 0x254 + 2 * (uint)k, () => c.ManaTail[k], v => c.ManaTail[k] = v);
                }
                S16(who + "NextInRadius", r + 0x100, () => c.NextInRadius, v => c.NextInRadius = v);
                F32(who + "RadiusDistance", r + 0x104, () => c.RadiusDistance, v => c.RadiusDistance = v);
                V3(who + "ImpulseDirection", r + 0x25C, () => c.ImpulseDirection, v => c.ImpulseDirection = v);
                F32(who + "ImpulseSpeed", r + 0x268, () => c.ImpulseSpeed, v => c.ImpulseSpeed = v);
            }
            for (var s = 0; s < Party.Size; s++)
            {
                var p = _partyRecords[s]!;
                var pc = 0x6500F0u + (uint)s * 0x27F8;
                var who = $"member {s} ";
                for (var i = 0; i < p.Mana.Length; i++)
                {
                    var k = i;
                    S16(who + $"Mana[{k}]", pc + 0x1D8 + 2 * (uint)k, () => p.Mana[k], v => p.Mana[k] = v);
                    S16(who + $"MaxMana[{k}]", pc + 0x1E4 + 2 * (uint)k, () => p.MaxMana[k], v => p.MaxMana[k] = v);
                }
                S16(who + "WisdomTest", pc + 0x2762, () => p.WisdomTest, v => p.WisdomTest = v);
                S16(who + "Fatigue", pc + 0x104, () => p.Fatigue, v => p.Fatigue = v);
                B8(who + "DeedFlags", pc + 0x275C, () => p.DeedFlags, v => p.DeedFlags = v);
                B8(who + "SpellDeedFlags", pc + 0x275D, () => p.SpellDeedFlags, v => p.SpellDeedFlags = v);
                B8(who + "SpecialDeedFlags", pc + 0x2760, () => p.SpecialDeedFlags, v => p.SpecialDeedFlags = v);
                S16(who + "Level", pc + 0x118, () => p.Level, v => p.Level = v);
                S16(who + "Load", pc + 0xFA, () => p.Capacity, v => p.Capacity = v);
                S16(who + "LoadLimit", pc + 0xFC, () => p.Carried, v => p.Carried = v);
                for (var i = 0; i < PartyMember.RoleCount; i++)
                {
                    var k = i;
                    B8(who + $"RoleLevels[{k}]", pc + 0x279C + (uint)k, () => p.RoleLevels[k], v => p.RoleLevels[k] = v);
                }
                for (var i = 0; i < p.QuestFlags.Length; i++)
                {
                    var k = i;
                    B8(who + $"QuestFlags[{k}]", pc + 0x1CE6 + (uint)k, () => p.QuestFlags[k], v => p.QuestFlags[k] = v);
                }
                for (var i = -1; i < PartyMember.ItemCount; i++)
                {
                    var it = p.ItemAt(i);
                    var at = (uint)(pc + 0x298 + 0x56 * i);
                    var w = $"{who}item {i} ";
                    B8(w + "FlagsHigh", at + 5, () => it.FlagsHigh, v => it.FlagsHigh = v);
                    for (var j = 0; j < InventoryItem.NameSize; j++)
                    {
                        var k = j;
                        B8(w + $"Name[{k}]", at + 0xA + (uint)k, () => it.Name[k], v => it.Name[k] = v);
                    }
                    S16(w + "Spell", at + 0x20, () => it.Spell, v => it.Spell = v);
                    S16(w + "Guard", at + 0x30, () => it.Guard, v => it.Guard = v);
                    for (var j = 0; j < InventoryItem.ResistanceCount; j++)
                    {
                        var k = j;
                        B8(w + $"Resistances[{k}]", at + 0x32 + (uint)k, () => it.Resistances[k], v => it.Resistances[k] = v);
                    }
                    S16(w + "Penalty", at + 0x46, () => it.Penalty, v => it.Penalty = v);
                    S16(w + "ArmorClass", at + 0x48, () => it.ArmorClass, v => it.ArmorClass = v);
                    S16(w + "Regeneration", at + 0x4A, () => it.Regeneration, v => it.Regeneration = v);
                    for (var j = 0; j < InventoryItem.TailSize; j++)
                    {
                        var k = j;
                        B8(w + $"Tail[{k}]", at + 0x4E + (uint)k, () => it.Tail[k], v => it.Tail[k] = v);
                    }
                }
                // the line helpers' and SpellCollide's copies of member words (the SpellLineWorld and SpellWorld, for the merge onto PartyMember)
                for (var i = 0; i < SpellLineWorld.NpcCount; i++)
                {
                    var k = i;
                    var m = s;
                    B8(who + $"NpcRegard[{k}]", pc + 0x1DE6 + (uint)k, () => (byte)deeds.LineWorld.NpcRegard[m][k], v => deeds.LineWorld.NpcRegard[m][k] = (sbyte)v);
                }
                var n = s;
                S16(who + "RaiseDraw", 0x628370u + (uint)s * 0x2A8 + 0x1D6, () => deeds.LineWorld.RaiseDraw[n], v => deeds.LineWorld.RaiseDraw[n] = v);
                S16(who + "MaxHitPoints (SpellWorld)", pc + 0xF8, () => _spellWorld.MemberMaxHitPoints[n], v => _spellWorld.MemberMaxHitPoints[n] = v);
                I32(who + "HomeTown (SpellWorld)", pc + 0x2764, () => _spellWorld.MemberHomeTown[n], v => _spellWorld.MemberHomeTown[n] = v);
                V3(who + "PortalHome", 0x65F198u + 12 * (uint)s, () => _spellWorld.PortalHome[n], v => _spellWorld.PortalHome[n] = v);
                I32(who + "PortalHomeReturn", 0x66E208 + 4 * (uint)s, () => _spellWorld.PortalHomeReturn[n], v => _spellWorld.PortalHomeReturn[n] = v);
            }
            for (var i = 0; i < PartyMember.TraitWordCount; i++)
            {
                var k = i;
                Add($"WordsPastRecords[{k}]", 0x65F250 + 4 * (uint)k, 4, () => _partyRecords.WordsPastRecords[k], v => _partyRecords.WordsPastRecords[k] = v);
            }
            // the kill book and the fight's flags
            var book = fight.Book;
            for (var i = 0; i < Party.Size; i++)
            {
                var k = i;
                S16($"ReplyOpen[{k}]", 0x6B38B8 + 12 * (uint)k, () => book.ReplyOpen[k], v => book.ReplyOpen[k] = v);
                S16($"ReplyFrom[{k}]", 0x6B38B8 + 12 * (uint)k + 2, () => book.ReplyFrom[k], v => book.ReplyFrom[k] = v);
                I32($"PlayerReview[{k}]", 0x6B4490 + 4 * (uint)k, () => book.PlayerReview[k], v => book.PlayerReview[k] = v);
            }
            for (var i = 0; i < KillBook.MountCount; i++)
            {
                var k = i;
                B8($"MountHeld[{k}]", 0xA8B9A4 + 18 * (uint)k, () => book.MountHeld[k], v => book.MountHeld[k] = v);
            }
            for (var i = 0; i < FightFlags.ConjuredCount; i++)
            {
                var k = i;
                S16($"Conjured[{k}]", 0xA4BF00 + 2 * (uint)k, () => fight.Flags.Conjured[k], v => fight.Flags.Conjured[k] = v);
            }
            // summoning composed (the C#): its turn, time and place words; the slots are the Conjured words above (one state)
            var conjure = _conjure!;
            for (var i = 0; i < ConjureState.Slots; i++)
            {
                var k = i;
                I32($"ConjureTurn[{k}]", 0xA4BE20 + 4 * (uint)k, () => conjure.Turn[k], v => conjure.Turn[k] = v);
                I32($"ConjureTime[{k}]", 0xA4BE48 + 4 * (uint)k, () => conjure.Time[k], v => conjure.Time[k] = v);
            }
            for (var i = 0; i < ConjureState.Places; i++)
            {
                var k = i;
                I32($"ConjurePlaced[{k}]", 0xA4BE98 + 4 * (uint)k, () => conjure.Placed[k], v => conjure.Placed[k] = v);
            }
            I32("ConjurePlaceIndex", 0xA4BEFC, () => conjure.PlaceIndex, v => conjure.PlaceIndex = v);
            // SpellCollide's level facts and portals
            I32("Spoke", SpokeAt, () => _spellWorld.Spoke, v => _spellWorld.Spoke = v);
            I32("TownNumber", 0x5D27D8, () => _spellWorld.TownNumber, v => _spellWorld.TownNumber = v);
            I32("GameState", 0x5D21CC, () => _spellWorld.GameState, v => _spellWorld.GameState = v);
            I32("SafeMode", 0x5D27FC, () => _spellWorld.SafeMode, v => _spellWorld.SafeMode = v);
            for (var i = 0; i < SpellWorld.PortalLevels; i++)
            {
                var k = i;
                V3($"PortalBase[{k}]", 0x65F0C0u + 12 * (uint)k, () => _spellWorld.PortalBase[k], v => _spellWorld.PortalBase[k] = v);
                I32($"PortalFlag[{k}]", 0x65F1E0 + 4 * (uint)k, () => _spellWorld.PortalFlag[k], v => _spellWorld.PortalFlag[k] = v);
            }
            // the missiles: 32 slots of 120 bytes; the body is the object by address
            for (var n = 0; n < MissileTable.Capacity; n++)
            {
                var ms = _missiles.Slots[n];
                var m = MissilesAt + MissileSize * (uint)n;
                var who = $"missile {n} ";
                Add(who + "Body", m, 4, () => AddressOf(ms.Body?.Object), v => ms.Body = v == 0 ? null : BodyAt(v));
                F32(who + "Orientation.M00", m + 0x04, () => ms.Orientation.M00, v => ms.Orientation = ms.Orientation with { M00 = v });
                F32(who + "Orientation.M01", m + 0x08, () => ms.Orientation.M01, v => ms.Orientation = ms.Orientation with { M01 = v });
                F32(who + "Orientation.M02", m + 0x0C, () => ms.Orientation.M02, v => ms.Orientation = ms.Orientation with { M02 = v });
                F32(who + "Orientation.M10", m + 0x10, () => ms.Orientation.M10, v => ms.Orientation = ms.Orientation with { M10 = v });
                F32(who + "Orientation.M11", m + 0x14, () => ms.Orientation.M11, v => ms.Orientation = ms.Orientation with { M11 = v });
                F32(who + "Orientation.M12", m + 0x18, () => ms.Orientation.M12, v => ms.Orientation = ms.Orientation with { M12 = v });
                F32(who + "Orientation.M20", m + 0x1C, () => ms.Orientation.M20, v => ms.Orientation = ms.Orientation with { M20 = v });
                F32(who + "Orientation.M21", m + 0x20, () => ms.Orientation.M21, v => ms.Orientation = ms.Orientation with { M21 = v });
                F32(who + "Orientation.M22", m + 0x24, () => ms.Orientation.M22, v => ms.Orientation = ms.Orientation with { M22 = v });
                F32(who + "Speed", m + 0x28, () => ms.Speed, v => ms.Speed = v);
                S16(who + "Shooter", m + 0x2C, () => ms.Shooter, v => ms.Shooter = v);
                S16(who + "Target", m + 0x2E, () => ms.Target, v => ms.Target = v);
                S16(who + "LastHit", m + 0x30, () => ms.LastHit, v => ms.LastHit = v);
                S16(who + "LaunchWord", m + 0x32, () => ms.LaunchWord, v => ms.LaunchWord = v);
                B8(who + "AimPoint", m + 0x34, () => ms.AimPoint, v => ms.AimPoint = v);
                B8(who + "End", m + 0x35, () => (byte)ms.End, v => ms.End = (MissileEnd)v);
                I32(who + "Item", m + 0x38, () => ms.Item, v => ms.Item = v);
                I32(who + "SpecialItem", m + 0x3C, () => ms.SpecialItem, v => ms.SpecialItem = v);
                I32(who + "Parry", m + 0x40, () => ms.Parry, v => ms.Parry = v);
                I32(who + "AccuracyBonus", m + 0x44, () => ms.AccuracyBonus, v => ms.AccuracyBonus = v);
                I32(who + "Heft", m + 0x48, () => ms.Heft, v => ms.Heft = v);
                I32(who + "Damage.Count", m + 0x4C, () => ms.Damage.Count, v => ms.Damage = ms.Damage with { Count = v });
                I32(who + "Damage.Sides", m + 0x50, () => ms.Damage.Sides, v => ms.Damage = ms.Damage with { Sides = v });
                I32(who + "Damage.Bonus", m + 0x54, () => ms.Damage.Bonus, v => ms.Damage = ms.Damage with { Bonus = v });
                V3(who + "Direction", m + 0x58, () => ms.Direction, v => ms.Direction = v);
                F32(who + "AimPlane", m + 0x64, () => ms.AimPlane, v => ms.AimPlane = v);
                B8(who + "Active", m + 0x6C, () => (byte)(ms.Active ? 1 : 0), v => ms.Active = v != 0);
                B8(who + "Contact", m + 0x6D, () => (byte)ms.Contact, v => ms.Contact = (MissileContact)v);
                B8(who + "Stage", m + 0x6E, () => ms.Stage, v => ms.Stage = v);
                B8(who + "Tracking", m + 0x6F, () => (byte)(ms.Tracking ? 1 : 0), v => ms.Tracking = v != 0);
                I32(who + "LaunchPitch", m + 0x70, () => ms.LaunchPitch, v => ms.LaunchPitch = v);
                I32(who + "LaunchHeading", m + 0x74, () => ms.LaunchHeading, v => ms.LaunchHeading = v);
            }
        }

        /// <summary>A flying missile's object against the original's words: place, angles, matrix, collision base, tag; a difference is counted and named.</summary>
        private int SameMissileBodies(string tag)
        {
            var differ = 0;
            foreach (var m in _missiles.Slots)
            {
                if (!m.Active || m.Body is not { } body || !_addressOf.TryGetValue(body.Object, out var at))
                {
                    continue;
                }
                var o = body.Object;
                ReadOnlySpan<(string Name, uint Off, uint Mine)> words =
                [
                    ("position.x", 0x08, Bits(o.Position.X)), ("position.y", 0x0C, Bits(o.Position.Y)), ("position.z", 0x10, Bits(o.Position.Z)),
                    ("pitch", 0x14, Bits(body.Pitch)), ("heading", 0x18, Bits(o.Heading)), ("roll", 0x1C, Bits(body.Roll)),
                    ("matrix.00", 0x2C, Bits(body.Orientation.M00)), ("matrix.01", 0x30, Bits(body.Orientation.M01)), ("matrix.02", 0x34, Bits(body.Orientation.M02)),
                    ("matrix.10", 0x38, Bits(body.Orientation.M10)), ("matrix.11", 0x3C, Bits(body.Orientation.M11)), ("matrix.12", 0x40, Bits(body.Orientation.M12)),
                    ("matrix.20", 0x44, Bits(body.Orientation.M20)), ("matrix.21", 0x48, Bits(body.Orientation.M21)), ("matrix.22", 0x4C, Bits(body.Orientation.M22)),
                    ("collision base.x", 0x50, Bits(o.CollisionBase.X)), ("collision base.y", 0x54, Bits(o.CollisionBase.Y)), ("collision base.z", 0x58, Bits(o.CollisionBase.Z)),
                    ("tag", 0x70, o.ObjectTag),
                ];
                foreach (var (name, off, mine) in words)
                {
                    var theirs = _fmem.Read(at + off, 4);
                    if (theirs != mine)
                    {
                        differ++;
                        Count($"fight differs: missile object {name} ({tag})");
                        ObjectWord(at + off, theirs);
                    }
                }
            }
            return differ;
        }

        private int MissileFrameMs => (int)_fmem.Read(0x5D547C, 4);

        // ---- IFightDeedSeams: each answered by the original's callee, in its order ----
        void IFightDeedWorldSeams.WeaponSwapped(int mon, int item)
        {
            Answer("ResetWeaponAttach_", "WeaponSwapped");
            if (PeekCallee("NetMsg_SWAPWEAPONEQUIP_"))
            {
                Answer("NetMsg_SWAPWEAPONEQUIP_", "WeaponSwapped");
            }
            else if (PeekCallee("NetMsg_MONSWAPWEAPONEQUIP_"))
            {
                Answer("NetMsg_MONSWAPWEAPONEQUIP_", "WeaponSwapped");
            }
        }

        void IFightDeedWorldSeams.QuiverTold(int member) => Answer("NetMsg_EQUIPQUIVER_", "QuiverTold");
        void IFightDeedWorldSeams.QuestFlagTold(int member, int flag) => Answer("NetMsg_PCQFLAG_", "QuestFlagTold");
        void IFightDeedWorldSeams.SpiritDiesForGood(int mon) => Answer("FinalCetDeath_", "SpiritDiesForGood", mon);
        void IFightDeedWorldSeams.NpcMessagesDropped(int npc) => Answer("NetMsg_NPCKILLMSGQ_", "NpcMessagesDropped");
        void IFightDeedWorldSeams.NpcSaysGoodbye(int npc, int member) => Answer("NetMsg_NPCADIOS_", "NpcSaysGoodbye");
        // stream version 20: SetNpcAlone_ and GetNPCItemPrice_ are the composed scripts' C#
        void IFightDeedWorldSeams.NpcAlone(int npc)
        {
            if (ScriptsComposed)
            {
                Scripts.Acts.Alone(npc);
                return;
            }
            Answer("SetNpcAlone_", "NpcAlone");
        }
        void IFightDeedWorldSeams.RidingInconsistent(RidingFault fault) => Answer("D6Debug_", "RidingInconsistent");
        bool IFightDeedWorldSeams.SplitLanding(int mount, int rider, int kind, float room, float rise) => Answer("PCSplitLanding_", "SplitLanding") != 0;
        void IFightDeedWorldSeams.DismountRefusedSound() => Answer("Audio__WavePlay_", "DismountRefusedSound");
        void IFightDeedWorldSeams.RemoveFromMount(int rider, int mount) => Answer("RemovePCFromMount_", "RemoveFromMount");
        // the answer is a float in st(0), which the hook does not record: met in real play, it is the harness's gap
        float IFightDeedWorldSeams.ModelHeight(int mon) => throw new Mismatch("harness: CalcModelHeight_'s float answer is not recorded");
        void IFightDeedWorldSeams.MountStackTold(int mount) => Answer("NetMsg_DSTACK_", "MountStackTold");
        void IFightDeedWorldSeams.DismountTold(int rider, int mount, int index) => Answer("NetMsg_DOMOUNT_", "DismountTold");
        void IFightDeedWorldSeams.ItemGone(int member, int slot) => Answer("NetMsg_ZEROINVITEM_", "ItemGone");
        void IFightDeedWorldSeams.GiveItem(int member, int kind, int how, InventoryItem? item) => Answer("NetMsg_GIVEITEMTOPC_", "GiveItem");
        int IFightDeedWorldSeams.NpcPrice(int npc, int kind) => ScriptsComposed ? Scripts.Trade.ItemPrice(_table[npc].Mind ?? throw new Mismatch($"scripts: creature {npc} has no NPC record"), kind) : Answer("GetNPCItemPrice_", "NpcPrice");
        // the fade is C# in the creature's turn (CreatureTurn.BeginFade); here the original's call is taken with what it wrote (a seam of this composition)
        void IFightDeedWorldSeams.Fade(int mon, int direction, int level, int target, int period) => Answer("Monster_SetFade_", "Fade", mon);
        void IFightDeedSeams.RemoveEnchant(int mon, int index) => throw new Mismatch("harness: RemoveEnchant is the C#'s (PortedDeedSeams)");
        void IFightDeedWorldSeams.SpellNotFound(int id) => Answer("D6Err_", "SpellNotFound");
        void IFightDeedWorldSeams.ArrowsDropped(int mon) => Answer("DropArrowAttachments_", "ArrowsDropped", mon);
        int IFightDeedWorldSeams.SpellAnimation(int mon, int sequence) => Answer("FindSpellAnimSeq_", "SpellAnimation", mon);
        void IFightDeedSeams.CastSpell(int spell, int caster, int target) => throw new Mismatch("harness: CastSpell is the C#'s (PortedDeedSeams)");
        void IFightDeedWorldSeams.PickLock(int mon, int target, int power) => Answer("PryTheBox_", "PickLock");
        SmashProp IFightDeedWorldSeams.PropAt(int slot) => throw new Mismatch("harness: a smashed prop's record is not recorded");
        void IFightDeedWorldSeams.SmashSound(int sound, int target, Vec3 at) => Answer("NetMsg_SFX_Ex_", "SmashSound", sound);
        void IFightDeedWorldSeams.CrateEffect(int effect, Vec3 from, Vec3 at)
        {
            if (ScriptsComposed)
            {
                throw new Mismatch("harness: not composed: CrateEffect (EventSpell_, the scripts' C#)");
            }
            Answer("EventSpell_", "CrateEffect");
        }
        void IFightDeedWorldSeams.PropRemoved(int slot) => Answer("NetMsg_DELTERROBJ_", "PropRemoved");
        int IFightDeedWorldSeams.LoadProp(int slot, int replacement) => Answer("LoadPropObject_", "LoadProp");
        void IFightDeedWorldSeams.PropTold(int slot) => Answer("NetMsg_NEWPROP_", "PropTold");
        void IFightDeedWorldSeams.CrateTreasure(int attacker, int target, int spell) => Answer("SetCrateTreasure_", "CrateTreasure");
        int IFightDeedWorldSeams.CastAnimation(int mon, int spell) => Answer("SpellAnimSeq_", "CastAnimation", mon);
        void IFightDeedWorldSeams.FindAllyTarget(int mon, int range, int spellId) => Answer("AllySpellAIFindTarget_", "FindAllyTarget", mon);
        int IFightDeedWorldSeams.LineHit(int mon, Vec3 from, Vec3 to) => Answer("AI_SM_Line_Collide_", "LineHit");

        // ---- ISpellEffectSeams: the helpers the C# has (SpellEffects, Enchantments, SpellLines) never reach here ----
        private static Mismatch Ported(string seam) => new($"harness: {seam} is the C#'s (PortedSpellEffects)");
        void ISpellEffectSeams.SpellDamage(int target, int amount, int caster, int at, int reach, int fullReach, int sound, int resistance) => throw Ported("SpellDamage");
        void ISpellEffectSeams.RadialDamage(int caster, int target, int at, float radius, float fullRadius, Dice dice, int undeadOnly, int resistance, int effect) => throw Ported("RadialDamage");
        void ISpellEffectSeams.RadialAffliction(int caster, int target, int at, float radius, float fullRadius, int affliction, Dice seconds, int resistance, int flags) => throw Ported("RadialAffliction");
        void ISpellEffectSeams.SpellAffliction(int target, int affliction, int ms, int caster, int at, int reach, int fullReach, int resistance) => throw Ported("SpellAffliction");
        void ISpellEffectSeams.RadialParty(int caster, int at, float radius, int kind) => throw Ported("RadialParty");
        void ISpellEffectSeams.RadialDeath(int caster, int target, int at, float radius) => throw Ported("RadialDeath");
        void ISpellEffectSeams.AddEnchant(int mon, int enchant, int power, int ms) => throw Ported("AddEnchant");
        void ISpellEffectSeams.RemoveAllEnchantments(int mon) => throw Ported("RemoveAllEnchantments");
        void ISpellEffectSeams.Cure(int mon, int affliction) => throw Ported("Cure");
        SpellReport? ISpellEffectSeams.Summon(int caster, int kind, int count, int how) => throw Ported("Summon");
        SpellReport? ISpellEffectSeams.Charm(int target, int caster, int ms) => throw Ported("Charm");
        SpellReport? ISpellEffectSeams.Resurrect(int target, int caster, int how) => throw Ported("Resurrect");
        SpellReport? ISpellEffectSeams.Petrify(int target, int caster) => throw Ported("Petrify");
        void ISpellEffectSeams.Unbind(int target) => throw Ported("Unbind");
        SpellReport? ISpellEffectSeams.TwistedMaster(int target, int caster) => throw Ported("TwistedMaster");
        SpellReport? ISpellEffectSeams.Unstone(int target, int caster) => throw Ported("Unstone");
        void ISpellEffectSeams.Banish(int target) => throw Ported("Banish");
        void ISpellEffectSeams.TeleportToPortal(int target) => throw Ported("TeleportToPortal");
        void ISpellEffectSeams.Poison(int target, int caster, int strength, int resistance) => throw Ported("Poison");
        void ISpellEffectSeams.ManaFood(int mon, int percent) => throw Ported("ManaFood");
        void ISpellEffectSeams.Afflict(int mon, int by, int affliction, int ms) => throw Ported("Afflict");
        void ISpellEffectSeams.Polymorph(int member, int on) => throw Ported("Polymorph");
        void ISpellEffectSeams.JoinWithSpirit(int mon) => throw Ported("JoinWithSpirit");
        void ISpellEffectSeams.RevealCreatures(int at, float range) => throw Ported("RevealCreatures");
        void ISpellWorldSeams.PryTheBox(int caster, int target, int skill, int how) => Answer("PryTheBox_", "PryTheBox");
        void ISpellWorldSeams.ReadMind(int caster, int target) => Answer("NpcMindRead_", "ReadMind");
        bool ISpellWorldSeams.CreatureExists(int kind) => Answer("WorldMonsterExists_", "CreatureExists") != 0;
        void ISpellWorldSeams.StartEffect(int caster, int target, int effect) => Answer("StartSpellEFX_", "StartEffect");
        void ISpellWorldSeams.PolymorphTold(int mon, int kind, int effect) => Answer("NetMsg_POLYMONS_", "PolymorphTold");
        void ISpellWorldSeams.SpiritJoinTold(int mon) => Answer("NetMsg_POLYCET_", "SpiritJoinTold");
        void ISpellWorldSeams.LightTold(int member) => Answer("NetMsg_TORCHLIGHT_", "LightTold");
        void ISpellWorldSeams.SpiritEyeTold(int member) => Answer("NetMsg_SPIRITEYE_", "SpiritEyeTold");
        void ISpellWorldSeams.GoldTold(int member, int amount) => Answer("NetMsg_PCGOLD_", "GoldTold");
        void ISpellWorldSeams.StateTold(int mon) => Answer("NetMsg_PMAN_", "StateTold", mon);

        // ---- ISpellHelperSeams and ISpellLineSeams ----
        void ISpellHelperWorldSeams.SoundAt(int sound, Vec3 place) => Answer("NetMsg_SFX_Ex_", "SoundAt", sound);
        void ISpellHelperSeams.RefreshAir(int mon) => Answer("RefreshAirSupply_", "RefreshAir");
        void ISpellLineSeams.RegardTold(int npc, int member) => Answer("NetMsg_NPCREGS_", "RegardTold");
        void ISpellLineSeams.StartEffect(int caster, int target, int effect) => Answer("StartSpellEFX_", "StartEffect");
        void ISpellLineSeams.ShadowRestored(int mon) => Answer("SetMonsterShadow_", "ShadowRestored");
        Vec3? ISpellLineSeams.BanishPlace(int mon) => throw new Mismatch("harness: FindBanishDest_'s place is not recorded");
        void ISpellLineSeams.TeleportGroup(int mon, Vec3 to) => Answer("TeleportGroupToDest_", "TeleportGroup");
        ILevelAreas ISpellLineSeams.Areas => new LevelAreasAnswers(_ => Answer("InBSPArea_", "AreaAt"));
        bool ISpellLineSeams.SpaceFree(Vec3 at, float radius, int area) => Answer("ObjectSpaceOK_", "SpaceFree") != 0;
        void ISpellLineSeams.ReverseShape(int member, int shape) => Answer("ReversePolymorph_", "ReverseShape");
        MemberVitals ISpellLineSeams.ApplyShape(int member, int shape) => throw new Mismatch("harness: ApplyPolymorph_'s vitals are not recorded");
        void ISpellLineSeams.ShapeTold(int member) => Answer("NetMsg_POLYMORPH_", "ShapeTold");
        int ISpellLineSeams.MemberModel(int member) => Answer("MyPCModel_", "MemberModel");
        void ISpellLineSeams.ShapeModel(int member, int model) => Answer("PolymorphMonsterModel_", "ShapeModel");
        int ISpellLineSeams.SummonCreatures(int caster, int kind, int count, int how) => Answer("SummonMonsters_", "SummonCreatures");

        // ---- IMissileSeams: the world's, the item objects' and the network's calls of the flight ----
        bool IMissileWorldSeams.HasAttach(WorldObject obj, int part) => Answer("GraphObj_ValidAttach_", "HasAttach", (int)AddressOf(obj)) != 0;

        Vec3 IMissileWorldSeams.AttachPoint(WorldObject obj, int part)
        {
            VectorCallee("GraphObj_CalcAttachBase_", "AttachPoint", out var at);
            return at;
        }

        void IMissileWorldSeams.Unlist(WorldObject obj) => Answer("RemOList_", "Unlist", (int)AddressOf(obj));
        void IMissileWorldSeams.List(WorldObject obj) => Answer("AddOList_", "List", (int)AddressOf(obj));
        void IMissileWorldSeams.TerrainFollows(WorldObject obj) => Answer("Terrain_MoveObject_", "TerrainFollows");

        int IMissileWorldSeams.LevelHit(Vec3 from, ref Vec3 to) => VectorCallee("CameraHit_", "LevelHit", out to).Result;

        ILevelAreas IMissileWorldSeams.Areas => new LevelAreasAnswers(_ => Answer("InBSPArea_", "BspArea"), _ => Answer("InBSPBounds_", "BspBounds"));

        int IMissileWorldSeams.ObjectSweep(WorldObject obj, Vec3 from, ref Vec3 to, bool outside, int shooter, int target, int how) =>
            VectorCallee("SM_ObjectCollision_nof_", "ObjectSweep", out to).Result;

        // SM_Model_Collide_ reads the member's group at pc +0x2758
        int IMissileWorldSeams.PartyGroup(int member) => _fmem.U8(0x6500F0u + 0x27F8 * (uint)member + 0x2758);

        MissileBody IMissileWorldSeams.CreateItemObject(int kind, Vec3 at, Vec3 angles, out int number)
        {
            number = Answer("CreateItemObject_", "CreateItemObject", kind);
            var obj = _fmem.Read(TerrainObjects + 4 * (uint)number, 4);
            return obj == 0 ? throw new Mismatch("harness: CreateItemObject_ made no object") : BodyAt(obj);
        }

        void IMissileWorldSeams.SetDrawingOrigin(MissileBody body, int attach) => Answer("GraphObj_SetOrigin_", "SetDrawingOrigin");

        // the block of Missile_Attach_ that takes the object out of the world: its record, then the lists it was on
        uint IMissileWorldSeams.LeaveTerrain(MissileBody body, int number)
        {
            var record = _fmem.Read(TerrainRecords + 4 * (uint)number, 4);
            Answer("RemOList_", "LeaveTerrain", (int)AddressOf(body.Object));
            if (PeekCallee("bsp_remove_object_"))
            {
                Answer("bsp_remove_object_", "LeaveTerrain");
            }
            if (PeekCallee("Tile_RemoveObject_"))
            {
                Answer("Tile_RemoveObject_", "LeaveTerrain");
            }
            return record;
        }

        void IMissileWorldSeams.Attach(WorldObject to, int part, WorldObject obj) => Answer("GraphObj_AttachObject_", "Attach", (int)AddressOf(to));
        void IMissileWorldSeams.LieInWorld(int number) => Answer("AddWorldItemList_", "LieInWorld");
        int IMissileWorldSeams.DeadDownSequence(int mon, int sequence) => Answer("Anim_DeadDown_", "DeadDownSequence", mon, sequence);
        void IMissileSeams.QueueEvent(int mon, int sequence, int target, int deed, int argument) => throw new Mismatch("harness: the queued reaction is the C#'s (PortedMissileSeams)");
        int IMissileSeams.LandMissile(int shooter, int target, int end, in BlowLanding.MissileHit hit) => throw new Mismatch("harness: the missile's hit is the C#'s (PortedMissileSeams)");
        void IMissileWorldSeams.ShowMessage() => Count("fight: missile message shown");
        void IMissileWorldSeams.ReturnItem(int mon, uint tag) => Answer("OpReturnItem_", "ReturnItem", mon);
        IItemSpellIndex IMissileSeams.ItemSpells => throw new Mismatch("harness: the item's spell is the C#'s (PortedMissileSeams)");
        void IMissileWorldSeams.SpellBursts(int spell, int caster, int target, in Vec3 place) => throw new Mismatch("harness: a bomb's spell at a place is not composed (SpellCollide takes a creature's place)");
        void IMissileWorldSeams.Explode(int effect, Vec3 at) => Answer("SpellEff_CreateExplosion_", "Explode");

        void IMissileWorldSeams.ExplosionTold(int effect, Vec3 at, int owner, int target, int spell)
        {
            Answer("NetMsg_EFX_", "ExplosionTold");
            Answer("NetMsg_SFX_Ex_", "ExplosionTold");
        }

        void IMissileWorldSeams.ItemCreatedTold(int number) => Answer("NetMsg_NEWITEM_", "ItemCreatedTold", number);
        void IMissileWorldSeams.MissileTold(int number, bool on) => Answer("NetMsg_NEWMISSILE_", "MissileTold", number);
        void IMissileWorldSeams.MissileMovedTold(int number) => Answer("NetMsg_MSLMOVE_", "MissileMovedTold", number);
        void IMissileWorldSeams.MissileOriginTold(int number, int attach) => Answer("NetMsg_MSLORIGIN_", "MissileOriginTold", number);
        void IMissileWorldSeams.MissileAttachedTold(int number, int mon, int part) => Answer("NetMsg_MSLATTACH_", "MissileAttachedTold", number);
        void IMissileWorldSeams.ObjectDeletedTold(int number) => Answer("NetMsg_DELTERROBJ_", "ObjectDeletedTold", number);
    }
}
