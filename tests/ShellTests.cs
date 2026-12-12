using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Freeworker;

static class ShellTests
{
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);

    static void HiddenWindows()
    {
        // Create handles only. Never display a window or send keyboard commands.
        for (int i = 0; i < 3; i++)
        {
            var window = new Window
            {
                WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                ShowActivated = false, ShowInTaskbar = false,
                AllowsTransparency = true, Background = Brushes.Transparent,
                AllowDrop = true, Width = 270, Height = 180
            };
            window.SourceInitialized += delegate { Shell.Attach(window); };
            IntPtr hwnd = new WindowInteropHelper(window).EnsureHandle();
            Shell.ToBack(window);
            window.Dispatcher.Invoke(DispatcherPriority.Background, new Action(delegate {}));
            int extended = GetWindowLong(hwnd, -20);
            Console.WriteLine("Extended style 0x{0:X}", extended);
            if ((extended & 0x80080) != 0x80080 || (extended & 0x40008) != 0 || window.IsVisible)
                throw new Exception("Unexpected window style or visibility");
            window.Close();
        }
    }

    [STAThread]
    static void Main()
    {
        Console.WriteLine("Desktop icons: {0}", Shell.DesktopIconsVisible().ToString());
        string folder = Path.GetFullPath("src");
        string testFile = Path.GetFullPath("src/Shell.cs");
        string missing = Path.Combine(folder, Guid.NewGuid().ToString());
        string shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            "Programs", "Accessories", "Paint.lnk");
        foreach (string test in new[] { folder, testFile, Path.Combine(Environment.SystemDirectory, "notepad.exe"), shortcut })
        {
            if (!File.Exists(test) && !Directory.Exists(test)) continue;
            var image = (BitmapSource)Shell.FileIcon(test, 48);
            if (image == null || !image.IsFrozen) throw new Exception("Invalid icon");
            Console.WriteLine("{0} {1}x{2}, format {3}", Path.GetFileName(test), image.PixelWidth, image.PixelHeight, image.Format);
            var source = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
            byte[] data = new byte[source.PixelWidth * source.PixelHeight * 4];
            source.CopyPixels(data, source.PixelWidth * 4, 0);
            int transparent = 0, opaque = 0;
            for (int i = 3; i < data.Length; i += 4)
            {
                if (data[i] == 0) transparent++;
                if (data[i] == 255) opaque++;
            }
            Console.WriteLine("Opaque {0}, transparent {1}", opaque, transparent);
            if (opaque + transparent == 0 || opaque == 0) throw new Exception("Unusable icon");
        }
        foreach (var action in new Action<string>[] {Shell.Open, Shell.Reveal})
        {
            try { action(missing); throw new Exception("Missing file was accepted"); }
            catch (FileNotFoundException) {}
        }
        HiddenWindows();
        Console.WriteLine("Shell tests passed");
    }
}

