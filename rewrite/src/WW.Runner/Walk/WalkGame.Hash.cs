using System.Security.Cryptography;
using WW.Content.Saves;
using WW.Content.Scenes;
using WW.Core;
using WW.Core.PartyMovement;
using WW.Core.Screens;
using WW.Core.Composition;
using WW.Core.Sound;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

// The frame hash covers selected world and interface fields. Keep its layout stable for existing recordings.
// new: no original counterpart
public sealed partial class WalkGame
{
    /// <summary>The world seed and a digest of the party's live records, in party order, after all seats played the turn.</summary>
    public (uint WorldSeed, string? PartySha256) ReplayCheckpoint()
    {
        // A new session already has a host front while everyone is still choosing characters.
        if (_worldSetAside || StartSave is null || !_world.AnyoneInTheWorld)
        {
            return (_world.RandomSeed, null);
        }
        // The live records include inventory and gold. Town rosters can still contain the last checkpoint.
        var bytes = PartyRecords().SelectMany(record => record).ToArray();
        return (_world.RandomSeed, Convert.ToHexString(SHA256.HashData(bytes)));
    }

    private ulong Hash(FrameInput input, WalkOverlay overlay)
    {
        var h = new Fnv1a64();
        h.Add(input.FrameNumber);
        HashShown(ref h, overlay);
        HashNpcs(ref h);
        HashParty(ref h, overlay);
        HashCreatures(ref h);
        HashThings(ref h);
        HashBodyAndView(ref h);
        HashEvents(ref h);
        return h.Value;
    }

    // the hash's part of what is shown: the overlay's lines, the answers waiting
    private static void HashShown(ref Fnv1a64 h, WalkOverlay overlay)
    {
        // what the overlay shows, the dialog window's lines (each character) and the members' hit points and modes
        foreach (var line in overlay.Lines)
        {
            foreach (var c in line)
            {
                h.Add((uint)c);
            }
            h.Add(0u);
        }
        // the answers waiting, and each NPC's script state (its waiting runs, acts, flags and run state)
        foreach (var answer in overlay.Answers ?? [])
        {
            foreach (var c in answer)
            {
                h.Add((uint)c);
            }
            h.Add(1u);
        }
    }

    // the hash's part of the NPCs: each one's script state, purse and stock; the message queue and the reply locks
    private void HashNpcs(ref Fnv1a64 h)
    {
        foreach (var npc in _world.Npcs.Active)
        {
            var c = _world.Creatures[npc];
            var mind = c.Mind!;
            h.Add((uint)npc);
            h.Add((uint)mind.Waits.Count);
            h.Add(unchecked((uint)c.NpcActionCount));
            h.Add(mind.RunState);
            foreach (var flag in mind.Flags)
            {
                h.Add(unchecked((uint)flag));
            }
            foreach (var greeted in c.NpcGreeted)
            {
                h.Add(greeted);
            }
            // its purse and stock (the trade)
            h.Add(unchecked((uint)mind.Purse));
            foreach (var stock in c.NpcStock)
            {
                h.Add(unchecked((uint)stock));
            }
        }
        // the NPCs' message queue and the reply locks
        h.Add((uint)_world.Npcs.Messages.Queue.Count);
        foreach (var reply in _world.Npcs.Messages.Replies)
        {
            h.Add(unchecked((uint)(ushort)reply.Waiting | (uint)(ushort)reply.Npc << 16));
        }
    }

    // the hash's part of the party: the members' hit points, modes and readied items, their bodies' places, angles and flags
    private void HashParty(ref Fnv1a64 h, WalkOverlay overlay)
    {
        foreach (var m in overlay.Members)
        {
            h.Add(unchecked((uint)m.HitPoints));
            h.Add(m.FightMode ? 1u : 0u);
            foreach (var c in m.ReadiedItem)
            {
                h.Add((uint)c);
            }
        }
        foreach (var slot in _world.World.Party)
        {
            var body = _world.World.CreatureObjects[slot];
            var c = body.Creature!;
            Add(ref h, c.Position);
            Add(ref h, c.Angles);
            Add(ref h, body.CollisionBase);
            h.Add((uint)c.Flags);
            h.Add((uint)c.Flags2);
            h.Add((uint)body.State);
            h.Add(body.FallTime);
            h.Add((uint)body.Light);
            h.Add((uint)body.TileX);
            h.Add((uint)body.TileZ);
        }
    }

    // the hash's part of the level's creatures
    private void HashCreatures(ref Fnv1a64 h)
    {
        // the creatures of the level, by slot: their places, what they are after and what they do
        var creatures = _world.World.CreatureObjects;
        for (var slot = Core.Creatures.CreatureTable.PartySlots; slot < _world.Creatures.Count; slot++)
        {
            if (creatures.TryGetValue(slot, out var body))
            {
                var c = body.Creature!;
                h.Add((uint)slot);
                Add(ref h, c.Position);
                Add(ref h, c.Angles);
                h.Add((uint)c.Flags);
                h.Add(unchecked((uint)c.Target));
                h.Add((uint)c.Action);
                h.Add(c.PhaseClock);
                h.Add((uint)c.PathCost);
                h.Add((uint)body.State);
                h.Add((uint)body.Light);
            }
        }
    }

    // the hash's part of the things in the world: the items made, the effects, the bubbles and plasmas, the attachments, the traps, the ready modes and packs
    private void HashThings(ref Fnv1a64 h)
    {
        // the items made while the walk runs (missiles, drops, treasure, loot), the traps' states, the members' ready modes and packs' first items
        foreach (var made in _world.ItemObjects.Made)
        {
            h.Add((uint)made.Slot);
            h.Add((uint)made.Kind);
            Add(ref h, made.Body.Position);
        }
        // the live spell effects (slot, kind, state, place, tip, spell), the accumulated spells, and what hangs on the bodies' attach points
        for (var slot = 0; slot < WW.Core.SpellAnimation.EffectTable.Slots; slot++)
        {
            if (_world.Effects.Table[slot] is { } e)
            {
                h.Add((uint)slot);
                h.Add(unchecked((uint)e.Kind));
                h.Add(unchecked((uint)e.State));
                h.Add(unchecked((uint)e.Spell));
                Add(ref h, e.Position);
                Add(ref h, e.Tip);
            }
        }
        h.Add(unchecked((uint)_world.Effects.Accumulation.Count));
        // the bubble sets (each live bubble's place and life) and plasma bitmaps (time left)
        foreach (var set in _world.Effects.Table.Bubbles.Where(b => b.InUse != 0))
        {
            for (var b = 0; b < WW.Core.SpellAnimation.BubbleSet.Bubbles; b++)
            {
                h.Add(unchecked((uint)set.Alive[b]));
                h.Add(unchecked((uint)set.Life[b]));
                Add(ref h, set.Places[b]);
            }
        }
        foreach (var plasma in _world.Effects.Table.Plasmas.Where(p => p.InUse))
        {
            h.Add(unchecked((uint)plasma.TimeLeftMs));
            h.Add(plasma.Rise);
        }
        foreach (var (slot, body) in _world.World.CreatureObjects)
        {
            for (var part = 0; part < body.Parts.Length; part++)
            {
                if (body.Parts[part] is not null)
                {
                    h.Add((uint)slot);
                    h.Add((uint)part);
                }
            }
        }
        foreach (var t in _world.Items.Traps)
        {
            h.Add((uint)t.State);
            h.Add(unchecked((uint)t.Kinds));
            h.Add(unchecked((uint)t.Kind));
            h.Add(unchecked((uint)t.SetOffs));
        }
        foreach (var slot in _world.World.Party)
        {
            h.Add(unchecked((uint)_world.Controls.Modes[slot]));
            h.Add(unchecked((uint)_world.Controls.Data[slot]));
            if (_world.Inventory.Members[slot] is { } pm)
            {
                foreach (var item in pm.Items)
                {
                    h.Add((uint)item.Id);
                    h.Add(unchecked((uint)item.Charges));
                }
            }
        }
    }

    // the hash's part of the body's inertia, the camera, the clock and the published frame values
    private void HashBodyAndView(ref Fnv1a64 h)
    {
        var inertia = _world.Body;
        h.Add((uint)inertia.Forward);
        h.Add((uint)inertia.Back);
        h.Add((uint)inertia.Left);
        h.Add((uint)inertia.Right);
        h.Add((uint)inertia.Bob);
        h.Add((uint)inertia.BodyMs);
        h.Add((uint)inertia.BobMs);
        Add(ref h, _world.Camera.Position);
        Add(ref h, _world.Camera.Angles);
        h.Add(_world.Simulation.Clock.Seconds);
        h.Add(_world.Simulation.Clock.Hhmm);
        h.Add(unchecked((uint)_world.Published.WavePhase));
        h.Add(unchecked((uint)_world.Published.CameraArea));
        h.Add(_world.Published.Underwater ? 1u : 0u);
    }

    // the hash's part of the events: the spoke's world states, the queue, the held creatures, every door's place and angle
    private void HashEvents(ref Fnv1a64 h)
    {
        if (_world.Events is { } events)
        {
            // the event state: the spoke's world states, the queue, the held creatures, every door's place and angle
            var w = events.World;
            for (var n = 0; n < Core.Events.WorldStates.PerSpoke; n++)
            {
                h.Add((uint)w.States[n]);
            }
            h.Add(unchecked((uint)w.Queue.Head));
            h.Add((uint)w.Holds.Count);
            foreach (var bsp in events.Doors.OrderBy(d => d.Key).Select(d => d.Value))
            {
                foreach (var e in bsp.Entities)
                {
                    h.Add(e.Angle);
                }
                foreach (var m in bsp.Models)
                {
                    Add(ref h, m.Origin);
                }
            }
        }
    }

    private static void Add(ref Fnv1a64 h, Vec3 v)
    {
        h.Add(v.X);
        h.Add(v.Y);
        h.Add(v.Z);
    }
}
