using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Collections.Generic;

namespace Freeworker
{
    internal sealed partial class Hub:Window
    {
        readonly Host app;
        public bool Settings;
        public bool Appearance;
        ScrollViewer scroll;
        double listOffset;
        public Hub(Host host)
        {
            app=host;Title="freeworker · 桌面分区";
            Ui.WindowBase(this,Math.Min(866,SystemParameters.WorkArea.Width),Math.Min(690,SystemParameters.WorkArea.Height));
            Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){if(!app.Quitting){e.Cancel=true;Hide();}};
            KeyDown+=delegate(object s,KeyEventArgs e){
                if(e.OriginalSource is TextBox)return;
                if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control)app.FindItem();
                if(e.Key==Key.Z&&Keyboard.Modifiers==ModifierKeys.Control)app.UndoLayout();
                if(e.Key==Key.Escape) Hide();
                if(e.Key==Key.F5) app.Refresh();
                if(e.Key==Key.N&&Keyboard.Modifiers==ModifierKeys.Control) app.Create(false);
            };
            // The host builds the view on ShowHub. Background startup only needs a message handle.
            IsVisibleChanged+=delegate{if(!IsVisible){Content=null;scroll=null;}};
        }
        Button Tab(string title,int index)
        {
            bool active=index==(Settings?2:Appearance?1:Scenes?3:0);
            var b=Ui.Btn(title,delegate{Settings=index==2;Appearance=index==1;Scenes=index==3;Render();},active?"White":"Transparent",
                active?Ui.Accent:Ui.Muted,active?"White":"#F1F8F6",32,13);
            return b;
        }
        UIElement Switch(bool on,Action change,string tip)
        {
            var dot=Ui.Box(null,"White",9); dot.Width=16;dot.Height=16;
            dot.HorizontalAlignment=on?HorizontalAlignment.Right:HorizontalAlignment.Left;
            var track=Ui.Box(dot,on?Ui.Accent:"#AFB7CC",12,3);track.Width=40;
            var b=Ui.Btn(track,change,"Transparent",Ui.Ink,"Transparent",32,1);
            b.ToolTip=tip; System.Windows.Automation.AutomationProperties.SetName(b,tip+(on?" 已开启":" 已关闭"));return b;
        }
        int lastTab=-1;
        public void Render()
        {
            var tab=Settings?2:Appearance?1:Scenes?3:0;
            double offset=tab==lastTab&&tab!=0&&scroll!=null?scroll.VerticalOffset:0;
            lastTab=tab;
            if(scroll!=null&&scroll.Tag as string=="zones")listOffset=scroll.VerticalOffset;
            var shell=new DockPanel();
            var logo=new Image{Source=Ui.Logo(),Width=30,Height=30};
            var brand=Ui.Row(logo,Ui.Text("freeworker",20,Ui.Ink,true).Margin(10,0)).Margin(3);
            var tabs=Ui.Box(Ui.Row(Tab("桌面分区",0),Tab("场景与备份",3),Tab("壁纸与外观",1),Tab("偏好设置",2)),"#DEEAE7",9,3);
            tabs.Height=38;tabs.VerticalAlignment=VerticalAlignment.Center;
            var sys=Ui.Row(Ui.Mini("\uE721","搜索文件   Ctrl+F",app.FindItem),Ui.Mini("\uE897","使用说明",app.Help),Ui.Mini("\uE921","最小化",()=>WindowState=WindowState.Minimized),
                Ui.Mini("\uE8BB","收起到系统托盘",Hide));
            var top=new Grid{Height=66, Background=Brushes.Transparent};
            brand.HorizontalAlignment=HorizontalAlignment.Left;sys.HorizontalAlignment=HorizontalAlignment.Right;
            top.Children.Add(brand);top.Children.Add(tabs.Center());top.Children.Add(sys);
            top.MouseLeftButtonDown+=delegate(object sender, MouseButtonEventArgs e){if(Ui.HeaderHit(e.OriginalSource)&&e.LeftButton==MouseButtonState.Pressed)DragMove();};
            DockPanel.SetDock(top,Dock.Top);shell.Children.Add(top);
            var foot=new Border{BorderThickness=new Thickness(0,1,0,0),BorderBrush=Ui.B(Ui.Line),Height=58};
            if(Appearance)
            {
                foot.Child=Ui.LineUp(Ui.Text("所有分区即时生效，自动保存。",12,Ui.Muted),
                    Ui.Btn("恢复默认外观",delegate{app.Data.Roundness=4;app.Data.HeadingSize=16;app.Data.Spacing=0;app.Data.FadeMs=300;app.Data.TintColor="";app.Data.BarHeight=48;app.Data.Opacity=15;app.Data.HoverOpacity=100;app.Data.FadeContents=true;foreach(var z in app.Data.Zones)z.IconSizeOverride=0;app.Data.TitleChinese=app.Data.TitleLatin=app.Data.ChineseFont=app.Data.LatinFont="";app.Data.IconSize=40;app.RefreshFonts();},Ui.Pale,Ui.Accent,"#DFDEFF"));
            }
            else if(Scenes)foot.Child=Ui.LineUp(Ui.Text("切换场景只改变布局，原文件位置不变。",13,Ui.Muted),Ui.Btn("撤销布局调整   Ctrl+Z",app.UndoLayout,Ui.Pale,Ui.Accent));
            else if(!Settings)
            {
                var toggle=Ui.Btn(app.Data.Hidden?"显示分区":app.Data.OnlyZones?"切回原桌面":"隐藏分区",app.ToggleHidden,Ui.Pale,Ui.Accent,"#E6E4FD");
                var lockBtn=Ui.Btn(Ui.Row(Ui.Glyph(app.Data.Locked?"\uE72E":"\uE785",14,app.Data.Locked?Ui.Accent:Ui.Muted),
                    Ui.Text(app.Data.Locked?"布局已锁定":"锁定布局",13,app.Data.Locked?Ui.Accent:Ui.Muted).Margin(7)),app.ToggleLock);
                var status=Ui.Row(Ui.Text(app.Hotkey?"Ctrl + Alt + Q":"托盘双击",12,Ui.Muted).Margin(9,0,0,0),Ui.Text(app.Hotkey?"切换显示":"打开管理",12,Ui.Muted).Margin(6));
                foot.Child=Ui.LineUp(Ui.Row(toggle,status),Ui.Row(lockBtn,Ui.Btn("重新排列",app.Reflow,"White",Ui.Ink,"#EAEAF7").Margin(5)));
            }
            else foot.Child=Ui.LineUp(Ui.Text("freeworker   2.0.1   ·   本地存储",12,Ui.Muted),Ui.Row(
                Ui.Btn("导出布局",app.Export),Ui.Btn("导入布局",app.Import),Ui.Btn("退出程序",app.Quit,"White","#C14254","#FFE3E7").Margin(6)));
            DockPanel.SetDock(foot,Dock.Bottom);shell.Children.Add(foot);
            shell.Children.Add(Settings?Preferences():Appearance?StylePage():Scenes?ScenePage():Dashboard());
            shell.Margin=new Thickness(22,0,22,0); Content=Ui.Surface(shell);if(offset>0)scroll.ScrollToVerticalOffset(offset);
        }
        UIElement Dashboard()
        {
            var dock=new DockPanel();
            var banner=WorkspaceBanner();
            DockPanel.SetDock(banner,Dock.Top);dock.Children.Add(banner);
            var actions=Ui.Row(Ui.Btn("框选新建",app.StartDrawing).Margin(0,0,6),Ui.Btn("关联文件夹",()=>app.Create(true),"White",Ui.Accent,"#E7E7FC",36,15).Margin(0,0,9),
                Ui.MainBtn("＋  新建分区",()=>app.Create(false)));
            var title=Ui.LineUp(Ui.Row(Ui.Text("我的分区",17,Ui.Ink,true),
                Ui.Mini("\uE72C","刷新  F5",app.Refresh).Margin(4)),actions).Margin(1,17,0,12);
            DockPanel.SetDock(title,Dock.Top);dock.Children.Add(title);
            var list=new StackPanel();
            foreach(var z in app.Data.Zones) list.Children.Add(ZoneRow(z));
            if(app.Data.Zones.Count==0) list.Children.Add(Ui.Col(Ui.Glyph("\uE8A9",32,"#9FA7C6"),Ui.Text("新建分区，再从桌面拖入文件",14,Ui.Muted).Margin(0,12)).Center().Margin(0,50));
            scroll=new ScrollViewer{Tag="zones",Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,0,0,9)};
            Ui.SlimScroll(scroll);scroll.ScrollToVerticalOffset(listOffset);dock.Children.Add(scroll);
            return dock;
        }
        UIElement ZoneRow(Zone z)
        {
            bool folder=Organizer.Mirror(z);
            string code=folder?"\uE8B7":z.CategoryId==-1?"\uECA5":new[]{"\uECAA","\uE8A5","\uEB9F","\uE8B7","\uE8A9","\uE7F4"}[z.CategoryId];
            var badge=Ui.Box(Ui.Glyph(code,19,"White"),Ui.Colors[z.Color],10);badge.Width=37;badge.Height=37;
            string sub=app.Kind(z);
            if(folder)sub+="   ·   "+DesktopScan.Label(z.Folder);
            var titles=Ui.Col(Ui.Text(z.Title,14,Ui.Ink,true),Ui.Text(sub,12,Ui.Muted).Margin(0,3)).Margin(12,0,12);
            titles.ToolTip=folder?z.Folder:"双击重命名";
            titles.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){if(e.ClickCount==2)app.Rename(z);};
            var more=Ui.Mini("\uE712","更多选项",delegate{});
            more.Click+=delegate{app.ZoneMenu(z,more,false);};
            var ops=Ui.Row(folder?Ui.Mini("\uE838","打开源文件夹",()=>app.Open(z.Folder,false)):
                Ui.Mini("\uE710","添加文件",()=>app.AddFiles(z)),
                more.Margin(5,0,0));
            var r=Ui.Box(Ui.LineUp(badge,ops,titles).Margin(14,0,11),"White",11);
            r.Height=64; r.Margin=new Thickness(0,0,1,7);
            if(!folder)
            {
                r.AllowDrop=true;
                r.DragOver+=delegate(object s,DragEventArgs e){
                    e.Effects=PinDrop.Effect(e,z);
                    r.Background=Ui.B(e.Effects!=DragDropEffects.None?"#DFE4FF":"White");e.Handled=true;};
                r.DragLeave+=delegate{r.Background=Ui.B("White");};
                r.Drop+=delegate(object s,DragEventArgs e){
                    r.Background=Ui.B("White");e.Handled=true;
                    PinDrop.Receive(e,app,z);
                };
            }
            r.MouseRightButtonUp+=delegate{app.ZoneMenu(z,r,true);};return r;
        }
        UIElement Setting(string title,string detail,UIElement control,FontFamily preview=null)
        {
            var sampleText=Ui.Text(detail,12,Ui.Muted);if(preview!=null)sampleText.FontFamily=preview;
            var caption=Ui.Col(Ui.Text(title,14,Ui.Ink,true),sampleText.Margin(0,4));
            var r=Ui.LineUp(null,control,caption.Margin(0,0,12)).Margin(16,0,15);r.Height=74;
            return Ui.Box(r,"White",10).Margin(0,0,0,7);
        }
        UIElement SliderRow(string title,string detail,bool hover,ZoneGlass sample)
        {
            int amount=100-(hover?app.Data.HoverOpacity:app.Data.Opacity);
            var value=Ui.Text(amount+"%",14,Ui.Accent,true);value.Width=52;value.TextAlignment=TextAlignment.Right;
            var slider=new Slider{Minimum=0,Maximum=100,Width=173,Value=amount,SmallChange=1,LargeChange=10,
                TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center};
            Ui.StyleSlider(slider);
            System.Windows.Automation.AutomationProperties.SetName(slider,title);
            slider.ValueChanged+=delegate{
                int n=(int)Math.Round(slider.Value);
                value.Text=n+"%";
                if(hover)app.Data.HoverOpacity=100-n;else app.Data.Opacity=100-n;
                app.ApplyGlass();sample.Apply(app.Data,0);
                if(slider.IsMouseCaptureWithin||slider.IsMouseOver)sample.Transition(hover,false);
            };
            slider.MouseEnter+=delegate{sample.Transition(hover,true);};
            slider.MouseLeave+=delegate{if(!slider.IsMouseCaptureWithin)sample.Transition(false,true);};
            slider.LostMouseCapture+=delegate{sample.Transition(hover&&slider.IsMouseOver,true);};
            return Setting(title,detail,Ui.Row(slider,value));
        }
        UIElement StylePage()
        {
            var scene=new Grid{Height=150,Margin=new Thickness(0,0,0,12)};
            scene.Children.Add(WallpaperSample.Create());
            var text=Ui.Col(Ui.Text("分区透明度预览",19,"White",true),
                Ui.Text("将鼠标移入右侧分区，查看悬停效果。",13,"White").Margin(0,8),
                Ui.Text("移开后，分区恢复原来的透明度。",13,"#E3E8FF").Margin(0,4)).Margin(21);
            text.HorizontalAlignment=HorizontalAlignment.Left;scene.Children.Add(text);
            var demo=new Grid();
            var header=new Grid();var left=Ui.Glyph("\uE700",13,"White");var right=Ui.Glyph("\uE711",12,"White");left.HorizontalAlignment=HorizontalAlignment.Left;right.HorizontalAlignment=HorizontalAlignment.Right;header.Children.Add(left);header.Children.Add(right);var sampleName=Ui.Text("常用项目",13,"White",true);sampleName.FontFamily=Ui.Heading;header.Children.Add(sampleName.Center());left.Visibility=right.Visibility=Visibility.Hidden;
            header.Height=34; header.VerticalAlignment=VerticalAlignment.Top;
            demo.Children.Add(header.Margin(13,0,14));
            var icons=Ui.Row();
            string[] symbols={"\uE8B7","\uE8A5","\uEB9F"};
            string[] names={"资料","笔记","相册"};
            for(int i=0;i<3;i++){
                var icon=Ui.Col(Ui.Glyph(symbols[i],22,Ui.Light[new[]{3,1,2}[i]]),Ui.Text(names[i],11,"White").Center().Margin(0,4));
                icon.Width=69;icons.Children.Add(icon);
            }
            demo.Children.Add(icons.Center().Margin(0,33));
            var sample=new ZoneGlass(demo){Width=233,Height=110,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,0,20,0)};
            sample.MouseEnter+=delegate{left.Visibility=right.Visibility=Visibility.Visible;};sample.MouseLeave+=delegate{left.Visibility=right.Visibility=Visibility.Hidden;};sample.Apply(app.Data,0);scene.Children.Add(sample);
            var sizes=Ui.Row();int index=0;
            foreach(int size in new[]{32,40,48})
            {
                bool current=size==app.Data.IconSize;
                sizes.Children.Add(Ui.Btn(new[]{"小","中","大"}[index++],()=>app.IconSize(size),current?Ui.Pale:"White",
                    current?Ui.Accent:Ui.Muted,"#E8E7FD",32,14));
            }
            var list=new StackPanel();
            list.Children.Add(scene);
            list.Children.Add(Presets());
            list.Children.Add(BarControl());
            list.Children.Add(Ui.Text("精选壁纸    ·    点击预览或另存为 4K 图片",13,Ui.Muted,true).Margin(6,8,0,6));
            list.Children.Add(Scenery.Gallery(this));
            list.Children.Add(new Border{Height=8});
            list.Children.Add(FontRow(true));
            list.Children.Add(FontRow(false));
            list.Children.Add(SliderRow("鼠标移开时的透明度","调到 100% 时，分区背景完全透明。",false,sample));
            list.Children.Add(SliderRow("鼠标悬停时的透明度","调到 0% 时，分区恢复原色。",true,sample));
            list.Children.Add(Setting("图标和文字一起淡出","移开时跟随背景淡出，悬停时恢复清晰。",
                Switch(app.Data.FadeContents,delegate{app.Data.FadeContents=!app.Data.FadeContents;app.ApplyGlass();Render();},"图标和文字一起淡出")));
            list.Children.Add(Setting("默认图标大小","移入分区，点左上角三横菜单 → 视图 → 图标大小。",sizes));
            list.Children.Add(DesignControls(sample));
            scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            Ui.SlimScroll(scroll);return scroll;
        }
        UIElement BarControl(){
            var slider=new Slider{Minimum=32,Maximum=60,Width=173,Value=app.Data.BarHeight,TickFrequency=1,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,VerticalAlignment=VerticalAlignment.Center};
            Ui.StyleSlider(slider);
            var value=Ui.Text(app.Data.BarHeight+" px",14,Ui.Accent,true);value.Width=52;value.TextAlignment=TextAlignment.Right;
            System.Windows.Automation.AutomationProperties.SetName(slider,"标题栏高度");
            slider.ValueChanged+=delegate{app.BarSize((int)Math.Round(slider.Value));value.Text=app.Data.BarHeight+" px";};
            return Setting("标题栏高度","小屏可调至 32，默认 48。收起时同步生效。",Ui.Row(slider,value));
        }
        UIElement FontRow(bool title)
        {
            var row=Setting(title?"分区标题字体":"界面与文件名字体","项目资料   Freeworker 2026",
                Ui.Row(FontChoice(title,true),FontChoice(title,false).Margin(8)),title?Ui.Heading:Ui.Font);
            return row;
        }
        ComboBox FontChoice(bool title,bool zh)
        {
            var data=app.Data;
            string selected=title?(zh?data.TitleChinese:data.TitleLatin):(zh?data.ChineseFont:data.LatinFont);
            var box=new ComboBox{Width=zh?134:164,Height=32,VerticalAlignment=VerticalAlignment.Center,
                VerticalContentAlignment=VerticalAlignment.Center,FontSize=13,FontFamily=Ui.Font};
            string label=(title?"分区标题":"界面与文件名")+(zh?"中文字体":"英文字体");
            box.ToolTip=label;
            System.Windows.Automation.AutomationProperties.SetName(box,label);
            box.Items.Add(new ComboBoxItem{Content=(zh?"中文":"英文")+(title?" · 跟随界面":" · 默认"),Tag=""});
            var names=zh?Ui.Chinese:Ui.Latin;
            int index=0;
            for(int i=0;i<names.Length;i++){
                if(!Ui.Installed(names[i]))continue;
                box.Items.Add(new ComboBoxItem{Content=zh?Ui.Labels[i]:names[i],FontFamily=new FontFamily(names[i]),Tag=names[i]});
                if(names[i]==selected)index=box.Items.Count-1;
            }
            box.SelectedIndex=index;
            box.SelectionChanged+=delegate{
                var choice=box.SelectedItem as ComboBoxItem;
                if(choice==null||app.Data!=data)return;
                string name=(string)choice.Tag;
                if(title){if(zh)data.TitleChinese=name;else data.TitleLatin=name;}
                else {if(zh)data.ChineseFont=name;else data.LatinFont=name;}
                double y=scroll.VerticalOffset;
                app.RefreshFonts();
                if(Appearance)scroll.ScrollToVerticalOffset(y);
            };
            return box;
        }
        UIElement Preferences()
        {
            var list=new StackPanel();
            list.Children.Add(Ui.Text("桌面与启动",16,Ui.Ink,true).Margin(2,4,0,12));
            list.Children.Add(Setting("只显示分区","自动收起 Windows 原图标，隐藏分区或退出时恢复。",
                Switch(app.Data.OnlyZones,app.ToggleIcons,"只显示分区")));
            list.Children.Add(Setting("自动对齐","拖边实时对齐，Alt 跳过。双击右边框对齐上方分区。",Switch(app.Data.Snap,delegate{app.Data.Snap=!app.Data.Snap;app.Schedule();Render();},"自动对齐")));
            list.Children.Add(Setting("桌面框选新建","只显示分区时，在桌面空白处按住左键拖动。",Switch(app.Data.DrawZone,delegate{app.Data.DrawZone=!app.Data.DrawZone;app.Schedule();Render();},"桌面框选新建")));
            list.Children.Add(Setting("双击空白处隐藏图标","只显示分区时，双击桌面空白处进入纯壁纸模式，再次双击恢复。",Switch(app.Data.DoubleHide,delegate{app.Data.DoubleHide=!app.Data.DoubleHide;if(!app.Data.DoubleHide)app.SetQuiet(false);app.Schedule();Render();},"双击隐藏")));
            list.Children.Add(Setting("登录时启动","登录 Windows 后在后台恢复桌面分区。",
                Switch(app.AutoStart,app.StartWithWindows,"登录时启动")));
            list.Children.Add(Setting("自动检查更新","每天首次启动时查询 GitHub，确认后才下载。",
                Switch(app.Data.AutoCheck,delegate{app.Data.AutoCheck=!app.Data.AutoCheck;app.Schedule();Render();},"自动检查更新")));
            list.Children.Add(Setting("freeworker "+Upgrade.Current.ToString(3),"手动检查也会显示已跳过的版本。",Ui.Btn("检查更新",()=>app.CheckVersion(true))));
            list.Children.Add(Setting("自动归类新桌面项目","未命中自定义规则时，按文件类型归类。",Switch(app.Data.AutoSort&&app.Data.GroupNew,app.ToggleAuto,"自动归类")));
            list.Children.Add(RuleControls());
            list.Children.Add(Ui.Text("布局与数据",16,Ui.Ink,true).Margin(2,15,0,12));
            list.Children.Add(Setting("重新收录已移除的项目","让仍在桌面上的已移除项目再次参与自动归类。",
                Ui.Btn("恢复收录  ("+app.Data.Excluded.Count+")",app.ResetExcluded,Ui.Pale,Ui.Accent,"#DFDEFF")));
            list.Children.Add(Setting("本地数据","布局和上一次自动备份保存在当前用户的应用数据目录。",Ui.Btn("打开目录",app.OpenData,Ui.Pale,Ui.Accent,"#DFDEFF")));

            scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
            Ui.SlimScroll(scroll);return scroll;
        }
    }

    internal sealed class NameDialog:Window
    {
        public string Value;
        public int Chosen;
        readonly StackPanel choices=Ui.Row();
        public NameDialog(string title,string seed,int color,Window owner)
        {
            Ui.WindowBase(this,432,277);
            Title=title;
            if(owner!=null && owner.IsVisible && owner.WindowState!=WindowState.Minimized)
            {Owner=owner;WindowStartupLocation=WindowStartupLocation.CenterOwner;}
            Chosen=color;
            var input=new TextBox{Text=seed,FontSize=15,Padding=new Thickness(9,7,9,7),MaxLength=60,BorderBrush=Ui.B("#C1C5DF"),VerticalContentAlignment=VerticalAlignment.Center};
            var ok=Ui.MainBtn("确定",delegate{Value=input.Text.Trim();if(Value.Length!=0)DialogResult=true;});
            input.TextChanged+=delegate{ok.IsEnabled=!String.IsNullOrWhiteSpace(input.Text);};ok.IsDefault=true;
            var cancel=Ui.Btn("取消",Close);cancel.IsCancel=true; 
            var head=Ui.Text(title,18,Ui.Ink,true);
            head.MouseLeftButtonDown+=delegate{DragMove();};
            var box=Ui.Col(head,input.Margin(0,19,0,15),Ui.LineUp(Ui.Text("分区颜色",13,Ui.Muted),choices),
                Ui.Row(cancel.Margin(0,0,8),ok).Right().Margin(0,22));
            Content=Ui.Surface(box.Margin(24,0,24));
            DrawChoices();
            Loaded+=delegate{input.Focus();input.SelectAll();};
        }
        void DrawChoices()
        {
            choices.Children.Clear();
            for(int i=0;i<6;i++){
                int num=i;
                var dot=Ui.Box(num==Chosen?Ui.Glyph("\uE73E",13,"White"):null,Ui.Colors[i],12);
                dot.Width=24;dot.Height=24;
                choices.Children.Add(Ui.Btn(dot,delegate{Chosen=num;DrawChoices();},"Transparent",Ui.Ink,"#DFDFEE",32,4).Margin(4));
            }
        }
    }
}
