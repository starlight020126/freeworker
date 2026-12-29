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
    internal sealed partial class ZoneWindow:Window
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
        int lastSize=-1,lastColor=-1; string[] shown;
        readonly WrapPanel tiles=new WrapPanel();
        readonly ScrollViewer viewer;
        readonly Border pager;
        readonly TextBlock pageText;
        readonly Border highlight;
        public int Page;
        public bool Changing;
        int pages=1;
        Button more,close;
        public ZoneWindow(Host app,Zone z)
        {
            host=app; zone=z;Focusable=true;FocusVisualStyle=null;
            Ui.WindowBase(this,z.Width,z.Height);
            Title="freeworker · "+zone.Title;
            ShowInTaskbar=false;ShowActivated=false;WindowStartupLocation=WindowStartupLocation.Manual;
            SourceInitialized+=delegate{Shell.Attach(this);};
            Loaded+=delegate{if(!Changing&&!revealing)ApplyPosition();};
            DpiChanged+=delegate{host.ScreenChanged();};
            header=Ui.Box(null,"Transparent",ZoneGlass.Radius-1);
            InstallTitleBar();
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
            Glass=new ZoneGlass(root);Content=Glass;
            AllowDrop=true;
            MouseEnter+=delegate{ShowControls(true);HoverDelay(65);};
            MouseLeave+=delegate{ShowControls(false);HoverDelay(155);};
            hoverTimer.Tick+=delegate{
                if(!IsVisible){hoverTimer.Stop();return;}
                bool inside=IsMouseOver;
                if(!inside&&peeking&&revealing){
                    var p=Pointer();var local=PointFromScreen(new Point(p.X,p.Y));
                    inside=new Rect(0,0,Width,Height).Contains(local);
                    if(inside){HoverDelay(80);return;}
                }
                HoverTick(inside);
            };
            IsVisibleChanged+=delegate{if(!IsVisible){hoverTimer.Stop();peeking=false;StopReveal();}};
            Closed+=delegate{hoverTimer.Stop();};
            PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if(e.Handled||editingTitle||!IsBlank(e.OriginalSource as DependencyObject))return;
                if(e.ClickCount==2){e.Handled=true;host.Fold(zone);}
                else if(e.ClickCount==1){host.ClearChoices();Focus();}
            };
            MouseRightButtonUp+=delegate(object s,MouseButtonEventArgs e){
                if(!e.Handled&&!editingTitle&&IsBlank(e.OriginalSource as DependencyObject)){
                    host.ClearChoices();host.SpaceMenu(zone,this);e.Handled=true;
                }
            };
            DragOver+=Over;DragLeave+=delegate{dragActive=false;HoverDelay(155);Glass.Dragging(false);highlight.Visibility=Visibility.Collapsed;panel.BorderBrush=Brushes.Transparent;};Drop+=Dropped;

            PreviewKeyDown+=delegate(object s,KeyEventArgs e){
                if(editingTitle)return;
                host.ChoiceKeys(zone,e);if(e.Handled)return;
                if(e.Key==Key.F2&&!tiles.IsKeyboardFocusWithin){BeginTitleEdit();e.Handled=true;}
                if(e.Key==Key.F5){host.Refresh();e.Handled=true;}
                if(e.Key==Key.PageDown && pages>1){Turn(1);e.Handled=true;}
                if(e.Key==Key.PageUp && pages>1){Turn(-1);e.Handled=true;}
            };
            Render();
        }
        readonly DispatcherTimer hoverTimer=new DispatcherTimer();
        bool peeking,menuActive,dragActive;
        bool Folded {get{return zone.Collapsed&&!peeking;}}
        void HoverDelay(int ms){
            hoverTimer.Stop();
            if(!zone.Collapsed||!IsVisible)return;
            hoverTimer.Interval=TimeSpan.FromMilliseconds(ms);hoverTimer.Start();
        }
        internal void HoverTick(bool inside){
            hoverTimer.Stop();
            if(!IsVisible||!zone.Collapsed)return;
            if(host.EditingFile!=null||editingTitle||Changing||menuActive||dragActive||IsMouseCaptureWithin){
                if(peeking||inside)HoverDelay(220);
                return;
            }
            if(peeking==inside)return;
            peeking=inside;Render();
        }
        internal void KeepMenu(ContextMenu menu){
            menuActive=true;Glass.Dragging(true);
            menu.Closed+=delegate{menuActive=false;Glass.Dragging(false);HoverDelay(300);};
        }
        void TileMenu(string path,FrameworkElement tile,bool mouse){
            menuActive=true;Glass.Dragging(true);
            try{host.FileMenu(zone,path,tile,mouse);}
            finally{menuActive=false;Glass.Dragging(false);HoverDelay(300);}
        }
        double deskX,deskY;
        DisplayArea monitor;
        void PlaceAt(double x,double y,double width,double height){
            deskX=x;deskY=y;
            monitor.Place(this,new Rect(x,y,width,height));
        }
        public void ApplyPosition()
        {
            if(Changing)return;
            if(revealing&&!preparing){StopReveal();viewer.Visibility=Folded?Visibility.Collapsed:Visibility.Visible;pager.Visibility=pages>1&&!Folded?Visibility.Visible:Visibility.Collapsed;}
            monitor=DisplayArea.At(new Point(zone.Left+zone.Width/2,zone.Top+host.Data.BarHeight/2));
            slot.Height=host.Data.BarHeight-2;editBar.MaxWidth=Math.Min(246,Math.Max(158,zone.Width-24));
            double h=Folded?host.Data.BarHeight:zone.Height,top=zone.Top;
            if(peeking){
                var area=Host.Screens().FirstOrDefault(a=>a.Contains(zone.Left+zone.Width/2,zone.Top+host.Data.BarHeight/2));
                if(area.Height>0){h=Math.Min(h,area.Height);top=Math.Max(area.Top,Math.Min(top,area.Bottom-h));}
            }
            if(preparing){targetHeight=h;targetTop=top;return;}
            PlaceAt(zone.Left,top,zone.Width,h);
        }
        double targetHeight,targetTop;
        void SavePosition()
        {
            zone.Left=deskX;zone.Top=deskY;zone.Width=Width;
            if(!zone.Collapsed) zone.Height=Height;
            Organizer.Clamp(zone,Host.Screens(),host.Data.BarHeight); ApplyPosition();host.SyncLoose();host.Schedule();
        }
        void AddGrip(int x,int y)
        {
            var grip=Ui.ResizeGrip(x,y);
            grip.Tag=new Vector(x,y);
            if(x==1&&y==0){
                grip.Width=12;
                grip.MouseEnter+=delegate{grip.Background=Ui.B("#4096CDFF");};
                grip.MouseLeave+=delegate{grip.Background=Brushes.Transparent;};
            }
            var origin=new System.Drawing.Point();
            var start=new Rect(); var area=new Rect();var scale=Matrix.Identity;
            bool active=false,free=false;
            var poll=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
            if(x==1&&y==0)grip.PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if(e.ClickCount!=2||host.Data.Locked)return;
                e.Handled=true;
                if(revealing)ApplyPosition();
                var screen=Host.Screens().FirstOrDefault(a=>a.Contains(deskX+Width/2,deskY+12));
                var box=new Rect(deskX,zone.Top,Width,zone.Collapsed?host.Data.BarHeight:Height);
                host.Remember();Width=MatchRight(host.Data,zone,box,screen);
                zone.Width=Width;host.FitStack(zone);
            };
            Func<Rect> measure=delegate{
                var p=Pointer();
                var offset=scale.Transform(new Vector(p.X-origin.X,p.Y-origin.Y));
                var raw=ResizeBounds.Compute(start,area,x,y,offset.X,offset.Y);
                free=free||AltHeld();
                if(raw==start||free)return raw;
                return AlignResize(host.Data,zone,start,raw,area,x,y);
            };
            Action resize=delegate{
                if(!active||host.Data.Locked)return;
                var r=measure();
                PlaceAt(r.Left,r.Top,r.Width,r.Height);
            };
            poll.Tick+=delegate{resize();};
            Closed+=delegate{poll.Stop();};
            grip.DragStarted+=delegate{
                if(host.Data.Locked || (Folded&&y!=0))return;
                if(revealing)ApplyPosition();
                host.Remember();free=AltHeld();
                Changing=active=true;
                origin=Pointer();start=new Rect(deskX,deskY,Width,Height);
                area=monitor.Work;
                if(area.Width==0)area=SystemParameters.WorkArea;
                scale=PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
            };
            grip.DragStarted+=delegate{if(active)poll.Start();};
            grip.DragDelta+=delegate{resize();};
            grip.DragCompleted+=delegate(object sender,DragCompletedEventArgs e){
                if(!active)return;
                poll.Stop();Changing=active=false;
                if(e.Canceled||host.Data.Locked){ApplyPosition();return;}
                var box=measure();
                PlaceAt(box.Left,box.Top,box.Width,box.Height);
                bool follow=x>0&&host.Data.Snap&&!free&&Width!=start.Width;
                if(peeking){
                    if(y!=0)zone.Height=box.Height;
                    zone.Left=deskX;zone.Width=Width;
                    ApplyPosition();host.SyncLoose();host.Schedule();if(follow)host.FitStack(zone);return;
                }

                SavePosition();
                if(follow)host.FitStack(zone);
            };
            grips.Add(grip);root.Children.Add(grip);
        }
        bool IsBlank(DependencyObject node)
        {
            // Header manages its own drag and double click. Never intercept the tiles or grips.
            while(node!=null){
                if(node==header||node==editBar||node is ButtonBase||node is Thumb||node is TextBox)return false;
                if(node==viewer||node==panel||node==root||node==Glass)return true;
                if(!(node is Visual))return false;
                var parent=VisualTreeHelper.GetParent(node);
                if(parent==tiles)return false;
                node=parent;
            }
            return false;
        }
        internal void ShowControls(bool show)
        {
            if(more==null)return;
            bool entering=show&&more.Visibility!=Visibility.Visible;
            more.Visibility=close.Visibility=show?Visibility.Visible:Visibility.Hidden;
            if(entering&&SystemParameters.ClientAreaAnimation){
                var fade=new System.Windows.Media.Animation.DoubleAnimation(0,1,TimeSpan.FromMilliseconds(85)){
                    FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop};
                more.BeginAnimation(OpacityProperty,fade);close.BeginAnimation(OpacityProperty,fade);
            }
        }
        void Turn(int step)
        {
            Page=(Page+pages+step)%pages;
            Render();viewer.ScrollToHome();
        }
        internal void DropHint(string text){
            highlight.VerticalAlignment=VerticalAlignment.Top;
            highlight.HorizontalAlignment=HorizontalAlignment.Center;
            highlight.Height=32;highlight.Padding=new Thickness(12,0,12,0);
            highlight.Background=Ui.B("#EA11534F");
            ((TextBlock)highlight.Child).Text=text;highlight.Visibility=Visibility.Visible;
        }
        void Over(object sender,DragEventArgs e)
        {
            bool bin=viewer.IsVisible&&new Rect(viewer.RenderSize).Contains(e.GetPosition(viewer))&&tiles.Children.OfType<FrameworkElement>().Any(t=>(string)t.Tag==SystemItems.Bin&&t.IsVisible&&new Rect(t.RenderSize).Contains(e.GetPosition(t)));
            e.Effects=bin?PinDrop.BinEffect(e):PinDrop.Effect(e,zone);
            bool moving=PinDrop.Internal&&e.Effects!=DragDropEffects.None;
            dragActive=true;Glass.Dragging(true);
            if(e.Effects==DragDropEffects.None)highlight.Visibility=Visibility.Collapsed;
            else DropHint(bin?"移到回收站":moving?"调整分区 · 文件位置不变":"添加图标到分区");
            panel.BorderBrush=moving?Ui.B("#C4FFFFFF"):Brushes.Transparent;
            e.Handled=true;
        }
        void Dropped(object sender,DragEventArgs e)
        {
            highlight.Visibility=Visibility.Collapsed;
            panel.BorderBrush=Brushes.Transparent;
            dragActive=false;HoverDelay(155);Glass.Dragging(false);
            string before=null;
            foreach(FrameworkElement tile in tiles.Children)
            {
                if(!tile.IsVisible || !new Rect(tile.RenderSize).Contains(e.GetPosition(tile)))continue;
                before=tile.Tag as string;break;
            }
            if(before==SystemItems.Bin&&viewer.IsVisible&&new Rect(viewer.RenderSize).Contains(e.GetPosition(viewer))){PinDrop.ToBin(e,host);return;}
            PinDrop.Receive(e,host,zone,before);
        }
        public void Tint()
        {
            Glass.Apply(host.Data,zone.Color);
        }
        bool lastFolded,initialized,revealing,preparing;
        bool refreshAfter;
        Rect lastBounds;
        readonly RectangleGeometry mask=new RectangleGeometry();
        readonly TranslateTransform slide=new TranslateTransform();
        int generation;
        internal double RevealHeight {get{return revealing?mask.Rect.Height:Height;}}
        void StopReveal(){
            generation++;revealing=false;
            Glass.Clip=null;Glass.RenderTransform=Transform.Identity;
            mask.BeginAnimation(RectangleGeometry.RectProperty,null);
            slide.BeginAnimation(TranslateTransform.YProperty,null);
        }
        public void Render(){
            bool folded=Folded;
            bool animate=initialized&&IsVisible&&!Changing&&SystemParameters.ClientAreaAnimation&&folded!=lastFolded;
            if(revealing&&!animate&&IsVisible&&!Changing&&folded==lastFolded&&
               lastBounds==new Rect(zone.Left,zone.Top,zone.Width,zone.Height)){refreshAfter=true;return;}
            refreshAfter=false;
            double from=RevealHeight;
            double oldTop=deskY+(revealing&&Glass.RenderTransform==slide?slide.Y:0);
            double priorHeight=Height,priorTop=deskY;
            if(revealing)StopReveal();
            lastBounds=new Rect(zone.Left,zone.Top,zone.Width,zone.Height);
            lastFolded=folded;initialized=true;
            preparing=animate;
            RenderCore();
            preparing=false;
            if(!animate)return;
            double target=targetHeight,finalTop=targetTop;
            if(Math.Abs(target-from)<1){ApplyPosition();return;}
            double baseTop=Math.Min(priorTop,finalTop);
            viewer.Visibility=Visibility.Visible;
            if(pages>1)pager.Visibility=Visibility.Visible;
            double ratio=Math.Min(1,Math.Abs(target-from)/Math.Max(1,zone.Height-host.Data.BarHeight));
            var duration=TimeSpan.FromMilliseconds(Math.Max(1,Math.Max(95,(folded?230:285)*Math.Sqrt(ratio))*host.Data.FadeMs/300.0));
            var ease=new System.Windows.Media.Animation.SineEase{EasingMode=System.Windows.Media.Animation.EasingMode.EaseInOut};
            var start=new Rect(0,0,Width,from);var end=new Rect(0,0,Width,target);
            var anim=new System.Windows.Media.Animation.RectAnimation(start,end,duration){EasingFunction=ease};
            int id=++generation;revealing=true;
            mask.Rect=start;Glass.Clip=mask;
            if(oldTop!=baseTop||finalTop!=baseTop){
                Glass.RenderTransform=slide;
                slide.BeginAnimation(TranslateTransform.YProperty,new System.Windows.Media.Animation.DoubleAnimation(oldTop-baseTop,finalTop-baseTop,duration){EasingFunction=ease});
            }
            // Keep the backing window stable throughout a reversal. Clip before enlarging it.
            PlaceAt(zone.Left,baseTop,zone.Width,Math.Max(priorTop+priorHeight,finalTop+target)-baseTop);
            anim.Completed+=delegate{
                if(id!=generation)return;
                StopReveal();ApplyPosition();
                if(refreshAfter){Render();return;}
                viewer.Visibility=Folded?Visibility.Collapsed:Visibility.Visible;
                pager.Visibility=pages>1&&!Folded?Visibility.Visible:Visibility.Collapsed;
            };
            mask.BeginAnimation(RectangleGeometry.RectProperty,anim);
        }
        void RenderCore()
        {
            if(!zone.Collapsed){peeking=false;hoverTimer.Stop();}
            ApplyPosition();if(!preparing)Tint(); Title="freeworker · "+zone.Title;
            header.Cursor=host.Data.Locked?Cursors.Arrow:Cursors.SizeAll;
            header.Background=Brushes.Transparent;
            var items=host.Items(zone);
            if(caption==null){
                more=Ui.Mini("\uE700","分区菜单",()=>{var menu=host.CompactMenu(zone,more,false,BeginTitleEdit,false);KeepMenu(menu);menu.IsOpen=true;},true);
                close=Ui.Mini("\uE711","移除分区（需确认）",()=>host.DeleteZone(zone),true);
                more.Focusable=close.Focusable=false;
                var bar=new Grid();more.HorizontalAlignment=HorizontalAlignment.Left;close.HorizontalAlignment=HorizontalAlignment.Right;
                bar.Children.Add(more);bar.Children.Add(close);
                caption=Ui.Text(zone.Title,16,"White",true);caption.HorizontalAlignment=HorizontalAlignment.Center;
                caption.TextAlignment=TextAlignment.Center;caption.Cursor=Cursors.IBeam;caption.Margin=new Thickness(34,0,34,0);
                bar.Children.Insert(0,Ui.WithShadow(caption));header.Child=bar.Margin(8,0,8);ShowControls(IsMouseOver);
            }
            caption.FontSize=host.Data.HeadingSize;
            panel.CornerRadius=new CornerRadius(host.Data.Roundness);
            FontFamily=Ui.Font;caption.FontFamily=titleInput.FontFamily=Ui.Heading;
            UpdateCaption();
            if(host.Kind(zone)=="目录离线")caption.Text+=" · 离线";
            foreach(var grip in grips)
                grip.Visibility=host.Data.Locked||(Folded&&((Vector)grip.Tag).Y!=0)?Visibility.Collapsed:Visibility.Visible;
            viewer.Visibility=Folded&&!preparing?Visibility.Collapsed:Visibility.Visible;
            pages=Math.Max(1,(items.Count+PageSize-1)/PageSize); Page=Math.Min(Page,pages-1);
            pager.Visibility=pages>1&&(!Folded||preparing)?Visibility.Visible:Visibility.Collapsed;
            pageText.Text=(Page+1)+" / "+pages;
            if(Folded&&shown!=null)return;
            var current=items.Skip(Page*PageSize).Take(PageSize).ToArray();
            int pixels=zone.EffectiveIconSize(host.Data);
            if(current.Length>0&&shown!=null&&pixels==lastSize&&zone.Color==lastColor&&shown.SequenceEqual(current))return;
            shown=current;lastSize=pixels;lastColor=zone.Color;
            tiles.Children.Clear();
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
            foreach(string path in current) tiles.Children.Add(Tile(path));
        }
#if TESTING
        internal Action<string> OpenOverride { get; set; }
#endif
        void OpenTile(string path)
        {
#if TESTING
            if(OpenOverride!=null){OpenOverride(path);return;}
#endif
            host.Open(path,false);
        }
        bool pointerFocus;
        internal void FocusTile(FrameworkElement tile)
        {
            pointerFocus=true;
            try{tile.Focus();}finally{pointerFocus=false;}
        }
        internal void InvalidateTiles(){shown=null;}
        FrameworkElement Tile(string path)
        {
            int size=zone.EffectiveIconSize(host.Data);
            int width=size+48+host.Data.Spacing;
            var img=new DesktopIcon(host.Icons,path,size);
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
            var col=Ui.Col(artwork,Ui.WithShadow(name));
            var icon=Ui.Box(col,"Transparent",5);
            icon.ToolTip=SystemItems.Label(path)??path;icon.Tag=path;icon.Width=width;icon.Height=size+50+host.Data.Spacing;
            icon.Cursor=Cursors.Arrow;icon.Focusable=true;icon.FocusVisualStyle=null;
            System.Windows.Automation.AutomationProperties.SetName(icon,DesktopScan.Label(path));
            // WPF normally scrolls a partially visible tile into view on focus, moving it between clicks.
            icon.RequestBringIntoView+=delegate(object s,RequestBringIntoViewEventArgs e){if(pointerFocus)e.Handled=true;};
            host.WireChoice(zone,icon,name,path,()=>FocusTile(icon),()=>OpenTile(path));
            if(path==SystemItems.Bin){
                icon.DragOver+=delegate{icon.Background=Ui.B("#A0AF3434");};
                icon.DragLeave+=delegate{host.PaintChoice(zone,icon);};
                icon.Drop+=delegate{host.PaintChoice(zone,icon);};
            }
            icon.MouseRightButtonUp+=delegate(object s, MouseButtonEventArgs e){
                e.Handled=true; FocusTile(icon);TileMenu(path,icon,true);
            };
            icon.KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.Key==Key.Enter){e.Handled=true;host.Open(path,false);}
                if(e.Key==Key.Apps || (e.Key==Key.F10 && Keyboard.Modifiers==ModifierKeys.Shift)){e.Handled=true;TileMenu(path,icon,false);}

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
