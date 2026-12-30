using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Freeworker
{
    // Never change Explorer's saved icon preference when entering a zone.
    internal static class DesktopLayer
    {
        const string Key="freeworker.temporary.54b99466a2d9";
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p,IntPtr after,string cls,string name);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr w,int how);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr w,string key,IntPtr value);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr w,string key);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr w,string key);
        static IntPtr owned;
        static readonly IntPtr owner=new IntPtr(Process.GetCurrentProcess().Id);
        static Process guard;
        static IntPtr Find()
        {
#if TESTING
            long simulated;
            if(long.TryParse(Environment.GetEnvironmentVariable("FW_TEST_SURFACE"),out simulated))return new IntPtr(simulated);
            return IntPtr.Zero;
#else
            IntPtr shell=GetShellWindow();uint pid,actual;
            if(shell==IntPtr.Zero||GetWindowThreadProcessId(shell,out pid)==0)return IntPtr.Zero;
            IntPtr worker=IntPtr.Zero;
            do{
                IntPtr view=FindWindowEx(worker==IntPtr.Zero?shell:worker,IntPtr.Zero,"SHELLDLL_DefView",null);
                if(view!=IntPtr.Zero){
                    IntPtr list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
                    if(list!=IntPtr.Zero&&GetWindowThreadProcessId(list,out actual)!=0&&actual==pid)return list;
                }
                worker=FindWindowEx(IntPtr.Zero,worker,"WorkerW",null);
            }while(worker!=IntPtr.Zero);
            return IntPtr.Zero;
#endif
        }
#if TESTING
        internal static bool FailHide=false;
#endif
        // Called only by the layer worker or the separate recovery process.
        static bool Change(IntPtr w,bool show)
        {
#if TESTING
            if(!show&&FailHide)return false;
#endif
            if(!ShowWindowAsync(w,show?8:0))return false;
            var clock=Stopwatch.StartNew();
            while(IsWindowVisible(w)!=show){
                if(clock.ElapsedMilliseconds>=200)return false;
                Thread.Sleep(5);
            }
            return true;
        }
        static bool Restore(IntPtr w,IntPtr id)
        {
            if(w==IntPtr.Zero||GetProp(w,Key)!=id)return true;
#if TESTING
            bool restore=true;
#else
            bool restore=Shell.DesktopIconsVisible()!=false;
#endif
            // The owner can die between posting a hide and Explorer processing it.
            if(restore&&(id!=owner||!IsWindowVisible(w))&&!Change(w,true))return false;
            return GetProp(w,Key)!=id||RemoveProp(w,Key)==id;
        }
        static bool GuardReady()
        {
            if(guard!=null){if(!guard.HasExited)return true;guard.Dispose();guard=null;}
            string signal="Local\\freeworker-recovery-"+Guid.NewGuid().ToString("N");
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,signal)){
                guard=Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,
                    "--recover-layer "+owner+" "+signal){UseShellExecute=false,CreateNoWindow=true});
                if(ready.WaitOne(3000)&&!guard.HasExited)return true;
                guard.Dispose();guard=null;
                return false;
            }
        }
        // Same-session helper waits on a process handle, never installed as a startup item.
        public static int Watch(string[] args)
        {
            try{
                int id=int.Parse(args[1]);
                using(var parent=Process.GetProcessById(id)){
                    if(!String.Equals(parent.MainModule.FileName,System.Reflection.Assembly.GetExecutingAssembly().Location,StringComparison.OrdinalIgnoreCase))return 2;
                    using(var ready=EventWaitHandle.OpenExisting(args[2]))ready.Set();
                    parent.WaitForExit();
                    for(int attempt=0;attempt<4;attempt++){
                        if(Restore(Find(),new IntPtr(id)))return 0;
                        Thread.Sleep(150);
                    }
                    return 1;
                }
            }catch(Exception ex){Diag.Write("DesktopLayer.Watch",ex);return 2;}
            finally{Diag.Flush();}
        }
        public static bool? Visible()
        {
            var w=Find();if(w==IntPtr.Zero)return null;
            return IsWindowVisible(w)?Shell.DesktopIconsVisible():false;
        }
        public static bool Apply(bool show)
        {
            try{
                if(show){if(!Restore(owned,owner))return false;owned=IntPtr.Zero;return true;}
                if(!GuardReady())return false;
                var w=Find();if(w==IntPtr.Zero||!IsWindowVisible(w)||GetProp(w,Key)!=IntPtr.Zero||!SetProp(w,Key,owner))return false;
                bool hidden=false;
                try{
                    hidden=Change(w,false);
                    if(hidden)owned=w;
                    return hidden;
                }finally{
                    if(!hidden){
                        owned=IntPtr.Zero;
                        if(GetProp(w,Key)==owner){
                            // A timed-out hide can still be queued in Explorer.
                            try{ShowWindowAsync(w,8);}
                            finally{if(GetProp(w,Key)==owner)RemoveProp(w,Key);}
                        }
                        Diag.Write("DesktopLayer.HideFailed");
                    }
                }
            }catch(Exception ex){Diag.Write("DesktopLayer.Apply",ex);return false;}
        }
        public static bool Lost {get{return owned!=IntPtr.Zero&&(GetProp(owned,Key)!=owner||IsWindowVisible(owned)||guard==null||guard.HasExited);}}
        public static DesktopMode Create(string folder)
        {
            var old=Path.Combine(folder,"restore-desktop.flag");
            try{
                if(File.Exists(old)&&File.ReadAllText(old).Trim()=="visible"&&Shell.RestoreLegacyIcons())File.Delete(old);
            }catch(IOException ex){Diag.Write("DesktopLayer.Legacy",ex);}catch(UnauthorizedAccessException ex){Diag.Write("DesktopLayer.Legacy",ex);}
            return new DesktopMode(Visible,Apply);
        }
    }
}
