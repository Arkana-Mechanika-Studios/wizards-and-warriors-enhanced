// new: the program's icon files, made from the artist's picture (the user's own art, 2026-12-07; rewrite/packaging/icon/); run as a .NET 10 file-based program:
//     dotnet run packaging/MakeIcons.cs -- <source.png> <out folder>
// <source.png> is a square RGBA picture with transparent corners (the original 1254 px art, or the 512 px copy kept in icon/); the folder gets
//     WizardsAndWarriorsEnhanced.ico         16, 24, 32, 48, 64, 128 and 256 px (the 256 px entry PNG-compressed, the others plain 32-bit bitmaps)
//     WizardsAndWarriorsEnhanced.png         256 px: the Linux package's icon, and the picture the SDL windows show (embedded in WW.Host.Sdl)
//     WizardsAndWarriorsEnhanced-512.png     512 px: the copy of the art kept in the repository
// Every size is scaled from the source by ffmpeg (set WW_FFMPEG to its path, else "ffmpeg" from PATH) with a Lanczos filter, in premultiplied alpha so the
// edge of the medallion does not pick up a dark fringe from the transparent pixels. Exit 0: written; 1: ffmpeg failed; 2: usage.
using System.Diagnostics;

if (args.Length != 2)
{
    Console.Error.WriteLine("usage: MakeIcons.cs <source.png> <out folder>");
    return 2;
}
var source = Path.GetFullPath(args[0]);
var folder = Path.GetFullPath(args[1]);
var ffmpeg = Environment.GetEnvironmentVariable("WW_FFMPEG") is { Length: > 0 } given ? given : "ffmpeg";
Directory.CreateDirectory(folder);

var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
var entries = new List<(int Size, byte[] Data)>();
foreach (var size in sizes)
{
    // the 256 px entry is a PNG, the smaller ones raw RGBA turned into bitmaps below
    entries.Add((size, size == 256 ? Scale(size, "png") : Scale(size, "rawvideo")));
}
File.WriteAllBytes(Path.Combine(folder, "WizardsAndWarriorsEnhanced.png"), entries[^1].Data);
File.WriteAllBytes(Path.Combine(folder, "WizardsAndWarriorsEnhanced-512.png"), Scale(512, "png"));
File.WriteAllBytes(Path.Combine(folder, "WizardsAndWarriorsEnhanced.ico"), Ico(entries));
Console.WriteLine($"wrote the icon files to {folder}");
return 0;

// the source scaled to size x size by ffmpeg: a PNG file, or raw RGBA bytes
byte[] Scale(int size, string format)
{
    var filter = $"format=gbrap,premultiply=inplace=1,scale={size}:{size}:flags=lanczos+accurate_rnd+full_chroma_int,unpremultiply=inplace=1,format=rgba";
    var start = new ProcessStartInfo(ffmpeg) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
    foreach (var a in new[] { "-v", "error", "-i", source, "-vf", filter, "-frames:v", "1", "-pix_fmt", "rgba", "-f", format == "png" ? "image2" : "rawvideo", "-c:v", format == "png" ? "png" : "rawvideo", "-" })
    {
        start.ArgumentList.Add(a);
    }
    using var process = Process.Start(start) ?? throw new InvalidOperationException("cannot start " + ffmpeg);
    var errors = process.StandardError.ReadToEndAsync();
    using var memory = new MemoryStream();
    process.StandardOutput.BaseStream.CopyTo(memory);
    process.WaitForExit();
    if (process.ExitCode != 0 || memory.Length == 0)
    {
        Console.Error.WriteLine($"ffmpeg failed for {size} px: {errors.Result}");
        Environment.Exit(1);
    }
    return memory.ToArray();
}

// the .ico file: header, one directory entry per picture, then the pictures
byte[] Ico(List<(int Size, byte[] Data)> pictures)
{
    var images = pictures.Select(p => p.Size == 256 ? p.Data : Bitmap(p.Size, p.Data)).ToList();
    using var output = new MemoryStream();
    using var w = new BinaryWriter(output);
    w.Write((ushort)0);
    w.Write((ushort)1);
    w.Write((ushort)pictures.Count);
    var offset = 6 + 16 * pictures.Count;
    for (var i = 0; i < pictures.Count; i++)
    {
        var size = pictures[i].Size;
        w.Write((byte)(size == 256 ? 0 : size));
        w.Write((byte)(size == 256 ? 0 : size));
        w.Write((byte)0);
        w.Write((byte)0);
        w.Write((ushort)1);
        w.Write((ushort)32);
        w.Write(images[i].Length);
        w.Write(offset);
        offset += images[i].Length;
    }
    foreach (var image in images)
    {
        w.Write(image);
    }
    return output.ToArray();
}

// a 32-bit bitmap for an icon entry: BITMAPINFOHEADER (the height counts the colour rows and the mask's), BGRA rows bottom-up, then the all-zero AND mask
byte[] Bitmap(int size, byte[] rgba)
{
    using var output = new MemoryStream();
    using var w = new BinaryWriter(output);
    w.Write(40);
    w.Write(size);
    w.Write(size * 2);
    w.Write((ushort)1);
    w.Write((ushort)32);
    w.Write(0);
    w.Write(size * size * 4);
    w.Write(0);
    w.Write(0);
    w.Write(0);
    w.Write(0);
    for (var y = size - 1; y >= 0; y--)
    {
        for (var x = 0; x < size; x++)
        {
            var p = (y * size + x) * 4;
            w.Write(rgba[p + 2]);
            w.Write(rgba[p + 1]);
            w.Write(rgba[p]);
            w.Write(rgba[p + 3]);
        }
    }
    w.Write(new byte[((size + 31) / 32 * 4) * size]);
    return output.ToArray();
}
