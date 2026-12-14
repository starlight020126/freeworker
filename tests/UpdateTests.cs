using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
namespace Freeworker {
    static class UpdateTests {
        static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
        static int Main(string[] args){
            var exe=Assembly.GetExecutingAssembly().Location;
            if(args.Length==3&&args[1]=="--update-ready"){
                using(var e=EventWaitHandle.OpenExisting(args[2]))e.Set();
                return 0;
            }
            if(args.Length==1&&args[0]=="--swap-test"){
                File.Copy(exe,exe+".new");
                Upgrade.Swap(exe,exe+".new",exe+".old",Upgrade.StartChecked);
                return 0;
            }
            var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"fw-check-"+Guid.NewGuid().ToString("N"))).FullName;
            var copy=Path.Combine(dir,"probe.exe");
            try{
                var settings=new Layout();
                Check(Host.Due(settings,"20261214"),"default");
                settings.CheckedDay="20261214";
                Check(!Host.Due(settings,"20261214")&&Host.Due(settings,"20261215"),"once a day");
                settings.AutoCheck=false;
                Check(!Host.Due(settings,"20261215"),"opt-out");
                var release=new ReleaseInfo{tag_name="v9.1.2",assets=new[]{new ReleaseInfo.Asset{name="freeworker.exe",size=new FileInfo(exe).Length,digest="sha256:"+new string('0',64)}}};
                var json=new JavaScriptSerializer();
                var update=Upgrade.Parse(json.Serialize(release));
                Check(update.Version.ToString()=="9.1.2","version");
                bool rejected=false;
                try{update.Verify(exe);}catch(InvalidDataException){rejected=true;}
                Check(rejected,"tamper");
                release.prerelease=true;rejected=false;
                try{Upgrade.Parse(json.Serialize(release));}catch(InvalidDataException){rejected=true;}
                Check(rejected,"preview");
                File.Copy(exe,copy);
                using(var p=Process.Start(new ProcessStartInfo(copy,"--swap-test"){UseShellExecute=false,CreateNoWindow=true}))
                    Check(p.WaitForExit(15000)&&p.ExitCode==0&&File.Exists(copy+".old"),"running swap");
                File.WriteAllText(copy+".new","bad");
                bool failed=false;
                try{Upgrade.Swap(copy,copy+".new",copy+".bak",p=>false);}catch(IOException){failed=true;}
                Check(failed&&new FileInfo(copy).Length==new FileInfo(exe).Length,"rollback");
                Console.WriteLine("Update tests passed: running executable swap, restart, rollback, hash, daily, disabled, preview");
                return 0;
            }finally{
                foreach(var suffix in new[]{"",".old",".new",".bak"})File.Delete(copy+suffix);
                Directory.Delete(dir);
            }
        }
    }
}
