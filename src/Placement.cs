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
                    y(r.Bottom+4-box.Top);y(r.Top-4-box.Bottom);
                }
            }
            x(area.Left+22-box.Left);x(area.Right-22-box.Right);
            y(area.Top+22-box.Top);y(area.Bottom-22-box.Bottom);
            box.Offset(Math.Abs(dx)<=10?dx:0,Math.Abs(dy)<=10?dy:0);
            return box;
        }
        [DllImport("user32.dll",EntryPoint="GetAsyncKeyState")]
        static extern short KeyStateNow(int key);
        static bool AltHeld(){return (KeyStateNow(0x12)&0x8000)!=0;}
        internal static double MatchRight(Layout data,Zone self,Rect box,Rect area,bool dragging=false){
            double best=double.MaxValue,width=dragging?double.NaN:box.Width;
            foreach(var z in data.Zones){
                if(z==self||z.Top>=box.Top||z.Top<area.Top)continue;
                double overlap=Math.Min(box.Right,z.Left+z.Width)-Math.Max(box.Left,z.Left);
                if(overlap<Math.Min(box.Width,z.Width)*0.5)continue;
                double bottom=z.Top+(z.Collapsed?data.BarHeight:z.Height);
                double gap=box.Top-bottom;
                double right=z.Left+z.Width;
                if(gap< -16||gap>=best||right>area.Right||right-box.Left<244)continue;
                best=gap;width=right-box.Left;
            }
            return width;
        }
        internal static Rect AlignResize(Layout data,Zone self,Rect start,Rect box,Rect area,int x,int y){
            if(!data.Snap)return box;
            double dx=17,dy=9;
            double edgeX=x<0?box.Left:box.Right,edgeY=y<0?box.Top:box.Bottom;
            Action<double> pickX=t=>{
                double d=t-edgeX;
                if(Math.Abs(d)<Math.Abs(dx)&&box.Width+x*d>=244&&t>=area.Left&&t<=area.Right)dx=d;
            };
            if(x>0)pickX(start.Left+MatchRight(data,self,start,area,true));
            Action<double> pickY=t=>{
                double d=t-edgeY;
                if(Math.Abs(d)<Math.Abs(dy)&&box.Height+y*d>=128&&t>=area.Top&&t<=area.Bottom)dy=d;
            };
            foreach(var z in data.Zones){
                if(z==self)continue;
                var r=new Rect(z.Left,z.Top,z.Width,z.Collapsed?data.BarHeight:z.Height);
                if(!area.IntersectsWith(r))continue;
                if(x<0&&(Math.Max(box.Top-r.Bottom,r.Top-box.Bottom)<=80||
                    Math.Abs(x>0?box.Left-r.Left:box.Right-r.Right)<=1)){
                    pickX(x>0?r.Right:r.Left);pickX(x>0?r.Left-12:r.Right+12);
                }
                if(y!=0&&Math.Max(box.Left-r.Right,r.Left-box.Right)<=80){
                    pickY(y>0?r.Bottom:r.Top);pickY(y>0?r.Top-4:r.Bottom+4);
                }
            }
            // Right-edge resizing follows only the nearest zone above.
            if(Math.Abs(dx)<=16){
                if(x<0)box.X+=dx;
                box.Width+=x*dx;
            }
            if(Math.Abs(dy)<=8&&Math.Abs(box.Height+y*dy-start.Height)>0.5){
                if(y<0)box.Y+=dy;
                box.Height+=y*dy;
            }
            return box;
        }
        void FinishMove(){
            var device=DisplayArea.Actual(this);
            if(device.IsEmpty){ApplyPosition();return;}
            monitor=DisplayArea.Containing(device);
            var pos=monitor.ToLayout(device.Location);
            var area=monitor.Work;
            var target=new Rect(pos.X,pos.Y,zone.Width,Height);
            if(host.Data.Snap&&!AltHeld()){
                target=SnapTo(host.Data,zone,target,area);
                var above=host.Data.Zones.Where(z=>z!=zone&&Math.Abs(z.Left-target.Left)<=2&&z.Top<target.Top&&area.Contains(z.Left+6,z.Top+6))
                    .OrderByDescending(z=>z.Top).FirstOrDefault();
                if(above!=null){
                    double gap=target.Top-above.Top-(above.Collapsed?host.Data.BarHeight:above.Height);
                    if(gap>=-2&&gap<=24&&above.Left+above.Width-target.Left>=244)target.Width=above.Left+above.Width-target.Left;
                }
            }
            deskX=Math.Max(area.Left,Math.Min(area.Right-target.Width,target.Left));
            deskY=Math.Max(area.Top,Math.Min(area.Bottom-target.Height,target.Top));
            Width=target.Width;
            SavePosition();
            if(host.Data.Snap&&!AltHeld())host.FitStack(zone);
        }
    }
    internal sealed partial class Host {
        internal static void AlignBelow(Layout data,Zone head){
            double bottom=head.Top+(head.Collapsed?data.BarHeight:head.Height);
            foreach(var z in data.Zones.OrderBy(t=>t.Top)){
                if(z==head||z.Top<bottom-2||Math.Abs(z.Left-head.Left)>2)continue;
                if(z.Top-bottom>24)break;
                z.Width=head.Left+head.Width-z.Left;
                if(z.Width<244){z.Left=head.Left;z.Width=head.Width;}
                bottom=z.Top+(z.Collapsed?data.BarHeight:z.Height);
            }
        }
        internal void FitStack(Zone head){
            if(!Data.Zones.Any(z=>z!=head&&z.Top<head.Top&&Math.Abs(z.Left-head.Left)<=2))
                AlignBelow(Data,head);
            foreach(var item in windows)
                if(item.Key!=head&&item.Value.Width!=item.Key.Width)item.Value.Width=item.Key.Width;
            SyncLoose();Schedule();
        }
        public void BarSize(int height){
            Data.BarHeight=Math.Max(32,Math.Min(60,height));
            var screens=Screens();
            foreach(var pair in windows){Organizer.Clamp(pair.Key,screens,Data.BarHeight);pair.Value.ApplyPosition();}
            SyncLoose();Schedule();
        }
        [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(System.Drawing.Point p);
        [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint flag);

        readonly DispatcherTimer drawTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
        bool down,manual;
        Point? origin;
        Rect workArea;DisplayArea drawScreen;
        Window outline,shield;
        readonly System.Collections.Generic.List<Window> otherLayers=new System.Collections.Generic.List<Window>();
        Window offer;
        Button createButton;
        void SyncDrawTimer(){
#if !TESTING
            bool needed=!Quitting&&(manual||(HidingIcons&&!Data.Hidden));
            if(needed!=drawTimer.IsEnabled)drawTimer.IsEnabled=needed;
            if(!needed){down=false;lastTap=0;}
#endif
        }
        void CancelDraw(){
            origin=null;manual=false;SyncDrawTimer();
            var extras=otherLayers.ToArray();otherLayers.Clear();
            foreach(var extra in extras)extra.Close();
            if(outline!=null){outline.Close();outline=null;}
            if(shield!=null){shield.Close();shield=null;}
            if(offer!=null){var old=offer;offer=null;createButton=null;old.Close();}
        }
        static Window Layer(Rect r,UIElement child){
            var win=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,ResizeMode=ResizeMode.NoResize,
                Background=Brushes.Transparent,ShowInTaskbar=false,ShowActivated=false,Left=r.Left,Top=r.Top,
                Width=r.Width,Height=r.Height,Content=child};
            var screen=DisplayArea.At(new Point(r.Left+r.Width/2,r.Top+r.Height/2));
            screen.Place(win,r);win.Show();screen.Place(win,r);return win;
        }
        static Point MousePosition(){var m=System.Windows.Forms.Cursor.Position;return new Point(m.X,m.Y);}
        public void StartDrawing(){
            if(Data.Locked){Info("请先解锁布局。");return;}
            CancelDraw();hub.Hide();manual=true;SyncDrawTimer();
            Rect all=DisplayArea.AtPixel(MousePosition()).Work;
            foreach(var d in DisplayArea.All.Where(item=>item.Work!=all)){
                var extra=Layer(d.Work,Ui.Box(null,"#240C1636",0));
                extra.Cursor=Cursors.Cross;otherLayers.Add(extra);
            }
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
            var hits=loose.Where(p=>box.IntersectsWith(p.Value.Bounds)).Select(p=>p.Key).ToArray();
            if(scope!=null||!chosen.SetEquals(prior.Concat(hits))){
                scope=null;chosen.Clear();chosen.UnionWith(prior);chosen.UnionWith(hits);
                anchor=OrderFor(null).FirstOrDefault(chosen.Contains);PaintChoices();
            }
            return hits.Length>0;
        }
        int lastTap;Point lastPoint;
        void DrawTick(object sender,EventArgs e){
            if(offer!=null)return;
            if(!manual&&!origin.HasValue&&(Data==null||!HidingIcons||Data.Hidden)){down=false;return;}
            bool pressed=(GetAsyncKeyState(1)&0x8000)!=0;
            bool start=pressed&&!down;down=pressed;

            if(!manual&&!origin.HasValue&&!start)return;
            if(Quitting||(manual&&Data.Locked)||(!manual&&(!HidingIcons||Data.Hidden))||(GetAsyncKeyState(27)&0x8000)!=0||
                (manual&&shield!=null&&!shield.IsActive&&!otherLayers.Any(layer=>layer.IsActive))){if(manual||origin.HasValue)CancelDraw();return;}
            if(!origin.HasValue&&!start)return;
            var mouse=System.Windows.Forms.Cursor.Position;
            var physical=new Point(mouse.X,mouse.Y);
            if(start||drawScreen==null)drawScreen=DisplayArea.AtPixel(physical);
            var here=drawScreen.ToLayout(physical);
            if(start){
                if(!manual&&(!Shell.IsDesktop(GetAncestor(WindowFromPoint(mouse),2))||(Keyboard.Modifiers&~(ModifierKeys.Control|ModifierKeys.Shift))!=0))return;
                workArea=drawScreen.Work;if(!workArea.Contains(here))return;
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
            if(!pressed&&!manual&&!extend&&Data.DoubleHide&&HidingIcons&&(origin.Value-here).Length<4){
                int now=Environment.TickCount;
                if(lastTap!=0&&unchecked((uint)(now-lastTap))<=System.Windows.Forms.SystemInformation.DoubleClickTime&&(here-lastPoint).Length<5){
                    lastTap=0;CancelDraw();ToggleQuiet();return;
                }
                lastTap=now;lastPoint=here;
            }
            if(quiet){if(!pressed)CancelDraw();return;}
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
                drawScreen.Place(outline,rect);
                ((TextBlock)((Border)outline.Content).Child).Text=manual?Math.Round(rect.Width)+" × "+Math.Round(rect.Height):"";
                if(!outline.IsVisible)outline.Show();return;
            }
            bool focusSelection=!manual&&scope==null&&chosen.Count>0;
            CancelDraw();
            if(focusSelection)FocusLooseSelection();
            if(create&&!rect.IsEmpty)OfferDraw(rect);
        }
        void FocusLooseSelection(){
            var first=OrderFor(null).FirstOrDefault(chosen.Contains);
            if(first==null)return;
            var win=loose[first].Owner;
            if(!win.IsVisible)return;
            win.Activate();
            loose[first].Content.Focus();
        }
        void OfferDraw(Rect rect){
            CancelDraw();
            var screens=Screens();
            Rect all=DisplayArea.At(new Point(rect.Left+rect.Width/2,rect.Top+rect.Height/2)).Work;
            foreach(var d in DisplayArea.All.Where(item=>item.Work!=all)){
                var extra=Layer(d.Work,Ui.Box(null,"#01000000",0));
                extra.PreviewMouseDown+=delegate(object sender,MouseButtonEventArgs e){
                    e.Handled=true;down=e.ChangedButton==MouseButton.Left;CancelDraw();
                };
                otherLayers.Add(extra);
            }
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
            Remember();Data.Zones.Add(z);Data.Hidden=false;Update(true);
            windows[z].Activate();windows[z].BeginTitleEdit();
        }
    }
}
