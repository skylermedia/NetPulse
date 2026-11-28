using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace NetPulse
{
    // The NetPulse logo mark (the purple pin), made from Logo.png at build time and embedded in
    // the app, plus the window and tray icons drawn from it.
    internal static class Brand
    {
        private static readonly int[] IconSizes = { 16, 20, 24, 32, 40, 48, 64 };
        private static Bitmap? mark;
        private static bool loaded;
        private static Icon? appIcon;

        // The full-size mark (256 × 256, transparent), or null if it couldn't be loaded.
        public static Bitmap? Mark
        {
            get
            {
                if (!loaded)
                {
                    loaded = true;
                    try
                    {
                        using var stream = typeof(Brand).Assembly.GetManifestResourceStream("NetPulse.Mark.png");
                        if (stream != null)
                        {
                            using var image = new Bitmap(stream);
                            mark = new Bitmap(image);
                        }
                    }
                    catch (ArgumentException)
                    {
                        mark = null;
                    }
                }
                return mark;
            }
        }

        // A smooth copy of the mark at the given size. The caller disposes it.
        public static Bitmap? MarkAt(int size) => Mark is { } source ? Scale(source, Math.Max(1, size)) : null;

        // The window icon, with an image for each size Windows asks for, so the title bar and
        // taskbar get a crisp one rather than a shrunk 32-pixel icon.
        public static Icon? AppIcon
        {
            get
            {
                if (appIcon == null && Mark is { } source)
                {
                    using var stream = new MemoryStream();
                    WriteIcon(stream, IconSizes.Select(size => Scale(source, size)).ToList());
                    stream.Position = 0;
                    appIcon = new Icon(stream);
                }
                return appIcon;
            }
        }

        public static void ApplyTo(Form form)
        {
            if (AppIcon is { } icon)
            {
                form.Icon = icon;
            }
        }

        // The tray icon: the mark with a status dot in its corner (no dot when idle).
        public static Bitmap TrayImage(int size, Color? status)
        {
            var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bitmap);
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (var image = MarkAt(size))
            {
                if (image != null)
                {
                    g.DrawImage(image, 0, 0, size, size);
                }
                else
                {
                    using var fallback = new SolidBrush(Theme.Accent);
                    g.FillEllipse(fallback, size * 0.1f, size * 0.1f, size * 0.8f, size * 0.8f);
                }
            }
            if (status is { } color)
            {
                float d = size * 0.5f;
                float x = size - d - 0.5f, y = size - d - 0.5f;
                float ring = Math.Max(1.5f, size / 12f);
                using var outline = new SolidBrush(Theme.Background);
                g.FillEllipse(outline, x - ring, y - ring, d + ring * 2, d + ring * 2);
                using var fill = new SolidBrush(color);
                g.FillEllipse(fill, x, y, d, d);
            }
            return bitmap;
        }

        // Downscales in halving steps, so small sizes stay smooth.
        private static Bitmap Scale(Bitmap source, int size)
        {
            Bitmap current = source;
            bool owned = false;
            while (current.Width / 2 >= size * 2)
            {
                var half = Resize(current, current.Width / 2);
                if (owned)
                {
                    current.Dispose();
                }
                current = half;
                owned = true;
            }
            var result = Resize(current, size);
            if (owned)
            {
                current.Dispose();
            }
            return result;
        }

        private static Bitmap Resize(Bitmap source, int size)
        {
            var result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(result);
            using var attributes = new ImageAttributes();
            g.Clear(Color.Transparent);
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(source, new Rectangle(0, 0, size, size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
            return result;
        }

        // Writes an .ico with a 32-bit bitmap per image (the format Icon reads most reliably).
        private static void WriteIcon(Stream stream, List<Bitmap> images)
        {
            var bodies = new List<byte[]>();
            foreach (var image in images)
            {
                using (image)
                {
                    bodies.Add(IconBitmap(image));
                }
            }
            using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)bodies.Count);
            int offset = 6 + 16 * bodies.Count;
            for (int i = 0; i < bodies.Count; i++)
            {
                int size = IconSizes[i];
                writer.Write((byte)size);
                writer.Write((byte)size);
                writer.Write((byte)0);
                writer.Write((byte)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(bodies[i].Length);
                writer.Write(offset);
                offset += bodies[i].Length;
            }
            foreach (var body in bodies)
            {
                writer.Write(body);
            }
        }

        // BITMAPINFOHEADER, bottom-up BGRA pixels, then an all-zero AND mask (alpha does the work).
        private static byte[] IconBitmap(Bitmap image)
        {
            int size = image.Width;
            int maskStride = ((size + 31) / 32) * 4;
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(40);
            writer.Write(size);
            writer.Write(size * 2);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(0);
            writer.Write(size * size * 4 + maskStride * size);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0);
            var data = image.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[size * 4];
                for (int y = size - 1; y >= 0; y--)
                {
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                    writer.Write(row);
                }
            }
            finally
            {
                image.UnlockBits(data);
            }
            writer.Write(new byte[maskStride * size]);
            return stream.ToArray();
        }
    }
}
