using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

namespace Freeworker
{
    internal sealed partial class Host
    {
        static string dest;
        static int result=1;
        [STAThread] static int Main()
        {
            if(!Environment.GetCommandLineArgs().Contains("--background")) {Console.WriteLine("UiTests requires --background");return 2;}
            dest=AppDomain.CurrentDomain.BaseDirectory;
            string root=Path.Combine(dest,"ui-fixture-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try{
                string watch=Directory.CreateDirectory(Path.Combine(root,"项目资料")).FullName;
                string desk=Directory.CreateDirectory(Path.Combine(root,"示例桌面")).FullName;
                foreach(string f in new[]{"项目进度.xlsx","周会记录.docx","交付清单.pdf","阅读笔记.txt","春日.png","演示视频.mp4","背景音乐.mp3"})
                    File.WriteAllText(Path.Combine(desk,f),"test");
                foreach(string f in new[]{"学习","设计素材","临时收件箱"})Directory.CreateDirectory(Path.Combine(desk,f));
                File.WriteAllText(Path.Combine(watch,"计划.md"),"ok");
                var layout=new Layout{Hidden=true};
                var doc=new Zone{Title="文档",Color=0,CategoryId=1};
                var media=new Zone{Title="图片与影音",Color=1,CategoryId=2};
                var pins=new Zone{Title="常用工具",Color=2};
                var mirror=new Zone{Title="本周项目",Color=4,Folder=watch};
                layout.Zones.AddRange(new[]{doc,media,pins,mirror});
                pins.Add(new[]{"notepad.exe","mspaint.exe","calc.exe"}.Select(f=>Path.Combine(Environment.SystemDirectory,f)));
                new LayoutStore(Path.Combine(root,"layout.json")).Save(layout);
                using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset))
                {
                    bool shown=true;
                    var app=new Host(root,ev,new DesktopMode(()=>shown,v=>{shown=v;return true;}));
                    app.ScanDesktop=()=>DesktopScan.FolderFiles(desk).Concat(new[]{SystemItems.Computer,SystemItems.Bin}).ToList();
                    app.Startup+=delegate{app.Dispatcher.BeginInvoke(new Action(()=>app.CheckUi(desk,watch)));};
                    app.Run();
                }
            }catch(Exception ex){Console.WriteLine(ex);result=1;}
            finally {Directory.Delete(root,true);}
            return result;
        }
        static async Task Await(Func<bool> condition,string name)
        {
            var clock=Stopwatch.StartNew();
            while(!condition() && clock.ElapsedMilliseconds<5500)await Task.Delay(50);
            if(!condition())throw new InvalidOperationException("Timed out "+name);
            Console.WriteLine("OK "+name);
        }
        async void CheckUi(string desk,string watch)
        {
            try{
                await Await(()=>Data.Zones.Count==6 && Items(Data.Zones[3]).Count==1,"desktop + watched folder");
                hub.ShowActivated=false;hub.ShowInTaskbar=false;hub.Opacity=0;
                hub.WindowStartupLocation=WindowStartupLocation.Manual;hub.Top=-8000;hub.Left=-8000;
                foreach(var w in windows.Values) w.Opacity=0;
                hub.Show();hub.Render();ToggleHidden();await Task.Delay(650);
                var d=Data.Zones[0];var pin=Data.Zones[2];
                var zw=windows[d];
                if(!zw.IsVisible||d.Paths.Count!=4||windows.Count!=6||!Hotkey && hwnd==IntPtr.Zero)throw new Exception("Initial windows");
                var sys=Data.Zones.Single(z=>z.CategoryId==5);
                if(!HidingIcons||!sys.Paths.Contains(SystemItems.Bin)||!sys.Paths.Contains(SystemItems.Computer))throw new Exception("system item migration");
                if(!Descendants<Border>(zw).Any(b=>b.CornerRadius.TopLeft==7))throw new Exception("new radius");
                ToggleHidden();if(HidingIcons)throw new Exception("desktop not restored");
                ToggleHidden();if(!HidingIcons)throw new Exception("desktop not hidden");
                ToggleIcons();if(HidingIcons)throw new Exception("switch off");
                ToggleIcons();if(!HidingIcons)throw new Exception("switch on");
                Console.WriteLine("OK system zone and reversible switching");
                await Task.Delay(150);
                Capture("dashboard",hub);zw.Glass.Transition(false,false);Capture("zone",zw);
                foreach(var sample in windows.Values)sample.Glass.Transition(true,false);CapturePreview();
                VerifyInlineTitle(zw,d);
                var label=Descendants<TextBlock>(zw).First(x=>x.Text==d.Title);
                if(Math.Abs(label.TranslatePoint(new Point(label.ActualWidth/2,0),zw).X-zw.ActualWidth/2)>1.5)throw new Exception("name not centered");
                var controls=Descendants<Button>(zw).Where(b=>b.ToolTip as string=="分区菜单" || b.ToolTip as string=="移除分区（需确认）").ToList();
                zw.ShowControls(false);if(controls.Count!=2||controls.Any(b=>b.IsVisible))throw new Exception("idle controls");
                zw.ShowControls(true);zw.UpdateLayout();if(controls.Any(b=>!b.IsVisible))throw new Exception("hover controls");
                zw.Glass.Transition(true,false);Capture("hover",zw);zw.ShowControls(false);zw.Glass.Transition(false,false);Capture("idle",zw);
                var body=Descendants<ScrollViewer>(zw).Single(v=>v.Content is WrapPanel);
                TestClick(body,2,true);zw.UpdateLayout();if(!d.Collapsed)throw new Exception("body did not fold");
                double savedHeight=d.Height,savedTop=d.Top;
                zw.HoverTick(true);zw.UpdateLayout();
                if(!d.Collapsed||!body.IsVisible||zw.Height<=48)throw new Exception("preview open");
                zw.Render();zw.HoverTick(false);zw.UpdateLayout();
                if(!d.Collapsed||body.IsVisible||zw.Height!=48||d.Height!=savedHeight||d.Top!=savedTop)throw new Exception("preview restore");
                Console.WriteLine("OK hover expansion without changing saved layout");
                TestClick((Grid)VisualTreeHelper.GetParent(label),2,false);zw.UpdateLayout();if(d.Collapsed)throw new Exception("header did not expand");
                Console.WriteLine("OK centered label, hover controls, body fold and header expand");
                if(Descendants<TextBlock>(zw).Any(t=>t.Text=="4") ||
                   Descendants<TextBlock>(hub).Any(t=>t.Text.EndsWith(" 项")) ||
                   Descendants<Border>(zw).Any(b=>b.Width==5 && b.Height==17))
                    throw new Exception("Unexpected zone labels");
                zw.Width=245;zw.Height=160;zw.UpdateLayout();
                var list=Descendants<ScrollViewer>(zw).Single(v=>v.Content is WrapPanel);
                if(list.VerticalScrollBarVisibility!=ScrollBarVisibility.Hidden || list.ScrollableHeight<=0)
                    throw new Exception("Hidden scrolling");
                list.ScrollToBottom();zw.UpdateLayout();await Task.Delay(100);
                if(list.VerticalOffset<=0)throw new Exception("Cannot scroll");
                list.ScrollToVerticalOffset(24);zw.UpdateLayout();await Task.Delay(100);
                var firstTile=(FrameworkElement)((WrapPanel)list.Content).Children[0];
                double offset=list.VerticalOffset;
                int opened=0;zw.OpenOverride=p=>{if(p==d.Paths[0])opened++;};
                TestClick(firstTile,1,true);TestClick(firstTile,1,false);firstTile.ReleaseMouseCapture();
                if(opened!=0 || d.Collapsed)throw new Exception("single click action");
                TestClick(firstTile,2,true);TestClick(firstTile,2,false);
                if(opened!=1||d.Collapsed)throw new Exception("double click action");zw.OpenOverride=null;
                await Task.Delay(150);zw.UpdateLayout();
                if(offset==0 || Math.Abs(offset-list.VerticalOffset)>0.01)throw new Exception("click scrolled tiles");
                list.ScrollToTop();zw.ApplyPosition();zw.UpdateLayout();
                zw.Render();zw.UpdateLayout();
                if(firstTile!=((WrapPanel)list.Content).Children[0])throw new Exception("tile rebuilt");
                foreach(var item in new[]{d.Paths[0],watch,SystemItems.Bin,SystemItems.Computer}){
                    if(!NativeMenu.Show(item,firstTile,true,true))throw new Exception("no shell menu "+item);
                }
                Console.WriteLine("OK native menus for file, directory, bin, computer and stable pointer focus");
                Console.WriteLine("OK minimal headers and hidden scrollbar with overflow");
                hub.Appearance=true;hub.Render();await Task.Delay(180);Capture("appearance",hub);
                var choices=Descendants<ComboBox>(hub).ToArray();
                if(choices.Length!=4)throw new Exception("font controls");
                if(Ui.Installed("SimSun")){
                    choices[0].SelectedItem=choices[0].Items.Cast<ComboBoxItem>().First(c=>(string)c.Tag=="SimSun");
                    hub.UpdateLayout();
                    var english=Descendants<ComboBox>(hub).ElementAt(3);
                    english.SelectedItem=english.Items.Cast<ComboBoxItem>().First(c=>(string)c.Tag=="Georgia");
                    hub.UpdateLayout();Flush();string note;var savedFonts=store.Load(out note);
                    if(savedFonts.TitleChinese!="SimSun"||savedFonts.LatinFont!="Georgia"||!Ui.Heading.Source.StartsWith("Georgia, SimSun")||Ui.Font.Source.Contains("SimSun"))throw new Exception("font persistence");
                    Data.TitleChinese=Data.LatinFont="";RefreshFonts();hub.UpdateLayout();
                    Console.WriteLine("OK independent font choices and persistence");
                }
                if(!Descendants<TextBlock>(hub).Any(t=>t.Text=="分区透明度预览")||
                    Descendants<Border>(hub).Any(b=>b.Width==4 && b.Height==14))throw new Exception("Appearance sample");
                var sliders=Descendants<Slider>(hub).ToArray();
                if(sliders.Length!=2 || sliders[0].Value!=85 || sliders[1].Value!=0)throw new Exception("wallpaper defaults");
                sliders[0].Value=100;sliders[1].Value=24;
                if(Data.Opacity!=0 || Data.HoverOpacity!=76)throw new Exception("sliders");
                Data.FadeContents=true;ApplyGlass();zw.Glass.Transition(false,false);
                if(zw.Glass.ContentAlpha!=0 || zw.Glass.BackgroundAlpha!=0 || zw.Glass.InputHitTest(new Point(9,54))==null)
                    throw new Exception("transparent hit surface");
                zw.Glass.Transition(true,true);await Task.Delay(340);
                if(zw.Glass.ContentAlpha!=1||Math.Abs(zw.Glass.BackgroundAlpha-.76)>.01)throw new Exception("hover restoration");
                zw.Glass.Transition(false,true);await Task.Delay(420);
                if(zw.Glass.ContentAlpha!=0||zw.Glass.BackgroundAlpha!=0)throw new Exception("fade out");
                sliders[1].Value=0;sliders[0].Value=85;Data.FadeContents=false;ApplyGlass();
                hub.Appearance=false;Console.WriteLine("OK wallpaper controls, opacity endpoints, hover, fade, hit testing");
                hub.Settings=true;hub.Render();await Task.Delay(100);Capture("settings",hub);
                hub.Settings=false;hub.Render();
                VerifyGrips(zw,d);
                int baseSize=Data.IconSize;
                var compact=CompactMenu(d,zw,false,zw.BeginTitleEdit,false);
                if(compact.Items.OfType<MenuItem>().Count()!=4)throw new Exception("compact menu");
                SetZoneSize(d,48);
                if(d.IconSizeOverride!=48||pin.EffectiveIconSize(Data)!=baseSize)throw new Exception("local zoom");
                SetZoneSize(d,24);
                var sizes=SizeMenu(d);
                if(!((MenuItem)sizes.Items[2]).IsChecked)throw new Exception("size menu state");
                ((MenuItem)sizes.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                if(d.IconSizeOverride!=0 || d.EffectiveIconSize(Data)!=baseSize)throw new Exception("inherit");
                var portal=Data.Zones[3];
                SetZoneSize(portal,56);
                if(portal.EffectiveIconSize(Data)!=56 || Data.IconSize!=baseSize)throw new Exception("folder size");
                ToggleLock(); Opacity(92);IconSize(48); Fold(d);
                if(Descendants<Thumb>(zw).Any(g=>g.Tag is Vector && g.IsVisible))throw new Exception("locked grips");
                if(zw.Height!=48 || !Data.Locked || !d.Collapsed) throw new Exception("Collapse");
                DoubleTitle(zw,d);
                var foldedBox=Descendants<TextBox>(zw).Single(t=>t.IsVisible);
                foldedBox.Text="新名称";
                EditorKey(foldedBox,System.Windows.Input.Key.Escape);
                if(!d.Collapsed || d.Title!="文档" || zw.Height!=48)throw new Exception("locked folded editing");
                ToggleLock();zw.UpdateLayout();
                if(Descendants<Thumb>(zw).Count(g=>g.Tag is Vector && g.IsVisible)!=2)throw new Exception("collapsed resize");
                Fold(d);IconSize(40);
                Console.WriteLine("OK unlocked, locked, folded, compact menu, size and per-folder override");
                var last=d.Paths.Last();Pin(d,new[]{last},d.Paths[0]);
                if(d.Paths[0]!=last)throw new Exception("reorder");
                var path=d.Paths[0];
                Pin(pin,new[]{path});Scan();await Await(()=>!scanning&&!d.Paths.Contains(path)&&pin.Paths.Contains(path),"pin overrides auto sort");
                Unpin(pin,path);Scan();await Await(()=>!scanning&&!d.Paths.Contains(path)&&Data.Excluded.Contains(path),"exclusion");
                File.WriteAllText(Path.Combine(watch,"会议纪要.txt"),"ok");
                await Await(()=>Items(Data.Zones[3]).Count==2,"live update");
                File.Delete(Path.Combine(watch,"会议纪要.txt"));Scan();
                await Await(()=>Items(Data.Zones[3]).Count==1,"live removal");
                var dir=Data.Zones[3];Directory.Move(watch,watch+"-offline");Scan();
                await Await(()=>offline.Contains(dir),"disconnected folder");
                if(Items(dir).Count!=1)throw new Exception("Lost last known snapshot");
                Directory.Move(watch+"-offline",watch);Scan();await Await(()=>!offline.Contains(dir),"reconnect");
                ToggleAuto();File.WriteAllText(Path.Combine(desk,"长标题与中文.txt"),"ok");Scan();
                if(d.Paths.Count!=3)throw new Exception("auto disabled");
                ToggleAuto();await Await(()=>d.Paths.Count==4,"auto enabled");
                ToggleHidden();Flush();string warning;var saved=store.Load(out warning);
                if(!saved.Hidden||saved.Opacity!=92||saved.Excluded.Count!=1||warning!=null)throw new Exception("Saved configuration");
                if(saved.Zones[3].IconSizeOverride!=56 || saved.Zones[0].IconSizeOverride!=0)throw new Exception("independent icon sizes were lost");
                if(File.ReadAllText(path)!="test")throw new Exception("Source changed");
                Data=new Layout{Hidden=true};initial=true;
                MergeDesktop(ScanDesktop());
                if(Data.Zones.Count!=4 || Data.Zones.Sum(z=>z.Paths.Count)!=13 || initial)throw new Exception("first scan");
                Console.WriteLine("OK first desktop arrangement");
                Console.WriteLine("freeworker UI integration passed.");result=0;
            }
            catch(Exception ex){Console.WriteLine(ex);}
            finally{Quit();}
        }
        static void TestClick(FrameworkElement target,int count,bool preview)
        {
            var arg=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=preview?System.Windows.Input.Mouse.PreviewMouseDownEvent:System.Windows.Input.Mouse.MouseDownEvent};
            typeof(System.Windows.Input.MouseButtonEventArgs).GetProperty("ClickCount").SetValue(arg,count,null);
            target.RaiseEvent(arg);
        }
        static void DoubleTitle(ZoneWindow window,Zone z)
        {
            window.UpdateLayout();
            var caption=Descendants<TextBlock>(window).First(b=>b.Text==z.Title&&b.IsVisible);
            var args=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,
                System.Windows.Input.MouseButton.Left){RoutedEvent=System.Windows.Input.Mouse.MouseDownEvent};
            typeof(System.Windows.Input.MouseButtonEventArgs).GetProperty("ClickCount").SetValue(args,2,null);
            caption.RaiseEvent(args);
            window.UpdateLayout();
        }
        static void EditorKey(TextBox t,System.Windows.Input.Key key)
        {
            var e=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(t),Environment.TickCount,key);
            e.RoutedEvent=System.Windows.Input.Keyboard.KeyDownEvent;t.RaiseEvent(e);
        }
        void VerifyInlineTitle(ZoneWindow window, Zone z)
        {
            var old=z.Title;
            var initialRect=new Rect(z.Left,z.Top,z.Width,z.Height);
            DoubleTitle(window,z);
            var editor=Descendants<TextBox>(window).Single(t=>t.IsVisible);
            if(editor.SelectedText!=old||z.Collapsed)throw new Exception("Double click did not select the original title");
            editor.SelectedText="项目资料";
            window.Render();window.UpdateLayout();
            if(editor.Text!="项目资料"||!editor.IsVisible||z.Title!=old)throw new Exception("Draft lost during refresh");
            Capture("rename",window);
            EditorKey(editor,System.Windows.Input.Key.Escape);
            if(editor.IsVisible||z.Title!=old)throw new Exception("Escape");
            DoubleTitle(window,z);editor.Text="    ";EditorKey(editor,System.Windows.Input.Key.Enter);
            if(editor.IsVisible||z.Title!=old)throw new Exception("Empty title");
            DoubleTitle(window,z);editor.Text="   资料与笔记  ";EditorKey(editor,System.Windows.Input.Key.Enter);
            if(editor.IsVisible||z.Title!="资料与笔记"||!window.Title.EndsWith(z.Title))throw new Exception("Enter");
            Flush();string warning;
            if(store.Load(out warning).Zones[0].Title!=z.Title)throw new Exception("Title was not saved");
            DoubleTitle(window,z);editor.Text=old;window.FinishTitleEdit(true);
            if(z.Title!=old ||new Rect(z.Left,z.Top,z.Width,z.Height)!=initialRect)throw new Exception("Rename changed geometry");
            Console.WriteLine("OK header double-click, draft, refresh, Chinese title, cancellation, commit and storage");
        }
        static void VerifyGrips(ZoneWindow w,Zone z)
        {
            var prior=new Rect(z.Left,z.Top,z.Width,z.Height);
            var actual=w.Pointer;
            var cursor=new System.Drawing.Point(200,200);
            w.Pointer=()=>cursor;
            var screen=Screens()[0];
            var anchor=new Rect(screen.Left+88,screen.Top+85,365,245);
            var controls=Descendants<Thumb>(w).Where(g=>g.Tag is Vector).ToList();
            if(controls.Count!=8)throw new Exception("eight handles");
            foreach(var g in controls)
            {
                z.Top=anchor.Top;z.Left=anchor.Left;z.Width=anchor.Width;z.Height=anchor.Height;
                w.ApplyPosition();w.UpdateLayout();
                var direction=(Vector)g.Tag;
                var pt=g.TranslatePoint(new Point(g.ActualWidth/2,g.ActualHeight/2),w.Glass);
                DependencyObject hit=(DependencyObject)w.Glass.InputHitTest(pt);
                while(hit!=null&&hit!=g)hit=VisualTreeHelper.GetParent(hit);
                if(hit!=g)throw new Exception("Hit area "+direction);
                cursor=new System.Drawing.Point(200,200);
                g.RaiseEvent(new DragStartedEventArgs(0,0){RoutedEvent=Thumb.DragStartedEvent});
                cursor=new System.Drawing.Point(225,235);
                g.RaiseEvent(new DragDeltaEventArgs(25,35){RoutedEvent=Thumb.DragDeltaEvent});
                g.RaiseEvent(new DragCompletedEventArgs(25,35,false){RoutedEvent=Thumb.DragCompletedEvent});
                var transform=PresentationSource.FromVisual(w).CompositionTarget.TransformFromDevice;
                var v=transform.Transform(new Vector(25,35));
                var expected=ResizeBounds.Compute(anchor,screen,(int)direction.X,(int)direction.Y,v.X,v.Y);
                if(Math.Abs(z.Width-expected.Width)>1 || Math.Abs(z.Height-expected.Height)>1 ||
                   Math.Abs(z.Top-expected.Top)>1 || Math.Abs(z.Left-expected.Left)>1)
                    throw new Exception("Unexpected dragged bounds "+direction+" got "+new Rect(z.Left,z.Top,z.Width,z.Height)+" expected "+expected);
            }
            z.Left=prior.Left;z.Top=prior.Top;z.Width=prior.Width;z.Height=prior.Height;
            w.Pointer=actual;w.ApplyPosition();w.UpdateLayout();
            Console.WriteLine("OK WPF hit test + drag for all four sides and four corners");
        }
        static IEnumerable<T> Descendants<T>(DependencyObject obj) where T:DependencyObject
        {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++){
                var child=VisualTreeHelper.GetChild(obj,i);
                if(child is T)yield return (T)child;
                foreach(var item in Descendants<T>(child))yield return item;
            }
        }
        void CapturePreview()
        {
            const int width=1160,height=694;
            var preview=new DrawingVisual();
            using(var ctx=preview.RenderOpen()){
                var bg=new LinearGradientBrush();
                bg.StartPoint=new Point(0,0);bg.EndPoint=new Point(1,0.84);
                bg.GradientStops.Add(new GradientStop(Ui.B("#D6DFED").Color,0));
                bg.GradientStops.Add(new GradientStop(Ui.B("#636CA5").Color,0.62));
                bg.GradientStops.Add(new GradientStop(Ui.B("#24787F").Color,1));
                ctx.DrawRectangle(bg,null,new Rect(0,0,width,height));
                DrawWindow(ctx,hub,18,18);
                int y=30;
                foreach(int i in new[]{0,1,5}){
                    var z=Data.Zones[i]; z.Height=201; z.Width=392;
                    var w=windows[z];w.ApplyPosition();w.UpdateLayout();
                    w.Glass.Transition(i==1,false);
                    DrawWindow(ctx,w,738,y);y+=216;
                }
            }
            var bmp=new RenderTargetBitmap(width*3/2,height*3/2,144,144,PixelFormats.Pbgra32);
            bmp.Render(preview);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var output=File.Create(Path.Combine(dest,"preview.png")))enc.Save(output);
        }
        static void DrawWindow(DrawingContext ctx,Window w,double x,double y)
        {
            var view=(FrameworkElement)w.Content;w.UpdateLayout(); view.UpdateLayout();
            var box=new Rect(0,0,w.ActualWidth,w.ActualHeight);
            ctx.DrawRectangle(new VisualBrush(view){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=box},
                    null,new Rect(x,y,box.Width,box.Height));
        }
        static void Capture(string name,Window w)
        {
            var view=(FrameworkElement)w.Content;w.UpdateLayout();view.UpdateLayout();
            int width=(int)w.ActualWidth;int height=(int)w.ActualHeight;
            var b=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            var v=new DrawingVisual();
            using(var ctx=v.RenderOpen()){
                ctx.DrawRectangle(new LinearGradientBrush(Ui.B("#D4DBEB").Color,Ui.B("#BEC9DF").Color,30),null,new Rect(0,0,width,height));
                var rect=new Rect(0,0,width,height);
                ctx.DrawRectangle(new VisualBrush(view){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=rect},null,rect);
            }
            b.Render(v);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(b));
            using(var output=File.Create(Path.Combine(dest,name+".png")))encoder.Save(output);
        }
    }
}
