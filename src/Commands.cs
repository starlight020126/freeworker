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
        internal bool Ask(string text)
        {return MessageBox.Show(text,"freeworker",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;}
        public void Help()
        {
            Info("自动整理也会收录回收站和桌面上的此电脑。手动调整的归属优先。\n\n"+
                "「只显示分区」会暂时收起 Windows 图标。隐藏分区或退出时恢复原来的显示状态。\n\n"+
                "新建分区后可从资源管理器拖入项目，也可以在分区间拖动。移除仅取消显示，不会删除原文件。\n\n"+
                "关联文件夹会显示该目录的第一层内容，自动跟踪本地文件变动，按 F5 可刷新。要更改文件，请打开源文件夹。\n\n"+
                "拖标题移动，双击名称改名，回车保存，Esc 取消。双击空白处折叠或展开。\n\n"+
                "拖左右边改宽度，拖上下边改高度，拖四角同时缩放。\n\n"+
                "移入分区，点左上角三横菜单 → 视图 → 图标大小。选「跟随全局」可恢复默认大小。\n\n"+
                "在管理窗口切换原桌面或分区。可在「场景与备份」中切换布局。"+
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
            Remember();Data.Zones.Add(z);Data.Hidden=false;
            Update(true);if(folderMode)ReadFolder(z);
        }
        public void Rename(Zone z)
        {
            var d=new NameDialog("编辑分区",z.Title,z.Color,hub);
            if(d.ShowDialog()!=true)return;
            Remember();z.Title=d.Value;z.Color=d.Chosen;Update(true);
        }
        public void AddFiles(Zone z)
        {
            var d=new OpenFileDialog {Title="选择要加入「"+z.Title+"」的文件",Filter="所有文件|*.*",Multiselect=true,DereferenceLinks=false,CheckFileExists=true};
            if(d.ShowDialog()==true)Pin(z,d.FileNames);
        }
        internal void DeleteZone(Zone z)
        {
            string detail=Organizer.Mirror(z)?"只会取消关联，源文件夹保持不变。":"原文件不受影响。当前项目将停止自动收录，可在偏好设置中恢复。";
            if(!Ask("移除分区「"+z.Title+"」？\n\n"+detail))return;
            Remember();Organizer.Unpin(Data,z,z.Paths.ToArray()); Data.Zones.Remove(z);foreach(string key in Data.Rules.Where(pair=>pair.Value==z.Id).Select(pair=>pair.Key).ToList())Data.Rules.Remove(key);Update(true);
        }
        internal MenuItem SizeMenu(Zone z)
        {
            var sizes=Ui.Item("图标大小",null);

            var inherit=Ui.Item("跟随全局（"+Data.IconSize+"）",()=>SetZoneSize(z,0));
            inherit.IsCheckable=true;inherit.IsChecked=z.IconSizeOverride==0;
            sizes.Items.Add(inherit);sizes.Items.Add(new Separator());
            string[] labels={"特小","小","中","大","特大","超大"};
            for(int i=0;i<labels.Length;i++)
            {
                int size=24+i*8;
                var option=Ui.Item(labels[i]+"  ·  "+size,()=>SetZoneSize(z,size));
                option.IsCheckable=true;option.IsChecked=z.IconSizeOverride==size;
                sizes.Items.Add(option);
            }
            return sizes;
        }
        public void ZoneMenu(Zone z,FrameworkElement at,bool mouse)
        {
            var menu=Ui.Menu(at,mouse);
            menu.Items.Add(Ui.Item("编辑名称和颜色…",()=>Rename(z)));
            menu.Items.Add(SizeMenu(z));
            menu.Items.Add(Ui.Item(z.Collapsed?"展开分区":"折叠分区",()=>Fold(z)));
            menu.Items.Add(new Separator());
            if(Organizer.Mirror(z))
            {
                menu.Items.Add(Ui.Item("打开源文件夹",()=>Open(z.Folder,false)));
                menu.Items.Add(Ui.Item("更换源文件夹…",delegate{
                    string path=PickFolder("选择新的源文件夹");
                    if(path!=null){Remember();z.Folder=path;mirrors.Remove(z);offline.Remove(z);Update(true);ReadFolder(z);}
                }));
            }
            else
            {
                menu.Items.Add(Ui.Item("添加文件…",()=>AddFiles(z)));
                menu.Items.Add(Ui.Item("添加文件夹图标…",delegate{
                    var path=PickFolder("选择要添加到分区的文件夹图标");if(path!=null)Pin(z,new[]{path});
                }));
                var system=Ui.Item("添加系统图标",null);
                foreach(string item in new[]{SystemItems.Computer,SystemItems.Bin})
                    system.Items.Add(Ui.Item(SystemItems.Label(item),()=>Pin(z,new[]{item}),!z.Paths.Contains(item,Organizer.Paths)));
                menu.Items.Add(system);
                menu.Items.Add(Ui.Item("按名称排序",delegate{
                    Remember();z.Paths.Sort((a,b)=>StringComparer.CurrentCultureIgnoreCase.Compare(DesktopScan.Label(a),DesktopScan.Label(b)));
                    Update(true);
                }));
            }
            menu.Items.Add(new Separator());
            menu.Items.Add(Ui.Item("新建分区…",()=>Create(false)));
            menu.Items.Add(Ui.Item("管理所有分区",ShowHub));
            menu.Items.Add(Ui.Item("移除此分区…",()=>DeleteZone(z)));
            menu.IsOpen=true;
        }
        internal ContextMenu CompactMenu(Zone z,FrameworkElement at,bool mouse,Action edit,bool show=true)
        {
            var menu=Ui.Menu(at,mouse);
            menu.Items.Add(Ui.Item("重命名分区",()=>Dispatcher.BeginInvoke(edit)));
            var view=Ui.Item("视图",null);
            view.Items.Add(SizeMenu(z));
            if(!Data.Locked&&Data.Zones.Any(a=>a.Top<z.Top)){
                view.Items.Add(Ui.Item("与上方右边对齐",()=>{
                    var area=Screens().FirstOrDefault(a=>a.Contains(z.Left+z.Width/2,z.Top+12));
                    Remember();z.Width=ZoneWindow.MatchRight(Data,z,new Rect(z.Left,z.Top,z.Width,z.Height),area);
                    Update(true);
                }));
            }
            view.Items.Add(Ui.Item("分区颜色…",()=>Rename(z)));
            view.Items.Add(Ui.Item(z.Collapsed?"展开":"收起",()=>Fold(z)));
            menu.Items.Add(view);
            if(Organizer.Mirror(z))menu.Items.Add(Ui.Item("打开源文件夹",()=>Open(z.Folder,false)));
            else {
                var sort=Ui.Item("排序方式",null);
                Action<bool> order=reverse=>{Remember();z.Paths.Sort((a,b)=>(reverse?-1:1)*StringComparer.CurrentCultureIgnoreCase.Compare(DesktopScan.Label(a),DesktopScan.Label(b)));Update(true);};
                sort.Items.Add(Ui.Item("名称 A → Z",()=>order(false)));sort.Items.Add(Ui.Item("名称 Z → A",()=>order(true)));
                menu.Items.Add(sort);
            }
            menu.Items.Add(new Separator());menu.Items.Add(Ui.Item("管理 freeworker",ShowHub));
            if(show)menu.IsOpen=true;
            return menu;
        }
        public void FileMenu(Zone z,string path,FrameworkElement at,bool mouse)
        {
            if(scope!=z||!chosen.Contains(path))Choose(z,path,System.Windows.Input.ModifierKeys.None);
            if(chosen.Count>1){BatchMenu(z,at,mouse);return;}
            if(NativeMenu.Show(path,at,mouse))return;
            var menu=Ui.Menu(at,mouse);
            menu.Items.Add(Ui.Item("打开",()=>Open(path,false)));
            if(!SystemItems.Is(path)){
                menu.Items.Add(Ui.Item("在资源管理器中定位",()=>Open(path,true)));
                menu.Items.Add(Ui.Item("复制完整路径",delegate{try{Clipboard.SetText(path);}catch(Exception ex){Info(ex.Message);}}));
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
                Remember();DisplayArea.UpgradeLayout(layout,DisplayArea.All);Data=layout;Ui.ApplyFonts(Data);hub.FontFamily=Ui.Font;Data.Hidden=false;initial=false;
                foreach(var z in Data.Zones)Organizer.Clamp(z,Screens(),Data.BarHeight);
                Update(true);Scan();
            }catch(Exception ex){Info("导入失败。\n"+ex.Message);}
        }
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        string AutoCommand{get{return "\""+Forms.Application.ExecutablePath+"\" --background";}}
        string InstalledLink(){
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\freeworker\Installer")){
                string dir=key==null?null:key.GetValue("InstallPath") as string;
                if(string.IsNullOrEmpty(dir)||!Organizer.Paths.Equals(Path.Combine(dir,"freeworker.exe"),Forms.Application.ExecutablePath))return null;
            }
            string startup=Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            if(string.IsNullOrEmpty(startup))throw new IOException("无法找到当前用户的启动目录。");
            return Path.Combine(startup,"freeworker-start-54b99466.lnk");
        }
        internal static void MakeLoginLink(string file,string target){
            if(File.Exists(file))throw new IOException("已有同名启动快捷方式。");
            var shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
            object link=null;
            try{
                link=shell.GetType().InvokeMember("CreateShortcut",System.Reflection.BindingFlags.InvokeMethod,null,shell,new object[]{file});
                var type=link.GetType();
                type.InvokeMember("TargetPath",System.Reflection.BindingFlags.SetProperty,null,link,new object[]{target});
                type.InvokeMember("Arguments",System.Reflection.BindingFlags.SetProperty,null,link,new object[]{"--background"});
                type.InvokeMember("Save",System.Reflection.BindingFlags.InvokeMethod,null,link,null);
            }finally{
                if(link!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
            }
        }
        public bool AutoStart{
            get{
                try{
                    if(File.Exists(InstalledLink()))return true;
                    using(var k=Registry.CurrentUser.OpenSubKey(RunKey))
                        return k!=null&&String.Equals(k.GetValue("freeworker") as string,AutoCommand,StringComparison.OrdinalIgnoreCase);
                }catch{return false;}
            }
        }
        public void StartWithWindows(){
            try{
                var link=InstalledLink();
                using(var k=Registry.CurrentUser.CreateSubKey(RunKey)){
                    var current=k.GetValue("freeworker") as string;
                    if(AutoStart){
                        if(File.Exists(link))File.Delete(link);
                        if(String.Equals(current,AutoCommand,StringComparison.OrdinalIgnoreCase))k.DeleteValue("freeworker",false);
                    }else if(link!=null){
                        if(current!=null){Info("请先关闭便携版的登录启动，再开启安装版的登录启动。");return;}
                        MakeLoginLink(link,Forms.Application.ExecutablePath);
                    }else{
                        if(current!=null&&!Ask("检测到同名启动项，是否替换为当前 freeworker 的路径？"))return;
                        k.SetValue("freeworker",AutoCommand);
                    }
                }
            }catch(Exception ex){Info("未能设置登录启动。\n"+ex.Message);}
            hub.Render();
        }
        public void ToggleIcons()
        {
            Data.OnlyZones=!Data.OnlyZones;
            Update(true);
        }
        public void RestoreIcons(bool silent=false)
        {
            if(!desktop.Restore()&&!silent)Info("暂时无法恢复系统图标。请在桌面空白处右键，选择「查看 → 显示桌面图标」。");
        }
    }
}
