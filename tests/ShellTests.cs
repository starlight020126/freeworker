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
    static void Main(string[] args)
    {
        bool iconsOnly = Array.IndexOf(args, "--icons-only") >= 0;
        if (!iconsOnly) Console.WriteLine("Desktop icons: {0}", Shell.DesktopIconsVisible().ToString());
        var system = SystemItems.Desktop();
        Console.WriteLine("System items: " + String.Join(", ", system));
        if (system.Count < 1 || system.Count > 2 || system[0] != SystemItems.Bin ||
            (system.Count == 2 && system[1] != SystemItems.Computer) ||
            SystemItems.Label(SystemItems.Bin.ToLowerInvariant()) != "回收站" ||
            SystemItems.Label(SystemItems.Computer) != "此电脑" ||
            SystemItems.Bin.Length != 40 || SystemItems.Computer.Length != 40)
            throw new Exception("Invalid system desktop items");
        foreach (string invalid in new[] { null, "", "shell:Example", SystemItems.Bin + " extra",
            "::{00000000-0000-0000-0000-000000000000}" })
            if (SystemItems.Is(invalid) || SystemItems.Label(invalid) != null || Shell.FileIcon(invalid, 48) != null)
                throw new Exception("Unexpected shell item accepted");
        string folder = Path.GetFullPath("src");
        string testFile = Path.GetFullPath("src/Shell.cs");
        string missing = Path.Combine(folder, Guid.NewGuid().ToString());
        string shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            "Programs", "Accessories", "Paint.lnk");
        foreach (string test in new[] { folder, testFile, Path.Combine(Environment.SystemDirectory, "notepad.exe"),
            shortcut, SystemItems.Bin, SystemItems.Computer })
        {
            if (!SystemItems.Is(test) && !File.Exists(test) && !Directory.Exists(test)) continue;
            var image = (BitmapSource)Shell.FileIcon(test, 48);
            if (image == null || !image.IsFrozen) throw new Exception("Invalid icon: " + test);
            Console.WriteLine("{0} {1}x{2}, format {3}", SystemItems.Label(test) ?? Path.GetFileName(test),
                image.PixelWidth, image.PixelHeight, image.Format);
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
        if (!iconsOnly) HiddenWindows();
        Console.WriteLine("Shell tests passed");
    }
}

