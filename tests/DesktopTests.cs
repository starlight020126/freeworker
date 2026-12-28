using System;
using System.IO;
using System.Linq;
using Freeworker;

static class DesktopTests
{
    static int stage;
    static void Check(bool ok){stage++;if(!ok)throw new Exception("Desktop state mismatch");}
    public static int Main()
    {
        try{Run();return 0;}
        catch(Exception ex){Console.WriteLine("After check "+stage+" "+ex.GetType().Name+" "+ex.Message);Console.WriteLine(ex.StackTrace);return 1;}
    }
    static void Run()
    {
        string folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"restore-"+Guid.NewGuid().ToString("N"));
        bool visible=false;
        int changes=0;
        Func<bool?> read=()=>visible;
        Func<bool,bool> apply=show=>{visible=show;changes++;return true;};
        var mode=new DesktopMode(read,apply);
        Check(mode.Activate()&&!mode.Owns&&mode.Restore()&&changes==0&&!visible);
        visible=true;
        Check(mode.Activate()&&mode.Owns&&!visible&&changes==1);
        Check(mode.Activate()&&changes==1);
        var recover=mode;
        Check(recover.Owns&&recover.Restore()&&visible&&changes==2&&!recover.Owns);
        Check(recover.Restore()&&changes==2);
        var unreadable=new DesktopMode(()=>null,apply);
        Check(!unreadable.Activate()&&changes==2&&visible);
        var fail=new DesktopMode(read,v=>v);
        Check(!fail.Activate()&&!fail.Owns&&visible);
        bool retry=false;
        var deferred=new DesktopMode(()=>true,show=>!show||retry);
        Check(deferred.Activate()&&!deferred.Restore()&&deferred.Owns);
        retry=true;Check(deferred.Restore()&&!deferred.Owns);
        var layout=new Layout();
        string[] icons={SystemItems.Bin,SystemItems.Computer};
        Check(Organizer.Sync(layout,icons)&&layout.Zones.Count==1&&layout.Zones.Single().CategoryId==5);
        var dest=new Zone();layout.Zones.Add(dest);
        Organizer.Pin(layout,dest,new[]{SystemItems.Bin});
        Organizer.Sync(layout,icons);
        Check(dest.Paths.Single()==SystemItems.Bin&&layout.Zones.First().Paths.Single()==SystemItems.Computer);
        Organizer.Unpin(layout,dest,new[]{SystemItems.Bin});
        Organizer.Sync(layout,icons);
        Check(dest.Paths.Count==0&&layout.Excluded.Single()==SystemItems.Bin);
        var store=new LayoutStore(Path.Combine(folder,"view.json"));store.Save(layout);string warning;
        var restored=store.Load(out warning);
        Check(restored.OnlyZones&&restored.Zones.First().CategoryId==5&&DesktopScan.Label(restored.Zones[0].Paths[0])=="此电脑");
        var link=Path.Combine(folder,"test-login.lnk");
        Host.MakeLoginLink(link,System.Reflection.Assembly.GetExecutingAssembly().Location);
        Check(new FileInfo(link).Length>0);
        File.Delete(link);
        File.Delete(Path.Combine(folder,"view.json"));Directory.Delete(folder);
        Console.WriteLine("OK desktop state, previous hidden icons, recovery, system pinning, exclusion, save and load");
    }
}
