using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// A measuring writer for multiplayer round R0: a frame as the host would send it, as plain bytes in
/// sections (the scene's arrays as their structs lie in memory, the screen's elements and texts, the town's party, the sounds, the world overlay's texts and
/// elements), raw, compressed, and as a change against the frame before. Not the R2 codec: it only counts.
/// </summary>
// new: no original counterpart; the frame's size measured for the host-runs-the-game model
internal sealed class FrameBytes
{
    /// <summary>The sections of one frame, by name, each its bytes; the order is the frame's.</summary>
    public List<(string Name, byte[] Bytes)> Sections { get; } = [];

    /// <summary>The bytes sent once per level, not per frame (the water's map), by name; counted apart.</summary>
    public List<(string Name, int Bytes)> PerLevel { get; } = [];

    /// <summary>The pictures the overlay carries as images (a map's, a model's), counted apart: a client would cache them by a hash.</summary>
    public int Images { get; private set; }

    /// <summary>The whole frame's bytes.</summary>
    public int Raw => Sections.Sum(s => s.Bytes.Length);

    /// <summary>A frame's sections, written from its output and the world's overlay (null on a screen without one).</summary>
    public static FrameBytes Of(in FrameOutput frame, WalkOverlay? overlay)
    {
        var bytes = new FrameBytes();
        var head = new BinaryWriter(new MemoryStream());
        head.Write(frame.FrameNumber);
        head.Write(frame.StateHash);
        head.Write(frame.CursorShape);
        head.Write(frame.Ended);
        var scene = frame.Scene;
        head.Write(scene.TimeMs);
        head.Write(scene.Spoke);
        head.Write(scene.InteriorBspId);
        head.Write(scene.PartyCount);
        var (camera, atmosphere) = (scene.Camera, scene.Atmosphere);
        head.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<SceneCamera>(in camera)));
        head.Write(MemoryMarshal.AsBytes(new ReadOnlySpan<SceneAtmosphere>(in atmosphere)));
        head.Write(frame.Music.Track);
        head.Write((byte)frame.Music.Action);
        bytes.Add("head", ((MemoryStream)head.BaseStream).ToArray());
        bytes.Add("objects", Struct(scene.ObjectSpan));
        bytes.Add("far objects", Struct(scene.FarObjectSpan));
        bytes.Add("placements", Struct(scene.PlacementSpan));
        bytes.Add("moved models", Struct(scene.ModelSpan));
        bytes.Add("sprites", Struct(scene.SpriteSpan));
        bytes.Add("plasma bitmaps", Struct(scene.BitmapSpan));
        bytes.Add("lights", Struct(scene.LightSpan));
        bytes.Add("shadows", [.. Struct(scene.ShadowSpan), .. Struct(scene.ShadowVertexSpan)]);
        if (scene.Water.Width > 0)
        {
            bytes.PerLevel.Add(("water map", Struct(scene.Water.TileSpan).Length + Struct(scene.Water.WaveSpan).Length));
        }
        bytes.Add("screen", Screen(frame.Screen));
        bytes.Add("town party", Party(frame.Party));
        bytes.Add("sounds", Sounds(frame.Sounds));
        if (overlay is not null)
        {
            bytes.Add("overlay", bytes.Overlay(overlay));
        }
        return bytes;
    }

    private void Add(string name, byte[] section) => Sections.Add((name, section));

    private static byte[] Struct<T>(ReadOnlySpan<T> span) where T : struct => MemoryMarshal.AsBytes(span).ToArray();

    private static byte[] Screen(in ScreenFrame screen)
    {
        var w = new BinaryWriter(new MemoryStream(), Encoding.UTF8);
        w.Write((byte)screen.Kind);
        w.Write(screen.PictureSet);
        w.Write(screen.Picture);
        w.Write(screen.WideColumns);
        w.Write(Struct(screen.ElementSpan));
        foreach (ref readonly var e in screen.ElementSpan)
        {
            w.Write(screen.TextOf(e).ToString());
        }
        return ((MemoryStream)w.BaseStream).ToArray();
    }

    private static byte[] Party(in ScreenParty party)
    {
        var w = new BinaryWriter(new MemoryStream(), Encoding.UTF8);
        w.Write(Struct(party.MemberSpan));
        foreach (ref readonly var m in party.MemberSpan)
        {
            w.Write(party.NameOf(m).ToString());
        }
        return ((MemoryStream)w.BaseStream).ToArray();
    }

    private static byte[] Sounds(in SoundFrame sounds)
    {
        var w = new BinaryWriter(new MemoryStream(), Encoding.UTF8);
        w.Write(Struct(sounds.RequestSpan));
        foreach (ref readonly var r in sounds.RequestSpan)
        {
            w.Write(sounds.PathOf(r).ToString());
        }
        return ((MemoryStream)w.BaseStream).ToArray();
    }

    // the overlay's texts, elements and panel values; its images and models by name only (their pixels counted in Images)
    private byte[] Overlay(WalkOverlay overlay)
    {
        var w = new BinaryWriter(new MemoryStream(), Encoding.UTF8);
        w.Write(overlay.Pointer);
        w.Write(overlay.DialogWindow);
        foreach (var line in overlay.Lines)
        {
            w.Write(line);
        }
        foreach (var part in overlay.LineParts.Concat(overlay.Messages).SelectMany(p => p))
        {
            w.Write(part.Colour);
            w.Write(part.Text);
        }
        foreach (var answer in overlay.Answers ?? [])
        {
            w.Write(answer);
        }
        foreach (var e in overlay.Interface)
        {
            w.Write((short)e.Left);
            w.Write((short)e.Top);
            w.Write((short)e.Right);
            w.Write((short)e.Bottom);
            w.Write(e.Text);
            w.Write(e.Pressed);
            w.Write(e.Command);
            w.Write(e.Argument);
            w.Write(e.Kind);
            w.Write(e.Selected);
            w.Write(e.Variant);
        }
        Values(w, overlay.Values);
        foreach (var m in overlay.Members)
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
            w.Write(m.SecondBarSchool ?? "");
            w.Write(m.DeadPortrait);
            w.Write(m.Slot);
            w.Write(m.Column);
            Values(w, m.Values);
        }
        return ((MemoryStream)w.BaseStream).ToArray();
    }

    private void Values(BinaryWriter w, PanelValues values)
    {
        foreach (var (name, text) in values.Texts)
        {
            w.Write(name);
            w.Write(text);
        }
        foreach (var (name, pictures) in values.Pictures)
        {
            w.Write(name);
            foreach (var p in pictures)
            {
                w.Write(p.Set);
                w.Write(p.Number);
            }
        }
        foreach (var (name, image) in values.Images)
        {
            w.Write(name);
            w.Write(0UL);                   // a content hash in place of the pixels
            Images += image.Rgba.Length;
        }
        foreach (var (name, _) in values.Models)
        {
            w.Write(name);
        }
    }

    /// <summary>The whole frame compressed (Brotli, quality 4, window 22: a fast setting a host could run each frame).</summary>
    public int Compressed() => Brotli(Sections.SelectMany(s => s.Bytes).ToArray());

    /// <summary>
    /// The frame as a change against <paramref name="before"/>, compressed: each section's records that differ from the record at the same place before
    /// (a bit per record, then the changed records); a section of mixed parts as its bytes XOR the bytes before; a section of another length sent whole.
    /// <paramref name="changed"/> gets each section's changed bytes before compression.
    /// </summary>
    public int ChangeCompressed(FrameBytes before, IDictionary<string, int> changed)
    {
        var change = new MemoryStream();
        for (var s = 0; s < Sections.Count; s++)
        {
            var (name, now) = Sections[s];
            var then = s < before.Sections.Count && before.Sections[s].Name == name ? before.Sections[s].Bytes : [];
            var record = RecordSize(name);
            if (then.Length != now.Length)
            {
                change.WriteByte(1);
                change.Write(BitConverter.GetBytes(now.Length));
                change.Write(now);
                changed[name] = changed.TryGetValue(name, out var whole) ? whole + now.Length : now.Length;
                continue;
            }
            if (record == 0)
            {
                change.WriteByte(2);
                var differ = 0;
                for (var i = 0; i < now.Length; i++)
                {
                    change.WriteByte((byte)(now[i] ^ then[i]));
                    differ += now[i] != then[i] ? 1 : 0;
                }
                changed[name] = changed.TryGetValue(name, out var mixed) ? mixed + differ : differ;
                continue;
            }
            change.WriteByte(0);
            var records = now.Length / record;
            var mask = new byte[(records + 7) / 8];
            var recordsChanged = new MemoryStream();
            for (var r = 0; r < records; r++)
            {
                if (!now.AsSpan(r * record, record).SequenceEqual(then.AsSpan(r * record, record)))
                {
                    mask[r / 8] |= (byte)(1 << (r % 8));
                    recordsChanged.Write(now, r * record, record);
                }
            }
            change.Write(mask);
            change.Write(recordsChanged.ToArray());
            changed[name] = (changed.TryGetValue(name, out var some) ? some : 0) + (int)recordsChanged.Length;
        }
        return Brotli(change.ToArray());
    }

    // the record size of a section that is an array of one struct (a change is a list of changed records), 0 for a section of mixed parts
    private static int RecordSize(string section) => section switch
    {
        "objects" or "far objects" => Marshal.SizeOf<SceneObject>(),
        "placements" => Marshal.SizeOf<SceneBspPlacement>(),
        "moved models" => Marshal.SizeOf<SceneBspModel>(),
        "sprites" => Marshal.SizeOf<SceneSprite>(),
        "plasma bitmaps" => Marshal.SizeOf<SceneBitmap>(),
        "lights" => Marshal.SizeOf<SceneLight>(),
        _ => 0,
    };

    private static int Brotli(byte[] bytes)
    {
        var output = new byte[BrotliEncoder.GetMaxCompressedLength(bytes.Length)];
        return BrotliEncoder.TryCompress(bytes, output, out var written, quality: 4, window: 22) ? written : bytes.Length;
    }
}
