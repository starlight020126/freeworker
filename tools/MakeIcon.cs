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

    static void Draw(Graphics g, int size)
    {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var mark=new GraphicsPath(FillMode.Winding))
        {
            mark.AddPolygon(new PointF[]{new PointF(.7f,1.5f),new PointF(12.8f,1.5f),new PointF(12.1f,3.8f),new PointF(3.1f,3.8f),new PointF(3.1f,5.5f),new PointF(6.7f,5.5f),new PointF(7.2f,7.7f),new PointF(3.1f,7.7f),new PointF(3.1f,14.5f),new PointF(.7f,14.5f)});
            mark.AddPolygon(new PointF[]{new PointF(3.9f,8.5f),new PointF(6.2f,8.5f),new PointF(6.95f,11.3f),new PointF(8.5f,5.5f),new PointF(10.5f,5.5f),new PointF(12,11.3f),new PointF(13.5f,5.5f),new PointF(15.8f,5.5f),new PointF(13.2f,14.5f),new PointF(10.9f,14.5f),new PointF(9.45f,9.4f),new PointF(8.1f,14.5f),new PointF(5.7f,14.5f)});
            using(var edge=new Pen(Color.FromArgb(225,255,255,255),size<=24?1.1f:.55f)){
                edge.LineJoin=LineJoin.Round;g.DrawPath(edge,mark);
            }
            using(var ink=new SolidBrush(Color.FromArgb(12,15,19)))g.FillPath(ink,mark);
        }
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
