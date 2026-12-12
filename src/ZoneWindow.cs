using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Freeworker
{
    internal sealed class ZoneWindow:Window
    {
        const int PageSize=96;
        readonly Host host;
        readonly Zone zone;
        readonly Border panel,header;
        readonly Grid root=new Grid();
        internal readonly ZoneGlass Glass;
        readonly DockPanel dock=new DockPanel();
        readonly List<Thumb> grips=new List<Thumb>();
        internal Func<System.Drawing.Point> Pointer=()=>System.Windows.Forms.Cursor.Position;
        int wheelRemainder;
        readonly WrapPanel tiles=new WrapPanel();
        readonly ScrollViewer viewer;
        readonly Border pager;
        readonly TextBlock pageText;
        readonly Border highlight;
        public int Page;
        public bool Changing;
        int pages=1;
        Button more;
        public ZoneWindow(Host app,Zone z)
        {
            host=app; zone=z;
            Ui.WindowBase(this,z.Width,z.Height);
            Title="freeworker · "+zone.Title;
            ShowInTaskbar=false;ShowActivated=false;WindowStartupLocation=WindowStartupLocation.Manual;
            SourceInitialized+=delegate{Shell.Attach(this);};
            header=Ui.Box(null,"Transparent",ZoneGlass.Radius-1);
            header.Height=46; header.MouseLeftButtonDown+=DragHeader;
            DockPanel.SetDock(header,Dock.Top);dock.Children.Add(header);
            pageText=Ui.Text("",11,"White").Margin(4,0,4);
            pager=Ui.Box(Ui.Row(Ui.Mini("\uE76B","上一页",()=>Turn(-1),true),pageText,Ui.Mini("\uE76C","下一页",()=>Turn(1),true)).Center(),"Transparent");
            DockPanel.SetDock(pager,Dock.Bottom);dock.Children.Add(pager);
            viewer=new ScrollViewer { HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility=ScrollBarVisibility.Hidden, Background=Brushes.Transparent, Margin=new Thickness(6,5,6,10),
                PanningMode=PanningMode.VerticalOnly, CanContentScroll=false };
            viewer.Content=tiles;dock.Children.Add(viewer);
            panel=Ui.Box(dock,"Transparent",ZoneGlass.Radius);
            panel.BorderBrush=Brushes.Transparent; panel.BorderThickness=new Thickness(1);
            root.Children.Add(panel);
            for(int x=-1;x<=1;x++)
                for(int y=-1;y<=1;y++)
                    if(x!=0 || y!=0)AddGrip(x,y);
            highlight=Ui.Box(Ui.Text("松开鼠标，添加到分区",15,"White",true).Center(),"#D84648BD",ZoneGlass.Radius);
            highlight.IsHitTestVisible=false;highlight.Visibility=Visibility.Collapsed;
            Panel.SetZIndex(highlight,3);
            root.Children.Add(highlight);
            Glass=new ZoneGlass(root,46);Content=Glass;
            AllowDrop=true;
            PreviewMouseWheel+=ChangeIconSize;
            DragOver+=Over;DragLeave+=delegate{Glass.Dragging(false);highlight.Visibility=Visibility.Collapsed;panel.BorderBrush=Brushes.Transparent;};Drop+=Dropped;
            MouseRightButtonUp+=delegate(object s, MouseButtonEventArgs e){
                if(!e.Handled){host.ZoneMenu(zone,panel,true);e.Handled=true;}
            };
            PreviewKeyDown+=delegate(object s,KeyEventArgs e){
                if(e.Key==Key.F2){host.Rename(zone);e.Handled=true;}
                if(e.Key==Key.F5){host.Refresh();e.Handled=true;}
                if(e.Key==Key.PageDown && pages>1){Turn(1);e.Handled=true;}
                if(e.Key==Key.PageUp && pages>1){Turn(-1);e.Handled=true;}
            };
            Render();
        }
        public void ApplyPosition()
        {
            if(Changing)return;
            Left=zone.Left;Top=zone.Top;Width=zone.Width;Height=zone.Collapsed ? 48 : zone.Height;
        }
        void DragHeader(object sender, MouseButtonEventArgs e)
        {
            if(!Ui.HeaderHit(e.OriginalSource))return;
            if(e.ClickCount==2){host.Fold(zone);e.Handled=true;return;}
            if(host.Data.Locked || e.LeftButton!=MouseButtonState.Pressed)return;
            Changing=true;
            try { DragMove(); }
            catch(InvalidOperationException){}
            finally { Changing=false;SavePosition(); }
        }
        void SavePosition()
        {
            zone.Left=Left;zone.Top=Top;zone.Width=Width;
            if(!zone.Collapsed) zone.Height=Height;
            Organizer.Clamp(zone,Host.Screens()); ApplyPosition();host.Schedule();
        }
        void AddGrip(int x,int y)
        {
            var grip=Ui.ResizeGrip(x,y);
            grip.Tag=new Vector(x,y);
            var origin=new System.Drawing.Point();
            var start=new Rect(); var area=new Rect();var scale=Matrix.Identity;
            bool active=false;
            grip.DragStarted+=delegate{
                if(host.Data.Locked || (zone.Collapsed&&y!=0))return;
                Changing=active=true;
                origin=Pointer();start=new Rect(Left,Top,Width,Height);
                area=Host.Screens().FirstOrDefault(a=>a.Contains(Left+Width/2,Top+Height/2));
                if(area.Width==0)area=SystemParameters.WorkArea;
                scale=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            };
            grip.DragDelta+=delegate{
                if(!active || host.Data.Locked)return;
                // Keep the opposite edge still even when the window origin moves during the drag.
                var p=Pointer();
                var offset=scale.Transform(new Vector(p.X-origin.X,p.Y-origin.Y));
                var r=ResizeBounds.Compute(start,area,x,y,offset.X,offset.Y);
                if(x<0)Left=r.Left;
                if(y<0)Top=r.Top;
                if(x!=0)Width=r.Width;
                if(y!=0)Height=r.Height;
            };
            grip.DragCompleted+=delegate(object sender,DragCompletedEventArgs e){
                if(!active)return;
                Changing=active=false;
                if(e.Canceled){ApplyPosition();return;}
                SavePosition();
            };
            grips.Add(grip);root.Children.Add(grip);
        }
        void ChangeIconSize(object sender,MouseWheelEventArgs e)
        {
            if(Keyboard.Modifiers!=ModifierKeys.Control || zone.Collapsed)return;
            e.Handled=true;
            StepIconSize(e.Delta);
        }
        internal void StepIconSize(int delta)
        {
            if(Math.Sign(wheelRemainder)!=Math.Sign(delta))wheelRemainder=0;
            wheelRemainder+=delta;
            int steps=wheelRemainder/120;
            if(steps==0)return;
            wheelRemainder%=120;
            int current=zone.EffectiveIconSize(host.Data);
            int next=Math.Min(64,Math.Max(24,current+8*steps));
            if(current!=next)host.SetZoneSize(zone,next);
        }
        void Turn(int step)
        {
            Page=(Page+pages+step)%pages;
            Render();viewer.ScrollToHome();
        }
        void Over(object sender,DragEventArgs e)
        {
            e.Effects=PinDrop.Effect(e,zone);
            bool moving=e.Effects==DragDropEffects.Move;
            Glass.Dragging(true);
            highlight.Visibility=!moving && e.Effects!=DragDropEffects.None?Visibility.Visible:Visibility.Collapsed;
            panel.BorderBrush=moving?Ui.B("#C4FFFFFF"):Brushes.Transparent;
            e.Handled=true;
        }
        void Dropped(object sender,DragEventArgs e)
        {
            highlight.Visibility=Visibility.Collapsed;
            panel.BorderBrush=Brushes.Transparent;
            Glass.Dragging(false);
            string before=null;
            foreach(FrameworkElement tile in tiles.Children)
            {
                if(!tile.IsVisible || !new Rect(tile.RenderSize).Contains(e.GetPosition(tile)))continue;
                before=tile.Tag as string;break;
            }
            PinDrop.Receive(e,host,zone,before);
        }
        public void Tint()
        {
            Glass.Apply(host.Data,zone.Color);
        }
        public void Render()
        {
            ApplyPosition();Tint(); Title="freeworker · "+zone.Title;
            header.Cursor=host.Data.Locked?Cursors.Arrow:Cursors.SizeAll;
            header.Background=Brushes.Transparent;
            var items=host.Items(zone);
            var tools=Ui.Row();
            if(host.Kind(zone)=="目录离线")tools.Children.Add(Ui.Text("离线",12,"#DDE6FA").Margin(0,0,5));
            tools.Children.Add(Ui.Mini(zone.Collapsed?"\uE70D":"\uE70E",zone.Collapsed?"展开":"折叠",()=>host.Fold(zone),true));
            if(Organizer.Mirror(zone))tools.Children.Add(Ui.Mini("\uE8B7","打开源文件夹",()=>host.Open(zone.Folder,false),true));
            else tools.Children.Add(Ui.Mini("\uE710","添加文件",()=>host.AddFiles(zone),true));
            more=Ui.Mini("\uE712","分区选项",()=>host.ZoneMenu(zone,more,false),true);tools.Children.Add(more);
            var caption=Ui.Text(zone.Title,14,"White",true).Margin(0,0,4);
            caption.ToolTip=zone.Title+"   ·   "+host.Kind(zone);
            header.Child=Ui.LineUp(null,tools,caption).Margin(16,0,9);
            foreach(var grip in grips)
                grip.Visibility=host.Data.Locked||(zone.Collapsed&&((Vector)grip.Tag).Y!=0)?Visibility.Collapsed:Visibility.Visible;
            viewer.Visibility=zone.Collapsed?Visibility.Collapsed:Visibility.Visible;
            pages=Math.Max(1,(items.Count+PageSize-1)/PageSize); Page=Math.Min(Page,pages-1);
            pager.Visibility=pages>1&&!zone.Collapsed?Visibility.Visible:Visibility.Collapsed;
            pageText.Text=(Page+1)+" / "+pages;
            tiles.Children.Clear();
            if(zone.Collapsed)return;
            if(items.Count==0)
            {
                string msg=Organizer.Mirror(zone)?host.FolderStatus(zone):"拖入文件、文件夹或快捷方式";
                var tip=Ui.Col(Ui.Glyph(Organizer.Mirror(zone)?"\uE8B7":"\uE896",26,Ui.Light[zone.Color]),
                    Ui.Text(msg,13,"#EFF4FF").Center().Margin(0,8)).Center();
                viewer.Content=tip;viewer.VerticalContentAlignment=VerticalAlignment.Center;
                return;
            }
            viewer.VerticalContentAlignment=VerticalAlignment.Top;
            viewer.Content=tiles;
            foreach(string path in items.Skip(Page*PageSize).Take(PageSize)) tiles.Children.Add(Tile(path));
        }
        FrameworkElement Tile(string path)
        {
            int size=zone.EffectiveIconSize(host.Data);
            int width=size+48;
            var img=new Image {Width=size,Height=size,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center};
            RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);
            host.Icons.Get(path,img);
            var name=Ui.Text(DesktopScan.Label(path),12,"White").Margin(4,5,4,0);name.TextWrapping=TextWrapping.Wrap;
            name.TextAlignment=TextAlignment.Center;name.Height=34;name.LineHeight=16;
            var fallback=Ui.Glyph("\uE7C3",size*0.8,Ui.Light[zone.Color]);
            var artwork=new Grid {Height=size,Width=size};
            if(img.Source==null)
            {
                artwork.Children.Add(fallback);
                fallback.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("Source"){
                    Source=img,Converter=new MissingIconVisibility()});
            }
            artwork.Children.Add(img);
            var col=Ui.Col(artwork,name);
            var icon=Ui.Box(col,"Transparent",8);
            icon.ToolTip=SystemItems.Label(path)??path;icon.Tag=path;icon.Width=width;icon.Height=size+50;
            icon.Cursor=Cursors.Hand;icon.Focusable=true;icon.FocusVisualStyle=null;
            System.Windows.Automation.AutomationProperties.SetName(icon,DesktopScan.Label(path));
            icon.GotKeyboardFocus+=delegate{icon.Background=Ui.B("#34FFFFFF");};
            icon.LostKeyboardFocus+=delegate{ icon.Background=Ui.B("#00FFFFFF");};
            icon.MouseEnter+=delegate{icon.Background=Ui.B("#28FFFFFF");};
            icon.MouseLeave+=delegate{icon.Background=Ui.B(icon.IsKeyboardFocused?"#34FFFFFF":"#00FFFFFF");};
            Point? start=null;
            icon.MouseLeftButtonDown+=delegate(object s, MouseButtonEventArgs e){
                icon.Focus();e.Handled=true;
                if(e.ClickCount==2){start=null;host.Open(path,false);}
                else if(icon.CaptureMouse())start=e.GetPosition(icon);
            };
            icon.MouseLeftButtonUp+=delegate{start=null;icon.ReleaseMouseCapture();};
            icon.LostMouseCapture+=delegate{start=null;};
            icon.MouseMove+=delegate(object s,MouseEventArgs e){
                if(e.LeftButton!=MouseButtonState.Pressed){start=null;icon.ReleaseMouseCapture();return;}
                if(!start.HasValue || (e.GetPosition(icon)-start.Value).Length<6) return;
                start=null;
                icon.ReleaseMouseCapture();PinDrop.Begin(icon,path);
            };
            icon.MouseRightButtonUp+=delegate(object s, MouseButtonEventArgs e){
                e.Handled=true; host.FileMenu(zone,path,icon,true);
            };
            icon.KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.Key==Key.Enter){e.Handled=true;host.Open(path,false);}
                if(e.Key==Key.Apps){e.Handled=true;host.FileMenu(zone,path,icon,false);}
                if(e.Key==Key.Delete && !Organizer.Mirror(zone)){e.Handled=true;host.Unpin(zone,path);}
            };
            return icon;
        }
        sealed class MissingIconVisibility:System.Windows.Data.IValueConverter
        {
            public object Convert(object value,Type target,object parameter,System.Globalization.CultureInfo culture)
            {return value==null?Visibility.Visible:Visibility.Collapsed;}
            public object ConvertBack(object value,Type target,object parameter,System.Globalization.CultureInfo culture)
            {throw new NotSupportedException();}
        }
    }
}
