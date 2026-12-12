using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace Freeworker
{
    internal sealed partial class Host
    {
        public void Info(string text){MessageBox.Show(text,"freeworker",MessageBoxButton.OK,MessageBoxImage.Information);}
        bool Ask(string text)
        {return MessageBox.Show(text,"freeworker",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
        public void Help()
        {
            Info("自动整理会按类型收录桌面上的可见文件、文件夹和快捷方式。手动调整的归属优先。\n\n"+
                "新建分区后可从资源管理器拖入项目，也可以在分区间拖动。移除仅取消显示，不会删除原文件。\n\n"+
                "关联文件夹会显示该目录的第一层内容，每隔约 3 秒更新。要更改文件，请打开源文件夹。\n\n"+
                "拖标题移动，拖右下角缩放。双击标题折叠，双击图标打开，右键查看更多操作。\n\n"+
                (Hotkey?"Ctrl + Alt + Q 切换显示。":"快捷键 Ctrl + Alt + Q 被占用，请使用托盘菜单。")+
                "关闭管理窗口后，双击托盘图标或重新运行程序即可打开。");
        }
        string PickFolder(string text)
        {
            using(var d=new Forms.FolderBrowserDialog{Description=text,ShowNewFolderButton=false})
            {return d.ShowDialog()==Forms.DialogResult.OK?d.SelectedPath:null;}
        }
        public void Create(bool folderMode)
        {
            string folder=folderMode?PickFolder("选择要同步显示的文件夹。freeworker 不会修改里面的文件。"):"";
            if(folder==null)return;
            var d=new NameDialog(folderMode?"关联文件夹":"新建分区",folderMode?DesktopScan.Label(folder):"常用项目",Data.Zones.Count%6,hub);
            if(d.ShowDialog()!=true)return;
            var z=new Zone{Title=d.Value,Color=d.Chosen,Folder=folder};
            Organizer.Place(Data,z,SystemParameters.WorkArea);
            Data.Zones.Add(z);Data.Hidden=false;
            Update(true);if(folderMode)ReadFolder(z);
        }
        public void Rename(Zone z)
        {
            var d=new NameDialog("编辑分区",z.Title,z.Color,hub);
            if(d.ShowDialog()!=true)return;
            z.Title=d.Value;z.Color=d.Chosen;Update(true);
        }
        public void AddFiles(Zone z)
        {
            var d=new OpenFileDialog {Title="选择要加入「"+z.Title+"」的文件",Filter="所有文件|*.*",Multiselect=true,DereferenceLinks=false,CheckFileExists=true};
            if(d.ShowDialog()==true)Pin(z,d.FileNames);
        }
        void DeleteZone(Zone z)
        {
            string detail=Organizer.Mirror(z)?"只会取消关联，源文件夹保持不变。":"原文件不受影响。当前项目将停止自动收录，可在偏好设置中恢复。";
            if(!Ask("移除分区「"+z.Title+"」？\n\n"+detail))return;
            Organizer.Unpin(Data,z,z.Paths.ToArray()); Data.Zones.Remove(z);Update(true);
        }
        public void ZoneMenu(Zone z,FrameworkElement at,bool mouse)
        {
            var menu=Ui.Menu(at,mouse);
            menu.Items.Add(Ui.Item("编辑名称和颜色…",()=>Rename(z)));
            menu.Items.Add(Ui.Item(z.Collapsed?"展开分区":"折叠分区",()=>Fold(z)));
            menu.Items.Add(new Separator());
            if(Organizer.Mirror(z))
            {
                menu.Items.Add(Ui.Item("打开源文件夹",()=>Open(z.Folder,false)));
                menu.Items.Add(Ui.Item("更换源文件夹…",delegate{
                    string path=PickFolder("选择新的源文件夹");
                    if(path!=null){z.Folder=path;mirrors.Remove(z);offline.Remove(z);Update(true);ReadFolder(z);}
                }));
            }
            else
            {
                menu.Items.Add(Ui.Item("添加文件…",()=>AddFiles(z)));
                menu.Items.Add(Ui.Item("添加文件夹图标…",delegate{
                    var path=PickFolder("选择要添加到分区的文件夹图标");if(path!=null)Pin(z,new[]{path});
                }));
                menu.Items.Add(Ui.Item("按名称排序",delegate{
                    z.Paths.Sort((a,b)=>StringComparer.CurrentCultureIgnoreCase.Compare(DesktopScan.Label(a),DesktopScan.Label(b)));
                    Update(true);
                }));
            }
            menu.Items.Add(new Separator());
            menu.Items.Add(Ui.Item("新建分区…",()=>Create(false)));
            menu.Items.Add(Ui.Item("管理所有分区",ShowHub));
            menu.Items.Add(Ui.Item("移除此分区…",()=>DeleteZone(z)));
            menu.IsOpen=true;
        }
        public void FileMenu(Zone z,string path,FrameworkElement at,bool mouse)
        {
            var menu=Ui.Menu(at,mouse);
            menu.Items.Add(Ui.Item("打开",()=>Open(path,false)));
            menu.Items.Add(Ui.Item("在资源管理器中定位",()=>Open(path,true)));
            menu.Items.Add(Ui.Item("复制完整路径",delegate{try{Clipboard.SetText(path);}catch(Exception ex){Info(ex.Message);}}));
            var move=Ui.Item(Organizer.Mirror(z)?"固定到分区":"移到分区",null);
            foreach(var target in Data.Zones.Where(a=>a!=z&&!Organizer.Mirror(a)))
                move.Items.Add(Ui.Item(target.Title,()=>Pin(target,new[]{path})));
            if(move.Items.Count>0)menu.Items.Add(move);
            if(!Organizer.Mirror(z)){
                menu.Items.Add(new Separator());menu.Items.Add(Ui.Item("从分区移除（保留原文件）",()=>Unpin(z,path)));
            }
            menu.IsOpen=true;
        }
        public void Open(string path,bool reveal)
        {
            try{if(reveal)Shell.Reveal(path);else Shell.Open(path);}
            catch(Exception ex){Info(ex.Message+"\n\n"+path);}
        }
        public void OpenData()
        {
            try{Directory.CreateDirectory(folder);Open(folder,false);}catch(Exception ex){Info(ex.Message);}
        }
        public void Export()
        {
            var picker=new SaveFileDialog {Title="导出分区布局",Filter="freeworker 布局 (*.json)|*.json",FileName="freeworker-"+DateTime.Now.ToString("yyyyMMdd")+".json"};
            if(picker.ShowDialog()!=true)return;
            try{new LayoutStore(picker.FileName).Save(Data);}
            catch(Exception ex){Info("导出失败。\n"+ex.Message);}
        }
        public void Import()
        {
            var picker=new OpenFileDialog{Title="从本机导入布局",Filter="freeworker 布局|*.json;*.bak|所有文件|*.*"};
            if(picker.ShowDialog()!=true)return;
            try{
                string warning;
                var layout=new LayoutStore(picker.FileName).Load(out warning);
                if(layout==null){Info(warning??"找不到布局文件。");return;}
                if(!Ask((warning==null?"":warning+"\n\n")+"用选定的 "+layout.Zones.Count+" 个分区替换当前布局？\n请只导入可信的布局文件，导入时会读取其中引用的图标和目录。"))return;
                Directory.CreateDirectory(folder);
                new LayoutStore(Path.Combine(folder,"before-import.json")).Save(Data);
                Data=layout;Data.Hidden=false;initial=false;
                foreach(var z in Data.Zones)Organizer.Clamp(z,Screens());
                Update(true);Scan();
            }catch(Exception ex){Info("导入失败。\n"+ex.Message);}
        }
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        string AutoCommand{get{return "\""+Forms.Application.ExecutablePath+"\" --background";}}
        public bool AutoStart{
            get{try{using(var k=Registry.CurrentUser.OpenSubKey(RunKey))return k!=null && String.Equals(k.GetValue("freeworker") as string,AutoCommand,StringComparison.OrdinalIgnoreCase);}catch{return false;}}
        }
        public void StartWithWindows()
        {
            bool on=AutoStart;
            try{
                using(var k=Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if(on)k.DeleteValue("freeworker",false);
                    else {
                        if(k.GetValue("freeworker")!=null&&!Ask("检测到同名启动项，是否替换为当前 freeworker 的路径？"))return;
                        k.SetValue("freeworker",AutoCommand);
                    }
                }
            }catch(Exception ex){Info("未能设置登录启动。\n"+ex.Message);}
            hub.Render();
        }
        string Marker{get{return Path.Combine(folder,"restore-desktop.flag");}}
        public void ToggleIcons()
        {
            if(HidingIcons){RestoreIcons();hub.Render();return;}
            bool? visible=Shell.DesktopIconsVisible();
            if(visible!=true){Info(visible==false?"Windows 已隐藏桌面图标，将保留这个设置。":"无法读取图标状态。请使用 Windows 桌面右键菜单中的「查看 → 显示桌面图标」。");return;}
            if(!Ask("暂时隐藏 Windows 桌面上的全部原始图标（包括回收站等系统图标）？\n\n分区仍会显示。正常退出 freeworker 时会恢复，也可以在托盘菜单中提前恢复。"))return;
            try{
                Directory.CreateDirectory(folder);File.WriteAllText(Marker,"visible");
                HidingIcons=true;
                if(!Shell.SetDesktopIconsVisible(false)){RestoreIcons(); Info("Windows 没有确认隐藏图标。可右键桌面，选择「查看 → 显示桌面图标」。");}
            }catch(Exception ex){Info(ex.Message);}
            hub.Render();
        }
        public void RestoreIcons(bool silent=false)
        {
            if(!HidingIcons)return;
            if(Shell.SetDesktopIconsVisible(true))
            {
                HidingIcons=false;
                try{File.Delete(Marker);}catch{}
            }
            else if(!silent)Info("暂时无法恢复系统图标。请在桌面空白处右键，选择「查看 → 显示桌面图标」。");
        }
    }
}
