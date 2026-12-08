using WW.Core.Creatures;
using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Walking;

namespace WW.Core.Tests;

/// <summary>
/// The target search and the sight tests are C#. R_SEARCH (pathoracle.c) comes at each search with what it reads of the creatures; the searcher's state after it
/// comes with the old exit seam. Per call and free-running the C# search runs, its result compared and never taken from the record.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordSearch = 50;

    /// <summary>The creature search with a compare at each of its boundaries.</summary>
    private sealed class ProbedTargetSearch(Replay replay, World.ObjectWorld world, IWalkSeams seams, GameRandom random, TargetFacts facts) : TargetSearch(world, seams, random, facts)
    {
        public override void Find(int mon, bool likeAMember, int radius)
        {
            replay.SearchIn(mon, likeAMember, radius);
            base.Find(mon, likeAMember, radius);
            replay.SearchOut(mon, likeAMember);
        }

        public override int InRadius(Vec3 at, float radius)
        {
            var head = base.InRadius(at, radius);
            replay.CheckRadius(at, radius, head);
            return head;
        }

        public override bool Invulnerable(int slot, int kind)
        {
            var mine = base.Invulnerable(slot, kind);
            replay.CheckInvulnerable(slot, kind, mine);
            return mine;
        }
    }

    private sealed partial class Replay
    {
        private readonly TargetFacts _targetFacts = new();
        private ProbedTargetSearch? _targets;
        private bool _searchBuilt;
        private readonly List<(Creature C, SavedFacts Saved)> _builtSaved = [];

        private ProbedTargetSearch Targets => _targets ??= new ProbedTargetSearch(this, _world, this, _walkRandom, _targetFacts);

        /// <summary>A creature's facts before a built state, put back after it.</summary>
        private readonly record struct SavedFacts(short InUse, Vec3 Position, Vec3 Angles, float Height, Vec3 Center, int Ai, short Death, int Target, int Flag, int Distance, int Allegiance, int Held, short Species, bool HasTemplate, NpcFacts? Npc,
            short Threat, short Spot, short Sneak, short Level, short Skill, short Hp, CreatureType? Type)
        {
            public static SavedFacts Of(Creature c, WorldObject o) =>
                new(c.InUse, c.Position, c.Angles, c.Height, o.CollisionBase, c.AiFlags, c.DeathState, c.Target, c.TargetFlag, c.WalkDistance, c.Afflictions[Affliction.Charmed], c.Afflictions[Affliction.Calmed], c.Species, c.HasTemplate, c.Npc, c.Threat, c.Spot, c.Sneak, c.Level, c.Skill, c.HitPoints, c.Type);

            public void Into(Creature c, WorldObject o)
            {
                c.InUse = InUse;
                c.Position = Position;
                c.Angles = Angles;
                c.Height = Height;
                o.CollisionBase = Center;
                c.AiFlags = Ai;
                c.DeathState = Death;
                c.Target = Target;
                c.TargetFlag = Flag;
                c.WalkDistance = Distance;
                c.Afflictions[Affliction.Charmed] = Allegiance;
                c.Afflictions[Affliction.Calmed] = Held;
                c.Species = Species;
                c.HasTemplate = HasTemplate;
                c.Npc = Npc;
                c.Threat = Threat;
                c.Spot = Spot;
                c.Sneak = Sneak;
                c.Level = Level;
                c.Skill = Skill;
                c.HitPoints = Hp;
                c.Type = Type;
            }
        }

        /// <summary>R_SEARCH: what the search reads, taken into the C#'s creatures. The fields the C# owns are compared in free-running: a difference that is not an outside write shows at the search's exit.</summary>
        public void SearchIn(int mon, bool likeAMember, int radius)
        {
            if (_in.Peek != RecordSearch)
            {
                throw new Mismatch("the C# searched for a target where the original has record " + _in.Peek + (_in.Peek == RecordWalkSeam ? " seam " + (WSeam)_in.Raw(_in.At + 1) : ""));
            }
            _in.U8();
            _searchBuilt = _in.U8() != 0;
            var theirsLikeMember = _in.U8() != 0;
            CurrentFrame = _in.U32();
            ArgInt(mon, _in.S32(), "search creature");
            var theirRadius = _in.S32();
            var seed = _in.U32();
            ArgInt(likeAMember ? 1 : 0, theirsLikeMember ? 1 : 0, "search kind");
            if (likeAMember)
            {
                ArgInt(radius, theirRadius, "search radius");
            }
            _journal.Take();
            _targetFacts.Species49Allowed = _in.U8() != 0;
            _targetFacts.Species48Allowed = _in.U8() != 0;
            for (var i = 0; i < Party.Size; i++)
            {
                _targetFacts.MarchingPlace[i] = _in.S32();
            }
            for (var i = 0; i < _targetFacts.Members.Length; i++)
            {
                var member = _targetFacts.Members[i] ??= new PartyMember();
                member.ClassCode = _in.S16();
                member.SkillPoints[(int)Skill.Leadership] = _in.S16();
                for (var w = 0; w < PartyMember.TraitWordCount; w++)
                {
                    member.TraitWords[w] = _in.U32();
                }
            }
            for (var slot = 0; slot < CreatureSlots; slot++)
            {
                ReadSearchSlot(slot);
            }
            if (_free && !_searchBuilt)
            {
                if (seed != _walkRandom.Seed)
                {
                    throw new Mismatch($"random seed at the search's entry: original {seed:X8}, C# {_walkRandom.Seed:X8}");
                }
            }
            else
            {
                _walkRandom.Reseed(seed);
            }
            Count(likeAMember ? "search: a member's rules" : "search: a monster's rules");
        }

        private const int CreatureSlots = 200;

        private void ReadSearchSlot(int slot)
        {
            var hasObject = _in.U8() != 0;
            var inUse = _in.S16();
            if (!hasObject)
            {
                // an object the C# knows for this slot can have no creature (a slot the game freed before its creature was ever read): nothing to update then, as below
                if (_world.CreatureObjects.TryGetValue(slot, out var gone) && gone.Creature is { } freed)
                {
                    freed.InUse = inUse;
                }
                return;
            }
            var pos = _in.V();
            var angleY = _in.F32();
            var height = _in.F32();
            var center = _in.V();
            var ai = _in.S32();
            var death = _in.S16();
            var target = _in.S32();
            var flag = _in.S32();
            var distance = _in.S32();
            var allegiance = _in.S32();
            var held = _in.S32();
            var species = _in.S16();
            var hasTemplate = _in.U8() != 0;
            var tplClass = _in.S16();
            var hasNpc = _in.U8() != 0;
            var talking = (sbyte)_in.U8();
            var busy = _in.S32();
            var threat = _in.S16();
            var spot = _in.S16();
            var sneak = _in.S16();
            var level = _in.S16();
            var skill = _in.S16();
            var hp = _in.S16();
            if (!_world.CreatureObjects.TryGetValue(slot, out var o) || o.Creature is not { } c)
            {
                return;
            }
            if (_searchBuilt)
            {
                _builtSaved.Add((c, SavedFacts.Of(c, o)));
            }
            var who = _free && !_searchBuilt ? "search" : null;
            T I<T>(T mine, T theirs, string name) where T : IEquatable<T> => who is null ? theirs : InI(mine, theirs, who + " " + name);
            Vec3 V(Vec3 mine, Vec3 theirs, string name) => who is null ? theirs : In(mine, theirs, who + " " + name);
            c.InUse = I(c.InUse, inUse, "in use");
            c.Position = V(c.Position, pos, "pos");
            c.Angles = c.Angles with { Y = angleY };
            c.Height = height;
            o.CollisionBase = V(o.CollisionBase, center, "center");
            c.AiFlags = I(c.AiFlags, ai, "ai flags");
            c.DeathState = I(c.DeathState, death, "death state");
            c.Target = I(c.Target, target, "target");
            c.TargetFlag = I(c.TargetFlag, flag, "target flag");
            c.WalkDistance = I(c.WalkDistance, distance, "target distance");
            c.Afflictions[Affliction.Charmed] = allegiance;
            c.Afflictions[Affliction.Calmed] = held;
            c.Species = species;
            c.HasTemplate = hasTemplate;
            var kept = c.Type;
            c.Type = kept is null ? new CreatureType(0, 0, tplClass, 0) : kept with { Class = tplClass };
            c.Npc = hasNpc ? new NpcFacts(talking, busy) : null;
            c.Threat = threat;
            c.Spot = spot;
            c.Sneak = sneak;
            c.Level = level;
            c.Skill = skill;
            c.HitPoints = hp;
        }

        /// <summary>The exit: the searcher's state after the search as the original left it, compared with the C#'s, field by field; never taken in free-running.</summary>
        public void SearchOut(int mon, bool likeAMember)
        {
            var r = NextSeam(likeAMember ? WSeam.FindPc : WSeam.Find, "target search");
            var tag = $"frame {CurrentFrame} search of {mon}";
            var c = Creature(mon);
            var ok = SameI(r.Mon!.Target, c.Target, "target", tag) & SameI(r.Mon.TargetFlag, c.TargetFlag, "target flag", tag) & SameI(r.Mon.Distance, c.WalkDistance, "target distance", tag)
                & SameI(r.Mon.Ai, c.AiFlags, "ai flags", tag) & SameV(r.Mon.Position, c.Position, "pos", tag) & SameI(r.Seed, _walkRandom.Seed, "random seed after the search", tag);
            Count(ok ? "search: target the C#'s own" : "search: target differs");
            if (!ok)
            {
                TakeWalk(r.Mon!, null);
                throw new Mismatch("the target search's exit differs");
            }
        }

        /// <summary>The list MonstersInRadius_ made, in the original's order: slot and distance of each creature.</summary>
        public void CheckRadius(Vec3 at, float radius, int head)
        {
            var r = NextSeamPure(WSeam.Radius, "creatures in radius");
            SameArg2(r.P1, at, "radius centre");
            Arg2(r.H, radius, "radius");
            if (_builtNow && OnlyPartyOrderDiffers(r.Chain!, head))
            {
                throw new Mismatch(PartyOrderStale);
            }
            ArgInt(r.Result, head, "radius list head");
            var c = head;
            foreach (var (slot, distance) in r.Chain!)
            {
                if (c == -1)
                {
                    throw new Mismatch($"radius list: the original goes on with {slot}, the C#'s ends");
                }
                ArgInt(slot, c, "radius list slot");
                var mine = _world.CreatureObjects[c].Creature!;
                if (BitConverter.SingleToUInt32Bits(distance) != BitConverter.SingleToUInt32Bits(mine.RadiusDistance))
                {
                    throw new Mismatch($"radius list distance of {c}: original {distance}, C# {mine.RadiusDistance}");
                }
                c = mine.NextInRadius;
            }
            if (c != -1)
            {
                throw new Mismatch($"radius list: the C#'s goes on with {c}, the original's ends");
            }
        }

        private const string PartyOrderStale = "built search: the party's order in a cell, not current per call";

        /// <summary>In a built state only, per call: the two lists hold the same creatures and differ only among party members. Per call the C#'s grid holds the party in the order of its own marching, not the recorded order (found on a split party, orders run, frame 481); free-running the order is compared at each move. Not a catch, so such a state is passed over and counted.</summary>
        private bool OnlyPartyOrderDiffers((short Slot, float Distance)[] theirs, int head)
        {
            var mine = new List<int>();
            for (var c = head; c != -1; c = _world.CreatureObjects[c].Creature!.NextInRadius)
            {
                mine.Add(c);
            }
            if (mine.Count != theirs.Length || mine.SequenceEqual(theirs.Select(t => (int)t.Slot)))
            {
                return false;
            }
            var same = mine.OrderBy(x => x).SequenceEqual(theirs.Select(t => (int)t.Slot).OrderBy(x => x));
            return same && !mine.Where((c, i) => c != theirs[i].Slot).Any(c => c >= Party.Size);
        }

        /// <summary>A creature that cannot be chosen: the answer and the health it may have restored.</summary>
        public void CheckInvulnerable(int slot, int kind, bool mine)
        {
            var r = NextSeamPure(WSeam.Invuln, "invulnerable");
            ArgInt(slot, r.A, "invulnerable slot");
            ArgInt(kind, r.B, "invulnerable kind");
            ArgInt(r.Result != 0 ? 1 : 0, mine ? 1 : 0, "invulnerable");
            var c = _world.CreatureObjects[slot].Creature!;
            var bits = BitConverter.SingleToInt32Bits(r.H);
            ArgInt(bits >> 16, c.HitPoints, "hit points after invulnerable");
            ArgInt((short)bits, c.DeathState, "death state after invulnerable");
        }

        /// <summary>A built state: a direct call of a target search, per call only.</summary>
        private void BuiltSearchCall()
        {
            var start = _in.At;
            _in.U8();
            _in.U8();
            var likeAMember = _in.U8() != 0;
            var frame = _in.U32();
            var mon = _in.S32();
            var radius = _in.S32();
            _in.At = start;
            if (_free)
            {
                SkipSearch();
                return;
            }
            var ok = true;
            _builtNow = true;
            _builtSaved.Clear();
            try
            {
                _walkMon = _walkSub = mon;
                Targets.Find(mon, likeAMember, radius);
                Count("search: built state");
            }
            catch (Mismatch e) when (e.Message == PartyOrderStale)
            {
                Count("search: built state passed over, party order in a cell");
                _in.At = start;
                SkipSearch();
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException or IndexOutOfRangeException)
            {
                ok = false;
                PartyMismatch(frame, "built search", e);
                _in.At = start;
                SkipSearch();
            }
            foreach (var (c, saved) in _builtSaved)
            {
                saved.Into(c, _world.CreatureObjects.First(k => k.Value.Creature == c).Value);
            }
            _builtSaved.Clear();
            _builtNow = false;
            PartyOutcome(frame, ok, true);
        }

        /// <summary>Over one built search: its header and table, and its records up to the exit seam.</summary>
        private void SkipSearch()
        {
            SkipSearchHeader();
            while (true)
            {
                if (_in.Peek != RecordWalkSeam)
                {
                    throw new InvalidDataException($"harness: unexpected record {_in.Peek} inside a built search at {_in.At}");
                }
                var r = ReadSeam();
                if (r.Seam is WSeam.Find or WSeam.FindPc)
                {
                    return;
                }
            }
        }

        private void SkipSearchHeader()
        {
            _ = _in.Peek;
            _in.U8();
            _in.U8();
            _in.U8();
            _in.At += 4 + 4 + 4 + 4 + 1 + 1 + 4 * Party.Size + (2 + 2 + 4 * PartyMember.TraitWordCount) * 7;
            for (var slot = 0; slot < CreatureSlots; slot++)
            {
                var hasObject = _in.U8() != 0;
                _in.At += 2;
                if (hasObject)
                {
                    _in.At += SearchSlotBytes;
                }
            }
        }

        private const int SearchSlotBytes = 12 + 4 + 4 + 12 + 4 + 2 + 4 + 4 + 4 + 4 + 4 + 2 + 1 + 2 + 1 + 1 + 4 + 2 + 2 + 2 + 2 + 2 + 2;
    }
}
