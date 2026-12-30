using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Threading;

namespace Freeworker {
    internal sealed partial class Host {
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
        Host(string root,DesktopMode fake,EventWaitHandle handle):this(root,handle,fake){asyncLayer=true;}
        static void TestLayer(string root){
            var ui=Thread.CurrentThread.ManagedThreadId;
            bool visible=true,running=true;
            int calls=0;
            using(var signal=new AutoResetEvent(false))
            using(var gate=new ManualResetEvent(false)){
                var app=new Host(root,new DesktopMode(()=>visible,show=>{
                    Check(!running||Thread.CurrentThread.ManagedThreadId!=ui,"blocked UI");
                    if(!gate.WaitOne(3000))throw new Exception("UI did not resume");
                    calls++;visible=show;return true;
                }),signal);
                var data=Layout.Default();data.Hidden=true;data.Zones[0].Add(new[]{SystemItems.Bin});
                new LayoutStore(Path.Combine(root,"layout.json")).Save(data);
                app.ScanDesktop=()=>null;
                app.Startup+=delegate{app.Dispatcher.BeginInvoke(new Action(delegate{
                    app.Data.Hidden=false;app.SyncLayer();app.Data.Hidden=true;app.SyncLayer();
                    gate.Set();
                }));};
                var clock=System.Diagnostics.Stopwatch.StartNew();
                var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
                bool switched=false;
                timer.Tick+=delegate{
                    if(clock.ElapsedMilliseconds>5000){app.Quit();return;}
                    if(calls!=2||app.layerJob!=null)return;
                    switched=visible&&!app.HidingIcons;
                    app.Data.Hidden=false;app.SyncLayer();app.Quit();
                };
                timer.Start();app.Run();timer.Stop();running=false;app.FinishLayer();
                Check(switched,"switch during activation");
                Check(visible&&calls==4,"quit during activation");
            }
            Console.WriteLine("OK background layer switching and exit during activation");
        }
        static void TestWatch(string root){
            Check(FolderWatches.IsAbsolute(@"D:\")&&FolderWatches.IsAbsolute(@"\\server\share")&&
                FolderWatches.IsAbsolute(@"\\server\share\sub")&&!FolderWatches.IsAbsolute(@"C:abc")&&
                !FolderWatches.IsAbsolute(@"\\server")&&!FolderWatches.IsAbsolute(@"\\.\pipe\test"),"watch paths");
            var dirs=Enumerable.Range(1,56).Select(i=>Directory.CreateDirectory(Path.Combine(root,i.ToString())).FullName).ToArray();
            int scans=0;
            using(var seen=new ManualResetEvent(false))
            using(var watchers=new FolderWatches((sender,e)=>{
                if(e==null)Interlocked.Increment(ref scans);
                else if(e is RenamedEventArgs&&e.Name=="new.txt")seen.Set();
            })){
                watchers.Sync(dirs.Concat(dirs),false);
                Check(SpinWait.SpinUntil(()=>dirs.All(d=>watchers.Active(d)!=null),7000),"56 active directories");
                string last=dirs.Last();
                var original=watchers.Active(last);
                Check(original.InternalBufferSize==32768,"buffer");
                int before=scans;
                watchers.SimulateFailure(last,new InternalBufferOverflowException());
                Check(scans==before+1&&watchers.Active(last)==original,"rescan without rebuilding");
                string prior=Path.Combine(last,"old.txt");
                File.WriteAllText(prior,"");
                var snapshot=PinIdentity.Capture(new[]{prior});
                var recovered=PinIdentity.Capture(new string[0]);
                string renamed=Path.Combine(last,"new.txt");
                File.Move(prior,renamed);
                PinIdentity.RecoverNames(new[]{prior},snapshot,recovered);
                Check(recovered.ContainsKey(renamed)&&recovered[renamed]==snapshot[prior],"recover missed rename by file ID");
                Check(seen.WaitOne(3000),"rename past 48");
                watchers.SimulateFailure(last,new IOException());
                Check(watchers.Active(last)==null,"release failed handle");
                watchers.Sync(new[]{last},true);
                Check(SpinWait.SpinUntil(()=>watchers.Active(last)!=null,3000)&&watchers.Active(last)!=original&&
                      watchers.Active(dirs[0])==null,"retry and remove");
            }
            Console.WriteLine("OK 56 directory watches, actual rename, simulated overflow and reconnect");
        }
        [STAThread] static int Main(){
            string root=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"stability-"+Guid.NewGuid().ToString("N"))).FullName;
            try{
                Diag.FileName=Path.Combine(root,"diag.log");
                File.WriteAllBytes(Diag.FileName,new byte[Diag.Limit]);
                Diag.Write("Test.Access",new UnauthorizedAccessException("sensitive-file"));Diag.Flush();
                var log=File.ReadAllText(Diag.FileName);
                Check(log.Contains("UnauthorizedAccessException")&&!log.Contains("sensitive-file")&&
                    new FileInfo(Diag.FileName+".1").Length==Diag.Limit,"log rotation and redaction");
                Console.WriteLine("OK 512 KiB rotation and redaction");
                var virtualItems=PinIdentity.Capture(new[]{SystemItems.Bin,SystemItems.Computer});
                Diag.Flush();
                Check(virtualItems.Count==0&&File.ReadAllText(Diag.FileName)==log,"no file ID probe for virtual shell items");
                TestWatch(root);TestLayer(root);
                return 0;
            }catch(Exception ex){Console.WriteLine(ex);return 1;}
            finally{Diag.Flush();Directory.Delete(root,true);}
        }
    }
}
