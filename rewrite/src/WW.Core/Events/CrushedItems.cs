using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Events;

/// <summary>
/// Level 2's crusher: the item objects of one kind it reaches are removed from the push list and from the world, and a world state records it.
/// </summary>
// orig: CheckCrushItem_, BACheckCrushItem_ (events.c); as the original behaves
public sealed class CrushedItems(EventWorld w, LevelObjects objects, IEventDeedSeams seams)
{
    private const int CrushSound = 4, ByTag = 1, AtPlace = 4, NoObject = -1;

    /// <summary>The item objects of data word <paramref name="data"/> on the push list are taken off it, set <paramref name="state"/> and are removed from the world.</summary>
    // orig: CheckCrushItem_ (events.c); as the original behaves: the list's own links; a removed object's next link is read before it goes
    public void Check(int data, int state, List<WorldObject> list)
    {
        for (var i = 0; i < list.Count;)
        {
            var o = list[i];
            var id = o.Slot;
            if (ObjectRef.Of(unchecked((int)o.ObjectTag)).IsItem && objects.Data[id] == data)
            {
                list.RemoveAt(i);
                w.States[state] = 1;
                seams.SoundAt(CrushSound, ByTag, id, null);
                seams.RemoveObject(id);
            }
            else
            {
                i++;
            }
        }
    }

    /// <summary>
    /// As <see cref="Check"/>, and then every item object of that data word that lies in bound area <paramref name="bound"/> (its box's edges included) goes the
    /// same way, wherever it was.
    /// </summary>
    // orig: BACheckCrushItem_ (events.c); as the original behaves: the objects from slot 0 to gTerrObjN (read again each time), the push list searched for each
    public void Crush(int data, int state, int bound, List<WorldObject> list)
    {
        Check(data, state, list);
        for (var slot = 0; slot < objects.End; slot++)
        {
            if (w.Objects.TerrainObjects.GetValueOrDefault(slot) is not { } o || !ObjectRef.Of(unchecked((int)o.ObjectTag)).IsItem || objects.Data[o.Slot] != data)
            {
                continue;
            }
            var b = w.BoundAreas[bound];
            var p = o.Position;
            if (!(p.X >= b.Min.X) || p.X > b.Max.X || !(p.Y >= b.Min.Y) || p.Y > b.Max.Y || !(p.Z >= b.Min.Z) || p.Z > b.Max.Z)
            {
                continue;
            }
            list.Remove(o);
            w.States[state] = 1;
            seams.SoundAt(CrushSound, AtPlace, NoObject, p);
            seams.RemoveObject(o.Slot);
        }
    }
}
