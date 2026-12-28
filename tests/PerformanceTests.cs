using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
namespace Freeworker {
    internal sealed partial class Host {
        static int code=1;
        [STAThread]
        static int Main(){
            var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"load-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var files=Enumerable.Range(0,96).Select(i=>Path.Combine(root,"sample-"+i+".txt")).ToArray();
            try{
                foreach(var p in files)File.WriteAllText(p,"test");
                var data=new Layout{AutoSort=false,IconSize=32};
                var fixedZone=new Zone{Left=8,Top=8,Width=185,Height=155};
                fixedZone.Paths.Add(Path.Combine(Environment.SystemDirectory,"notepad.exe"));
                data.Zones.Add(fixedZone);
                new LayoutStore(Path.Combine(root,"layout.json")).Save(data);
                bool visible=true;
                using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset)){
                    var app=new Host(root,ev,new DesktopMode(()=>visible,v=>{visible=v;return true;}));
                    app.ScanDesktop=()=>new System.Collections.Generic.List<string>();
                    app.Dispatcher.BeginInvoke(new Action(()=>app.Stress(files)));
                    app.Run();
                    if(!visible)throw new Exception("failed to restore simulated desktop");
                }
            }finally{
                foreach(var p in files)File.Delete(p);
                foreach(var name in new[]{"layout.json","layout.json.bak"})File.Delete(Path.Combine(root,name));
                if(!Directory.EnumerateFileSystemEntries(root).Any())Directory.Delete(root);
            }
            return code;
        }
        async void Stress(string[] files){
            try{
                await Task.Delay(500);syncTimer.Stop();StopWatching();
                var proc=Process.GetCurrentProcess();
                long start=proc.PrivateMemorySize64;
                int baseWindows=Windows.Count;
                var sw=Stopwatch.StartNew();
                desktopFiles=files.ToList();SyncLoose();sw.Stop();
                await Task.Delay(900);proc.Refresh();
                Console.WriteLine("loose={0} windows={1} createMs={2} privateDeltaMB={3:f1} handles={4}",loose.Count,Windows.Count-baseWindows,sw.ElapsedMilliseconds,(proc.PrivateMemorySize64-start)/1048576.0,proc.HandleCount);
                Console.WriteLine("privateMB={0:f1} workingMB={1:f1}",proc.PrivateMemorySize64/1048576.0,proc.WorkingSet64/1048576.0);
                sw.Restart();for(int i=0;i<100;i++)SyncLoose();sw.Stop();
                Console.WriteLine("100 same sync ms="+sw.ElapsedMilliseconds);
                if(loose.Count==0)throw new Exception("No accessible loose items");

                var firstTile=loose[files[0]].Content;
                if(!NavigateItems(null,firstTile,System.Windows.Input.Key.End,System.Windows.Input.ModifierKeys.None)||
                   !chosen.SetEquals(new[]{OrderFor(null).Last()}))throw new Exception("loose End key");
                if(!NavigateItems(null,loose[OrderFor(null).Last()].Content,System.Windows.Input.Key.Home,System.Windows.Input.ModifierKeys.Shift)||
                    chosen.Count!=loose.Count)throw new Exception("loose Shift Home");
                ClearChoices();
                if(runs.Count>=loose.Count&&loose.Count>20)throw new Exception("window count");
                desktopFiles=Enumerable.Range(0,5000).Select(i=>Path.Combine(folder,"test"+i+".txt")).ToList();
                SyncLoose();if(loosePages<2||!HidingIcons)throw new Exception("overflow");
                var old=loose.Keys.First();Choose(null,old,System.Windows.Input.ModifierKeys.None);
                ChangePage(1);
                if(loosePage!=1||loose.ContainsKey(old)||chosen.Count>0)throw new Exception("page selection");
                ChangePage(-1);if(!loose.ContainsKey(old))throw new Exception("back");
                SetQuiet(true);await Task.Delay(350);
                if(runs.Any(w=>w.IsVisible))throw new Exception("quiet");
                SetQuiet(false);await Task.Delay(350);
                if(runs.Any(w=>!w.IsVisible))throw new Exception("restore");
                Console.WriteLine("5000 desktop items, overflow paging, selection and quiet passed");
                desktopFiles=files.ToList();SyncLoose();

                var z=Data.Zones.First();
                z.Paths.AddRange(Enumerable.Range(0,10000).Select(i=>Path.Combine(folder,"file"+i+".txt")));
                sw.Restart();windows[z].Render();sw.Stop();
                Console.WriteLine("10000 zone first page ms="+sw.ElapsedMilliseconds);
                await Task.Delay(350);
                Console.WriteLine("Stress tests passed");code=0;
            }catch(Exception e){Console.WriteLine(e);}
            finally{Quit();}
        }
    }
}
