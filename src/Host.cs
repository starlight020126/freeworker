using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
using Microsoft.Win32;

namespace Freeworker
{
    internal sealed partial class Host:Application
    {
        public Layout Data;
        public bool Quitting,Hotkey;
        readonly DesktopMode desktop;
        public bool HidingIcons {get{return desktop.Owns;}}
        bool soloActive, modeWarning;
        public readonly IconLoader Icons=new IconLoader();
        readonly Dictionary<Zone,ZoneWindow> windows=new Dictionary<Zone,ZoneWindow>();
        readonly Dictionary<Zone,List<string>> mirrors=new Dictionary<Zone,List<string>>();
        readonly HashSet<Zone> offline=new HashSet<Zone>();
        readonly HashSet<Zone> reading=new HashSet<Zone>();
        bool scanning,initial,dirty,saveWarned;
        readonly string folder;
        readonly LayoutStore store;
        readonly DispatcherTimer saveTimer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(420)};
        readonly DispatcherTimer syncTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};
        Hub hub;
        Forms.NotifyIcon tray;
        System.Drawing.Icon trayIcon;
        readonly EventWaitHandle showEvent;
        RegisteredWaitHandle waitHandle;
        IntPtr hwnd;
        const int HotkeyId=0x3814;
        [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
        [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        internal Func<List<string>> ScanDesktop=DesktopScan.Files;
        public Host(string settingsFolder,EventWaitHandle signal,DesktopMode icons=null)
        {
            desktop=icons??DesktopLayer.Create(settingsFolder);
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            folder=settingsFolder;store=new LayoutStore(Path.Combine(folder,"layout.json"));
            showEvent=signal;
            saveTimer.Tick+=delegate{Flush();};
            syncTimer.Tick+=delegate{Icons.CheckBin();Scan();};
        }
        protected override void OnStartup(StartupEventArgs args)
        {
            base.OnStartup(args);
            string warning;
            Data=store.Load(out warning);
            initial=Data==null;
            if(initial)Data=new Layout();
            Ui.ApplyFonts(Data);
            foreach(var z in Data.Zones)Organizer.Clamp(z,Screens(),Data.BarHeight);
            if(args.Args.Contains("--align-column")&&Data.Snap&&!Data.Locked&&Data.Zones.Count>0){
                AlignBelow(Data,Data.Zones.OrderBy(z=>z.Top).First());Schedule();
            }
            hub=new Hub(this);MainWindow=hub;
            hwnd=new WindowInteropHelper(hub).EnsureHandle();
            HwndSource.FromHwnd(hwnd).AddHook(Messages);
            Hotkey=RegisterHotKey(hwnd,HotkeyId,0x4003,0x51);
            MakeTray();
#if !TESTING
            drawTimer.Tick+=DrawTick;drawTimer.Start();
#endif
            waitHandle=ThreadPool.RegisterWaitForSingleObject(showEvent,delegate {Dispatcher.BeginInvoke(new Action(ShowHub));},null,-1,false);
            SystemEvents.DisplaySettingsChanged+=OnDisplay;
            if(HidingIcons)RestoreIcons();
            Update(false);
            if(initial || !args.Args.Contains("--background"))ShowHub();
            if(warning!=null)Info(warning);
            syncTimer.Start();Scan();
#if !TESTING
            if(args.Args.Length==3&&args.Args[1]=="--update-ready"&&args.Args[2].StartsWith(@"Local\freeworker-ready-")){
                try{using(var ready=EventWaitHandle.OpenExisting(args.Args[2]))ready.Set();}catch(WaitHandleCannotBeOpenedException){}
            }
            CheckVersion(false);
#endif
        }
        public static Rect[] Screens()
        {
            var main=Forms.Screen.PrimaryScreen.WorkingArea;
            Rect primary=SystemParameters.WorkArea;
            double fac=main.Width>0?primary.Width/main.Width:1;
            return Forms.Screen.AllScreens.OrderByDescending(s=>s.Primary).Select(s=>{
                var r=s.WorkingArea; return new Rect(r.X*fac,r.Y*fac,r.Width*fac,r.Height*fac);
            }).ToArray();
        }
        void OnDisplay(object sender,EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate{
                var areas=Screens();foreach(var z in Data.Zones)Organizer.Clamp(z,areas,Data.BarHeight);
                if(hub.IsVisible && !areas.Any(a=>a.Contains(hub.Left+48,hub.Top+36)))
                {hub.Left=areas[0].Left+22;hub.Top=areas[0].Top+22;}
                Update(true);
            }));
        }
        IntPtr Messages(IntPtr w,int message,IntPtr a,IntPtr b,ref bool handled)
        {
            if(message==0x312 && a.ToInt32()==HotkeyId)
            {handled=true;Dispatcher.BeginInvoke(new Action(ToggleHidden));}
            return IntPtr.Zero;
        }
        void MakeTray()
        {
            trayIcon=System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath);
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("管理桌面分区",null,delegate{ShowHub();});
            menu.Items.Add("框选新建分区",null,delegate{StartDrawing();});
            menu.Items.Add("新建分区…",null,delegate{Create(false);});
            menu.Items.Add("关联文件夹…",null,delegate{Create(true);});
            menu.Items.Add(new Forms.ToolStripSeparator());
            var visible=menu.Items.Add("",null,delegate{ToggleHidden();});
            var locked=menu.Items.Add("",null,delegate{ToggleLock();});
            menu.Items.Add("刷新分区",null,delegate{Refresh();});
            var restore=menu.Items.Add("同时显示 Windows 原图标",null,delegate{Data.OnlyZones=false;Update(true);});
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("检查更新…",null,delegate{CheckVersion(true);});
            menu.Items.Add("退出 freeworker",null,delegate{Quit();});
            menu.Opening+=delegate{
                visible.Text=Data.Hidden?"显示所有分区":Data.OnlyZones?"切回原桌面":"隐藏所有分区";
                locked.Text=Data.Locked?"解锁布局":"锁定布局";restore.Visible=HidingIcons;
            };
            tray=new Forms.NotifyIcon{Icon=trayIcon,Text="freeworker · 双击管理桌面分区",ContextMenuStrip=menu,Visible=true};
            tray.MouseDoubleClick+=delegate(object s,Forms.MouseEventArgs e){if(e.Button==Forms.MouseButtons.Left)ShowHub();};
        }
        public void ShowHub()
        {
            if(Quitting)return;
            if(!hub.IsVisible){hub.Render();hub.Show();}
            if(hub.WindowState==WindowState.Minimized)hub.WindowState=WindowState.Normal;
            hub.Activate();
        }
        public void Schedule()
        {
            dirty=true;saveTimer.Stop();saveTimer.Start();
        }
        void Flush()
        {
            saveTimer.Stop();
            if(!dirty || Data==null)return;
            try{store.Save(Data);dirty=false;saveWarned=false;}
            catch(Exception ex){if(!saveWarned){saveWarned=true;Info("无法保存布局。可在偏好设置中导出备份。\n"+ex.Message);}}
        }
        public void Quit()
        {
            if(Quitting)return;
            Quitting=true;Shutdown();
        }
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            base.OnSessionEnding(e);
            if(!e.Cancel){syncTimer.Stop();RestoreIcons(true);Flush();}
        }
        protected override void OnExit(ExitEventArgs e)
        {
            Quitting=true;
            drawTimer.Stop();CancelDraw();
            SystemEvents.DisplaySettingsChanged-=OnDisplay;
            if(waitHandle!=null)waitHandle.Unregister(null);
            syncTimer.Stop();
            if(HidingIcons)RestoreIcons(true);
            Flush();
            if(Hotkey)UnregisterHotKey(hwnd,HotkeyId);
            if(tray!=null){tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose();}
            if(trayIcon!=null)trayIcon.Dispose();
            base.OnExit(e);
        }
        public List<string> Items(Zone z)
        {
            if(!Organizer.Mirror(z))return z.Paths;
            List<string> items;return mirrors.TryGetValue(z,out items)?items:new List<string>();
        }
        public string Kind(Zone z)
        {return Organizer.Mirror(z)?(offline.Contains(z)?"目录离线":"文件夹同步"):z.CategoryId!=-1 && Data.AutoSort?"自动归类":"手动整理";}
        public string FolderStatus(Zone z)
        {return offline.Contains(z)?"无法访问源文件夹":mirrors.ContainsKey(z)?"文件夹内没有可见项目":"正在读取文件夹…";}
        public void Refresh()
        {
            ClearLoose();Icons.Clear();foreach(var w in windows.Values)w.InvalidateTiles(); Scan();Update(false);
        }
        void Scan()
        {
            if(Quitting)return;
            if(DesktopLayer.Lost && desktop.Restore()){soloActive=false;SyncDesktop();}
            if(!scanning)
            {
                scanning=true;
                var snapshot=Data;int revision=renameRevision;
                Task.Run(ScanDesktop).ContinueWith(task=>{
                    Dispatcher.BeginInvoke(new Action(delegate{
                        scanning=false;
                        if(Quitting || snapshot!=Data||revision!=renameRevision)return;
                        if(task.IsFaulted){Debug.WriteLine(task.Exception);return;}
                        if(task.Result!=null)MergeDesktop(task.Result);
                    }));
                });
            }
            foreach(var z in Data.Zones.Where(Organizer.Mirror).ToArray()) ReadFolder(z);
        }
        internal void MergeDesktop(List<string> files)
        {
            int before=Data.Zones.Count;
            desktopFiles=files;
            bool changed=Organizer.Sync(Data,files,initial||Data.GroupNew);
            if(initial && before==0)
            {
                if(Data.Zones.Count==0)Data.Zones.Add(new Zone{Title="常用项目"});
                Organizer.Arrange(Data,SystemParameters.WorkArea);changed=true;
            }
            else if(Data.Zones.Count>before)
            {
                foreach(var z in Data.Zones.Skip(before))Organizer.Place(Data,z,SystemParameters.WorkArea);
            }
            initial=false;
            if(changed)Update(true);else SyncLoose();
        }
        void ReadFolder(Zone z)
        {
            if(!reading.Add(z))return;
            string path=z.Folder;int revision=renameRevision;
            Task.Run(()=>DesktopScan.TryRead(path)).ContinueWith(task=>{
                Dispatcher.BeginInvoke(new Action(delegate{
                    reading.Remove(z);
                    if(Quitting || !Data.Zones.Contains(z) || path!=z.Folder||revision!=renameRevision)return;
                    bool unavailable=task.IsFaulted || task.Result==null;
                    var items=unavailable?Items(z):task.Result;
                    if(mirrors.ContainsKey(z) && unavailable==offline.Contains(z) && items.SequenceEqual(mirrors[z]))return;
                    if(unavailable)offline.Add(z);else offline.Remove(z);
                    mirrors[z]=items;
                    ZoneWindow w;
                    if(windows.TryGetValue(z,out w))w.Render();
                    SyncDesktop();
                    if(hub.IsVisible&&!hub.Settings)hub.Render();
                }));
            });
        }
        void Update(bool save)
        {
            if(Quitting)return;
            foreach(var z in windows.Keys.Except(Data.Zones).ToArray())
            {
                windows[z].Close(); windows.Remove(z);mirrors.Remove(z);offline.Remove(z);
            }
            foreach(var z in Data.Zones)
            {
                ZoneWindow w;
                if(!windows.TryGetValue(z,out w))
                {
                    w=new ZoneWindow(this,z);windows.Add(z,w);
                    w.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
                        if(!Quitting && Data.Zones.Contains(z))e.Cancel=true;
                    };
                }
                else w.Render();
                if(Data.Hidden){if(w.IsVisible)w.Hide();}
                else if(!w.IsVisible)w.Show();
            }
            SyncDesktop();
            if(hub.IsVisible)hub.Render();
            if(save)Schedule();
        }
        void SyncDesktop(){
            SyncLayer();SyncLoose();
        }
        void SyncLayer()
        {
            bool wanted=Data.OnlyZones&&!Data.Hidden&&Data.Zones.Any(z=>Items(z).Count>0);
            if(!wanted)
            {
                soloActive=false;
                if(HidingIcons)RestoreIcons();
                modeWarning=false;
                return;
            }
            if(soloActive||modeWarning)return;
            soloActive=desktop.Activate();
            if(!soloActive)
            {
                modeWarning=true;
                Info("暂时无法安全收起原桌面图标，已保留系统显示状态。可在偏好设置中重新开启「只显示分区」。");
            }
        }
        public void ToggleHidden(){Data.Hidden=!Data.Hidden;Update(true);}
        public void TitleChanged()
        {
            Schedule();
            if(!Quitting && hub.IsVisible && !hub.Settings && !hub.Appearance)
                Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                    if(!Quitting && hub.IsVisible && !hub.Settings && !hub.Appearance)hub.Render();
                }));
        }
        public void ToggleLock(){Data.Locked=!Data.Locked;Update(true);}
        public void ToggleAuto()
        {
            Data.GroupNew=!(Data.AutoSort&&Data.GroupNew);Data.AutoSort=true;
            initial=false;Update(true);Scan();
        }
        public void Fold(Zone z)
        {
            z.Collapsed=!z.Collapsed;Organizer.Clamp(z,Screens(),Data.BarHeight);Update(true);
        }
        public void Reflow()
        {
            if(Data.Locked){Info("请先解除布局锁定。");return;}
            if(Data.Zones.Count==0)return;
            if(!Ask("将所有分区重新排列到主屏幕右侧？自定义的位置和大小将被替换。"))return;
            bool overflow=Organizer.Arrange(Data,SystemParameters.WorkArea);
            Data.Hidden=false;Update(true);
            if(overflow)Info("当前屏幕无法平铺全部分区，部分分区会重叠。可拖到其他显示器或手动折叠。");
        }
        public void Opacity(int value){Data.Opacity=value;ApplyGlass();}
        public void RefreshFonts(){
            ClearLoose();Ui.ApplyFonts(Data);
            hub.FontFamily=Ui.Font;
            foreach(var w in windows.Values)w.InvalidateTiles();
            Update(true);
        }
        public void ApplyGlass(){foreach(var w in windows.Values)w.Tint();Schedule();}
        public void IconSize(int value){Data.IconSize=value;Update(true);}
        public void SetZoneSize(Zone z,int value)
        {
            if(value!=0&&(value<24||value>64||value%8!=0))return;
            if(z.IconSizeOverride==value)return;
            z.IconSizeOverride=value;
            ZoneWindow window;
            if(windows.TryGetValue(z,out window))window.Render();
            Schedule();
        }
        public void ResetExcluded()
        {
            if(Data.Excluded.Count==0){Info("没有被排除的项目。");return;}
            if(!Ask("清空排除列表并开启自动整理？仍在桌面上的项目会重新归类。"))return;
            Data.Excluded.Clear();Data.AutoSort=true;Data.GroupNew=true;Update(true);Scan();
        }
        public void Pin(Zone z,IEnumerable<string> values,string before=null)
        {
            var added=values.Distinct(Organizer.Paths).ToList();
            ClearChoices();Organizer.Pin(Data,z,added);
            if(before!=null&&!added.Contains(before,Organizer.Paths)&&z.Paths.Contains(before))
            {
                var set=new HashSet<string>(added,Organizer.Paths);
                var toMove=z.Paths.Where(set.Contains).ToList();
                z.Paths.RemoveAll(set.Contains);
                z.Paths.InsertRange(z.Paths.IndexOf(before),toMove);
            }
            z.Collapsed=false;Data.Hidden=false;Organizer.Clamp(z,Screens(),Data.BarHeight);Update(true);
        }
        public void Unpin(Zone z,string path)
        {
            Organizer.Unpin(Data,z,new[]{path});Update(true);
        }
    }
}
