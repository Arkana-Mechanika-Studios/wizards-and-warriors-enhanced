using WW.Core;
using WW.Core.Camera;
using WW.Core.Particles;
using WW.Core.Physics;
using WW.Core.SpellAnimation;
using WW.Core.PartyMovement;
using WW.Core.Composition;
using WW.Core.World;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: the members' bodies in the scene dressed as their sheets dress them (MemberDress): the model, the hair and eye groups, the items hung on them
public sealed unsafe partial class WalkScene
{
    // the eye groups (5 to 8), which the member's blink sets on its body (TwiddleEyes_)
    private const uint EyeGroups = 0x1E0;

    private readonly Dictionary<int, (int Key, Screens.MemberLook Look, int ModelId)> _looks = [];
    private readonly Dictionary<string, int> _hungModelIds = new(StringComparer.OrdinalIgnoreCase);

    // a member's look, made again only when what it wears or how it looks changes; its dressed model named in the scene's models when first met
    // orig: SetPCCostume_ (monster.c): as the costume dresses the member's body (C# MemberDress and MemberCostume)
    // presentation: the world's state is not changed
    private (Screens.MemberLook Look, int ModelId)? Look(int slot)
    {
        if (_world.Inventory.Members[slot] is not { } member)
        {
            return null;
        }
        var key = HashCode.Combine(member.ModelPicture, member.Likeness, member.LikenessMark, member.HeadItemFlags, member.WisdomTest, member.Ready[0], member.Race, member.Sex);
        for (var i = WornFirst; i < WornEnd; i++)
        {
            key = HashCode.Combine(key, member.Items[i].Id, member.Items[i].Flags);
        }
        if (!_looks.TryGetValue(slot, out var known) || known.Key != key)
        {
            if (_dress(member, _world.Inventory.Kinds) is not { } look)
            {
                _looks.Remove(slot);
                return null;
            }
            known = _looks[slot] = (key, look, NameOf(look.Model));
            foreach (var hung in look.Hung)
            {
                _hungModelIds[hung.Model] = NameOf(hung.Model);
            }
        }
        return (known.Look, known.ModelId);
    }

    private static readonly SceneMatrix Unturned = new(1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f);

    // the members' dressed models named up front, as the items' are: a new scene of the same save names them alike
    private void NameTheLooks()
    {
        for (var slot = 0; slot < _partyCount; slot++)
        {
            Look(slot);
        }
    }

    // the worn slots the costume reads (60 to 77)
    private const int WornFirst = 60, WornEnd = 78;

    // a model's id in the scene's models, named on first use (the renderers read the same list, so a model named while the walk runs is drawn)
    private int NameOf(string name)
    {
        var at = _names.IndexOf(name);
        if (at < 0)
        {
            at = _names.Count;
            _names.Add(name);
        }
        return at;
    }

    // the items the member's look hangs on its body (the helmet with its fit), at the places its body does not hold an object of the world's at; each with the
    // id the body's hung objects take (the parent's id times the parts, plus its place)
    // orig: LoadAttachItemObject_ (scenload.c), Attachment_Draw_ and Attachment_DrawModified_ (model.c)
    private int Worn(int count, int slot, WorldObject body, (Screens.MemberLook Look, int ModelId)? look)
    {
        if (look is not { } l)
        {
            return count;
        }
        foreach (var hung in l.Look.Hung)
        {
            if (hung.Place >= HungPartsPerBody || count >= _objects.Length || (hung.Place < body.Parts.Length && body.Parts[hung.Place] is not null))
            {
                continue;
            }
            var model = _hungModelIds[hung.Model];
            _objects[count++] = new SceneObject(new SceneObjectId(_hungIdBase + (slot * HungPartsPerBody) + hung.Place), SceneObjectKind.Item, model, Vec3(body.Position),
                Unturned, 0, 0, body.Visible != 0, FullLight, 0, new SceneObjectId(slot), hung.Place, Fit: hung.Fit);
        }
        return count;
    }
}
