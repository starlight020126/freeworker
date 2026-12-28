using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Runtime.InteropServices;
namespace Freeworker{
    internal sealed partial class Host{
        const string PreferredEffect="Preferred DropEffect";
        [DllImport("user32.dll")]static extern uint GetClipboardSequenceNumber();
        string[] SelectedFiles(Zone z){
            return scope==z?OrderFor(z).Where(chosen.Contains).Distinct(Organizer.Paths).ToArray():new string[0];
        }
        internal static DataObject FileClipboard(string[] paths,bool cut){
            var data=new DataObject();
            data.SetData(DataFormats.FileDrop,paths);
            data.SetData(PreferredEffect,new MemoryStream(BitConverter.GetBytes(cut?2:1)));
            return data;
        }
        internal static bool IsCut(IDataObject data){
            var effect=data.GetData(PreferredEffect) as MemoryStream;
            return effect!=null&&effect.Length>=4&&BitConverter.ToInt32(effect.ToArray(),0)==2;
        }
        void CopyFiles(string[] paths,bool cut){
            if(paths.Length==0)return;
            if(paths.Any(SystemItems.Is)){Info("请先取消选中系统图标。");return;}
            try{Clipboard.SetDataObject(FileClipboard(paths,cut),true);}
            catch(Exception){Info("剪贴板正在使用，请重试。");}
        }
        void PasteFiles(Zone z){
            try{
                var seq=GetClipboardSequenceNumber();
                var data=Clipboard.GetDataObject();
                if(data==null)return;
                var paths=data.GetData(DataFormats.FileDrop) as string[];
                if(paths==null||paths.Length==0){Info("请先复制或剪切文件。");return;}
                paths=paths.Distinct(Organizer.Paths).ToArray();
                if(paths.Any(p=>!Path.IsPathRooted(p)||(!File.Exists(p)&&!Directory.Exists(p)))){Info("剪贴板里有已失效的文件。");return;}
                bool cut=IsCut(data);
                var selection=SelectedFiles(z);string folder=selection.Length==1?selection[0]:null;
                if(!Directory.Exists(folder))folder=z==null?Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory):Organizer.Mirror(z)?z.Folder:null;
                if(folder==null){
                    if(cut&&!Ask("仅将图标放入「"+z.Title+"」，磁盘上的文件位置不变。继续吗？"))return;
                    Pin(z,paths,null,!cut);
                }else{
                    if(cut&&!Ask("将 "+paths.Length+" 个原项目移动到下列文件夹？\n"+folder))return;
                    Transfer(paths,folder,!cut);
                    if(cut&&paths.Any(p=>File.Exists(p)||Directory.Exists(p)))return;
                }
                if(cut&&seq==GetClipboardSequenceNumber())Clipboard.Clear();
            }catch(Exception ex){Info("粘贴未完成。"+ex.Message);}
        }
        void BatchMenu(Zone z,FrameworkElement at,bool mouse){
            var paths=SelectedFiles(z);var menu=Ui.Menu(at,mouse);
            bool regular=!paths.Any(SystemItems.Is);
            menu.Items.Add(Ui.Item("复制    Ctrl+C",()=>CopyFiles(paths,false),regular));
            menu.Items.Add(Ui.Item("剪切    Ctrl+X",()=>CopyFiles(paths,true),regular));
            var move=Ui.Item("移到分区",null);
            foreach(var to in Data.Zones.Where(t=>t!=z&&!Organizer.Mirror(t)))
                move.Items.Add(Ui.Item(to.Title,()=>Pin(to,paths)));
            if(move.Items.Count>0)menu.Items.Add(move);
            if(z!=null&&!Organizer.Mirror(z))menu.Items.Add(Ui.Item("从分区移除",()=>{Remember();Organizer.Unpin(Data,z,paths);ClearChoices();Update(true);}));
            menu.Items.Add(new Separator());
            menu.Items.Add(Ui.Item("移到回收站",()=>Recycle(paths),regular));
            menu.IsOpen=true;
        }
        internal void SpaceMenu(Zone z,FrameworkElement at){
            var menu=Ui.Menu(at,true);
            menu.Items.Add(Ui.Item(Organizer.Mirror(z)?"粘贴到源文件夹":"粘贴到分区（仅添加图标）",()=>PasteFiles(z)));
            menu.Items.Add(Ui.Item("撤销布局调整    Ctrl+Z",UndoLayout,history.Count>0));
            menu.Items.Add(Ui.Item("搜索文件    Ctrl+F",FindItem));
            menu.IsOpen=true;
        }
    }
}
