# Builds NetPulse's icon and logo mark from the project logo (Logo.png at the repository root).
# The build runs this whenever Logo.png or this script changes, so replacing the logo is all it
# takes to rebrand. It writes two files to -OutDir:
#   Mark.png      the pin from the logo on a transparent background, 256 x 256 (used in the app)
#   NetPulse.ico  the same mark at the sizes Windows uses for the exe, taskbar and Explorer
#
# The logo is a mark on a solid background with the wordmark underneath. The mark is found as
# the first block of rows from the top that isn't plain background, then cut out by dropping
# every pixel that matches the background colour.
param(
    [Parameter(Mandatory = $true)][string]$Logo,
    [Parameter(Mandatory = $true)][string]$OutDir
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class NetPulseBrandAssets
{
    private const int Tolerance = 36;   // summed RGB difference that still counts as background

    public static void Make(string logoPath, string outDir)
    {
        Directory.CreateDirectory(outDir);
        using (var logo = LoadArgb(logoPath))
        using (var mark = CutOutMark(logo))
        {
            var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            var images = new List<byte[]>();
            foreach (int size in sizes)
            {
                using (var scaled = Scale(mark, size))
                using (var stream = new MemoryStream())
                {
                    scaled.Save(stream, ImageFormat.Png);
                    images.Add(stream.ToArray());
                    if (size == 256)
                    {
                        File.WriteAllBytes(Path.Combine(outDir, "Mark.png"), stream.ToArray());
                    }
                }
            }
            WriteIcon(Path.Combine(outDir, "NetPulse.ico"), sizes, images);
        }
    }

    private static Bitmap LoadArgb(string path)
    {
        using (var original = new Bitmap(path))
        {
            var copy = new Bitmap(original.Width, original.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(copy))
            {
                g.DrawImage(original, 0, 0, original.Width, original.Height);
            }
            return copy;
        }
    }

    private static int[] Pixels(Bitmap bitmap)
    {
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var pixels = new int[bitmap.Width * bitmap.Height];
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            return pixels;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    private static bool IsBackground(int argb, int bg)
    {
        int dr = Math.Abs(((argb >> 16) & 255) - ((bg >> 16) & 255));
        int dg = Math.Abs(((argb >> 8) & 255) - ((bg >> 8) & 255));
        int db = Math.Abs((argb & 255) - (bg & 255));
        return dr + dg + db <= Tolerance;
    }

    private static Bitmap CutOutMark(Bitmap logo)
    {
        int w = logo.Width, h = logo.Height;
        int[] px = Pixels(logo);
        int bg = px[0];

        // Rows that contain anything but background.
        var busy = new bool[h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!IsBackground(px[y * w + x], bg)) { busy[y] = true; break; }
            }
        }
        int top = Array.IndexOf(busy, true);
        if (top < 0) throw new InvalidOperationException("The logo is blank.");
        int bottom = top;
        while (bottom + 1 < h && busy[bottom + 1]) bottom++;

        int left = w, right = -1;
        for (int y = top; y <= bottom; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (!IsBackground(px[y * w + x], bg))
                {
                    if (x < left) left = x;
                    if (x > right) right = x;
                }
            }
        }

        // A square around the mark with a little breathing room, background made transparent.
        int side = (int)(Math.Max(right - left + 1, bottom - top + 1) * 1.04);
        int ox = (left + right + 1) / 2 - side / 2;
        int oy = (top + bottom + 1) / 2 - side / 2;
        var cut = new int[side * side];
        for (int y = 0; y < side; y++)
        {
            for (int x = 0; x < side; x++)
            {
                int sx = ox + x, sy = oy + y;
                if (sx < 0 || sy < 0 || sx >= w || sy >= h) continue;
                int p = px[sy * w + sx];
                if (!IsBackground(p, bg)) cut[y * side + x] = p | unchecked((int)0xFF000000);
            }
        }
        var mark = new Bitmap(side, side, PixelFormat.Format32bppArgb);
        var data = mark.LockBits(new Rectangle(0, 0, side, side), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        Marshal.Copy(cut, 0, data.Scan0, cut.Length);
        mark.UnlockBits(data);
        return mark;
    }

    // Downscales in halving steps, so small sizes stay smooth instead of aliased.
    private static Bitmap Scale(Bitmap source, int size)
    {
        Bitmap current = source;
        bool owned = false;
        while (current.Width / 2 >= size * 2)
        {
            var half = Resize(current, current.Width / 2);
            if (owned) current.Dispose();
            current = half;
            owned = true;
        }
        var result = Resize(current, size);
        if (owned) current.Dispose();
        return result;
    }

    private static Bitmap Resize(Bitmap source, int size)
    {
        var result = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(result))
        using (var attributes = new ImageAttributes())
        {
            g.Clear(Color.Transparent);
            g.CompositingMode = CompositingMode.SourceOver;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.SmoothingMode = SmoothingMode.HighQuality;
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(source, new Rectangle(0, 0, size, size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
        }
        return result;
    }

    // An .ico holding one PNG image per size (supported by every Windows since Vista).
    private static void WriteIcon(string path, int[] sizes, List<byte[]> images)
    {
        using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                writer.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(images[i].Length);
                writer.Write(offset);
                offset += images[i].Length;
            }
            foreach (var image in images)
            {
                writer.Write(image);
            }
        }
    }
}
'@
[NetPulseBrandAssets]::Make((Resolve-Path $Logo).Path, [System.IO.Path]::GetFullPath($OutDir))
