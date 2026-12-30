using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Freeworker
{
    public static class Shell
    {
        static bool FileSystemPath(string path)
        {
            if (String.IsNullOrWhiteSpace(path)) return false;
            if (path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
            return path.Length >= 3 && Char.IsLetter(path[0]) && path[1] == ':' &&
                (path[2] == '\\' || path[2] == '/');
        }

        // Request icons, never file previews. Shell extensions can perform I/O,
        // so the caller runs this on a background STA. Only frozen images cross threads.
        [StructLayout(LayoutKind.Sequential)]
        struct BinInfo {public uint size;public long bytes,count;}
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern int SHQueryRecycleBin(string root,ref BinInfo info);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern uint ExtractIconEx(string file,int index,out IntPtr large,IntPtr small,uint count);
        internal static bool? BinFull(){
            var info=new BinInfo{size=(uint)Marshal.SizeOf(typeof(BinInfo))};
            return SHQueryRecycleBin(null,ref info)==0?(bool?)(info.count>0):null;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern int SHDefExtractIcon(string file,int index,uint flags,out IntPtr large,IntPtr small,uint size);
        internal static ImageSource BinImage(bool full,int pixels=64){
            IntPtr icon=IntPtr.Zero;
            try{
                using(var key=Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"CLSID\{645FF040-5081-101B-9F08-00AA002F954E}\DefaultIcon")){
                    string spec=key==null?null:key.GetValue(full?"full":"empty") as string;
                    if(string.IsNullOrEmpty(spec))return null;
                    int sep=spec.LastIndexOf(','),index;
                    if(sep<=0||!int.TryParse(spec.Substring(sep+1),out index))return null;
                    string file=Environment.ExpandEnvironmentVariables(spec.Substring(0,sep).Trim().Trim('"'));
                    if(!System.IO.Path.IsPathRooted(file)||file.StartsWith(@"\\"))return null;
                    if(SHDefExtractIcon(file,index,0,out icon,IntPtr.Zero,(uint)pixels)!=0||icon==IntPtr.Zero){
                        if(ExtractIconEx(file,index,out icon,IntPtr.Zero,1)!=1||icon==IntPtr.Zero)return null;
                    }
                    var result=Imaging.CreateBitmapSourceFromHIcon(icon,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
                    result.Freeze();return result;
                }
            }finally{if(icon!=IntPtr.Zero)DestroyIcon(icon);}
        }
        public static ImageSource FileIcon(string path, int pixels)
        {
            if (!SystemItems.Is(path) && !FileSystemPath(path)) return null;
            try
            {
                IShellItemImageFactory factory = null;
                IntPtr bitmap = IntPtr.Zero;
                try
                {
                    Guid iid = typeof(IShellItemImageFactory).GUID;
                    int side = Math.Max(16, Math.Min(256, pixels));
                    if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factory) == 0
                        && factory.GetImage(new NativeSize { Width = side, Height = side },
                                            0x4, out bitmap) == 0 && bitmap != IntPtr.Zero)
                    {
                        // SIIGBF_ICONONLY: keep the requested size, not jumbo shell images.
                        BitmapSource image = Imaging.CreateBitmapSourceFromHBitmap(
                            bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        image.Freeze();
                        return image;
                    }
                }
                finally
                {
                    if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
                    Release(factory);
                }
            }
            catch (Exception) { /* Older shell extensions may only implement IExtractIcon. */ }

            ShellFileInfo info = new ShellFileInfo();
            try
            {
                // SHGFI_ICON | SHGFI_LARGEICON
                if (SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf(info), 0x100) == IntPtr.Zero ||
                    info.Icon == IntPtr.Zero) return null;
                BitmapSource fallback = Imaging.CreateBitmapSourceFromHIcon(
                    info.Icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                fallback.Freeze();
                return fallback;
            }
            catch(Exception err){Diag.Write("Shell",err);return null; }
            finally { if (info.Icon != IntPtr.Zero) DestroyIcon(info.Icon); }
        }

        static string ExistingPath(string path)
        {
            if (!FileSystemPath(path))
                throw new ArgumentException("需要完整的文件或文件夹路径。");
            path = Path.GetFullPath(path);
            if (!File.Exists(path) && !Directory.Exists(path))
                throw new FileNotFoundException("无法访问此项目，可能已移动、删除或所在设备已断开。", path);
            return path;
        }

        public static void Open(string path)
        {
            if (SystemItems.Is(path))
            {
                // Supply a fixed Explorer argument, never an arbitrary shell URI.
                string target = String.Equals(path, SystemItems.Bin, StringComparison.OrdinalIgnoreCase)
                    ? SystemItems.Bin : SystemItems.Computer;
                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                using (Process.Start(new ProcessStartInfo(explorer, target) { UseShellExecute = true })) { }
                return;
            }
            path = ExistingPath(path);
            // Keep paths separate from command line arguments, including for linked apps.
            ProcessStartInfo info = new ProcessStartInfo(path) { UseShellExecute = true };
            if (File.Exists(path)) info.WorkingDirectory = Path.GetDirectoryName(path);
            Process started = Process.Start(info);
            if (started != null) started.Dispose();
        }

        public static void Reveal(string path)
        {
            path = ExistingPath(path);
            IntPtr pidl = IntPtr.Zero;
            try
            {
                uint attrs;
                Marshal.ThrowExceptionForHR(SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out attrs));
                if (pidl == IntPtr.Zero) throw new IOException("资源管理器无法定位此项目。");
                // cidl == 0 selects this item in its parent folder.
                Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(pidl, 0, IntPtr.Zero, 0));
            }
            finally { if (pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl); }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeSize { public int Width, Height; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ShellFileInfo
        {
            public IntPtr Icon;
            public int Index;
            public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
        }

        [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(NativeSize size, uint flags, out IntPtr bitmap);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid,
            [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory item);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SHGetFileInfo(string path, uint attrs, ref ShellFileInfo info, uint size, uint flags);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int SHParseDisplayName(string path, IntPtr context, out IntPtr pidl, uint mask, out uint attrs);
        [DllImport("shell32.dll")]
        static extern int SHOpenFolderAndSelectItems(IntPtr pidl, uint count, IntPtr items, uint flags);

        // Each zone remains an independent WPF top-level window. Reparenting
        // across processes interferes with DPI handling, OLE drops and Explorer restarts.
        const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000;
        const int WS_EX_TOPMOST = 8;
        const uint SWP_KEEP_RECT = 0x001 | 0x002 | 0x010 | 0x200; // NOSIZE, NOMOVE, NOACTIVATE, NOOWNERZORDER
        static readonly IntPtr Bottom = new IntPtr(1);
        static readonly List<IntPtr> zones = new List<IntPtr>();
        static readonly WinEventCallback foregroundCallback = ForegroundChanged;
        static IntPtr foregroundHook;
        static DispatcherTimer afterTransition;
        static bool showingDesktop;
        static bool queued;

        public static void Attach(Window w)
        {
            IntPtr hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero || zones.Contains(hwnd)) return;
            int style = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, (style | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW);
            SetWindowPos(hwnd, Bottom, 0, 0, 0, 0, SWP_KEEP_RECT | 0x020); // SWP_FRAMECHANGED
            zones.Add(hwnd);
            if (zones.Count == 1)
            {
                // The callback runs on this UI thread (WINEVENT_OUTOFCONTEXT).
                // Only listen for foreground changes, without polling or loading a DLL into Explorer.
                const uint EVENT_SYSTEM_FOREGROUND = 3;
                foregroundHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                    IntPtr.Zero, foregroundCallback, 0, 0, 0);
                afterTransition = new DispatcherTimer(DispatcherPriority.Background, w.Dispatcher);
                afterTransition.Interval = TimeSpan.FromMilliseconds(180);
                afterTransition.Tick += delegate { afterTransition.Stop(); PlaceGroup(); };
            }
            w.IsVisibleChanged += delegate { if (w.IsVisible) ToBack(w); };
            w.Activated += delegate
            {
                // Keep keyboard navigation available, and bring the clicked zone to
                // the front of the group only, behind ordinary application windows.
                if (zones.Remove(hwnd)) zones.Insert(0, hwnd);
                ToBack(w);
            };
            w.Closed += delegate
            {
                zones.Remove(hwnd);
                if (zones.Count != 0) return;
                if (foregroundHook != IntPtr.Zero) UnhookWinEvent(foregroundHook);
                foregroundHook = IntPtr.Zero;
                afterTransition.Stop();
                afterTransition = null;
                showingDesktop = false;
            };
            ToBack(w);
        }

        public static void ToBack(Window w)
        {
            if (queued || w.Dispatcher.HasShutdownStarted) return;
            queued = true;
            w.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                queued = false;
                PlaceGroup();
            }));
        }

        internal static bool IsDesktop(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            IntPtr shell = GetShellWindow();
            if (shell == IntPtr.Zero) return false;
            if (hwnd == shell) return true;
            uint shellProcess, activeProcess;
            GetWindowThreadProcessId(shell, out shellProcess);
            GetWindowThreadProcessId(hwnd, out activeProcess);
            if (shellProcess != activeProcess || shellProcess == 0) return false;
            var name = new StringBuilder(64);
            GetClassName(hwnd, name, name.Capacity);
            return name.ToString() == "WorkerW" || name.ToString() == "Progman";
        }

        static void ForegroundChanged(IntPtr hook, uint evt, IntPtr hwnd, int idObject,
                                      int idChild, uint thread, uint time)
        {
            if (afterTransition == null || (!showingDesktop && !IsDesktop(hwnd))) return;
            // Win+D can reorder Explorer after its foreground event. Re-evaluate
            // once after the transition, based on the actual current foreground.
            afterTransition.Stop();
            afterTransition.Start();
        }

        static void PlaceGroup()
        {
            if (zones.Count == 0) return;
            IntPtr foreground = GetForegroundWindow();
            showingDesktop = IsDesktop(foreground);
            IntPtr after = Bottom;
            if (showingDesktop)
            {
                // If Explorer raised the desktop, insert immediately above it.
                // Never place a zone into the topmost band.
                const uint GW_HWNDPREV = 3;
                after = GetWindow(foreground, GW_HWNDPREV);
                for (int i = 0; i < zones.Count && zones.Contains(after); i++)
                    after = GetWindow(after, GW_HWNDPREV);
                if (after != IntPtr.Zero && (GetWindowLong(after, GWL_EXSTYLE) & WS_EX_TOPMOST) != 0)
                    after = IntPtr.Zero; // HWND_TOP, below all topmost windows
                if (GetForegroundWindow() != foreground || zones.Contains(after)) after = Bottom;
            }
            foreach (IntPtr zone in zones.ToArray())
            {
                if (!IsWindowVisible(zone)) continue;
                if (SetWindowPos(zone, after, 0, 0, 0, 0, SWP_KEEP_RECT) && after != Bottom)
                    after = zone;
            }
        }

        delegate void WinEventCallback(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module,
            WinEventCallback callback, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after,
            int left, int top, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr hwnd, StringBuilder name, int length);

        // Use the desktop folder's flags, not a toggle message. Leave all other
        // flags alone and do not write registry values or manipulate Explorer's controls.
        public static bool? DesktopIconsVisible() { return DesktopVisibility(null); }
        public static bool RestoreLegacyIcons() { return DesktopVisibility(true)==true; }

        static bool? DesktopVisibility(bool? request)
        {
            const uint FWF_DESKTOP = 0x20, FWF_NOICONS = 0x1000;
            const int SWC_DESKTOP = 8, SWFO_NEEDDISPATCH = 1;
            IShellWindows windows = null;
            object desktop = null, activeView = null;
            IShellBrowser browser = null;
            try
            {
                windows = (IShellWindows)Activator.CreateInstance(Type.GetTypeFromCLSID(
                    new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), true));
                object location = 0, root = null;
                int hwnd;
                desktop = windows.FindWindowSW(ref location, ref root, SWC_DESKTOP, out hwnd, SWFO_NEEDDISPATCH);
                if (desktop == null) return null;
                Guid service = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); // SID_STopLevelBrowser
                Guid iid = typeof(IShellBrowser).GUID;
                ((IServiceProvider)desktop).QueryService(ref service, ref iid, out browser);
                browser.QueryActiveShellView(out activeView);
                IFolderView2 folder = (IFolderView2)activeView;
                uint flags;
                folder.GetCurrentFolderFlags(out flags);
                if ((flags & FWF_DESKTOP) == 0) return null;
                bool visible = (flags & FWF_NOICONS) == 0;
                if (!request.HasValue || request.Value == visible) return visible;
                folder.SetCurrentFolderFlags(FWF_NOICONS, 0); // Legacy recovery only.
                folder.GetCurrentFolderFlags(out flags);
                return (flags & FWF_NOICONS) == 0;
            }
            catch(Exception err){Diag.Write("Shell",err);return null; } // Shell restart, policies, or alternate desktop.
            finally
            {
                Release(activeView);
                Release(browser);
                Release(desktop);
                Release(windows);
            }
        }

        static void Release(object instance)
        {
            if (instance != null && Marshal.IsComObject(instance)) Marshal.ReleaseComObject(instance);
        }

        // Unused methods below preserve the original COM vtable slots only.
        [ComImport, Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"),
         InterfaceType(ComInterfaceType.InterfaceIsDual)]
        interface IShellWindows
        {
            void Count(); void Item(); void NewEnum(); void Register(); void RegisterPending();
            void Revoke(); void OnNavigate(); void OnActivated();
            [return: MarshalAs(UnmanagedType.IDispatch)]
            object FindWindowSW([In, MarshalAs(UnmanagedType.Struct)] ref object location,
                [In, MarshalAs(UnmanagedType.Struct)] ref object root, int kind, out int hwnd, int flags);
        }

        [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IServiceProvider
        {
            void QueryService(ref Guid service, ref Guid iid,
                [MarshalAs(UnmanagedType.Interface)] out IShellBrowser browser);
        }

        [ComImport, Guid("000214E2-0000-0000-C000-000000000046"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellBrowser
        {
            void GetWindow(); void ContextSensitiveHelp();
            void InsertMenusSB(); void SetMenuSB(); void RemoveMenusSB(); void SetStatusTextSB();
            void EnableModelessSB(); void TranslateAcceleratorSB(); void BrowseObject();
            void GetViewStateStream(); void GetControlWindow(); void SendControlMsg();
            void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
        }

        [ComImport, Guid("1AF3A467-214F-4298-908E-06B03E0B39F9"),
         InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFolderView2
        {
            void GetCurrentViewMode(); void SetCurrentViewMode(); void GetFolder(); void Item();
            void ItemCount(); void Items(); void GetSelectionMarkedItem(); void GetFocusedItem();
            void GetItemPosition(); void GetSpacing(); void GetDefaultSpacing(); void GetAutoArrange();
            void SelectItem(); void SelectAndPositionItems();
            void SetGroupBy(); void GetGroupBy(); void SetViewProperty(); void GetViewProperty();
            void SetTileViewProperties(); void SetExtendedTileViewProperties(); void SetText();
            void SetCurrentFolderFlags(uint mask, uint flags);
            void GetCurrentFolderFlags(out uint flags);
        }
    }
}
