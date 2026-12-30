using System;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Freeworker;

static class GuardTests {
    [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr handle);
    [STAThread] static int Main(string[] args){
        if(args.Length==3&&args[0]=="--recover-layer")return DesktopLayer.Watch(args);
        if(args.Length==1&&args[0]=="--test-owner"){
            DesktopLayer.FailHide=true;
            if(DesktopLayer.Apply(false)||DesktopLayer.Lost)return 3;
            DesktopLayer.FailHide=false;
            // A leaked property from the failed attempt would prevent this retry.
            if(!DesktopLayer.Apply(false))return 4;
            // End the owner without running the application's normal shutdown/restore handler.
            Thread.Sleep(100);Environment.Exit(27);
        }
        using(var surface=new Form{Left=-30000,Top=-30000,StartPosition=FormStartPosition.Manual,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,Width=8,Height=8}){
            surface.Show();
            var file=System.Reflection.Assembly.GetExecutingAssembly().Location;
            for(int i=0;i<3;i++){
                var psi=new ProcessStartInfo(file,"--test-owner"){UseShellExecute=false,CreateNoWindow=true};
                psi.EnvironmentVariables["FW_TEST_SURFACE"]=surface.Handle.ToInt64().ToString();
                using(var owner=Process.Start(psi)){
                    var timer=Stopwatch.StartNew();
                    bool hidden=false;
                    while(timer.ElapsedMilliseconds<7500){
                        Application.DoEvents();Thread.Sleep(4);
                        if(!IsWindowVisible(surface.Handle))hidden=true;
                        else if(hidden&&owner.HasExited&&owner.ExitCode==27)break;
                    }
                    if(!owner.HasExited||owner.ExitCode!=27||!hidden||!IsWindowVisible(surface.Handle))throw new Exception("Guard recovery failed");
                }
            }
        }
        Console.WriteLine("Recovery guard passed 3 owner exits on isolated test window");
        return 0;
    }
}
