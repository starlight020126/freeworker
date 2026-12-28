using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Freeworker {
    internal sealed partial class Host {
        void WireFolder(Zone zone,Border tile,string folder){
            tile.AllowDrop=true;
            DragEventHandler over=delegate(object sender,DragEventArgs e){
                if(!PinDrop.Internal)return;
                e.Handled=true;
                bool allowed=PinDrop.Selection.All(p=>!SystemItems.Is(p)&&!Organizer.Paths.Equals(p,folder));
                e.Effects=allowed?DragDropEffects.Copy:DragDropEffects.None;
                if(allowed)tile.Background=Ui.B("#AB397CDC");
                var target=Window.GetWindow(tile) as ZoneWindow;
                if(target!=null&&allowed)target.DropHint((e.KeyStates&DragDropKeyStates.ControlKey)!=0?"复制到文件夹":"移动到文件夹 · Ctrl 复制");
            };
            tile.PreviewDragEnter+=over;
            tile.PreviewDragOver+=over;
            tile.DragLeave+=delegate{PaintChoice(zone,tile);};
            tile.PreviewDrop+=delegate(object sender,DragEventArgs e){
                if(!PinDrop.Internal)return;
                over(sender,e);
                PaintChoice(zone,tile);
                var w=Window.GetWindow(tile) as ZoneWindow;
                if(w!=null)w.EndFolderDrag();
                if(e.Effects==DragDropEffects.None)return;
                var files=PinDrop.Selection.Distinct(Organizer.Paths).ToArray();
                bool copy=(e.KeyStates&DragDropKeyStates.ControlKey)!=0;
                Dispatcher.BeginInvoke(new Action(()=>Transfer(files,folder,copy)));
            };
        }
        internal static void TransferItems(string[] files,string folder,bool copy,IntPtr owner){
            if(!Directory.Exists(folder))throw new IOException("目标文件夹已不存在。");
            string target=Path.GetFullPath(folder).TrimEnd('\\')+"\\";
            foreach(string p in files){
                if(SystemItems.Is(p)||!Path.IsPathRooted(p)||(!File.Exists(p)&&!Directory.Exists(p)))
                    throw new IOException("选中项目包含系统图标或已不存在的文件。");
                string full=Path.GetFullPath(p).TrimEnd('\\');
                if(target.StartsWith(full+"\\",StringComparison.OrdinalIgnoreCase)||string.IsNullOrEmpty(Path.GetFileName(full)))
                    throw new IOException("不能把文件夹移入自身或其子目录。");
                if(!copy&&Organizer.Paths.Equals(Path.GetDirectoryName(full),folder))
                    throw new IOException("选中的项目已在目标文件夹中。");
            }
            var op=(FileOp)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
            IntPtr dest=IntPtr.Zero;
            try{
                op.SetOwnerWindow(owner);
                op.SetOperationFlags(0x40); // FOF_ALLOWUNDO, retain Windows conflict dialogs
                Guid iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
                SHCreateItemFromParsingName(folder,IntPtr.Zero,ref iid,out dest);
                foreach(string p in files){
                    IntPtr src;
                    SHCreateItemFromParsingName(p,IntPtr.Zero,ref iid,out src);
                    try{
                        if(copy)op.CopyItem(src,dest,null,IntPtr.Zero);
                        else op.MoveItem(src,dest,null,IntPtr.Zero);
                    }finally{Marshal.Release(src);}
                }
                op.PerformOperations();
            }finally{if(dest!=IntPtr.Zero)Marshal.Release(dest);Marshal.ReleaseComObject(op);}
        }
        internal void Transfer(string[] files,string folder,bool copy){
            if(Quitting)return;
            try{
                var active=windows.Values.FirstOrDefault(w=>w.IsActive);
                TransferItems(files,folder,copy,active==null?IntPtr.Zero:new WindowInteropHelper(active).Handle);
            }catch(Exception ex){
                if(ex.HResult!=unchecked((int)0x800704C7)&&ex.HResult!=unchecked((int)0x80004004))Info("文件操作未完成。"+ex.Message);
            }finally{
                if(!Quitting){
                    foreach(var p in files.Where(p=>!copy&&!SystemItems.Is(p)&&!File.Exists(p)&&!Directory.Exists(p))){
                        string dest=Path.Combine(folder,Path.GetFileName(p));
                        if(!File.Exists(dest)&&!Directory.Exists(dest))continue;
                        foreach(var z in Data.Zones){
                            if(!Organizer.Mirror(z))z.Remove(p);
                            else if(Organizer.Paths.Equals(z.Folder,p))z.Folder=dest;
                        }
                        Data.Managed.RemoveAll(a=>Organizer.Paths.Equals(a,p));
                        Data.Excluded.RemoveAll(a=>Organizer.Paths.Equals(a,p));
                        desktopFiles.RemoveAll(a=>Organizer.Paths.Equals(a,p));
                    }
                    renameRevision++;ClearChoices();Update(true);Scan();
                }
            }
        }
    }
    internal sealed partial class ZoneWindow {
        internal void EndFolderDrag(){
            highlight.Visibility=Visibility.Collapsed;panel.BorderBrush=System.Windows.Media.Brushes.Transparent;
            dragActive=false;HoverDelay(155);Glass.Dragging(false);
        }
    }
}
