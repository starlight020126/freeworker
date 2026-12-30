using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Microsoft.Win32.SafeHandles;

namespace Freeworker{
    // Follow manual pins only when a directory notification and a single, matching
    // file identity agree. Never keep a handle open across user operations.
    internal static class PinIdentity{
        [StructLayout(LayoutKind.Sequential)]
        struct FileInfoNative{
            public uint attributes,createdLow,createdHigh,accessLow,accessHigh,writeLow,writeHigh;
            public uint volume,sizeHigh,sizeLow,links,indexHigh,indexLow;
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
        [DllImport("kernel32.dll")]
        static extern bool GetFileInformationByHandle(SafeFileHandle handle,out FileInfoNative value);
        static string Identity(string path){
            try{
                if(string.IsNullOrEmpty(path)||path.Length<4||!char.IsLetter(path[0])||
                   path[1]!=':'||path[2]!='\\'||SystemItems.Is(path))return null;
                if(new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)return null;
                using(var handle=CreateFile(path,0,7,IntPtr.Zero,3,0x02200000,IntPtr.Zero)){
                    FileInfoNative f;
                    if(handle.IsInvalid||!GetFileInformationByHandle(handle,out f)||f.links!=1||
                       f.volume==0||(f.attributes&0x400)!=0||(f.indexHigh==0&&f.indexLow==0))return null;
                    return string.Join("-",f.volume,f.indexHigh,f.indexLow,f.createdHigh,f.createdLow);
                }
            }catch(Exception ex){Diag.Write("Pin.Identity",ex);return null;}
        }
        // Only after a dropped notification batch. Match known, single-link local
        // file IDs in the original parent. Never infer a rename from a similar name.
        internal static void RecoverNames(IEnumerable<string> missing,Dictionary<string,string> prior,Dictionary<string,string> created){
            var dirs=new HashSet<string>(Organizer.Paths);
            var ids=new HashSet<string>();
            foreach(var path in missing){
                string id;
                if(!prior.TryGetValue(path,out id))continue;
                dirs.Add(Path.GetDirectoryName(path));ids.Add(id);
            }
            foreach(var dir in dirs){
                try{
                    foreach(var path in Directory.EnumerateFileSystemEntries(dir)){
                        string id=Identity(path);
                        if(id!=null&&ids.Contains(id))created[path]=id;
                    }
                }catch(Exception ex){Diag.Write("Pin.Reconcile",ex);}
            }
        }
        internal static Dictionary<string,string> Capture(IEnumerable<string> paths){
            var result=new Dictionary<string,string>(Organizer.Paths);
            foreach(string p in paths){
                string id=Identity(p);if(id!=null)result[p]=id;
            }
            return result;
        }
    }
    internal sealed partial class Host{
        readonly HashSet<string> arrivals=new HashSet<string>(Organizer.Paths);
        Dictionary<string,string> identities=new Dictionary<string,string>(Organizer.Paths);
        bool FollowMoves(HashSet<string> missing,Dictionary<string,string> next,Dictionary<string,string> created){
            var moves=new Dictionary<string,string>(Organizer.Paths);
            foreach(var path in missing){
                string id;
                if(!identities.TryGetValue(path,out id))continue;
                next[path]=id;
                foreach(var entry in created){
                    if(entry.Value!=id)continue;
                    if(moves.ContainsKey(path)){moves.Remove(path);break;}
                    moves[path]=entry.Key;
                }
            }
            identities=next;
            bool changed=false;
            foreach(var move in moves){
                if(!Data.Zones.Exists(z=>z.Paths.Exists(p=>Organizer.Paths.Equals(p,move.Key)))||
                    Data.Zones.Exists(z=>z.Paths.Exists(p=>Organizer.Paths.Equals(p,move.Value)))||
                    File.Exists(move.Key)||Directory.Exists(move.Key))continue;
                FollowName(move.Key,move.Value,false);
                changed=true;
            }
            if(changed){Flush();Refresh();}
            return changed;
        }
    }
}
