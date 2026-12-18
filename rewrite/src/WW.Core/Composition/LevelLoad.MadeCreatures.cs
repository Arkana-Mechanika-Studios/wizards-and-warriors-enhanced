using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

// new: LevelLoad's creatures that enter by MonsterEntry_: made while the level runs (a summoning, an encounter, the fauna), and a level never visited's own
public sealed partial class LevelLoad
{
    private const byte MayWait = 0x08;          // the template's byte +0x132, bit 8: it may wait under ground
    private const int DeadCause = 0x1A;         // MonsterEntry_'s Anim_DeadDown_ cause

    private readonly SortedSet<int> _made = [];

    /// <summary>The creatures made while the level runs (summoned, an encounter's, the fauna's), by slot; the scene draws them.</summary>
    public IReadOnlySet<int> MadeCreatures => _made;

    /// <summary>A summon, encounter or animal took this slot. A multiplayer scene may still show its previous occupant.</summary>
    public Action<int>? CreatureMade { get; set; }

    /// <summary>A fade's start (<c>Monster_SetFade_</c>: the creature, direction, level, last level, milliseconds a step); the world's creature turn sets it.</summary>
    public Action<int, int, int, int, int>? Fade { get; set; }

    /// <summary>
    /// A creature of a kind is made at a place, turned, after a target, with the maker's flags (a summoning, an encounter, the fauna): in the slot given, or a new one
    /// after the last (-1). Its slot, or -1 when the kind has no template. A buried creature is held by the events' <paramref name="holds"/> (none without
    /// events); a made NPC joins the <paramref name="npcs"/>.
    /// </summary>
    // orig: CreateMonsterObject_, RECreateMonsterObject_ (scenload.c); MonsterEntry_ (CreatureEntrance), then Monster_SetTarget_
    public int MakeCreature(int slot, int kind, Vec3 at, Vec3 angles, int target, int flags, HoldTriggers? holds, WalkNpcTalk? npcs)
    {
        slot = slot >= CreatureTable.PartySlots ? slot : _roster.Count;
        if (!Enter(slot, kind, at, angles, flags, holds, npcs))
        {
            return -1;
        }
        decisions.SetTarget(slot, target, 1);
        _made.Add(slot);
        CreatureMade?.Invoke(slot);
        return slot;
    }

    /// <summary>
    /// The creatures and the props' and items' texture draws of a level never visited, in its object lists' order: each object's draws, each creature's entry
    /// (no target is set). Run once, as soon as the world's events and NPCs exist (a creature's hold trigger and an NPC's set-up are theirs).
    /// </summary>
    // orig: LoadBspObjects_, LoadTerrainObjects_ (scenload.c); their loop: LoadPropObject_'s and LoadItemObject_'s SetPropAnt_, MonsterEntry_
    public void EnterTheListsCreatures(HoldTriggers? holds, WalkNpcTalk? npcs)
    {
        foreach (var e in start.FreshEntries ?? [])
        {
            PropPhases.Drawn(LevelLoadDraws.PropTextures(e.TextureFrames, _random));
            if (e.Creature is { } m)
            {
                Enter(m.Slot, m.Kind, m.At, m.Angles, m.Flags, holds, npcs);
            }
            foreach (var group in e.Mines)
            {
                PlaceMineGroup(group);
            }
        }
    }

    // a mine group's items, each on a prop drawn among those left (Random_ of their count), set where the prop stands with no turn and no ground rule
    // (LoadItemObject_ with flags 0: it may fall); the prop is taken out of the group
    // orig: MakeMineGrup_ (minegrup.c); as the original behaves: Random_(left), the chain walked r steps, LoadItemObject_(gTerrObjN, item, &pos, &angle, 0),
    // DelPropFromMineGrup_
    private void PlaceMineGroup(StartingMineGroup group)
    {
        var props = group.PropSlots.Select((slot, i) => (Slot: slot, Place: group.PropPlaces[i])).ToList();
        foreach (var (slot, kind, frames) in group.Items)
        {
            var r = _random.Next(props.Count);
            var (prop, listed) = props[r];
            var at = _world.TerrainObjects.TryGetValue(prop, out var body) ? body.Position : listed;
            objects.CreateIn(slot, kind, at, default, flies: false, mode: 0);
            PropPhases.Drawn(LevelLoadDraws.PropTextures(frames, _random));
            props.RemoveAt(r);
        }
    }

    // MonsterEntry_ in a slot over the load's parts; false when the kind has no template
    private bool Enter(int slot, int kind, Vec3 at, Vec3 angles, int flags, HoldTriggers? holds, WalkNpcTalk? npcs)
    {
        if (start.Summoned(kind) is not { Template: { } template } s)
        {
            return false;
        }
        var entrance = new CreatureEntrance(_roster, new EntranceSeams(this, s, template, holds, npcs)) { ActiveNpcs = npcs?.Active.Count ?? 0 };
        entrance.Enter(slot, kind, at, angles, flags, start.Spoke);
        _roster.Count = slot >= _roster.Count ? slot + 1 : _roster.Count;
        return true;
    }

    // the load's parts the entrance's seams reach
    private CreatureEntry Entry => entry;
    private WorldMover Mover => mover;
    private IAnimationSets Animations => animations;
    private bool OwnsTheWorld => ownsTheWorld;

    // MonsterEntry_'s callees over the load: the old body put away and the record cleared, the template's facts (MonRec_Load_, LoadMonsterGFX_), the set-up's
    // rules (CreatureEntry), the ground, the body's filing; a buried creature's hold, the animations, the fade, the NPCs
    // orig: MonsterEntry_ (monster.c); its callees, in CreatureEntrance's order
    private sealed class EntranceSeams(LevelLoad load, StartingCreature s, CreatureTemplate template, HoldTriggers? holds, WalkNpcTalk? npcs) : ICreatureEntranceSeams
    {
        public void Clear(int mon)
        {
            if (load._world.CreatureObjects.TryGetValue(mon, out var old))
            {
                load._world.MonsterTextures.Remove(old);
                load._world.Grid.Remove(old, old.Position);
                old.Visible = 0;
            }
            load.Entry.Clear(mon);
        }

        public void LoadRecord(int mon, int kind) => s.Restore(load._roster[mon]);

        public void LoadBody(int mon, int kind, Vec3 angles) => load.MakeBody(s, mon);

        public void Init(int mon, int kind, Vec3 at, Vec3 angles) => load.Entry.Init(mon, kind, template, at, angles);

        public Vec3 AdjustBase(Vec3 at) => load.Mover.AdjustBase(at, 0f);

        public void File(int mon)
        {
            var c = load._roster[mon];
            load.FileBody(s, mon, (c.Position, c.Angles));
        }

        public void MakeLoot(int mon) => load.Entry.Loot(mon, template);

        // C: SetMonEquipment_'s flags (ebx) are not read by the walk's equipping
        public void Dress(int mon, int flags) => load.Entry.Equip(mon, template, load.Entry.AttachList(template));

        public WorldObject Body(int mon) => load._world.CreatureObjects[mon];

        public bool MayWaitUnderGround(int mon) => (template.SpecialFlags & MayWait) != 0;

        // single play: a world that is not the town's adds the trigger
        public void Hold(int mon, float radius)
        {
            if (load.OwnsTheWorld)
            {
                holds?.Add(mon, radius);
            }
        }

        public int ReadyAnimation(int mon, int cause) => load.Animations.ReadyAnimation(mon, cause);

        public int DeadDownAnimation(int mon) => load.Animations.DeadDownAnimation(mon, DeadCause);

        public void PlayAnimation(int mon, int animation, int next) => load.Animations.PlayAnimation(mon, animation, next, -1, -1);

        public void Fade(int mon, int direction, int level, int target, int period) => load.Fade?.Invoke(mon, direction, level, target, period);

        // a made NPC joins the active NPCs (NpcInitNPC_'s C#)
        public void EnterNpc(int mon) => npcs?.EnterMade(mon);
    }
}
