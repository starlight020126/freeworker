using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media.Animation;
namespace Freeworker{
    internal sealed partial class Host{
        readonly List<string> history=new List<string>();
        readonly JavaScriptSerializer snapshots=new JavaScriptSerializer{MaxJsonLength=16777216};
        internal string ScenePath(int slot){return Path.Combine(folder,"scene-"+slot+".json");}
        internal string[] Backups(){
            try{return Directory.GetFiles(folder,"layout-history-*.json").OrderByDescending(f=>f).Take(8).ToArray();}
            catch{return new string[0];}
        }
        DateTime lastBackup;
        internal void Remember(){
            if(Quitting||Data==null)return;
            try{
                var text=snapshots.Serialize(Data);
                if(history.LastOrDefault()==text)return;
                history.Add(text);
                if(history.Count>16)history.RemoveAt(0);
                if((DateTime.UtcNow-lastBackup).TotalMinutes<5)return;
                lastBackup=DateTime.UtcNow;
                var dir=folder;
                System.Threading.Tasks.Task.Run(delegate{
                    try{
                        Directory.CreateDirectory(dir);
                        string name="layout-history-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".json";
                        using(var f=new StreamWriter(new FileStream(Path.Combine(dir,name),FileMode.CreateNew,FileAccess.Write)))f.Write(text);
                        foreach(var file in Directory.GetFiles(dir,"layout-history-*.json").Where(p=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),@"^layout-history-\d{8}-\d{6}-\d{3}\.json$")).OrderByDescending(p=>p).Skip(8))File.Delete(file);
                    }catch(Exception e){System.Diagnostics.Debug.WriteLine(e);}
                });
            }catch(Exception e){System.Diagnostics.Debug.WriteLine(e);}
        }
        internal void UndoLayout(){
            if(history.Count==0){Info("没有可以撤销的布局调整。文件操作不在撤销范围内。");return;}
            if(Data.Locked){Info("请先解锁布局。");return;}
            var previous=snapshots.Deserialize<Layout>(history.Last());
            history.RemoveAt(history.Count-1);
            RestoreZones(previous);
        }
        void RestoreZones(Layout saved){
            displayPlans.Clear();ClearChoices();CancelDraw();renameRevision++;initial=false;
            saved.Normalize();
            Data.Zones=saved.Zones;Data.Managed=saved.Managed;Data.Excluded=saved.Excluded;Data.Rules=saved.Rules;
            var screens=Screens();foreach(var z in Data.Zones)Organizer.Clamp(z,screens,Data.BarHeight);
            Data.Hidden=false;SetQuiet(false);Update(true);Scan();
        }
        internal readonly bool[] sceneKeys=new bool[4];
        void EnableSceneKey(int slot){
            if(!sceneKeys[slot]&&File.Exists(ScenePath(slot)))
                sceneKeys[slot]=RegisterHotKey(hwnd,HotkeyId+1+slot,0x4003,(uint)(48+slot));
        }
        internal void SaveScene(int slot){
            try{
                string file=ScenePath(slot);
                if(File.Exists(file)&&!Ask("用当前分区和布局覆盖已保存的场景？"))return;
                new LayoutStore(file).Save(Data);EnableSceneKey(slot);hub.Render();
            }catch(Exception e){Info("保存场景失败。"+e.Message);}
        }
        internal void LoadScene(string file,bool backup=false){
            if(Data.Locked){Info("请先解锁布局。");return;}
            try{
                string warning;var saved=new LayoutStore(file).Load(out warning);
                if(saved==null){Info(warning??"请先保存这个场景。");return;}
                if(backup&&!Ask("恢复所选时间的分区、位置和文件引用？磁盘文件不变。"))return;
                Remember();RestoreZones(saved);
            }catch(Exception e){Info("切换布局失败。"+e.Message);}
        }
        bool quiet;
        int fadeGeneration;
        internal void SetQuiet(bool hide){
            if(hide&&!HidingIcons){Info("请先开启「只显示分区」，并确保分区中有图标。");return;}
            if(quiet==hide)return;
            quiet=hide;ClearChoices();int generation=++fadeGeneration;
            foreach(var w in windows.Values.Cast<Window>().Concat(runs).ToArray()){
                if(!hide&&!Data.Hidden&&!w.IsVisible)w.Show();
                var fade=new DoubleAnimation(w.Opacity,hide?0:1,TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation?180:0)){FillBehavior=FillBehavior.Stop};
                w.Opacity=hide?0:1;
                if(hide)fade.Completed+=delegate{if(generation==fadeGeneration&&w.IsVisible)w.Hide();};
                w.BeginAnimation(Window.OpacityProperty,fade);
            }
        }
        internal void ToggleQuiet(){SetQuiet(!quiet);}
    }
}
