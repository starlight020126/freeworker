using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace Freeworker{
    internal sealed partial class Host{
        readonly Dictionary<string,FileSystemWatcher> watched=new Dictionary<string,FileSystemWatcher>(Organizer.Paths);
        readonly DispatcherTimer settle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(260)};
        void StopWatching(){
            settle.Stop();
            foreach(var w in watched.Values)w.Dispose();
            watched.Clear();
        }
        void QueueScan(){
            if(Quitting)return;
            settle.Stop();settle.Start();
        }
        readonly object eventGate=new object();
        readonly List<FileSystemEventArgs> changes=new List<FileSystemEventArgs>();
        bool dispatchQueued;
        void DiskChange(object sender,FileSystemEventArgs e){
            lock(eventGate){
                if(Quitting)return;
                // A burst of creates or deletes only needs one scan. Preserve useful
                // names for the move detector and process ordered rename events together.
                if((e.ChangeType==WatcherChangeTypes.Created&&changes.Count<512)||
                   (e is RenamedEventArgs&&changes.Count<4096))changes.Add(e);
                if(dispatchQueued)return;
                dispatchQueued=true;
            }
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(DrainChanges));
        }
        void DrainChanges(){
            FileSystemEventArgs[] batch;
            lock(eventGate){
                batch=changes.ToArray();changes.Clear();dispatchQueued=false;
            }
            if(Quitting)return;
            bool renamed=false;
            foreach(var e in batch){
                if(e.ChangeType==WatcherChangeTypes.Created&&arrivals.Count<512)arrivals.Add(e.FullPath);
                var action=e as RenamedEventArgs;
                if(action==null||string.IsNullOrEmpty(action.OldName)||string.IsNullOrEmpty(action.Name))continue;
                string source=action.OldFullPath;
                Func<string,bool> affected=p=>!String.IsNullOrEmpty(p)&&(Organizer.Paths.Equals(p,source)||p.StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase));
                if(Data.Zones.Any(z=>affected(z.Folder)||z.Paths.Any(affected))||Data.Excluded.Any(affected)){
                    FollowName(source,action.FullPath,false);renamed=true;
                }
            }
            if(renamed)Update(false);
            QueueScan();
        }
        void WatchFolders(bool validate=false){
#if TESTING
            var dirs=Data.Zones.Where(Organizer.Mirror).Select(z=>z.Folder).Where(p=>p.StartsWith(folder,StringComparison.OrdinalIgnoreCase)).ToArray();
#else
            var dirs=new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)}
                .Concat(Data.Zones.Where(Organizer.Mirror).Select(z=>z.Folder))
                .Concat(Data.Zones.SelectMany(z=>z.Paths.Concat(new[]{z.Folder})).Where(p=>!String.IsNullOrEmpty(p)&&!SystemItems.Is(p)).Select(Path.GetDirectoryName))
                .Where(p=>!string.IsNullOrEmpty(p)&&p.Length>3&&p[1]==':').Distinct(Organizer.Paths).Take(48).ToArray();
#endif
            foreach(string gone in watched.Keys.Except(dirs,Organizer.Paths).ToArray()){watched[gone].Dispose();watched.Remove(gone);}
            foreach(string dir in dirs){
                if(watched.ContainsKey(dir)){
                    if(!validate||Directory.Exists(dir))continue;
                    watched[dir].Dispose();watched.Remove(dir);
                }
                FileSystemWatcher w=null;
                try{
                    if(new DriveInfo(dir.Substring(0,3)).DriveType!=DriveType.Fixed||!Directory.Exists(dir))continue;
                    w=new FileSystemWatcher(dir){NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName};
                    w.Created+=DiskChange;w.Deleted+=DiskChange;w.Renamed+=DiskChange;
                    w.Error+=delegate{Dispatcher.BeginInvoke(new Action(delegate{
                        FileSystemWatcher current;
                        if(!Quitting&&watched.TryGetValue(dir,out current)&&current==w){
                            watched.Remove(dir);w.Dispose();QueueScan();
                        }
                    }));};
                    w.EnableRaisingEvents=true;watched.Add(dir,w);
                }catch{if(w!=null)w.Dispose();}
            }
        }
        readonly Dictionary<string,Dictionary<string,Rect>> displayPlans=new Dictionary<string,Dictionary<string,Rect>>();
        string displayKey;
        static string ScreenKey(Rect[] areas){return string.Join("|",areas.Select(a=>a.ToString(System.Globalization.CultureInfo.InvariantCulture)));}
        void AdjustDisplays(Rect[] areas,DisplayArea[] old=null){
            string next=ScreenKey(areas);
            if(displayKey!=null&&displayKey!=next){
                if(displayPlans.Count>8)displayPlans.Clear();
                displayPlans[displayKey]=Data.Zones.ToDictionary(z=>z.Id,z=>new Rect(z.Left,z.Top,z.Width,z.Height));
                if(old!=null)foreach(var z in Data.Zones){
                    var before=old.FirstOrDefault(d=>d.Work.Contains(z.Left+z.Width/2,z.Top+Data.BarHeight/2));
                    if(before==null)continue;
                    var after=DisplayArea.All.FirstOrDefault(d=>d.Device==before.Device);
                    if(after==null)continue;
                    z.Left=after.Work.Left+(z.Left-before.Work.Left);
                    z.Top=after.Work.Top+(z.Top-before.Work.Top);
                }
                Dictionary<string,Rect> plan;
                if(displayPlans.TryGetValue(next,out plan))foreach(var z in Data.Zones){
                    Rect r;if(plan.TryGetValue(z.Id,out r)){z.Left=r.Left;z.Top=r.Top;z.Width=r.Width;z.Height=r.Height;}
                }
            }
            displayKey=next;
            foreach(var z in Data.Zones)Organizer.Clamp(z,areas,Data.BarHeight);
        }
    }
}
