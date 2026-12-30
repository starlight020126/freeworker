using System;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Freeworker {
    // Window content and saved rectangles use DIPs. The desktop and mouse use physical pixels.
    // Anchor a secondary screen at its adjoining edge so its scale never shifts the primary.
    internal sealed class DisplayArea{
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(System.Drawing.Point pt,int flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int mode,out uint x,out uint y);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle,out NativeBounds bounds);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr handle,IntPtr after,int x,int y,int width,int height,uint flags);
        [StructLayout(LayoutKind.Sequential)]struct NativeBounds{public int left,top,right,bottom;}
        internal readonly Rect Pixels,Work;
        internal readonly double Scale;
        internal readonly string Device;
        internal DisplayArea(Rect pixels,double scale,double primary,string name){
            Device=name;Pixels=pixels;Scale=scale;
            double x=pixels.Right<=0?pixels.Right/primary-pixels.Width/scale:pixels.Left/primary;
            double y=pixels.Bottom<=0?pixels.Bottom/primary-pixels.Height/scale:pixels.Top/primary;
            Work=new Rect(x,y,pixels.Width/scale,pixels.Height/scale);
        }
        internal Point ToLayout(Point p){return new Point(Work.Left+(p.X-Pixels.Left)/Scale,Work.Top+(p.Y-Pixels.Top)/Scale);}
        internal Point ToPixels(Point p){return new Point(Pixels.Left+(p.X-Work.Left)*Scale,Pixels.Top+(p.Y-Work.Top)*Scale);}
        static double Dpi(Forms.Screen screen){
            try{
                var r=screen.Bounds;
                uint x,y;
                IntPtr monitor=MonitorFromPoint(new System.Drawing.Point(r.X+r.Width/2,r.Y+r.Height/2),2);
                if(GetDpiForMonitor(monitor,0,out x,out y)==0&&x>=96&&x<=768)return x/96.0;
            }catch(DllNotFoundException err){Diag.Write("DisplayArea",err);}catch(EntryPointNotFoundException err){Diag.Write("DisplayArea",err);}
            var primary=Forms.Screen.PrimaryScreen;
            return primary==null?1:Math.Max(1,primary.WorkingArea.Width/Math.Max(1,SystemParameters.WorkArea.Width));
        }
        static DisplayArea[] current;
        internal static DisplayArea[] All{get{return current??(current=Read());}}
        internal static DisplayArea[] Read(){
            var screens=Forms.Screen.AllScreens.OrderByDescending(s=>s.Primary).ToArray();
            if(screens.Length==0)return current??new[]{new DisplayArea(SystemParameters.WorkArea,1,1,"fallback")};
            double primary=Dpi(screens[0]);
            return screens.Select(s=>{
                var r=s.WorkingArea;
                return new DisplayArea(new Rect(r.X,r.Y,r.Width,r.Height),Dpi(s),primary,s.DeviceName);
            }).ToArray();
        }
        internal static bool Refresh(){
            var next=Read();
            if(All.Length==next.Length&&All.Zip(next,(a,b)=>a.Pixels==b.Pixels&&a.Scale==b.Scale&&a.Device==b.Device).All(v=>v))return false;
            current=next;return true;
        }
        // Layout files from 2.0.1 store every display in primary-screen units.
        internal static void UpgradeLayout(Layout data,DisplayArea[] displays){
            if(data.PerMonitorUnits||displays==null||displays.Length==0)return;
            double basis=displays[0].Scale;
            foreach(var z in data.Zones){
                var rect=new Rect(z.Left*basis,z.Top*basis,z.Width*basis,(z.Collapsed?data.BarHeight:z.Height)*basis);
                var d=displays.OrderByDescending(m=>{var r=Rect.Intersect(m.Pixels,rect);return r.IsEmpty?0:r.Width*r.Height;}).First();
                if(Math.Abs(d.Scale-basis)<0.001||!rect.IntersectsWith(d.Pixels))continue;
                var pos=d.ToLayout(rect.Location);
                z.Left=pos.X;z.Top=pos.Y;
                z.Width=rect.Width/d.Scale;z.Height=z.Height*basis/d.Scale;
                Organizer.Clamp(z,new[]{d.Work},data.BarHeight);
            }
            data.PerMonitorUnits=true;
        }
        internal static DisplayArea At(Point p){
            return All.FirstOrDefault(d=>d.Work.Contains(p))??All[0];
        }
        internal static DisplayArea AtPixel(Point p){
            return All.FirstOrDefault(d=>p.X>=d.Pixels.Left&&p.X<d.Pixels.Right&&p.Y>=d.Pixels.Top&&p.Y<d.Pixels.Bottom)??All[0];
        }
        internal static Rect Actual(Window window){
            NativeBounds r;
            if(!GetWindowRect(new WindowInteropHelper(window).Handle,out r))return Rect.Empty;
            return new Rect(r.left,r.top,r.right-r.left,r.bottom-r.top);
        }
        internal static DisplayArea Containing(Rect pixels){
            return All.OrderByDescending(d=>{Rect part=Rect.Intersect(d.Pixels,pixels);return part.IsEmpty?0:part.Width*part.Height;}).First();
        }
        internal void Place(Window win,Rect r){
            var p=ToPixels(r.Location);
            if(win.Width!=r.Width)win.Width=r.Width;
            if(win.Height!=r.Height)win.Height=r.Height;
            var handle=new WindowInteropHelper(win).Handle;
            if(handle==IntPtr.Zero){
                win.Left=p.X/All[0].Scale;win.Top=p.Y/All[0].Scale;
                return;
            }
            // WPF's Left/Top are relative to the current HWND DPI, not the target monitor.
            int x=(int)Math.Round(p.X),y=(int)Math.Round(p.Y);
            int w=Math.Max(1,(int)Math.Round(r.Width*Scale)),h=Math.Max(1,(int)Math.Round(r.Height*Scale));
            NativeBounds b;
            if(GetWindowRect(handle,out b)&&b.left==x&&b.top==y&&b.right-x==w&&b.bottom-y==h)return;
            SetWindowPos(handle,IntPtr.Zero,x,y,w,h,0x14);
        }
    }
}
