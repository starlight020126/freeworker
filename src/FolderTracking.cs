using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Threading;

namespace Freeworker{
    internal sealed partial class Host{
        FolderWatches watches;
        readonly DispatcherTimer settle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(260)};
        void StopWatching(){
            settle.Stop();
            if(watches!=null)watches.Dispose();
        }
        void QueueScan(){
            if(Quitting)return;
            settle.Stop();settle.Start();
        }
        readonly object eventGate=new object();
        readonly List<FileSystemEventArgs> changes=new List<FileSystemEventArgs>();
        bool dispatchQueued,eventsLost,reconcilePins;
        void DiskChange(object sender,FileSystemEventArgs e){
            lock(eventGate){
                if(Quitting)return;
                // A burst of creates or deletes only needs one scan. Preserve useful
                // names for the move detector and process ordered rename events together.
                if(e==null){if(sender!=null)eventsLost=true;}
                else if(e.ChangeType==WatcherChangeTypes.Created||e is RenamedEventArgs){
                    if(changes.Count<(e is RenamedEventArgs?4096:512))changes.Add(e);
                    else eventsLost=true;
                }
                if(dispatchQueued)return;
                dispatchQueued=true;
            }
            Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(DrainChanges));
        }
        void DrainChanges(){
            FileSystemEventArgs[] batch;
            lock(eventGate){
                reconcilePins|=eventsLost;eventsLost=false;
                batch=changes.ToArray();changes.Clear();dispatchQueued=false;
            }
            if(Quitting)return;
            bool renamed=false;
            foreach(var e in batch){
                if(e.ChangeType==WatcherChangeTypes.Created){
                    if(arrivals.Count<512)arrivals.Add(e.FullPath);else reconcilePins=true;
                }
                var action=e as RenamedEventArgs;
                if(action==null||string.IsNullOrEmpty(action.OldName)||string.IsNullOrEmpty(action.Name))continue;
                string source=action.OldFullPath;
                Func<string,bool> affected=p=>!String.IsNullOrEmpty(p)&&(Organizer.Paths.Equals(p,source)||p.StartsWith(source+"\\",StringComparison.OrdinalIgnoreCase));
                if(Data.Zones.Any(z=>affected(z.Folder)||z.Paths.Any(affected))||Data.Managed.Any(affected)||Data.Excluded.Any(affected)){
                    FollowName(source,action.FullPath,false);renamed=true;
                }
            }
            if(renamed){Flush();Update(false);}
            QueueScan();
        }
        void WatchFolders(bool validate=false){
            if(Quitting)return;
            if(watches==null)watches=new FolderWatches(DiskChange);
#if TESTING
            var dirs=Data.Zones.Where(Organizer.Mirror).Select(z=>z.Folder).Where(p=>p.StartsWith(folder,StringComparison.OrdinalIgnoreCase));
#else
            var dirs=new[]{Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                           Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)}
                .Concat(Data.Zones.Where(Organizer.Mirror).Select(z=>z.Folder))
                .Concat(Data.Zones.SelectMany(z=>z.Paths.Concat(new[]{z.Folder}))
                    .Where(FolderWatches.IsAbsolute).Select(FolderWatches.Parent));
#endif
            watches.Sync(dirs,validate);
        }
    }
}
