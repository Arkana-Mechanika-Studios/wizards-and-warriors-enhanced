using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Net;

/// <summary>
/// What a host draws beside a frame, on the wire: the world's overlay (<see cref="WalkOverlay"/>: the dialog window, the panels, the interface's elements, the
/// pointer) and a screen's values (<see cref="PanelValues"/>), every field in a fixed order, the dictionaries in their order; the screens' 3D pictures
/// (<see cref="PanelValues.Models"/>) as <see cref="ModelCodec"/> writes them (v17c: a player's town drew none).
/// </summary>
// new: no original counterpart; the original drew these on each player's machine from its own state
public static class OverlayCodec
{
    /// <summary>Writes an overlay.</summary>
    public static void Write(BinaryWriter w, WalkOverlay overlay)
    {
        Strings(w, overlay.Lines);
        w.Write(overlay.Members.Count);
        foreach (var m in overlay.Members)
        {
            Member(w, m);
        }
        w.Write(overlay.Answers is not null);
        if (overlay.Answers is { } answers)
        {
            Strings(w, answers);
        }
        Runs(w, overlay.LineParts);
        Runs(w, overlay.Messages);
        w.Write(overlay.Interface.Count);
        foreach (var e in overlay.Interface)
        {
            w.Write(e.Left);
            w.Write(e.Top);
            w.Write(e.Right);
            w.Write(e.Bottom);
            w.Write(e.Text);
            w.Write(e.Pressed);
            w.Write(e.Command);
            w.Write(e.Argument);
            w.Write(e.Kind);
            w.Write(e.Selected);
            w.Write(e.Variant);
        }
        w.Write(overlay.Pointer);
        Values(w, overlay.Values);
        w.Write(overlay.DialogWindow);
        w.Write((sbyte)overlay.AutomaticTurnFrom);
        w.Write(overlay.CanStrike);
        w.Write(overlay.CanResumeFight);
    }

    /// <summary>Reads an overlay <see cref="Write"/> wrote.</summary>
    public static WalkOverlay Read(BinaryReader r)
    {
        var lines = Strings(r);
        var members = Enumerable.Range(0, r.ReadInt32()).Select(_ => Member(r)).ToArray();
        var answers = r.ReadBoolean() ? Strings(r) : null;
        var parts = Runs(r);
        var messages = Runs(r);
        var elements = Enumerable.Range(0, r.ReadInt32()).Select(_ => new OverlayElement(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadString(), r.ReadBoolean())
        {
            Command = r.ReadString(),
            Argument = r.ReadInt32(),
            Kind = r.ReadString(),
            Selected = r.ReadBoolean(),
            Variant = r.ReadInt32(),
        }).ToArray();
        return new WalkOverlay(lines, members, answers)
        {
            LineParts = parts,
            Messages = messages,
            Interface = elements,
            Pointer = r.ReadString(),
            Values = Values(r),
            DialogWindow = r.ReadInt32(),
            AutomaticTurnFrom = r.ReadSByte(),
            CanStrike = r.ReadBoolean(),
            CanResumeFight = r.ReadBoolean(),
        };
    }

    /// <summary>Writes a screen's values.</summary>
    public static void Values(BinaryWriter w, PanelValues values)
    {
        w.Write(values.Texts.Count);
        foreach (var (name, text) in values.Texts)
        {
            w.Write(name);
            w.Write(text);
        }
        w.Write(values.Pictures.Count);
        foreach (var (name, pictures) in values.Pictures)
        {
            w.Write(name);
            w.Write(pictures.Count);
            foreach (var p in pictures)
            {
                w.Write(p.Set);
                w.Write(p.Number);
            }
        }
        w.Write(values.Images.Count);
        foreach (var (name, image) in values.Images)
        {
            w.Write(name);
            Image(w, image);
        }
        ModelCodec.Write(w, values.Models);
    }

    /// <summary>Reads a screen's values <see cref="Values(BinaryWriter, PanelValues)"/> wrote.</summary>
    public static PanelValues Values(BinaryReader r)
    {
        var texts = new Dictionary<string, string>();
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            texts[r.ReadString()] = r.ReadString();
        }
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            var name = r.ReadString();
            pictures[name] = [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => new PanelPicture(r.ReadString(), r.ReadInt32()))];
        }
        var images = new Dictionary<string, TextureImage>();
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            var name = r.ReadString();
            images[name] = Image(r);
        }
        var models = ModelCodec.Read(r);
        return texts.Count + pictures.Count + images.Count + models.Count == 0 ? PanelValues.Empty
            : new PanelValues { Texts = texts, Pictures = pictures, Images = images, Models = models };
    }

    private static void Member(BinaryWriter w, MemberPanel m)
    {
        w.Write(m.Name);
        w.Write(m.HitPoints);
        w.Write(m.MaxHitPoints);
        w.Write(m.FightMode);
        w.Write(m.Steered);
        w.Write(m.ReadiedItem);
        w.Write(m.Portrait);
        w.Write(m.Mana);
        w.Write(m.MaxMana);
        w.Write(m.SecondBar);
        w.Write(m.SecondBarMost);
        w.Write(m.SecondBarSchool is not null);
        w.Write(m.SecondBarSchool ?? "");
        w.Write(m.DeadPortrait);
        w.Write(m.Slot);
        w.Write(m.Column);
        Values(w, m.Values);
    }

    private static MemberPanel Member(BinaryReader r)
    {
        var panel = new MemberPanel(r.ReadString(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean(), r.ReadBoolean(), r.ReadString())
        {
            Portrait = r.ReadInt32(),
            Mana = r.ReadInt32(),
            MaxMana = r.ReadInt32(),
            SecondBar = r.ReadInt32(),
            SecondBarMost = r.ReadInt32(),
        };
        var school = r.ReadBoolean();
        var name = r.ReadString();
        return panel with
        {
            SecondBarSchool = school ? name : null,
            DeadPortrait = r.ReadInt32(),
            Slot = r.ReadInt32(),
            Column = r.ReadBoolean(),
            Values = Values(r),
        };
    }

    private static void Image(BinaryWriter w, TextureImage image)
    {
        w.Write(image.Width);
        w.Write(image.Height);
        w.Write(image.Rgba.Length);
        w.Write(image.Rgba);
        w.Write(image.Detail is not null);
        if (image.Detail is { } detail)
        {
            Image(w, detail);
        }
    }

    private static TextureImage Image(BinaryReader r)
    {
        var (width, height) = (r.ReadInt32(), r.ReadInt32());
        var image = new TextureImage(width, height, r.ReadBytes(r.ReadInt32()));
        return r.ReadBoolean() ? image with { Detail = Image(r) } : image;
    }

    private static void Strings(BinaryWriter w, IReadOnlyList<string> list)
    {
        w.Write(list.Count);
        foreach (var s in list)
        {
            w.Write(s);
        }
    }

    private static string[] Strings(BinaryReader r) => [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => r.ReadString())];

    private static void Runs(BinaryWriter w, IReadOnlyList<IReadOnlyList<(byte Colour, string Text)>> runs)
    {
        w.Write(runs.Count);
        foreach (var run in runs)
        {
            w.Write(run.Count);
            foreach (var (colour, text) in run)
            {
                w.Write(colour);
                w.Write(text);
            }
        }
    }

    private static IReadOnlyList<IReadOnlyList<(byte Colour, string Text)>> Runs(BinaryReader r) =>
        [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => (IReadOnlyList<(byte, string)>)[.. Enumerable.Range(0, r.ReadInt32()).Select(_ => (r.ReadByte(), r.ReadString()))])];
}
