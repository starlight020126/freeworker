using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Freeworker {
    internal sealed partial class ZoneWindow {

        internal static Rect SnapTo(Layout data,Zone self,Rect box,Rect area){
            if(!data.Snap)return box;
            double dx=11,dy=11;
            Action<double> x=v=>{if(Math.Abs(v)<Math.Abs(dx))dx=v;};
            Action<double> y=v=>{if(Math.Abs(v)<Math.Abs(dy))dy=v;};
            foreach(var z in data.Zones){
                if(z==self)continue;
                var r=new Rect(z.Left,z.Top,z.Width,z.Collapsed?data.BarHeight:z.Height);
                if(!area.IntersectsWith(r))continue;
                double horizontal=Math.Max(box.Left-r.Right,r.Left-box.Right);
                double vertical=Math.Max(box.Top-r.Bottom,r.Top-box.Bottom);
                if(vertical<=80){
                    x(r.Left-box.Left);x(r.Right-box.Right);
                    x(r.Right+12-box.Left);x(r.Left-12-box.Right);
                }
                if(horizontal<=80){
                    y(r.Top-box.Top);y(r.Bottom-box.Bottom);
                    y(r.Bottom+12-box.Top);y(r.Top-12-box.Bottom);
                }
            }
            x(area.Left+22-box.Left);x(area.Right-22-box.Right);
            y(area.Top+22-box.Top);y(area.Bottom-22-box.Bottom);
            box.Offset(Math.Abs(dx)<=10?dx:0,Math.Abs(dy)<=10?dy:0);
            return box;
        }
        void FinishMove(){
            if(host.Data.Snap&&(Keyboard.Modifiers&ModifierKeys.Alt)==0){
                var area=Host.Screens().FirstOrDefault(a=>a.Contains(Left+Width/2,Top+16));
                if(area.Width>0){
                    var target=SnapTo(host.Data,zone,new Rect(Left,Top,Width,Height),area);
                    if(target.Left!=Left)Left=target.Left;
                    if(target.Top!=Top)Top=target.Top;
                }
            }
            SavePosition();
        }
    }
    internal sealed partial class Host {
        public void BarSize(int height){
            Data.BarHeight=Math.Max(32,Math.Min(60,height));
            var screens=Screens();
            foreach(var pair in windows){Organizer.Clamp(pair.Key,screens,Data.BarHeight);pair.Value.ApplyPosition();}
            Schedule();
        }
        [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(System.Drawing.Point p);
        [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flag);

        readonly DispatcherTimer drawTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(45)};
        bool down,manual;
        Point? origin;
        Rect workArea;
        Window outline,shield;
        Window offer;
        Button createButton;
        void CancelDraw(){
            origin=null;manual=false;
            if(outline!=null){outline.Close();outline=null;}
            if(shield!=null){shield.Close();shield=null;}
            if(offer!=null){var old=offer;offer=null;createButton=null;old.Close();}
        }
        static Window Layer(Rect r,UIElement child){
            var win=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,ResizeMode=ResizeMode.NoResize,
                Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Left=r.Left,Top=r.Top,
                Width=r.Width,Height=r.Height,Content=child};
            win.Show();return win;
        }
        public void StartDrawing(){
            if(Data.Locked){Info("请先解锁布局。");return;}
            CancelDraw();hub.Hide();manual=true;
            var screens=Screens();Rect all=screens.Aggregate((a,b)=>Rect.Union(a,b));
            var panel=Ui.Box(Ui.Box(Ui.Text("按住左键框选分区   ·   Esc 取消",15,"White",true),"#E01D2340",8,14).Center(),"#240C1636");
            shield=Layer(all,panel);shield.Cursor=Cursors.Cross;shield.Activate();down=false;
        }
        internal static Rect DrawBounds(Point a,Point b,Rect area){
            var r=new Rect(a,b);r.Intersect(area);
            if(r.IsEmpty||r.Width<48||r.Height<36)return Rect.Empty;
            double w=Math.Min(area.Width,Math.Max(244,r.Width)),h=Math.Min(area.Height,Math.Max(160,r.Height));
            return new Rect(Math.Min(r.Left,area.Right-w),Math.Min(r.Top,area.Bottom-h),w,h);
        }
        bool extend;
        string[] prior;
        bool BoxSelect(Rect box){
            var hits=loose.Where(p=>box.IntersectsWith(new Rect(p.Value.Left,p.Value.Top,p.Value.Width,p.Value.Height))).Select(p=>p.Key).ToArray();
            if(scope!=null||!chosen.SetEquals(prior.Concat(hits))){
                scope=null;chosen.Clear();chosen.UnionWith(prior);chosen.UnionWith(hits);
                anchor=OrderFor(null).FirstOrDefault(chosen.Contains);PaintChoices();
            }
            return hits.Length>0;
        }
        void DrawTick(object sender,EventArgs e){
            if(offer!=null)return;
            if(!manual&&!origin.HasValue&&(Data==null||!HidingIcons||Data.Hidden)){down=false;return;}
            bool pressed=(GetAsyncKeyState(1)&0x8000)!=0;
            bool start=pressed&&!down;down=pressed;

            if(!manual&&!origin.HasValue&&!start)return;
            if(Quitting||(manual&&Data.Locked)||(!manual&&(!HidingIcons||Data.Hidden))||(GetAsyncKeyState(27)&0x8000)!=0||
                (manual&&shield!=null&&!shield.IsActive)){if(manual||origin.HasValue)CancelDraw();return;}
            if(!origin.HasValue&&!start)return;
            var mouse=System.Windows.Forms.Cursor.Position;
            double scale=HwndSource.FromHwnd(hwnd).CompositionTarget.TransformFromDevice.M11;
            var here=new Point(mouse.X*scale,mouse.Y*scale);
            if(start){
                if(!manual&&(!Shell.IsDesktop(GetAncestor(WindowFromPoint(mouse),2))||(Keyboard.Modifiers&~(ModifierKeys.Control|ModifierKeys.Shift))!=0))return;
                workArea=Screens().FirstOrDefault(a=>a.Contains(here));
                if(workArea.Width<=0)return;
                origin=here;
                if(!manual){
                    extend=Keyboard.Modifiers!=ModifierKeys.None;
                    prior=extend&&scope==null?chosen.ToArray():new string[0];
                    if(!extend)ClearChoices();
                }
                return;
            }
            if(!origin.HasValue)return;
            Rect rect=DrawBounds(origin.Value,here,workArea);
            bool create=manual;
            if(!manual){
                var raw=new Rect(origin.Value,here);raw.Intersect(workArea);
                if((origin.Value-here).Length<4)raw=Rect.Empty;
                bool hit=BoxSelect(raw);
                create=!hit&&!extend&&Data.DrawZone&&!Data.Locked;
                if(pressed)rect=raw.Width>0&&raw.Height>0?raw:Rect.Empty;
            }
            if(pressed){
                if(rect.IsEmpty){if(outline!=null)outline.Hide();return;}
                if(outline==null){
                    var label=Ui.Text("",14,"White",true).Center();
                    var frame=Ui.Box(label,"#494C79DB",6);frame.BorderBrush=Ui.B("#C8E6FF");frame.BorderThickness=new Thickness(2);
                    outline=Layer(rect,frame);
                }
                outline.Left=rect.Left;outline.Top=rect.Top;outline.Width=rect.Width;outline.Height=rect.Height;
                ((TextBlock)((Border)outline.Content).Child).Text=manual?Math.Round(rect.Width)+" × "+Math.Round(rect.Height):"";
                if(!outline.IsVisible)outline.Show();return;
            }
            CancelDraw();
            if(create&&!rect.IsEmpty)OfferDraw(rect);
        }
        void OfferDraw(Rect rect){
            CancelDraw();
            var screens=Screens();
            Rect all=screens.Aggregate((a,b)=>Rect.Union(a,b));
            var surface=new Canvas{Background=Ui.B("#01000000")};
            var win=Layer(all,surface);offer=win;
            var cursor=System.Windows.Forms.Cursor.Position;
            var pos=surface.PointFromScreen(new Point(cursor.X,cursor.Y));
            var area=screens.FirstOrDefault(a=>a.Contains(rect.Left+rect.Width/2,rect.Top+rect.Height/2));
            if(area.Width<=0)area=screens[0];
            var button=Ui.Btn("在此新建分区",delegate{
                if(offer!=win)return;
                CancelDraw();Dispatcher.BeginInvoke(new Action(()=>CreateAt(rect)));
            },"White",Ui.Ink,"#EAEAFE",40,12);
            createButton=button;button.Width=158;
            var frame=Ui.Box(button,"White",8,2);
            Canvas.SetLeft(frame,Math.Max(area.Left-all.Left,Math.Min(pos.X+4,area.Right-all.Left-162)));
            Canvas.SetTop(frame,Math.Max(area.Top-all.Top,Math.Min(pos.Y+4,area.Bottom-all.Top-44)));
            surface.Children.Add(frame);
            win.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e){
                if(offer!=win|| (e.ChangedButton==MouseButton.Left&&e.OriginalSource is DependencyObject&&button.IsAncestorOf((DependencyObject)e.OriginalSource)))return;
                e.Handled=true;down=e.ChangedButton==MouseButton.Left;CancelDraw();
            };
            win.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape&&offer==win){e.Handled=true;CancelDraw();}
            };
            win.Deactivated+=delegate{if(offer==win)CancelDraw();};
            win.Activate();button.Focus();
        }
        internal void CreateAt(Rect rect){
            if(Data.Locked||rect.IsEmpty)return;
            var z=new Zone{Title="新分区",Color=Data.Zones.Count%6,Left=rect.Left,Top=rect.Top,Width=rect.Width,Height=rect.Height};
            Data.Zones.Add(z);Data.Hidden=false;Update(true);
            windows[z].Activate();windows[z].BeginTitleEdit();
        }
    }
}
