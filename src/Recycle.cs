using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
namespace Freeworker{
    internal sealed partial class Host{
        [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface FileOp{
            void Advise();void Unadvise();void SetOperationFlags(uint flags);
            void SetProgressMessage();void SetProgressDialog();void SetProperties();void SetOwnerWindow(IntPtr owner);
            void ApplyPropertiesToItem();void ApplyPropertiesToItems();void RenameItem();void RenameItems();
            void MoveItem(IntPtr item,IntPtr folder,[MarshalAs(UnmanagedType.LPWStr)]string name,IntPtr sink);void MoveItems();void CopyItem(IntPtr item,IntPtr folder,[MarshalAs(UnmanagedType.LPWStr)]string name,IntPtr sink);void CopyItems();
            void DeleteItem(IntPtr item,IntPtr sink);void DeleteItems();void NewItem();
            void PerformOperations();void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
        static extern void SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out IntPtr item);
        internal static bool CanRecycle(string p){
            if(string.IsNullOrEmpty(p)||p.Length<4||p[1]!=':'||p[2]!='\\'||p.IndexOf(':',2)>=0||
               !String.Equals(Path.GetFullPath(p),p,StringComparison.OrdinalIgnoreCase)||(!File.Exists(p)&&!Directory.Exists(p)))return false;
            if(Directory.Exists(p)&&(File.GetAttributes(p)&(FileAttributes.ReparsePoint|FileAttributes.System))!=0)return false;
            return new DriveInfo(Path.GetPathRoot(p)).DriveType==DriveType.Fixed;
        }
        internal static bool SendFilesToBin(string[] paths,IntPtr owner,bool validateOnly=false){
            if(paths.Length==0||!paths.All(CanRecycle))return false;
            var op=(FileOp)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
            try{
                op.SetOwnerWindow(owner);
                const uint recycleOnDelete=0x80000, allowUndo=0x40, warnPermanent=0x4000;
                op.SetOperationFlags(recycleOnDelete|allowUndo|warnPermanent);
                Guid iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                foreach(var path in paths){
                    IntPtr item;
                    SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out item);
                    try{op.DeleteItem(item,IntPtr.Zero);}finally{Marshal.Release(item);}
                }
                if(validateOnly)return true;
                op.PerformOperations();bool aborted;op.GetAnyOperationsAborted(out aborted);return !aborted;
            }finally{Marshal.ReleaseComObject(op);}
        }
        internal void Recycle(string[] paths){
            bool requested=false;
            try{
                if(Quitting||paths.Length==0)return;
                if(!paths.All(CanRecycle)){Info("仅支持本地固定磁盘上的普通文件、文件夹和快捷方式。选中项含不支持或已不存在的项目，本次未删除。");return;}

                requested=true;
                var active=windows.Values.FirstOrDefault(w=>w.IsActive);
                SendFilesToBin(paths,active==null?IntPtr.Zero:new System.Windows.Interop.WindowInteropHelper(active).Handle);
            }catch(COMException ex){if(ex.ErrorCode!=unchecked((int)0x800704C7)&&ex.ErrorCode!=unchecked((int)0x80004004))Info("回收操作未完成。"+ex.Message);}
            catch(Exception ex){Info("回收操作未完成。"+ex.Message);}
            finally{
                if(requested&&!Quitting){
                    foreach(var p in paths.Where(p=>!File.Exists(p)&&!Directory.Exists(p)&&!SystemItems.Is(p))){
                        foreach(var z in Data.Zones.Where(z=>!Organizer.Mirror(z)))z.Remove(p);
                        Data.Managed.RemoveAll(a=>Organizer.Paths.Equals(a,p));
                        desktopFiles.RemoveAll(a=>Organizer.Paths.Equals(a,p));
                        foreach(var list in mirrors.Values)list.RemoveAll(a=>Organizer.Paths.Equals(a,p));
                    }
                    ClearChoices();renameRevision++;Update(true);Scan();Icons.CheckBin();
                }
            }
        }
    }
}
