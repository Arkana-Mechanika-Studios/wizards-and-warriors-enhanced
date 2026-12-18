using WW.Core;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: the scene's objects hung on bodies (an item in the hand, a stuck arrow, a ship's wheel), drawn with their parents
public sealed unsafe partial class WalkScene
{
    // what hangs on a drawn body's attach points (an item in the hand, a stuck arrow), with its kind's model, which the renderer draws at the point of the
    // parent's frame; drawn right after the parent, which the renderer needs placed first; shown only while the parent is (an arrow stuck in the hidden camera
    // man, or in any member of the party walking behind it, is not drawn: the view would carry it on the pointer's turns)
    // orig: Attachment_Draw_ (model.c); the parent's draw draws its attached objects; new: the scene names the parent and the point instead
    // orig: Model_Draw_ (model.c); as the original behaves: a body whose visible byte (+0x7D) is 0 is not drawn, nor its attachments
    private int Hung(int count, SceneObjectId parent, WW.Core.Physics.WorldObject body)
    {
        if (body.Attachments is null)
        {
            return count;
        }
        for (var part = 0; part < body.Parts.Length && part < HungPartsPerBody && count < _objects.Length; part++)
        {
            if (body.Parts[part] is not { } child || HungModel(child) is not (>= 0 and var model))
            {
                continue;
            }
            _hung.Add(child);
            _hungTags[_hungIdBase + (parent.Value * HungPartsPerBody) + part] = child.ObjectTag;
            // a helmet whose record the body keeps is fitted to the head (Attachment_DrawModified_); the rest sit at their places
            var fit = part == CreatureAttachments.HeadPlace && body.HelmData is { } helm ? _helmFit(helm.Model, helm.Helm) : SceneFit.None;
            _objects[count++] = new SceneObject(new SceneObjectId(_hungIdBase + parent.Value * HungPartsPerBody + part), SceneObjectKind.Item, model, Vec3(child.Position),
                Matrix(child.Orientation), 0, 0, parent.Value < _partyCount ? Shown(parent.Value, body) : Seen(body), body.Light, 0, parent, part, Fit: fit);
        }
        return count;
    }

    // a hung object's model id: a ship's wheel is its own item model (tagged as the ship's part), the rest their item kind's
    // orig: LoadShipWheelAttachObject_ (scenload.c): the wheel's object of item model 140; LoadAttachItemObject_: the kind's
    private int HungModel(WorldObject child) => (child.ObjectTag & ~ObjectRef.IndexMask) == ObjectRef.ShipPartTag
        ? ItemModelId(CreatureAttachments.WheelModel) : ItemModel(_world.ItemObjects.KindOf(child));
}
