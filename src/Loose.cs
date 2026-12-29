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
        // Keep input, hit testing and focus per tile, but share one layered HWND per run.
        sealed class LooseCell{
            internal Window Owner;
            internal Border Content;
            internal Rect Bounds;
        }
        readonly Dictionary<string,LooseCell> loose=new Dictionary<string,LooseCell>(Organizer.Paths);
        readonly List<Window> runs=new List<Window>();
        int loosePage,loosePages=1,looseSize;
        Border pageControl;
        void ClearLoose(){
            foreach(var w in runs)w.Close();
            runs.Clear();loose.Clear();loosePage=0;loosePages=1;pageControl=null;
        }
        void ChangePage(int delta){
            if(loosePages<=1||EditingFile!=null||PinDrop.Internal)return;
            ClearChoices();loosePage=(loosePage+loosePages+delta)%loosePages;SyncLoose();
            if(pageControl!=null)pageControl.Focus();
        }
        Window Column(int i,Rect first,int rows){
            Window win;
            if(i>=runs.Count){
                win=new Window{ShowActivated=false,ShowInTaskbar=false,Content=new Canvas()};
                Ui.WindowBase(win,first.Width,first.Height);win.WindowStartupLocation=WindowStartupLocation.Manual;
                win.DpiChanged+=delegate{ScreenChanged();};
                win.SourceInitialized+=delegate{
                    Shell.Attach(win);
                    // Static columns need no dedicated hardware rendering buffers.
                    var source=(System.Windows.Interop.HwndSource)PresentationSource.FromVisual(win);
                    source.CompositionTarget.RenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                };
                win.PreviewKeyDown+=delegate(object s,KeyEventArgs e){
                    if(loosePages>1&&(e.Key==Key.PageUp||e.Key==Key.PageDown)){
                        e.Handled=true;ChangePage(e.Key==Key.PageUp?-1:1);
                    }else ChoiceKeys(null,e);
                };
                runs.Add(win);
            }else win=runs[i];
            double height=rows*(first.Height+4)-4;
            var bounds=new Rect(first.Left,first.Top,first.Width,height);
            var screen=DisplayArea.At(new Point(first.Left+first.Width/2,first.Top+first.Height/2));
            var previous=win.Tag as Tuple<DisplayArea,Rect>;
            if(previous==null||previous.Item1!=screen||previous.Item2!=bounds){
                screen.Place(win,bounds);
                win.Tag=Tuple.Create(screen,bounds);
            }
            if(!quiet&&!win.IsVisible){win.Show();screen.Place(win,bounds);}
            return win;
        }
        Border LooseTile(string file,int size){
            var img=new DesktopIcon(Icons,file,size);
            var name=Ui.Text(DesktopScan.Label(file),12,"White").Margin(4,5,4,0);
            name.TextWrapping=TextWrapping.Wrap;name.TextAlignment=TextAlignment.Center;name.Height=34;

            var tile=Ui.Box(Ui.Col(img,Ui.WithShadow(name)),"#01000000",5);tile.ToolTip=file;tile.Focusable=true;
            WireChoice(null,tile,name,file,()=>tile.Focus(),()=>Open(file,false));
            tile.MouseRightButtonUp+=delegate(object s,MouseButtonEventArgs e){
                tile.Focus();e.Handled=true;FileMenu(null,file,tile,true);
            };
            tile.KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.Key==Key.Enter){e.Handled=true;Open(file,false);}
                if(e.Key==Key.Apps||(e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift)){
                    e.Handled=true;FileMenu(null,file,tile,false);
                }
            };
            return tile;
        }
        static void Detach(Border tile){
            var parent=tile.Parent as Canvas;if(parent!=null)parent.Children.Remove(tile);
        }
        Border PageControl(){
            if(pageControl==null){
                var prev=Ui.Mini("\uE76B","上一页",()=>ChangePage(-1),true);
                var next=Ui.Mini("\uE76C","下一页",()=>ChangePage(1),true);
                pageControl=Ui.Box(Ui.Col(Ui.Text("",12,"White",true).Center(),Ui.Row(prev,next).Center()).Center(),"#BC142B35",6);
                pageControl.Focusable=true;
                pageControl.MouseWheel+=delegate(object s,MouseWheelEventArgs e){e.Handled=true;ChangePage(e.Delta<0?1:-1);};
            }
            var caption=(TextBlock)((StackPanel)pageControl.Child).Children[0];
            string label=(loosePage+1)+" / "+loosePages;
            if(caption.Text!=label)caption.Text=label;
            return pageControl;
        }
        internal void SyncLoose(){
            if(Quitting)return;
            if(!HidingIcons||Data.Hidden||!Data.OnlyZones){ClearLoose();return;}
            var used=new HashSet<string>(Data.Zones.SelectMany(z=>Items(z)),Organizer.Paths);
            var files=desktopFiles.Where(p=>!used.Contains(p)&&!SystemItems.Is(p)).Distinct(Organizer.Paths).ToList();
            if(files.Count==0){ClearLoose();return;}
            int size=Data.IconSize,w=size+48+Data.Spacing,h=size+50+Data.Spacing;
            var taken=Data.Zones.Select(z=>new Rect(z.Left,z.Top,z.Width,z.Collapsed?Data.BarHeight:z.Height)).ToArray();
            var slots=new List<Rect>();
            foreach(var a in Screens())
            for(double x=a.Left+6;x+w<=a.Right&&slots.Count<files.Count;x+=w+4)
            for(double y=a.Top+6;y+h<=a.Bottom&&slots.Count<files.Count;y+=h+4){
                var cell=new Rect(x,y,w,h);if(!taken.Any(r=>r.IntersectsWith(cell)))slots.Add(cell);
            }
            bool overflow=files.Count>slots.Count;
            int capacity=slots.Count-(overflow?1:0);
            if(capacity<=0){ClearLoose();RestoreIcons(true);soloActive=false;return;}
            if(looseSize!=size){ClearLoose();looseSize=size;}
            loosePages=(files.Count+capacity-1)/capacity;
            loosePage=Math.Min(loosePage,loosePages-1);
            var page=files.Skip(loosePage*capacity).Take(capacity).ToArray();
            foreach(var key in loose.Keys.Except(page,Organizer.Paths).ToArray()){
                Detach(loose[key].Content);loose.Remove(key);if(scope==null)chosen.Remove(key);
            }
            if(!overflow&&pageControl!=null){Detach(pageControl);pageControl=null;}
            int run=0;
            for(int i=0;i<slots.Count;){
                int end=i+1;
                while(end<slots.Count&&slots[end].X==slots[i].X&&slots[end].Y==slots[end-1].Bottom+4)end++;
                if(i>=page.Length&&end<=capacity){i=end;continue;}
                Window win=Column(run++,slots[i],end-i);
                var canvas=(Canvas)win.Content;
                for(int j=i;j<end;j++){
                    Border tile;
                    if(j==capacity)tile=PageControl();
                    else if(j>=page.Length)continue;
                    else{
                        LooseCell cell;
                        if(!loose.TryGetValue(page[j],out cell)){
                            cell=new LooseCell{Content=LooseTile(page[j],size)};loose.Add(page[j],cell);
                        }
                        cell.Bounds=slots[j];cell.Owner=win;tile=cell.Content;
                    }
                    if(tile.Parent!=canvas){Detach(tile);canvas.Children.Add(tile);}
                    if(tile.Width!=w)tile.Width=w;if(tile.Height!=h)tile.Height=h;
                    double top=slots[j].Y-slots[i].Y;
                    if(Canvas.GetTop(tile)!=top)Canvas.SetTop(tile,top);
                }
                if(!quiet&&!win.IsVisible)win.Show();
                i=end;
            }
            while(runs.Count>run){runs[run].Close();runs.RemoveAt(run);}
        }
    }
}
