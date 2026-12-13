using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Freeworker{
    internal sealed partial class Host{
        List<string> desktopFiles=new List<string>();
        readonly Dictionary<string,Window> loose=new Dictionary<string,Window>(Organizer.Paths);
        void ClearLoose(){foreach(var w in loose.Values)w.Close();loose.Clear();}
        internal void SyncLoose(){
            if(Quitting)return;
            if(!HidingIcons||Data.Hidden||!Data.OnlyZones){ClearLoose();return;}
            var used=new HashSet<string>(Data.Zones.SelectMany(z=>Items(z)),Organizer.Paths);
            var files=desktopFiles.Where(p=>!used.Contains(p)&&!SystemItems.Is(p)).Distinct(Organizer.Paths).ToList();
            foreach(var key in loose.Keys.Except(files,Organizer.Paths).ToArray()){loose[key].Close();loose.Remove(key);}
            if(files.Count==0)return;
            var taken=Data.Zones.Select(z=>new Rect(z.Left,z.Top,z.Width,z.Collapsed?Data.BarHeight:z.Height)).ToArray();
            int size=Data.IconSize,w=size+48,h=size+50,index=0;
            foreach(var a in Screens())
            for(double x=a.Left+6;x+w<=a.Right;x+=w+4)
            for(double y=a.Top+6;y+h<=a.Bottom;y+=h+4){
                var cell=new Rect(x,y,w,h);if(taken.Any(r=>r.IntersectsWith(cell)))continue;
                string file=files[index++];
                Window win;
                if(loose.TryGetValue(file,out win)&&win.Width!=w){win.Close();loose.Remove(file);win=null;}
                if(win==null){
                    win=new Window{ShowActivated=false,ShowInTaskbar=false};
                    Ui.WindowBase(win,w,h);win.WindowStartupLocation=WindowStartupLocation.Manual;
                    var local=win;
                    win.SourceInitialized+=delegate{Shell.Attach(local);};
                    var img=new Image{Width=size,Height=size};Icons.Get(file,img);
                    var name=Ui.Text(DesktopScan.Label(file),12,"White").Margin(4,5,4,0);
                    name.TextWrapping=TextWrapping.Wrap;name.TextAlignment=TextAlignment.Center;name.Height=34;
                    name.Effect=new System.Windows.Media.Effects.DropShadowEffect{BlurRadius=3,ShadowDepth=1,Opacity=1};
                    var tile=Ui.Box(Ui.Col(img,name),"#01000000",5);tile.ToolTip=file;tile.Focusable=true;
                    tile.MouseEnter+=delegate{tile.Background=Ui.B("#38FFFFFF");};
                    tile.MouseLeave+=delegate{tile.Background=Ui.B("#01000000");};
                    Point? first=null;
                    tile.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
                        tile.Focus();if(e.ClickCount==2){first=null;Open(file,false);return;}
                        if(tile.CaptureMouse())first=e.GetPosition(tile);
                    };
                    tile.MouseMove+=delegate(object s,MouseEventArgs e){
                        if(first.HasValue&&e.LeftButton==MouseButtonState.Pressed&&(e.GetPosition(tile)-first.Value).Length>6){
                            first=null;tile.ReleaseMouseCapture();PinDrop.Begin(tile,file);
                        }
                    };
                    tile.MouseLeftButtonUp+=delegate{first=null;tile.ReleaseMouseCapture();};
                    tile.LostMouseCapture+=delegate{first=null;};
                    tile.MouseRightButtonUp+=delegate{FileMenu(null,file,tile,true);};
                    tile.KeyDown+=delegate(object s,KeyEventArgs e){if(e.Key==Key.Enter)Open(file,false);};
                    win.Content=tile;loose[file]=win;
                }
                win.Left=x;win.Top=y;if(!win.IsVisible)win.Show();
                if(index==files.Count)return;
            }
            // If the workspace is full, make the actual desktop accessible.
            ClearLoose();RestoreIcons(true);soloActive=false;
        }
    }
}
