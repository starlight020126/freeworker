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
        public bool Quitting;
        readonly DesktopMode desktop;
        public bool HidingIcons {get{return layerOwned;}}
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

        internal Func<List<string>> ScanDesktop=DesktopScan.Files;
        public Host(string settingsFolder,EventWaitHandle signal,DesktopMode icons=null)
        {
            asyncLayer=icons==null;
            desktop=icons??DesktopLayer.Create(settingsFolder);
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            folder=settingsFolder;store=new LayoutStore(Path.Combine(folder,"layout.json"));
            showEvent=signal;
            saveTimer.Tick+=delegate{Flush();};
            int ticks=0;
            settle.Tick+=delegate{settle.Stop();if(scanning)QueueScan();else Scan();};
            syncTimer.Tick+=delegate{Icons.CheckBin();if(++ticks%5==0||missingPins.Count>0||LayerLost)Scan();};
        }
        protected override void OnStartup(StartupEventArgs args)
        {
            base.OnStartup(args);
            string warning;
            Data=store.Load(out warning);
            initial=Data==null;
            if(initial&&warning!=null){
                foreach(var path in Backups()){
                    string issue;
                    var recovered=new LayoutStore(path).Load(out issue);
                    if(recovered==null)continue;
                    Data=recovered;initial=false;
                    warning+=" 已从自动备份恢复布局，原文件不变。";break;
                }
            }
            if(initial)Data=new Layout();else TrimHistory(folder);
            DisplayArea.UpgradeLayout(Data,DisplayArea.All);
            Ui.ApplyFonts(Data);
            foreach(var z in Data.Zones)Organizer.Clamp(z,Screens(),Data.BarHeight);
            if(args.Args.Contains("--align-column")&&Data.Snap&&!Data.Locked&&Data.Zones.Count>0){
                AlignBelow(Data,Data.Zones.OrderBy(z=>z.Top).First());Schedule();
            }
            displayKey=ScreenKey(Screens());hub=new Hub(this);MainWindow=hub;
            hwnd=new WindowInteropHelper(hub).EnsureHandle();

            MakeTray();
#if !TESTING
            drawTimer.Tick+=DrawTick;
#endif
            waitHandle=ThreadPool.RegisterWaitForSingleObject(showEvent,delegate {Dispatcher.BeginInvoke(new Action(ShowHub));},null,-1,false);
            hub.DpiChanged+=delegate{ScreenChanged();};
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
        public static Rect[] Screens(){return DisplayArea.All.Select(d=>d.Work).ToArray();}
        bool displayPending;
        internal void ScreenChanged(){
            if(displayPending||Quitting)return;
            displayPending=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                displayPending=false;
                var old=DisplayArea.All;
                if(Quitting||!DisplayArea.Refresh())return;
                CancelDraw();
                var areas=Screens();AdjustDisplays(areas,old);
                if(hub.IsVisible&&!DisplayArea.All.Any(d=>d.Pixels.IntersectsWith(DisplayArea.Actual(hub))))
                    DisplayArea.All[0].Place(hub,new Rect(areas[0].Left+22,areas[0].Top+22,hub.Width,hub.Height));
                Update(true);
            }));
        }
        void OnDisplay(object sender,EventArgs e){
            Dispatcher.BeginInvoke(new Action(ScreenChanged));
        }

        bool silverIcon;
        void RefreshTrayTheme(object sender,UserPreferenceChangedEventArgs e){
            if(Quitting||Dispatcher.HasShutdownStarted)return;
            Dispatcher.BeginInvoke(new Action(delegate{
                if(Quitting||tray==null)return;
                bool silver=Ui.DarkTaskbar();
                if(silverIcon==silver)return;
                var old=trayIcon;
                tray.Icon=trayIcon=Ui.TrayLogo(silver);
                hub.Icon=Ui.Logo(silver);
                silverIcon=silver;
                old.Dispose();
            }));
        }
        void MakeTray()
        {
            silverIcon=Ui.DarkTaskbar();
            hub.Icon=Ui.Logo(silverIcon);
            trayIcon=Ui.TrayLogo(silverIcon);
            SystemEvents.UserPreferenceChanged+=RefreshTrayTheme;
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("管理桌面分区",null,delegate{ShowHub();});
            menu.Items.Add("搜索文件…",null,delegate{FindItem();});
            menu.Items.Add("切换纯壁纸模式",null,delegate{ToggleQuiet();});
            menu.Items.Add("撤销布局调整",null,delegate{UndoLayout();});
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
            catch(Exception ex){Diag.Write("Layout.Save",ex);if(!saveWarned){saveWarned=true;Info("无法保存布局。可在偏好设置中导出备份。\n"+ex.Message);}}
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
            SystemEvents.UserPreferenceChanged-=RefreshTrayTheme;
            if(waitHandle!=null)waitHandle.Unregister(null);
            syncTimer.Stop();
            RestoreIcons(true);
            Flush();

            StopWatching();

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
        HashSet<string> missingPins=new HashSet<string>(Organizer.Paths);
        internal enum PinState { Present, Missing, Offline, Denied, Unverified }
        internal static bool MissingLocalPin(string path){return ProbePin(path)==PinState.Missing;}
        internal static PinState ProbePin(string path){
            if(string.IsNullOrEmpty(path)||path.Length<4||path[1]!=':'||path[2]!='\\'||SystemItems.Is(path))return PinState.Unverified;
            try{
                var drive=new DriveInfo(Path.GetPathRoot(path));
                if(drive.DriveType==DriveType.NoRootDirectory){Diag.Write("Pin.Offline");return PinState.Offline;}
                if(drive.DriveType!=DriveType.Fixed)return PinState.Unverified;
                if(!drive.IsReady){Diag.Write("Pin.Offline");return PinState.Offline;}
                try{File.GetAttributes(path);return PinState.Present;}
                catch(FileNotFoundException){
                    // Enumerate the parent to distinguish absent entries from inaccessible ones.
                    return Directory.GetFileSystemEntries(Path.GetDirectoryName(path),Path.GetFileName(path)).Length==0
                        ?PinState.Missing:PinState.Present;
                }
            }catch(UnauthorizedAccessException ex){Diag.Write("Pin.Denied",ex);return PinState.Denied;}
            catch(System.Security.SecurityException ex){Diag.Write("Pin.Denied",ex);return PinState.Denied;}
            catch(DriveNotFoundException ex){Diag.Write("Pin.Offline",ex);return PinState.Offline;}
            catch(Exception ex){Diag.Write("Pin.Unverified",ex);return PinState.Unverified;}
        }
        internal bool PruneMissingPins(HashSet<string> missing){
            bool changed=false;
            foreach(var z in Data.Zones.Where(z=>!Organizer.Mirror(z)))
                changed|=z.Paths.RemoveAll(p=>missing.Contains(p)&&missingPins.Contains(p))>0;
            missingPins=missing;
            if(changed)chosen.RemoveWhere(missing.Contains);
            return changed;
        }
        void Scan()
        {
            if(Quitting)return;
            WatchFolders(true);
            if(LayerLost){RestoreIcons(true);resyncLayer=true;}
            if(scanning)QueueScan();
            if(!scanning)
            {
                scanning=true;
                var snapshot=Data;int revision=renameRevision;
                var pins=Data.Zones.Where(z=>!Organizer.Mirror(z)).SelectMany(z=>z.Paths).Except(Data.AutoSort?Data.Managed:new List<string>(),Organizer.Paths).ToArray();
                var missing=new HashSet<string>(Organizer.Paths);
                var candidates=arrivals.ToArray();arrivals.Clear();
                var prior=identities;
                bool recover=reconcilePins;reconcilePins=false;
                Dictionary<string,string> next=null,created=null;
                Task.Run(()=>{
                    var files=ScanDesktop();
                    foreach(var p in pins)if(MissingLocalPin(p))missing.Add(p);
                    next=PinIdentity.Capture(pins.Where(p=>!missing.Contains(p)));
                    created=PinIdentity.Capture(missing.Count==0?new string[0]:candidates);
                    if(recover)PinIdentity.RecoverNames(missing,prior,created);
                    return files;
                }).ContinueWith(task=>{
                    Dispatcher.BeginInvoke(new Action(delegate{
                        scanning=false;
                        if(Quitting||snapshot!=Data)return;
                        if(revision!=renameRevision){reconcilePins|=recover;QueueScan();return;}
                        if(task.IsFaulted){reconcilePins|=recover;Diag.Write("Desktop.Scan",task.Exception);return;}
                        if(FollowMoves(missing,next,created))return;
                        if(PruneMissingPins(missing))Update(true);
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
                    if(task.IsFaulted)Diag.Write("Mirror.Scan",task.Exception);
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
                if(Data.Hidden||quiet){if(w.IsVisible)w.Hide();}
                else if(!w.IsVisible)w.Show();
            }
            SyncDesktop();
            if(hub.IsVisible)hub.Render();
            if(save)Schedule();
        }
        void SyncDesktop(){
            SyncLayer();SyncLoose();WatchFolders();SyncDrawTimer();
        }
        public void ToggleHidden(){if(quiet){SetQuiet(false);return;}Data.Hidden=!Data.Hidden;Update(true);}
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
            Remember();z.Collapsed=!z.Collapsed;Organizer.Clamp(z,Screens(),Data.BarHeight);Update(true);
        }
        public void Reflow()
        {
            if(Data.Locked){Info("请先解除布局锁定。");return;}
            if(Data.Zones.Count==0)return;
            if(!Ask("将所有分区重新排列到主屏幕右侧？自定义的位置和大小将被替换。"))return;
            Remember();bool overflow=Organizer.Arrange(Data,SystemParameters.WorkArea);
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
            Remember();z.IconSizeOverride=value;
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
        public void Pin(Zone z,IEnumerable<string> values,string before=null,bool copyReference=false)
        {
            var added=values.Distinct(Organizer.Paths).ToList();
            Remember();ClearChoices();
            if(copyReference){
                var set=new HashSet<string>(added,Organizer.Paths);
                Data.Managed.RemoveAll(set.Contains);Data.Excluded.RemoveAll(set.Contains);z.Add(added);
            }else Organizer.Pin(Data,z,added);
            if(before!=null&&!added.Contains(before,Organizer.Paths)&&z.Paths.Contains(before,Organizer.Paths))
            {
                var set=new HashSet<string>(added,Organizer.Paths);
                var toMove=z.Paths.Where(set.Contains).ToList();
                z.Paths.RemoveAll(set.Contains);
                z.Paths.InsertRange(z.Paths.FindIndex(p=>Organizer.Paths.Equals(p,before)),toMove);
            }
            z.Collapsed=false;Data.Hidden=false;Organizer.Clamp(z,Screens(),Data.BarHeight);Update(true);
        }
        public void Unpin(Zone z,string path)
        {
            Remember();Organizer.Unpin(Data,z,new[]{path});Update(true);
        }
    }
}
