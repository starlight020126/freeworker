using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Freeworker {
    // A slot is the lifetime of one requested directory. A removed or replaced
    // slot cannot publish a late result after a slow network connection.
    internal sealed class FolderWatches:IDisposable {
        sealed class Slot {
            internal FileSystemWatcher Watcher;
            internal bool Busy;
        }
        readonly Dictionary<string,Slot> slots=new Dictionary<string,Slot>(Organizer.Paths);
        readonly SemaphoreSlim local=new SemaphoreSlim(4),remote=new SemaphoreSlim(2);
        readonly FileSystemEventHandler changed;
        bool stopped;
        internal FolderWatches(FileSystemEventHandler notify){changed=notify;}

        internal static bool IsAbsolute(string p){
            if(string.IsNullOrEmpty(p)||p.Length<3||p.IndexOfAny(Path.GetInvalidPathChars())>=0)return false;
            if(p[1]==':'&&char.IsLetter(p[0])&&(p[2]=='\\'||p[2]=='/'))return true;
            if(!p.StartsWith(@"\\")||p[2]=='?'||p[2]=='.'||p[2]=='\\')return false;
            int share=p.IndexOf('\\',2)+1;
            return share>0&&share<p.Length&&p[share]!='\\';
        }
        internal static string Parent(string path){
            try{return Path.GetDirectoryName(path);}
            catch(Exception ex){Diag.Write("Watch.Parent",ex);return null;}
        }
        internal void Sync(IEnumerable<string> paths,bool validate){
            var desired=new HashSet<string>(paths.Where(IsAbsolute).Select(Zone.CleanPath),Organizer.Paths);
            desired.Remove(null);
            lock(slots){
                if(stopped)return;
                foreach(var path in slots.Keys.Except(desired,Organizer.Paths).ToArray()){
                    Release(slots[path]);slots.Remove(path);
                }
                foreach(var path in desired){
                    Slot slot;
                    if(!slots.TryGetValue(path,out slot))slots.Add(path,slot=new Slot());
                    if(slot.Busy||(!validate&&slot.Watcher!=null))continue;
                    slot.Busy=true;
                    Task.Run(()=>Check(path,slot));
                }
            }
        }
        static void Release(Slot slot){
            var w=slot.Watcher;slot.Watcher=null;
            if(w!=null)w.Dispose();
        }
        bool Current(string path,Slot slot){
            Slot current;
            return !stopped&&slots.TryGetValue(path,out current)&&current==slot;
        }
        async Task Check(string path,Slot slot){
            var limiter=path.StartsWith(@"\\")?remote:local;
            await limiter.WaitAsync().ConfigureAwait(false);
            FileSystemWatcher pending=null;
            try{
                FileSystemWatcher existing;
                lock(slots){
                    if(!Current(path,slot))return;
                    existing=slot.Watcher;
                }
                if(existing!=null){
                    if(Directory.Exists(path))return;
                    lock(slots)if(slot.Watcher==existing)Release(slot);
                    Diag.Write("Watch.Disconnected");
                    return;
                }
                pending=new FileSystemWatcher(path){
                    InternalBufferSize=32768,IncludeSubdirectories=false,
                    NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName
                };
                pending.Created+=Notify;pending.Deleted+=Notify;pending.Renamed+=Notify;
                pending.Error+=(sender,e)=>Failed(path,slot,(FileSystemWatcher)sender,e.GetException());
                lock(slots){
                    if(!Current(path,slot))return;
                    slot.Watcher=pending;
                }
                // Opening a share can block. Never hold the slots lock over this call.
                pending.EnableRaisingEvents=true;
                lock(slots){
                    if(!Current(path,slot)||slot.Watcher!=pending)return;
                    pending=null;
                }
                changed(null,null); // close the scan-to-subscription gap
            }catch(Exception ex){
                lock(slots)if(slot.Watcher==pending)slot.Watcher=null;
                Diag.Write("Watch.Open",ex);
            }finally{
                if(pending!=null)pending.Dispose();
                lock(slots)slot.Busy=false;
                limiter.Release();
            }
        }
        void Notify(object sender,FileSystemEventArgs e){
            var w=(FileSystemWatcher)sender;
            Slot slot;
            lock(slots)if(!slots.TryGetValue(w.Path,out slot)||slot.Watcher!=w)return;
            changed(w,e);
        }
        void Failed(string path,Slot slot,FileSystemWatcher w,Exception error){
            bool overflow=error is InternalBufferOverflowException;
            lock(slots){
                if(!Current(path,slot)||slot.Watcher!=w)return;
                if(!overflow)Release(slot);
            }
            // .NET re-arms ReadDirectoryChangesW after overflow. Keep that handle.
            Diag.Write(overflow?"Watch.Overflow":"Watch.Error",error);
            changed(w,null);
        }
#if TESTING
        internal FileSystemWatcher Active(string path){
            lock(slots){
                Slot slot;
                return slots.TryGetValue(path,out slot)&&!slot.Busy?slot.Watcher:null;
            }
        }
        internal void SimulateFailure(string path,Exception error){
            Slot slot;
            lock(slots)slot=slots[path];
            Failed(path,slot,slot.Watcher,error);
        }
#endif
        public void Dispose(){
            lock(slots){
                stopped=true;
                foreach(var slot in slots.Values)Release(slot);
                slots.Clear();
            }
        }
    }
}
