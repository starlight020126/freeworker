// Build with .NET Framework 4.x csc and System.Drawing. No assets required.
using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal static class MakeIcon
{
    static readonly int[] Sizes = { 16, 20, 24, 32, 40, 48, 64, 96, 128, 256 };

    static GraphicsPath Tile(float x, float y, float w, float h, float r)
    {
        var path = new GraphicsPath();
        float d = r * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    static void Pane(Graphics g, float x, float y, float w, float h, bool floating)
    {
        var save = g.Save();
        if (floating)
        {
            g.TranslateTransform(x + w / 2, y + h / 2);
            g.RotateTransform(10);
            x = -w / 2; y = -h / 2;
        }
        float radius = Math.Min(w, h) * 0.255f;
        for (int i = 4; i >= 1; i--)
        {
            float blur = i * .057f;
            using (var bottom = Tile(x - blur, y + .18f - blur, w + 2 * blur, h + 2 * blur, radius + blur))
            using (var shadow = new SolidBrush(Color.FromArgb(13, 20, 12, 89)))
                g.FillPath(shadow, bottom);
        }
        using (var face = Tile(x, y, w, h, radius))
        using (var fill = new LinearGradientBrush(new PointF(x, y), new PointF(x + w, y + h),
            floating ? Color.FromArgb(177, 255, 231) : Color.White,
            floating ? Color.FromArgb(75, 236, 202) : Color.FromArgb(224, 229, 255)))
            g.FillPath(fill, face);
        g.Restore(save);
    }

    static void Draw(Graphics g, int size)
    {
        // Coordinates are in 16-unit space. Snap the grid to whole device pixels.
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        using (var body = Tile(.12f, .12f, 15.76f, 15.76f, 3.72f))
        using (var color = new LinearGradientBrush(new PointF(0, 0), new PointF(11, 19),
            Color.FromArgb(116, 118, 252), Color.FromArgb(47, 36, 146)))
        using (var highlight = new Pen(Color.FromArgb(68, 255, 255, 255), .16f))
        using (var edge = Tile(.21f, .21f, 15.58f, 15.58f, 3.64f))
        {
            var stops = new ColorBlend();
            stops.Positions = new float[] { 0, .52f, 1 };
            stops.Colors = new Color[] { Color.FromArgb(116, 118, 252),
                Color.FromArgb(82, 73, 218), Color.FromArgb(47, 36, 146) };
            color.InterpolationColors = stops;
            g.FillPath(color, body);
            g.DrawPath(highlight, edge);
        }
        float unit = 16f / size;
        float inset = (float)Math.Round(3 / unit) * unit;
        float end = 16 - inset;
        float cutoff = (float)Math.Round(7 / unit) * unit;
        float gap = (float)Math.Round(1.12f / unit) * unit;
        float width = end - inset;
        float square = (width - gap) * .5f;
        Pane(g, inset, inset, width, cutoff - inset, false);
        Pane(g, inset, cutoff + gap, square, end - cutoff - gap, false);
        Pane(g, end - square + .27f, cutoff + gap + .22f, square, square, true);
    }

    static Bitmap Render(int size)
    {
        const int aa = 8;
        var result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        int n = size * aa;
        using (var high = new Bitmap(n, n, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(high))
            {
                g.ScaleTransform(n / 16f, n / 16f);
                Draw(g, size);
            }
            var locked = high.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, high.PixelFormat);
            int stride = locked.Stride;
            var data = new byte[stride * n];
            Marshal.Copy(locked.Scan0, data, 0, data.Length);
            high.UnlockBits(locked);
            // Average premultiplied samples before restoring straight alpha for ICO.
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int r = 0, green = 0, b = 0, a = 0;
                for (int j = 0; j < aa; j++)
                {
                    int offset = (y * aa + j) * stride + x * aa * 4;
                    for (int k = 0; k < aa; k++, offset += 4)
                    {
                        b += data[offset]; green += data[offset + 1];
                        r += data[offset + 2]; a += data[offset + 3];
                    }
                }
                if (a != 0) result.SetPixel(x, y, Color.FromArgb((a + aa * aa / 2) / (aa * aa),
                    Math.Min(255, (r * 255 + a / 2) / a), Math.Min(255, (green * 255 + a / 2) / a),
                    Math.Min(255, (b * 255 + a / 2) / a)));
            }
        }
        return result;
    }

    static byte[] Encode(Bitmap image)
    {
        using (var bytes = new MemoryStream())
        using (var writer = new BinaryWriter(bytes))
        {
            int n = image.Width;
            if (n == 256)
                image.Save(bytes, ImageFormat.Png);
            else
            {
                int maskStride = (n + 31) / 32 * 4;
                var mask = new byte[maskStride * n];
                writer.Write(40); writer.Write(n); writer.Write(n * 2);
                writer.Write((short)1); writer.Write((short)32);
                writer.Write(0); writer.Write(n * n * 4);
                for (int i = 0; i < 4; i++) writer.Write(0);
                for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Color p = image.GetPixel(x, n - 1 - y);
                    writer.Write(p.ToArgb());
                    if (p.A == 0) mask[y * maskStride + x / 8] |= (byte)(128 >> (x % 8));
                }
                writer.Write(mask);
            }
            return bytes.ToArray();
        }
    }

    static void WriteIcon(string file)
    {
        var parts = new byte[Sizes.Length][];
        for (int i = 0; i < parts.Length; i++)
            using (var image = Render(Sizes[i])) parts[i] = Encode(image);
        using (var w = new BinaryWriter(File.Create(file)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)parts.Length);
            int offset = 6 + 16 * parts.Length;
            for (int i = 0; i < parts.Length; i++)
            {
                byte dimension = Sizes[i] == 256 ? (byte)0 : (byte)Sizes[i];
                w.Write(dimension); w.Write(dimension);
                w.Write((short)0); w.Write((short)1); w.Write((short)32);
                w.Write(parts[i].Length); w.Write(offset);
                offset += parts[i].Length;
            }
            foreach (byte[] part in parts) w.Write(part);
        }
    }

    static void Main(string[] args)
    {
        if (args.Length < 1) throw new ArgumentException("MakeIcon.exe target.ico [preview.png]");
        WriteIcon(args[0]);
        using (var preview = new Bitmap(708, 600))
        using (var g = Graphics.FromImage(preview))
        {
            g.Clear(Color.FromArgb(246, 247, 251));
            using (var dark = new SolidBrush(Color.FromArgb(32, 33, 44)))
                g.FillRectangle(dark, 0, 300, preview.Width, 300);
            int x = 22;
            for (int i = Sizes.Length - 1; i >= 0; i--)
            {
                int n = Sizes[i];
                // Legacy System.Drawing selects the 128px DIB for a 256px
                // request because ICO stores the 256px dimension as zero.
                if (n == 256)
                {
                    using (var large = Render(n))
                        for (int j = 0; j < 2; j++)
                            g.DrawImageUnscaled(large, x, 150 - n / 2 + j * 300);
                    x += n + 16;
                    continue;
                }
                using (var icon = new Icon(args[0], n, n))
                {
                    if (icon.Width != n || icon.Height != n) throw new InvalidDataException("Invalid ICO entry");
                    if (n == 96 || n == 40 || n == 20) continue;
                    for (int j = 0; j < 2; j++)
                        g.DrawIconUnstretched(icon, new Rectangle(x, 150 - n / 2 + j * 300, n, n));
                }
                x += n + 16;
            }
            if (args.Length > 1) preview.Save(args[1], ImageFormat.Png);
        }
    }
}
