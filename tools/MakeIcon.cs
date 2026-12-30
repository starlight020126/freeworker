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

    // Transparent monogram. Fit horizontal edges to whole device pixels at each size.
    static void Draw(Graphics g,int size,Color color)
    {
        g.SmoothingMode=SmoothingMode.None;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        Func<float,float,PointF> p=(x,y)=>new PointF(x/2f,(float)Math.Round(y*size/32f)*16f/size);
        using(var ink=new SolidBrush(color))
        {
            float left=(float)Math.Round(size/32.0,MidpointRounding.AwayFromZero)*32/size;
            float stem=(float)Math.Round(size*6.0/32)*32/size;
            g.FillPolygon(ink,new[]{p(left,3),p(27,3),p(25,8),p(stem,8),p(stem,12),
                p(13,12),p(14.4f,17),p(stem,17),p(stem,29),p(left,29)});
            g.FillPolygon(ink,new[]{p(8,19),p(12.5f,19),p(13.6f,23),p(17.2f,12),
                p(21.5f,12),p(24.6f,23),p(27.5f,12),p(32,12),p(27.1f,29),
                p(22.5f,29),p(19.2f,19),p(16.2f,29),p(11.1f,29)});
        }
    }
    static Bitmap Render(int size,Color color)
    {
        const int aa = 8;
        var result = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        int n = size * aa;
        using (var high = new Bitmap(n, n, PixelFormat.Format32bppPArgb))
        {
            using (Graphics g = Graphics.FromImage(high))
            {
                g.ScaleTransform(n / 16f, n / 16f);
                Draw(g,size,color);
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

    static void WriteIcon(string file,Color color,int count)
    {
        var parts = new byte[count][];
        for (int i = 0; i < parts.Length; i++)
            using (var image = Render(Sizes[i],color)) parts[i] = Encode(image);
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
        // Explorer chooses its own background. Use a neutral midtone for the
        // file and separate solid silhouettes for light and dark Windows surfaces.
        WriteIcon(args[0],Color.FromArgb(112,114,116),Sizes.Length);
        var files=new[]{Path.ChangeExtension(args[0],"ink.ico"),Path.ChangeExtension(args[0],"silver.ico")};
        var colors=new[]{Color.FromArgb(30,32,34),Color.FromArgb(234,236,238)};
        int count=Array.IndexOf(Sizes,64)+1;
        using(var preview=new Bitmap(472,216))
        using(var g=Graphics.FromImage(preview)){
            for(int row=0;row<2;row++){
                WriteIcon(files[row],colors[row],count);
                using(var bg=new SolidBrush(row==0?Color.FromArgb(245,246,247):Color.FromArgb(28,30,32)))
                    g.FillRectangle(bg,0,row*108,preview.Width,108);
                int x=37;
                for(int i=count-1;i>=0;i--){
                    int n=Sizes[i];
                    using(var icon=new Icon(files[row],n,n)){
                        if(icon.Width!=n||icon.Height!=n)throw new InvalidDataException("Invalid ICO entry");
                        g.DrawIconUnstretched(icon,new Rectangle(x,54+row*108-n/2,n,n));
                    }
                    x+=n+26;
                }
            }
            if(args.Length>1)preview.Save(args[1],ImageFormat.Png);
        }
    }
}
