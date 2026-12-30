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
                var layout=new Layout{Hidden=true,GroupNew=true};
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
                if(!zw.IsVisible||d.Paths.Count!=4||windows.Count!=6||hwnd==IntPtr.Zero)throw new Exception("Initial windows");
                var updatePreview=new UpdateDialog("2.0.4",new Upgrade{
                    Version=new Version("2.0.5"),
                    Notes="#### 打开与改名\n- 快速双击图标或名称，即可打开文件或文件夹。\n- 选中后稍停，再点同一项即可改名，也可以按 **F2**。\n\n### 检查更新\n- 简化了更新说明，保留版本信息和主要改动。\n[使用说明](https://example.org/info)"});
                updatePreview.ShowActivated=false;updatePreview.ShowInTaskbar=false;updatePreview.Opacity=0;
                updatePreview.Show();updatePreview.UpdateLayout();
                Capture("update",updatePreview);
                var plain=string.Join(" ",Descendants<TextBlock>(updatePreview).Select(t=>t.Text));
                if(plain.Contains("#")||plain.Contains("**")||plain.Contains("https:")||!plain.Contains("F2")||!plain.Contains("打开与改名"))throw new Exception("release note markup "+plain);
                Descendants<Button>(updatePreview).First(b=>b.Content as string=="稍后提醒").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if(!updatePreview.Remind||updatePreview.Install||updatePreview.Skip)throw new Exception("remind");
                var latestPreview=new UpdateDialog("2.0.5",null){ShowActivated=false,ShowInTaskbar=false,Opacity=0};
                latestPreview.Show();latestPreview.UpdateLayout();Capture("current",latestPreview);latestPreview.Close();
                Console.WriteLine("OK plain update notes, remind and current dialog");
                var originalPins=pin.Paths.ToArray();
                var keptTile=Descendants<Border>(windows[pin]).Single(t=>t.Tag as string==originalPins[0]);
                Pin(pin,new[]{originalPins[2]},originalPins[0].ToUpperInvariant(),true);
                if(!pin.Paths.SequenceEqual(new[]{originalPins[2],originalPins[0],originalPins[1]})||
                    !Descendants<Border>(windows[pin]).Contains(keptTile))throw new Exception("case-insensitive insert or tile reuse");
                pin.Paths=originalPins.ToList();windows[pin].Render();
                var invalid=new ZoneGlass(new Grid());
                invalid.Apply(new Layout{Opacity=-11,HoverOpacity=301,Roundness=-1,TintColor="invalid"},-1);
                invalid.Transition(false,false);
                if(invalid.BackgroundAlpha!=0||invalid.ContentAlpha!=0)throw new Exception("alpha below zero");
                invalid.Transition(true,false);
                if(invalid.BackgroundAlpha!=1)throw new Exception("alpha over one");
                pin.Color=int.MaxValue;windows[pin].Render();pin.Color=2;windows[pin].Render();
                Console.WriteLine("OK mixed-case insertion, retained tile and invalid appearance bounds");
                var emptyBin=Shell.BinImage(false);var fullBin=Shell.BinImage(true);
                if(emptyBin==null||fullBin==null||!Shell.BinFull().HasValue)throw new Exception("Bin state");
                CaptureBin("empty",emptyBin);CaptureBin("full",fullBin);
                Console.WriteLine("Bin full="+Shell.BinFull());
                var sys=Data.Zones.Single(z=>z.CategoryId==5);
                if(!HidingIcons||!sys.Paths.Contains(SystemItems.Bin)||!sys.Paths.Contains(SystemItems.Computer))throw new Exception("system item migration");
                if(!Descendants<Border>(zw).Any(b=>b.CornerRadius.TopLeft==4))throw new Exception("new radius");
                ToggleHidden();if(HidingIcons)throw new Exception("desktop not restored");
                ToggleHidden();if(!HidingIcons)throw new Exception("desktop not hidden");
                ToggleIcons();if(HidingIcons)throw new Exception("switch off");
                ToggleIcons();if(!HidingIcons)throw new Exception("switch on");
                Console.WriteLine("OK system zone and reversible switching");
                await Task.Delay(150);
                Capture("dashboard",hub);hub.Scenes=true;hub.Render();hub.UpdateLayout();Capture("scenes",hub);hub.Scenes=false;hub.Render();zw.Glass.Transition(false,false);Capture("zone",zw);
                foreach(var sample in windows.Values)sample.Glass.Transition(true,false);CapturePreview();
                VerifyInlineTitle(zw,d);
                var label=Descendants<TextBlock>(zw).First(x=>x.Text==d.Title&&x.IsHitTestVisible);
                if(Math.Abs(label.TranslatePoint(new Point(label.ActualWidth/2,0),zw).X-zw.ActualWidth/2)>1.5)throw new Exception("name not centered");
                var controls=Descendants<Button>(zw).Where(b=>b.ToolTip as string=="分区菜单" || b.ToolTip as string=="移除分区（需确认）").ToList();
                zw.ShowControls(false);if(controls.Count!=2||controls.Any(b=>b.IsVisible))throw new Exception("idle controls");
                zw.ShowControls(true);zw.UpdateLayout();if(controls.Any(b=>!b.IsVisible))throw new Exception("hover controls");
                zw.Glass.Transition(true,false);Capture("hover",zw);zw.ShowControls(false);zw.Glass.Transition(false,false);Capture("idle",zw);
                var body=Descendants<ScrollViewer>(zw).Single(v=>v.Content is WrapPanel);
                TestClick(body,2,true);zw.UpdateLayout();if(!d.Collapsed)throw new Exception("body did not fold");
                double savedHeight=d.Height,savedTop=d.Top;
                await Task.Delay(390);
                for(int pass=0;pass<2;pass++){
                    bool opening=pass==0;
                    double previous=zw.RevealHeight;
                    zw.HoverTick(opening);
                    int steps=0;
                    for(int frame=0;frame<25;frame++){
                        await Task.Delay(16);
                        if(frame==5)zw.Render();
                        double value=zw.RevealHeight;
                        if((value-previous)*(opening?1:-1)<-0.6)throw new Exception("bounce "+previous+" -> "+value);
                        if(Math.Abs(value-previous)>0.1)steps++;
                        previous=value;
                    }
                    if(SystemParameters.ClientAreaAnimation&&steps<3)throw new Exception("too few steps");
                    Console.WriteLine("Monotonic opening="+opening+" steps="+steps+" end="+previous);
                }
                zw.HoverTick(true);await Task.Delay(120);
                double middle=zw.RevealHeight;
                Console.WriteLine("Motion "+SystemParameters.ClientAreaAnimation+" middle="+middle+" target="+savedHeight);
                if(SystemParameters.ClientAreaAnimation&&(middle<=48||middle>=savedHeight))throw new Exception("no intermediate height");
                zw.HoverTick(false);await Task.Delay(25);
                zw.HoverTick(true);await Task.Delay(390);zw.UpdateLayout();
                if(!d.Collapsed||!body.IsVisible||zw.Height<=48)throw new Exception("preview open");
                zw.Render();zw.HoverTick(false);await Task.Delay(390);zw.UpdateLayout();
                if(!d.Collapsed||body.IsVisible||zw.Height!=48||d.Height!=savedHeight||d.Top!=savedTop)throw new Exception("preview restore");
                Console.WriteLine("OK hover expansion without changing saved layout");
                TestClick((Grid)VisualTreeHelper.GetParent(label),2,false);await Task.Delay(390);zw.UpdateLayout();if(d.Collapsed)throw new Exception("header did not expand");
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
                Choose(d,d.Paths[0],System.Windows.Input.ModifierKeys.None);
                Choose(d,d.Paths[2],System.Windows.Input.ModifierKeys.Control);
                if(!chosen.SetEquals(new[]{d.Paths[0],d.Paths[2]}))throw new Exception("Ctrl add");
                Choose(d,d.Paths[0],System.Windows.Input.ModifierKeys.Control);
                if(chosen.Count!=1)throw new Exception("Ctrl remove");
                Choose(d,d.Paths[3],System.Windows.Input.ModifierKeys.None);
                Choose(d,d.Paths[1],System.Windows.Input.ModifierKeys.Shift);
                if(!chosen.SetEquals(d.Paths.Skip(1)))throw new Exception("Shift reverse");
                Choose(d,d.Paths[2],System.Windows.Input.ModifierKeys.Shift);
                if(!chosen.SetEquals(d.Paths.Skip(2)))throw new Exception("Shift anchor");
                ClearChoices();
                var exportFiles=new[]{d.Paths[0],watch};
                var payload=PinDrop.Payload(exportFiles);
                if(!((string[])payload.GetData(DataFormats.FileDrop,false)).SequenceEqual(exportFiles))throw new Exception("FileDrop");
                if(PinDrop.Payload(new[]{SystemItems.Bin}).GetDataPresent(DataFormats.FileDrop,false))throw new Exception("virtual export");
                string[] requested=null;
                CheckDelete=files=>requested=files;
                Action<FrameworkElement> pressDelete=element=>element.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(element),Environment.TickCount,System.Windows.Input.Key.Delete){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});
                zw.Activate();zw.FocusTile(firstTile);
                Choose(d,d.Paths[0],System.Windows.Input.ModifierKeys.None);
                Choose(d,d.Paths[1],System.Windows.Input.ModifierKeys.Control);
                pressDelete(firstTile);
                if(requested==null||!requested.SequenceEqual(d.Paths.Take(2)))throw new Exception("zone Delete");
                ClearChoices();requested=null;pressDelete(firstTile);
                if(requested!=null)throw new Exception("empty Delete");
                int opened=0;zw.OpenOverride=p=>{if(p==d.Paths[0])opened++;};
                TestClick(firstTile,1,true);TestClick(firstTile,1,false);
                firstTile.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=System.Windows.Input.Mouse.MouseUpEvent});
                if(opened!=0 || d.Collapsed)throw new Exception("single click action");
                TestClick(firstTile,2,true);TestClick(firstTile,2,false);
                if(opened!=1||d.Collapsed)throw new Exception("double click action");zw.OpenOverride=null;
                await Task.Delay(150);zw.UpdateLayout();
                if(offset==0 || Math.Abs(offset-list.VerticalOffset)>0.01)throw new Exception("click scrolled tiles");
                if(!NavigateItems(d,(Border)firstTile,System.Windows.Input.Key.Right,System.Windows.Input.ModifierKeys.None)||!chosen.SetEquals(new[]{d.Paths[1]}))throw new Exception("right arrow");
                var second=(Border)((WrapPanel)list.Content).Children[1];
                if(!NavigateItems(d,second,System.Windows.Input.Key.Right,System.Windows.Input.ModifierKeys.Shift)||!chosen.SetEquals(d.Paths.Skip(1).Take(2)))throw new Exception("shift arrow");
                ClearChoices();Console.WriteLine("OK directional and Shift selection");
                list.ScrollToTop();zw.ApplyPosition();zw.UpdateLayout();
                zw.Render();zw.UpdateLayout();
                if(firstTile!=((WrapPanel)list.Content).Children[0])throw new Exception("tile rebuilt");
                foreach(var item in new[]{d.Paths[0],watch,SystemItems.Bin,SystemItems.Computer}){
                    if(!NativeMenu.Show(item,firstTile,true,true))throw new Exception("no shell menu "+item);
                }
                Console.WriteLine("OK native menus for file, directory, bin, computer and stable pointer focus");
                Console.WriteLine("OK minimal headers and hidden scrollbar with overflow");
                var testArea=new Rect(0,0,1500,900);var snapData=new Layout();
                snapData.Zones.Add(new Zone{Left=100,Top=120,Width=350,Height=210});
                var snapped=ZoneWindow.SnapTo(snapData,new Zone(),new Rect(466,124,300,200),testArea);
                if(snapped.Left!=462||snapped.Top!=120)throw new Exception("snap");
                var lower=new Rect(100,342,300,190);
                var aligned=ZoneWindow.SnapTo(snapData,new Zone(),lower,testArea);
                if(aligned.Top!=334)throw new Exception("stack gap");
                var resized=ZoneWindow.AlignResize(snapData,new Zone(),lower,new Rect(100,334,346,190),testArea,1,0);
                if(resized.Left!=100||resized.Right!=450)throw new Exception("right snap");
                var fine=ZoneWindow.AlignResize(snapData,new Zone(),resized,new Rect(100,334,348,190),testArea,1,0);
                if(fine.Width!=350)throw new Exception("return to aligned edge");
                var stackLayout=new Layout();
                stackLayout.Zones.Add(new Zone{Left=4.8,Top=7.2,Width=486.4,Height=258.4});
                stackLayout.Zones.Insert(0,new Zone{Left=4.8,Top=450.4,Width=474,Height=160});
                var mid=new Rect(4.8,277.6,312,168.8);
                if(Math.Abs(ZoneWindow.MatchRight(stackLayout,new Zone(),mid,testArea)-486.4)>0.01)throw new Exception("match right");
                var live=ZoneWindow.AlignResize(stackLayout,new Zone(),mid,new Rect(4.8,277.6,474,168.8),testArea,1,0);
                if(live.Left!=mid.Left||Math.Abs(live.Width-486.4)>0.01)throw new Exception("live edge");
                var stack=new Layout{BarHeight=33};
                var topZ=new Zone{Left=4.8,Top=7.2,Width=405.6,Height=258.4};
                stack.Zones.Add(new Zone{Left=4.8,Top=317.6,Width=540,Collapsed=true});
                stack.Zones.Add(topZ);
                stack.Zones.Add(new Zone{Left=4.8,Top=277.6,Width=474.4,Collapsed=true});
                AlignBelow(stack,topZ);
                if(stack.Zones.Any(z=>Math.Abs(z.Width-405.6)>0.01))throw new Exception("stack mismatch");
                var drawn=DrawBounds(new Point(510,410),new Point(110,110),testArea);
                if(drawn.Width!=400||drawn.Top!=110||!DrawBounds(new Point(1,1),new Point(4,5),testArea).IsEmpty)throw new Exception("draw");
                for(int i=0;i<3;i++)Scenery.Save(i,Path.Combine(dest,Scenery.Names[i]+".png"));
                Console.WriteLine("OK snap spacing, reverse draw, tiny drag, wallpapers");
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
                if(sliders.Length!=7 || sliders[1].Value!=85 || sliders[2].Value!=0)throw new Exception("wallpaper defaults");
                sliders[0].Value=32;Fold(d);await Task.Delay(390);if(zw.Height!=32)throw new Exception("bar");Fold(d);BarSize(48);hub.UpdateLayout();sliders=Descendants<Slider>(hub).Skip(1).ToArray();
                sliders[0].Value=100;sliders[1].Value=24;
                if(Data.Opacity!=0 || Data.HoverOpacity!=76)throw new Exception("sliders");
                Data.FadeContents=true;ApplyGlass();zw.Glass.Transition(false,false);
                if(zw.Glass.ContentAlpha!=0 || zw.Glass.BackgroundAlpha!=0 || zw.Glass.InputHitTest(new Point(9,54))==null)
                    throw new Exception("transparent hit surface");
                zw.Glass.Transition(true,true);await Task.Delay(130);
                zw.Tint();
                if(zw.Glass.BackgroundAlpha<=0||zw.Glass.BackgroundAlpha>=.76)throw new Exception("fade midpoint");
                await Task.Delay(260);
                if(zw.Glass.ContentAlpha!=1||Math.Abs(zw.Glass.BackgroundAlpha-.76)>.01)throw new Exception("hover restoration");
                zw.Glass.Transition(false,true);await Task.Delay(420);
                if(zw.Glass.ContentAlpha!=0||zw.Glass.BackgroundAlpha!=0)throw new Exception("fade out");
                sliders[1].Value=0;sliders[0].Value=85;Data.FadeContents=false;ApplyGlass();
                hub.Appearance=false;Console.WriteLine("OK wallpaper controls, opacity endpoints, hover, fade, hit testing");
                hub.Settings=true;hub.Render();await Task.Delay(100);Capture("settings",hub);
                hub.Settings=false;hub.Render();
                bool savedSnap=Data.Snap;VerifyGrips(zw,d,Data);Data.Snap=savedSnap;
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
                ToggleLock(); Opacity(92);IconSize(48); Fold(d);await Task.Delay(390);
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
                Pin(pin,new[]{path},null,true);
                if(!d.Paths.Contains(path)||!pin.Paths.Contains(path))throw new Exception("copy changed source");
                Console.WriteLine("OK copy reference keeps original");
                Pin(pin,new[]{path});Scan();await Await(()=>!scanning&&!d.Paths.Contains(path)&&pin.Paths.Contains(path),"pin overrides auto sort");
                Unpin(pin,path);Scan();await Await(()=>!scanning&&!d.Paths.Contains(path)&&Data.Excluded.Contains(path),"exclusion");
                var sampleClipboard=FileClipboard(new[]{path},true);
                if(!IsCut(sampleClipboard)||IsCut(FileClipboard(new[]{path},false))||!((string[])sampleClipboard.GetData(DataFormats.FileDrop)).Contains(path))throw new Exception("clipboard payload");
                if(Initials("微信")!="wx"||Rank("photoshop","photoshop","ps")>=99)throw new Exception("search ranking");
                var rulesLayout=new Layout();
                rulesLayout.Zones.Add(new Zone());rulesLayout.Rules[".txt"]=rulesLayout.Zones[0].Id;
                Organizer.Sync(rulesLayout,new[]{Path.Combine(watch,"a.TXT")},false);
                if(rulesLayout.Zones[0].Paths.Count!=1)throw new Exception("rules");
                Console.WriteLine("OK clipboard, search initials and extension routing");
                File.WriteAllText(Path.Combine(watch,"会议纪要.txt"),"ok");
                await Await(()=>Items(Data.Zones[3]).Count==2,"live update");
                File.Delete(Path.Combine(watch,"会议纪要.txt"));Scan();
                await Await(()=>Items(Data.Zones[3]).Count==1,"live removal");
                var oldName=Path.Combine(watch,"改名前.txt");var nextName=Path.Combine(watch,"改名后.txt");
                File.WriteAllText(oldName,"rename");pin.Paths.Add(oldName);
                File.Move(oldName,nextName);
                await Await(()=>pin.Paths.Contains(nextName)&&!pin.Paths.Contains(oldName),"external rename");
                string renameWarning;
                var savedRename=store.Load(out renameWarning);
                if(savedRename==null||!savedRename.Zones.Any(z=>z.Paths.Contains(nextName)))throw new Exception("rename not persisted immediately");
                await Await(()=>identities.ContainsKey(nextName),"pin identity");
                var inDesk=Path.Combine(desk,"外部移动.txt");
                File.WriteAllText(inDesk,"move");pin.Paths.Add(inDesk);Scan();
                await Await(()=>identities.ContainsKey(inDesk),"pin before move");
                var inFolder=Path.Combine(watch,"跨目录改名.txt");
                File.Move(inDesk,inFolder);
                await Await(()=>pin.Paths.Contains(inFolder)&&!pin.Paths.Contains(inDesk),"external move");
                pin.Paths.Remove(inFolder);File.Delete(inFolder);
                pin.Paths.Remove(nextName);File.Delete(nextName);
                await Await(()=>Items(Data.Zones[3]).Count==1&&!scanning,"rename removal");
                Console.WriteLine("OK watched external rename");
                var dir=Data.Zones[3];Directory.Move(watch,watch+"-offline");Scan();
                await Await(()=>offline.Contains(dir),"disconnected folder");
                if(Items(dir).Count!=1)throw new Exception("Lost last known snapshot");
                Directory.Move(watch+"-offline",watch);Scan();await Await(()=>!offline.Contains(dir),"reconnect");
                ToggleAuto();
                var stale=Path.Combine(watch,"临时固定.pptx");
                File.WriteAllText(stale,"sample");
                if(MissingLocalPin(stale)||MissingLocalPin(SystemItems.Bin)||MissingLocalPin(Path.Combine(watch,"offline","x.txt")))throw new Exception("pin protection");
                pin.Paths.Add(stale);File.Delete(stale);
                if(!MissingLocalPin(stale))throw new Exception("missing local file");
                var absent=new HashSet<string>(Organizer.Paths){stale};
                if(PruneMissingPins(absent)||!pin.Paths.Contains(stale))throw new Exception("removed early");
                PruneMissingPins(new HashSet<string>(Organizer.Paths));
                if(PruneMissingPins(absent)||!PruneMissingPins(absent)||pin.Paths.Contains(stale))throw new Exception("missing pin cleanup");
                Console.WriteLine("OK stale pin and offline protection");
                var download=Path.Combine(desk,"新下载.zip");int priorZones=Data.Zones.Count;
                File.WriteAllText(download,"test");Scan();
                await Await(()=>loose.ContainsKey(download),"download outside");
                if(Data.Zones.Count!=priorZones||Data.Zones.Any(z=>z.Paths.Contains(download)))throw new Exception("unexpected group");
                prior=new string[0];
                var cell=loose[download];
                if(!BoxSelect(new Rect(cell.Bounds.Left+1,cell.Bounds.Top+1,10,10))||!chosen.Contains(download))throw new Exception("box hit");
                await Task.Delay(150);FocusLooseSelection();await Task.Delay(60);pressDelete((Border)cell.Content);
                if(requested==null||!requested.SequenceEqual(new[]{download}))throw new Exception("box Delete "+cell.Owner.IsActive+" "+System.Windows.Input.Keyboard.FocusedElement+" "+chosen.Count);
                CheckDelete=null;Console.WriteLine("OK Delete selection, empty selection and loose marquee");
                if(BoxSelect(Rect.Empty)||chosen.Count!=0)throw new Exception("box miss");
                Pin(pin,new[]{download});if(loose.ContainsKey(download)||!pin.Paths.Contains(download))throw new Exception("loose pin");
                await Task.Delay(400);
                var newFile=Path.Combine(desk,"新名称.zip");
                var tileForName=(Border)Descendants<Border>(windows[pin]).First(b=>download.Equals(b.Tag));
                var labelForName=Descendants<TextBlock>(tileForName).First(t=>t.IsHitTestVisible&&t.Text==DesktopScan.Label(download));
                windows[pin].Activate();windows[pin].UpdateLayout();
                int safeOpens=0;
                int limit=System.Windows.Forms.SystemInformation.DoubleClickTime;
                if(ClickAction(0,limit,limit)!=TileClick.Open||ClickAction(0,limit+1,limit)!=TileClick.Rename||
                   ClickAction(0,limit+1001,limit)!=TileClick.Select||
                   ClickAction(int.MaxValue-5,int.MinValue+5,limit)!=TileClick.Open)throw new Exception("click boundaries");
                windows[pin].OpenOverride=p=>safeOpens++;
                int stamp=Environment.TickCount;
                Action<FrameworkElement,int> tap=(el,gap)=>{
                    stamp=unchecked(stamp+gap);
                    TestClick(el,1,false,stamp);
                    el.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,stamp+2,System.Windows.Input.MouseButton.Left){RoutedEvent=System.Windows.Input.Mouse.MouseUpEvent});
                };
                tap(labelForName,1);tap(labelForName,limit/2);
                tap(tileForName,1);tap(labelForName,limit/2);
                if(safeOpens!=2||EditingFile!=null)throw new Exception("quick click on text or mixed");
                tap(labelForName,1);tap(tileForName,limit+1001);
                if(renameTimer!=null||!chosen.Contains(download))throw new Exception("long gap");
                tap(tileForName,limit+150);
                if(renameTimer==null)throw new Exception("slow click on icon");
                tap(tileForName,limit/2);
                if(renameTimer!=null||safeOpens!=3)throw new Exception("fast double after selection");
                tap(tileForName,1);tap(labelForName,limit+200);ClearChoices();
                if(renameTimer!=null||EditingFile!=null)throw new Exception("cancel slow edit");
                Console.WriteLine("OK timed click boundaries, label, icon, mixed, late and cancelled edits");
                windows[pin].OpenOverride=null;
                tap(tileForName,1);tap(labelForName,limit+200);
                await Task.Delay(limit+180);
                var renameBox=System.Windows.Input.Keyboard.FocusedElement as TextBox;
                if(EditingFile!=tileForName||renameBox==null)throw new Exception("rename popup focus "+(EditingFile==tileForName)+" "+System.Windows.Input.Keyboard.FocusedElement);
                renameBox.Text="新名称";
                renameBox.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(renameBox),Environment.TickCount,System.Windows.Input.Key.Enter){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});
                await Await(()=>File.Exists(newFile)&&pin.Paths.Contains(newFile),"rename in zone");
                RenameFile(newFile,"新下载");
                var link=Path.Combine(Path.GetDirectoryName(desk),"demo.lnk");File.WriteAllText(link,"dummy");
                var renamedLink=MoveName(link,"示例");
                if(!renamedLink.EndsWith("示例.lnk"))throw new Exception("shortcut");
                File.WriteAllText(link,"original");
                try{MoveName(renamedLink,"demo");throw new Exception("overwrite");}catch(IOException){}
                if(File.ReadAllText(link)!="original")throw new Exception("collision");
                var targetDir=Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(desk),"收件目录")).FullName;
                Pin(pin,new[]{targetDir,renamedLink});
                await Task.Delay(300);
                var folderTile=Descendants<Border>(windows[pin]).First(b=>targetDir.Equals(b.Tag));
                var folderName=Descendants<TextBlock>(folderTile).First(t=>t.IsHitTestVisible&&t.Text=="收件目录");
                int folderOpened=0;
                windows[pin].OpenOverride=p=>{if(p==targetDir)folderOpened++;};
                tap(folderName,1);tap(folderName,limit/2);
                if(folderOpened!=1||EditingFile!=null)throw new Exception("fast folder open");
                tap(folderTile,1);tap(folderTile,limit+100);
                if(renameTimer==null)throw new Exception("slow folder press");
                ClearChoices();windows[pin].OpenOverride=null;
                Console.WriteLine("OK fast folder open and slow folder rename");
                var batchField=typeof(PinDrop).GetField("batch",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                var sources=new[]{download,renamedLink};
                var ctor=typeof(DragEventArgs).GetConstructors(System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).First();
                var drop=(DragEventArgs)ctor.Invoke(new object[]{PinDrop.Payload(sources),DragDropKeyStates.None,DragDropEffects.Copy,folderTile,new Point(10,10)});
                drop.RoutedEvent=DragDrop.PreviewDropEvent;
                batchField.SetValue(null,sources);
                try{folderTile.RaiseEvent(drop);}finally{batchField.SetValue(null,null);}
                if(!drop.Handled)throw new Exception("folder drop ignored");
                await Await(()=>!File.Exists(download)&&!File.Exists(renamedLink)&&!pin.Paths.Contains(download)&&!pin.Paths.Contains(renamedLink),"same zone move");
                if(File.ReadAllText(Path.Combine(targetDir,"新下载.zip"))!="test"||!File.Exists(Path.Combine(targetDir,"示例.lnk")))throw new Exception("folder contents");
                TransferItems(new[]{link},targetDir,true,IntPtr.Zero);
                if(!File.Exists(link)||!File.Exists(Path.Combine(targetDir,"demo.lnk")))throw new Exception("copy");
                try{TransferItems(new[]{targetDir},targetDir,false,IntPtr.Zero);throw new Exception("recursive move");}catch(IOException){}
                pin.Remove(targetDir);Scan();await Await(()=>!scanning,"removed download");
                if(!SendFilesToBin(new[]{path,targetDir},hwnd,true)||!File.Exists(path))throw new Exception("shell queue");
                Console.WriteLine("OK queued test file without executing operation");
                if(CanRecycle(SystemItems.Bin)||!CanRecycle(desk)||!CanRecycle(path))throw new Exception("recycle validation");
                File.WriteAllText(Path.Combine(desk,"长标题与中文.txt"),"ok");Scan();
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
                int oldCount=Data.Zones.Count;
                Data.Locked=true;CreateAt(drawn);Data.Locked=false;
                if(Data.Zones.Count!=oldCount)throw new Exception("locked creation");
                hub.Hide();OfferDraw(drawn);await Task.Delay(80);
                if(offer==null||!offer.IsVisible)throw new Exception("creation overlay");
                var overlay=offer;var surface=(Canvas)offer.Content;
                if(surface.Children.Count!=1||surface.InputHitTest(new Point(2,2))!=surface)throw new Exception("outside hit");
                var handle=new System.Windows.Interop.WindowInteropHelper(overlay).Handle;
                SendTestMessage(handle,0x201,new IntPtr(1),new IntPtr(0x20002));
                if(offer!=null||overlay.IsVisible||Data.Zones.Count!=oldCount)throw new Exception("outside click");
                OfferDraw(drawn);
                offer.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(offer),Environment.TickCount,System.Windows.Input.Key.Escape){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent});
                if(offer!=null||Data.Zones.Count!=oldCount)throw new Exception("escape");
                Console.WriteLine("OK native mouse down outside and Escape");
                OfferDraw(drawn);createButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(120);
                var made=Data.Zones.Last();
                if(Data.Zones.Count!=oldCount+1||made.Left!=110||made.Top!=110||made.Height!=300||made.Width!=400||!Descendants<TextBox>(windows[made]).Any(box=>box.IsVisible))throw new Exception("draw commit");
                Console.WriteLine("OK popup, cancel, locked layout, commit and inline edit");
                windows[made].FinishTitleEdit(false);
                UndoLayout();
                if(Data.Zones.Count!=oldCount)throw new Exception("undo creation");
                SaveScene(1);var titleBefore=Data.Zones[0].Title;
                Data.Zones[0].Title="test";LoadScene(ScenePath(1));
                if(Data.Zones[0].Title!=titleBefore)throw new Exception("scene restore");
                SetQuiet(true);await Task.Delay(300);
                if(windows.Values.Any(w=>w.IsVisible))throw new Exception("quiet");
                SetQuiet(false);await Task.Delay(300);
                if(windows.Values.Any(w=>!w.IsVisible))throw new Exception("restore quiet");
                Console.WriteLine("OK scene restore, quiet and undo");
                var dual=new[]{new Rect(0,0,1600,900),new Rect(-1280,-180,1280,1024)};
                var primary=new[]{new Rect(0,0,1024,720)};
                var original=snapshots.Serialize(Data);
                try{
                    AdjustDisplays(dual);
                    var monitorZone=Data.Zones[0];
                    monitorZone.Left=-1100;monitorZone.Top=140;monitorZone.Width=410;monitorZone.Height=290;
                    AdjustDisplays(primary);
                    if(monitorZone.Left<0||monitorZone.Top<0||monitorZone.Left+monitorZone.Width>1024)throw new Exception("screen fallback");
                    AdjustDisplays(dual);
                    if(monitorZone.Left!=-1100||monitorZone.Top!=140||monitorZone.Width!=410)throw new Exception("screen restore");
                }finally{RestoreZones(snapshots.Deserialize<Layout>(original));}
                Console.WriteLine("OK simulated display removal, resolution and reattachment");
                Console.WriteLine("freeworker UI integration passed.");result=0;
            }
            catch(Exception ex){Console.WriteLine(ex);}
            finally{Quit();}
        }
        static void CaptureBin(string name,ImageSource image){
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create((BitmapSource)image));
            using(var output=File.Create(Path.Combine(dest,name+".png")))enc.Save(output);
        }
        [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
        static extern IntPtr SendTestMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
        static void TestClick(FrameworkElement target,int count,bool preview,int? timestamp=null)
        {
            var arg=new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,timestamp??Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=preview?System.Windows.Input.Mouse.PreviewMouseDownEvent:System.Windows.Input.Mouse.MouseDownEvent};
            typeof(System.Windows.Input.MouseButtonEventArgs).GetProperty("ClickCount").SetValue(arg,count,null);
            target.RaiseEvent(arg);
        }
        static void DoubleTitle(ZoneWindow window,Zone z)
        {
            window.UpdateLayout();
            var caption=Descendants<TextBlock>(window).First(b=>b.Text==z.Title&&b.IsVisible&&b.IsHitTestVisible);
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
            var frame=Descendants<Border>(window).First(b=>b.MinWidth==158&&b.IsVisible);
            var draft=editor.Text;
            foreach(var sample in new[]{"文档",new string('长',60)}){
                editor.Text=sample;window.UpdateLayout();
                if(frame.ActualWidth>247||frame.ActualHeight>27||Math.Abs(frame.TranslatePoint(new Point(frame.ActualWidth/2,0),window).X-window.ActualWidth/2)>1)throw new Exception("editor size "+frame.RenderSize);
            }
            editor.Text=draft;window.UpdateLayout();
            Console.WriteLine("OK compact title editor");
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
        static void VerifyGrips(ZoneWindow w,Zone z,Layout layout)
        {
            var prior=new Rect(z.Left,z.Top,z.Width,z.Height);
            var actual=w.Pointer;
            var cursor=new System.Drawing.Point(200,200);
            w.Pointer=()=>cursor;
            var screen=Screens()[0];
            var anchor=new Rect(screen.Left+88,screen.Top+85,365,245);
            var controls=Descendants<Thumb>(w).Where(g=>g.Tag is Vector).ToList();
            layout.Snap=true;
            var neighbor=new Zone{Left=anchor.Left,Top=anchor.Top-layout.BarHeight-10,Width=400,Height=128,Collapsed=true};
            var below=new Zone{Left=anchor.Left,Top=anchor.Bottom+4,Width=396,Height=128};
            layout.Zones.Insert(0,below);
            layout.Zones.Insert(0,neighbor);
            z.Left=anchor.Left;z.Top=anchor.Top;z.Width=365;z.Height=245;w.ApplyPosition();w.UpdateLayout();
            var rightGrip=controls.First(t=>(Vector)t.Tag==new Vector(1,0));
            rightGrip.RaiseEvent(new DragStartedEventArgs(0,0){RoutedEvent=Thumb.DragStartedEvent});
            cursor.X+=(int)(31*PresentationSource.FromVisual(w).CompositionTarget.TransformToDevice.M11);
            rightGrip.RaiseEvent(new DragDeltaEventArgs(31,0){RoutedEvent=Thumb.DragDeltaEvent});
            if(w.Width!=400||w.Left!=anchor.Left)throw new Exception("live right grip");
            rightGrip.RaiseEvent(new DragCompletedEventArgs(31,0,false){RoutedEvent=Thumb.DragCompletedEvent});
            if(z.Width!=400||z.Left!=anchor.Left)throw new Exception("saved right grip");
            layout.Zones.Remove(neighbor);layout.Zones.Remove(below);layout.Snap=false;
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
