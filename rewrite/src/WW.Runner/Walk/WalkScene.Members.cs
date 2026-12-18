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
                Unturned, 0, 0, Shown(slot, body), FullLight, 0, new SceneObjectId(slot), hung.Place, Fit: hung.Fit);
        }
        return count;
    }

    // whether a member's body is drawn: as the world has it (single play); in a multiplayer session each player's view hides its own camera man's body and
    // shows the other players' (the original's SetCamMan_ hid it on that player's own machine only)
    // orig: SetCamMan_ (d6spoke.c); new: one world drawn for each player's front in place
    private bool Shown(int slot, WW.Core.Physics.WorldObject body)
    {
        if (_world.FrontInPlace is not { } front)
        {
            return body.Visible != 0;
        }
        return slot != _world.CameraMan && (body.Visible != 0 || _world.Fronts.Any(f => f != front && f.CameraMan == slot))
            && !CameraWithin(_world.Creatures[slot].Position, body);
    }

    // v19b recorded every member at frame zero, even a hidden character in its own camera.
    internal bool V19bScenes { get; set; }

    // the frame a member's body is drawn at: in a session the frame its animation stands at (walking, fighting, hit, dying), as each player's machine of the
    // original drew another player's member at the frame the controller sent it (PCPACK: the graph object's frame, +0x20, with its animation's words); single
    // play's view never shows a member's body and draws it at the model's first frame, as before (its frames' hashes unchanged)
    // orig: NetMsg_ADDPCDATA_, ProcMsgPCPACK_ (network.c); MonsterAnimate_ (monster.c) steps the frame on the controller
    private int MemberFrame(WorldObject body) => V19bScenes || _world.FrontInPlace is null ? 0 : body.Frame;

    // the nearest the renderers draw (ViewTransform.NearPlane; the GPU's view draws from 32)
    private const float NearDistance = 64f;

    // whether a creature's body (not a member's) is drawn: as the world has it; in a session, not when it stands in the camera's way (the safety net below;
    // single play draws as the world has it, its frames' hashes unchanged)
    private bool Seen(WorldObject body) => body.Visible != 0 && (_world.FrontInPlace is null || !CameraWithin(body.Position, body));

    // The camera's safety net (v18i): a body standing at base is not drawn when the camera stands within it (within its radius across, between its feet and
    // twice its lift up, each widened by the nearest distance drawn), or when it stands deep in the camera's own member, whose body the view hides for being
    // too near the camera (SetCamMan_): drawn, it would fill the view from inside (the play test: one player's view filled with another player's face, the
    // two members inside each other). Not a body the camera's member rides or a mount (the camera is on it), nor a turning one (a ship, a raft). In a
    // session only: single play draws every body as the world has it (a creature can come that near a camera there, and its frames' hashes stay the same).
    // new: no original counterpart (the original's members never shared a place: one player's party, one camera)
    private bool CameraWithin(Vec3 at, WorldObject body)
    {
        if (body.HasTurningObject || body.Creature is { DeathState: Core.Creatures.DeathStates.Mount })
        {
            return false;
        }
        var man = _world.Creatures[_world.CameraMan];
        if (man.Riding == new ObjectRef(body.ObjectTag).Index)
        {
            return false;
        }
        var eye = _world.Camera.Position;
        if (Inside(eye, at, body, body.ModelRadius + NearDistance, NearDistance))
        {
            return true;
        }
        return _world.World.CreatureObjects.TryGetValue(_world.CameraMan, out var own) && own != body
            && Inside(man.Position, at, body, (own.ModelRadius + body.ModelRadius) / 2f, 2f * own.ModelLift);
    }

    // a point is within reach of a body standing at base across, and between its feet and twice its lift up, each widened by pad
    private static bool Inside(Vec3 point, Vec3 at, WorldObject body, double reach, double pad)
    {
        var (dx, dz) = ((double)point.X - at.X, (double)point.Z - at.Z);
        return (dx * dx) + (dz * dz) < reach * reach && point.Y >= at.Y - pad && point.Y <= at.Y + (2.0 * body.ModelLift) + pad;
    }
}
