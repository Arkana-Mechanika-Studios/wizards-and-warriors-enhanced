using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Sound;

namespace WW.Core.Events;

/// <summary>The work of the props' sounds that lies outside the rules: a sound plays at a place, or stops.</summary>
// orig: Audio__WavePlay_Ex_, Audio__WaveStopDup_ (audioc.c)
public interface IPropSoundSeams
{
    /// <summary>Starts sound <paramref name="sound"/> (of the sound list); returns the voice it plays on.</summary>
    /// <param name="sound">The sound's number.</param>
    /// <param name="loop">1: it plays again and again.</param>
    /// <param name="place">What its place is.</param>
    /// <param name="who">The prop's object slot, or an entity's key (bsp * 100,000 + entity).</param>
    /// <param name="at">A prop's: no x, the model's height, the far radius in z; an entity's: its place.</param>
    // orig: Audio__WavePlay_Ex_ (audioc.c): sfxHandle[sound] is its first argument
    int Play(int sound, int loop, SoundPlace place, int who, Vec3 at);

    /// <summary>Stops a voice that sound <paramref name="sound"/> plays on.</summary>
    // orig: Audio__WaveStopDup_ (audioc.c)
    void Stop(int sound, int voice);
}

/// <summary>One looping prop sound: the prop it comes from, the sound, how far it is heard, and whether it plays now.</summary>
// orig: _PropSFXData (events.c): 16-byte entries (object slot +0, sound word +4, playing word +6, radius +8, voice +0xC)
public struct PropSound
{
    /// <summary>The prop's object slot (<c>gTerrObj</c>'s index).</summary>
    public int Object;
    /// <summary>The sound's number.</summary>
    public short Sound;
    /// <summary>1 while it plays.</summary>
    public short Playing;
    /// <summary>The distance within which it is heard.</summary>
    public int Radius;
    /// <summary>The voice it plays on.</summary>
    public int Voice;
}

/// <summary>
/// The props' looping sounds: a table of entries, each started when the listener comes within its radius and stopped when the listener leaves it; an entry
/// whose object is gone is dropped.
/// </summary>
// orig: DoPropSFX_, KillPropSFX_, RemovePropSFX_, SetPropSFX_, DoRadialFog_ (events.c)
public sealed class PropSounds(EventWorld w, EventDeedState moves, IPropSoundSeams seams)
{
    /// <summary>The rules the game plays with: switch PB-creak (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>How many entries the table holds (a full table overwrites its last).</summary>
    public const int Capacity = 0x400;

    /// <summary>The entries; the first <see cref="Count"/> are in use.</summary>
    public PropSound[] Table { get; } = new PropSound[Capacity];

    /// <summary>How many entries are in use (<c>gPropSFXN</c>).</summary>
    // orig: _gPropSFXN (events.c)
    public int Count { get; set; }

    /// <summary>Starts and stops the sounds by the listener's distance; an entry whose object is gone leaves the table. Returns how many entries it went through.</summary>
    // orig: DoPropSFX_ (events.c); C: the length is DeltaVec_'s (a float), the radius an int stored as a float; jae, so false when unordered
    public int Frame(int listener)
    {
        var n = 0;
        if (Count <= 0)
        {
            return n;
        }
        var at = w.Creatures[listener].Position;
        do
        {
            ref var e = ref Table[n];
            if (w.Objects.TerrainObjects.GetValueOrDefault(e.Object) is not { } prop)
            {
                // the original drops the entry with its sound still playing: a looping sound plays on for good. Fixed: it is stopped first
                if (e.Playing != 0 && GameRules.IsOn(RuleSets.RuleSwitches.GonePropSoundStops))
                {
                    seams.Stop(e.Sound, e.Voice);
                }
                Count--;
                for (var j = n; j < Count; j++)
                {
                    Table[j] = Table[j + 1];
                }
                continue;
            }
            float radius = e.Radius;
            if (X87.AboveOrEqual(PartyOrders.Distance(prop.Position, at), radius))
            {
                if (e.Playing != 0)
                {
                    seams.Stop(e.Sound, e.Voice);
                    e.Playing = 0;
                }
            }
            else if (e.Playing != 1)
            {
                e.Voice = seams.Play(e.Sound, 1, SoundPlace.Prop, e.Object, new Vec3(0f, prop.ModelLift, radius));
                e.Playing = 1;
            }
            n++;
        }
        while (n < Count);
        return n;
    }

    /// <summary>Stops every sound that plays and empties the table.</summary>
    // orig: KillPropSFX_ (events.c)
    public void Kill()
    {
        for (var i = 0; i < Count; i++)
        {
            if (Table[i].Playing != 0)
            {
                seams.Stop(Table[i].Sound, Table[i].Voice);
                Table[i].Playing = 0;
            }
        }
        Count = 0;
    }

    /// <summary>Drops the entries that the animation table's entry of the same number names the object of.</summary>
    // orig: RemovePropSFX_ (events.c); sic: the original looks the object up in the props' animation table (PropAnimData), not in its own
    public void Remove(WorldObject? prop)
    {
        for (var i = 0; i < Count;)
        {
            var slot = moves.PropMoves[i]?.ObjectSlot ?? 0;
            if (w.Objects.TerrainObjects.GetValueOrDefault(slot) == prop)
            {
                Count--;
                for (var j = i; j < Count; j++)
                {
                    Table[j] = Table[j + 1];
                }
            }
            else
            {
                i++;
            }
        }
    }

    /// <summary>Adds a sound for a prop, heard within <paramref name="radius"/> (nothing for a radius of 0 or less).</summary>
    // orig: SetPropSFX_ (events.c); DoRadialFog_ (events.c) is a bare ret: nothing to port
    public void Set(int objectSlot, short sound, int radius)
    {
        if (radius > 0)
        {
            Table[Count] = new PropSound { Object = objectSlot, Sound = sound, Radius = radius };
            Count++;
            if (Count >= Capacity)
            {
                Count--;
            }
        }
    }

    /// <summary>The level's events end: every prop sound stops. The buffers the original frees are not the rules' state.</summary>
    // orig: DoneEvents_ (events.c); the frees of its buffers are not the rules' state
    public void Done() => Kill();
}
