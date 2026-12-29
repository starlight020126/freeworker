using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Runtime.InteropServices;
using System.Reflection;
using Freeworker;

static class DisplayTests{
    [DllImport("user32")] static extern IntPtr GetThreadDpiAwarenessContext();
    [DllImport("user32")] static extern bool AreDpiAwarenessContextsEqual(IntPtr a,IntPtr b);
    static int checks;
    static void Check(bool ok,string issue){if(!ok)throw new Exception(issue);checks++;}
    [STAThread]static int Main(){
        try{
            if(Environment.OSVersion.Version.Major>=10&&Environment.OSVersion.Version.Build>=15063)
                Check(AreDpiAwarenessContextsEqual(GetThreadDpiAwarenessContext(),new IntPtr(-4)),"PMv2 manifest inactive");
            foreach(double primary in new[]{1.0,1.25,1.5,2.0})
            foreach(double scale in new[]{1.0,1.25,1.5,1.75,2.0})
            foreach(Rect panel in new[]{new Rect(1920,0,2560,1440),new Rect(-2560,-180,2560,1440),new Rect(0,-1440,2560,1440),new Rect(0,1080,2560,1440)}){
                var first=new DisplayArea(new Rect(0,0,1920,1080),primary,primary,"A");
                var next=new DisplayArea(panel,scale,primary,"B");
                var intersection=Rect.Intersect(first.Work,next.Work);
                Check(intersection.IsEmpty||intersection.Width*intersection.Height<0.001,"overlap");
                var cursor=new Point(panel.Left+248,panel.Top+126);
                Point p=next.ToLayout(cursor);
                Check(next.Work.Contains(p)&&(next.ToPixels(p)-cursor).Length<0.001,"round trip");
                var drag=next.ToLayout(new Point(cursor.X+300,cursor.Y+225))-p;
                Check(Math.Abs(drag.X*scale-300)<0.001&&Math.Abs(drag.Y*scale-225)<0.001,"grip scale");
                Check(DesktopIcon.Pixels(64,scale)==64*scale,"icon size");
                var layout=new Layout();
                var z=new Zone{Left=cursor.X/primary,Top=cursor.Y/primary,Width=600/primary,Height=400/primary};
                layout.Zones.Add(z);
                DisplayArea.UpgradeLayout(layout,new[]{first,next});
                Check((next.ToPixels(new Point(z.Left,z.Top))-cursor).Length<0.001,"legacy placement");
                Check(Math.Abs(z.Width*scale-600)<0.001&&Math.Abs(z.Height*scale-400)<0.001,"legacy size");
                DisplayArea.UpgradeLayout(layout,new[]{first,next});
                Check(Math.Abs(z.Width*scale-600)<0.001,"double migration");
            }
            var dir=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"history-test-"+Guid.NewGuid().ToString("N"))).FullName;
            string other=Path.Combine(dir,"layout-history-manual.json"),scene=Path.Combine(dir,"scene-1.json");
            File.WriteAllText(other,"keep");File.WriteAllText(scene,"keep");
            for(int i=1;i<=6;i++)new LayoutStore(Path.Combine(dir,"layout-history-20261229-11223"+i+"-123.json")).Save(Layout.Default());
            Host.TrimHistory(dir);
            string[] remaining=Host.HistoryFiles(dir);
            Check(remaining.Length==2&&remaining[0].Contains("112236")&&remaining[1].Contains("112235"),"history limit");
            Check(File.ReadAllText(other)=="keep"&&File.ReadAllText(scene)=="keep","manual layout lost");
            foreach(var f in remaining)File.Delete(f);File.Delete(other);File.Delete(scene);Directory.Delete(dir);
            Check(!typeof(Host).GetMethods(BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static).Any(m=>m.Name=="RegisterHotKey"),"global shortcuts");
            Console.WriteLine("PMv2, 80 dual screen scenarios, two backups and no hotkeys: "+checks+" checks passed");
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
