using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Threading;

namespace Freeworker
{
    internal static class Ui
    {
        public const string Ink="#152A32", Muted="#556B72", Accent="#08685F", Pale="#DAF0EA", Line="#DAE5E4", Paper="#F1F6F5";
        internal static string Palette(string[] colors,int index){
            return colors[index>=0&&index<colors.Length?index:0];
        }
        public static readonly string[] Colors = { "#7970F7", "#399DEB", "#26B99A", "#EAAB4F", "#DA78AF", "#8A9CB7" };
        public static readonly string[] Light = { "#B7B3FF", "#95D5FF", "#80E9CF", "#FFCF86", "#FFAECD", "#CAD6EA" };
        public static readonly string[] Shades = { "#242628", "#172F4C", "#123F40", "#463628", "#432B42", "#252F43" };
        public static FontFamily Font = new FontFamily("Microsoft YaHei UI, Segoe UI");
        public static FontFamily Heading=Font;
        public static readonly string[] Chinese={"Microsoft YaHei UI","Microsoft YaHei","SimSun","KaiTi","FangSong","SimHei","DengXian"};
        public static readonly string[] Latin={"Segoe UI","Arial","Georgia","Times New Roman","Consolas"};
        public static readonly string[] Labels={"微软雅黑 UI","微软雅黑","宋体","楷体","仿宋","黑体","等线"};
        static readonly Lazy<HashSet<string>> available=new Lazy<HashSet<string>>(()=>new HashSet<string>(Fonts.SystemFontFamilies.Select(f=>f.Source),StringComparer.OrdinalIgnoreCase));
        public static bool Installed(string name){return available.Value.Contains(name);}
        static string Pick(string name,string[] choices,string fallback){
            return choices.Contains(name)&&Installed(name)?name:fallback;
        }
        static FontFamily Pair(string zh,string en){
            return new FontFamily((en==""?"":en+", ")+zh+", Microsoft YaHei UI, Segoe UI");
        }
        public static void ApplyFonts(Layout d){
            string zh=Pick(d.ChineseFont,Chinese,"Microsoft YaHei UI"),en=Pick(d.LatinFont,Latin,"");
            Font=Pair(zh,en);
            Heading=Pair(Pick(d.TitleChinese,Chinese,zh),Pick(d.TitleLatin,Latin,en));
        }
        public static readonly FontFamily Glyphs = new FontFamily("Segoe MDL2 Assets");
        static readonly Dictionary<string, SolidColorBrush> brushes = new Dictionary<string, SolidColorBrush>();
        public static SolidColorBrush B(string c)
        {
            SolidColorBrush b;
            if (!brushes.TryGetValue(c,out b))
            {
                b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));
                b.Freeze(); brushes.Add(c,b);
            }
            return b;
        }
        public static SolidColorBrush Alpha(string c, int opacity)
        {
            var color = B(c).Color;
            color.A = (byte)Math.Round(opacity * 2.55);
            return new SolidColorBrush(color);
        }
        public static TextBlock Text(string t, double size=14, string color=Ink, bool bold=false)
        {
            return new TextBlock { Text=t, Foreground=B(color), FontFamily=Font, FontSize=size,
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
                VerticalAlignment=VerticalAlignment.Center, TextTrimming=TextTrimming.CharacterEllipsis };
        }
        public static Grid WithShadow(TextBlock label){
            var layer=new Grid{SnapsToDevicePixels=true};
            var copy=new TextBlock{IsHitTestVisible=false,Foreground=B("#A0101721"),
                TextWrapping=label.TextWrapping,TextTrimming=label.TextTrimming,
                TextAlignment=label.TextAlignment,LineHeight=label.LineHeight,Height=label.Height,
                FontWeight=label.FontWeight,Margin=label.Margin,
                HorizontalAlignment=label.HorizontalAlignment,VerticalAlignment=label.VerticalAlignment,
                RenderTransform=new TranslateTransform(0,1)};
            foreach(var property in new[]{TextBlock.TextProperty,TextBlock.FontSizeProperty,TextBlock.FontFamilyProperty})
                copy.SetBinding(property,new System.Windows.Data.Binding(property.Name){Source=label});
            Panel.SetZIndex(copy,-1);layer.Children.Add(label);layer.Children.Add(copy);return layer;
        }
        public static TextBlock Glyph(string t,double size=16,string color=Ink)
        {
            var a=Text(t,size,color); a.FontFamily=Glyphs; a.HorizontalAlignment=HorizontalAlignment.Center;
            a.TextTrimming=TextTrimming.None; return a;
        }
        public static StackPanel Row(params UIElement[] children)
        {
            var p=new StackPanel{ Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
            foreach(var ch in children) p.Children.Add(ch); return p;
        }
        public static StackPanel Col(params UIElement[] children)
        {
            var p=new StackPanel{ VerticalAlignment=VerticalAlignment.Center };
            foreach(var ch in children) p.Children.Add(ch); return p;
        }
        public static Border Box(UIElement child,string bg,double radius=9,double pad=0)
        {
            return new Border{ Child=child, Background=B(bg),CornerRadius=new CornerRadius(radius),Padding=new Thickness(pad) };
        }
        public static T Margin<T>(this T el,double l,double t=0,double r=0,double b=0) where T : FrameworkElement
        { el.Margin=new Thickness(l,t,r,b);return el; }
        public static T Right<T>(this T el) where T: FrameworkElement
        { el.HorizontalAlignment=HorizontalAlignment.Right; return el; }
        public static T Center<T>(this T el) where T: FrameworkElement
        { el.HorizontalAlignment=HorizontalAlignment.Center; return el; }
        public static DockPanel LineUp(UIElement left, UIElement right, UIElement center=null)
        {
            var p=new DockPanel();
            if(right!=null){ DockPanel.SetDock(right,Dock.Right); p.Children.Add(right); }
            if(left!=null){ DockPanel.SetDock(left,Dock.Left); p.Children.Add(left); }
            if(center!=null)p.Children.Add(center);
            return p;
        }
        static ControlTemplate buttonTemplate;
        public static Button Btn(object value, Action action, string bg="Transparent", string color=Ink, string hover="#E1EBE9", double h=34, double pad=12)
        {
            if(buttonTemplate==null) buttonTemplate=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
<Border x:Name='frame' CornerRadius='7' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' Padding='{TemplateBinding Padding}'>
<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='False'/>
</Border>
<ControlTemplate.Triggers>
<Trigger Property='IsPressed' Value='True'><Setter TargetName='frame' Property='Opacity' Value='0.72'/></Trigger>
<Trigger Property='IsEnabled' Value='False'><Setter TargetName='frame' Property='Opacity' Value='0.43'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate>");
            var b=new Button { Content=value, Template=buttonTemplate, FontSize=13,FontWeight=FontWeights.SemiBold,FontFamily=Font,
                Padding=new Thickness(pad,0,pad,0), Background=B(bg), Foreground=B(color), BorderThickness=new Thickness(0), Height=h,
                Cursor=Cursors.Hand, VerticalAlignment=VerticalAlignment.Center };
            b.Click+=delegate{action();}; b.MouseEnter+=delegate{ b.Background=B(hover); };
            b.MouseLeave+=delegate{ b.Background=B(bg); }; return b;
        }
        public static Button MainBtn(string label, Action action)
        { return Btn(label,action,Accent,"White","#05524C",36,17); }
        public static Button Mini(string code,string tip,Action action, bool dark=false)
        {
            var b=Btn(Glyph(code,14,dark?"#F8FAFF":Muted),action,"Transparent",Ink,dark?"#20FFFFFF":"#E1EBE9",30,0);
            b.Width=30; b.ToolTip=tip;
            System.Windows.Automation.AutomationProperties.SetName(b,tip);return b;
        }
        static ControlTemplate edgeTemplate;
        public static Thumb ResizeGrip(int x,int y)
        {

            if(edgeTemplate==null)edgeTemplate=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Thumb'><Border Background='{TemplateBinding Background}'/></ControlTemplate>");
            bool corner=x!=0 && y!=0;
            double span=corner?18:9;
            var grip=new Thumb{
                Template=edgeTemplate,Background=Brushes.Transparent,
                Cursor=x==0?Cursors.SizeNS:y==0?Cursors.SizeWE:x==y?Cursors.SizeNWSE:Cursors.SizeNESW,
                HorizontalAlignment=x==0?HorizontalAlignment.Stretch:x<0?HorizontalAlignment.Left:HorizontalAlignment.Right,
                VerticalAlignment=y==0?VerticalAlignment.Stretch:y<0?VerticalAlignment.Top:VerticalAlignment.Bottom,
                Width=x==0?Double.NaN:span, Height=y==0?Double.NaN:span,
                Focusable=false,IsTabStop=false};
            Panel.SetZIndex(grip,corner?2:1);
            System.Windows.Automation.AutomationProperties.SetName(grip,"调整分区"+(corner?"大小":x==0?"高度":"宽度"));
            return grip;
        }
        static ControlTemplate sliderTemplate;
        public static void StyleSlider(Slider slider)
        {
            if(sliderTemplate==null)sliderTemplate=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
 <Grid Height='32' Background='Transparent'>
  <Border Height='5' CornerRadius='2.5' Background='#E0E2F0' VerticalAlignment='Center'/>
  <Track x:Name='PART_Track' Orientation='Horizontal' VerticalAlignment='Center' Height='24'>
   <Track.DecreaseRepeatButton>
    <RepeatButton Command='Slider.DecreaseLarge'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
     <Border Background='#16776B' CornerRadius='2.5,0,0,2.5' Height='5' VerticalAlignment='Center'/>
    </ControlTemplate></RepeatButton.Template></RepeatButton>
   </Track.DecreaseRepeatButton>
   <Track.Thumb>
    <Thumb Width='17' Height='17' Cursor='Hand'><Thumb.Template><ControlTemplate TargetType='Thumb'>
     <Ellipse Stroke='#125D54' StrokeThickness='3.5' Fill='White'/>
    </ControlTemplate></Thumb.Template></Thumb>
   </Track.Thumb>
   <Track.IncreaseRepeatButton><RepeatButton Opacity='0' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton>
  </Track>
 </Grid>
</ControlTemplate>");
            slider.Template=sliderTemplate;
        }
        static Style barStyle;
        public static void SlimScroll(ScrollViewer viewer)
        {
            if(barStyle==null)barStyle=(Style)XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
  <Setter Property='Width' Value='9'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
  <Grid Background='Transparent'><Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical'>
  <Track.DecreaseRepeatButton><RepeatButton Opacity='0' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
  <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
    <Border CornerRadius='3' Margin='3,1,0,1' Background='#989DA8C4'/>
  </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
  <Track.IncreaseRepeatButton><RepeatButton Opacity='0' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
  </Track></Grid></ControlTemplate></Setter.Value></Setter>
</Style>");
            viewer.Resources[typeof(ScrollBar)]=barStyle;
        }
        public static MenuItem Item(string label, Action action, bool enabled=true)
        {
            var i=new MenuItem{Header=label.Replace("_","__"),IsEnabled=enabled, Padding=new Thickness(9,6,14,6)};
            if(action!=null)i.Click+=delegate(object sender,RoutedEventArgs e){action(); e.Handled=true;};return i;
        }
        public static ContextMenu Menu(FrameworkElement element, bool atMouse=false)
        {
            return new ContextMenu{ PlacementTarget=element,Placement=atMouse?PlacementMode.MousePoint:PlacementMode.Bottom,
                FontFamily=Font,FontSize=13,Foreground=B(Ink),Background=B("#FCFCFF"),BorderBrush=B(Line),Padding=new Thickness(3) };
        }
        static readonly ImageSource[] logos=new ImageSource[2];
        static Stream IconData(bool silver){
            return typeof(Ui).Assembly.GetManifestResourceStream(silver?"Freeworker.Silver":"Freeworker.Ink");
        }
        internal static bool DarkTaskbar(){
            try{
                object mode=Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",null);
                return mode is int?(int)mode==0:SystemColors.WindowColor.R<128;
            }catch(Exception ex){Diag.Write("Icon.Theme",ex);return false;}
        }
        public static System.Drawing.Icon TrayLogo(bool silver){
            using(var stream=IconData(silver))
            using(var icon=new System.Drawing.Icon(stream,System.Windows.Forms.SystemInformation.SmallIconSize))
                return (System.Drawing.Icon)icon.Clone();
        }
        public static ImageSource Logo(bool silver=false){
            int i=silver?1:0;
            if(logos[i]!=null)return logos[i];
            using(var stream=IconData(silver)){
                var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                var image=decoder.Frames.First(f=>f.PixelWidth==64);
                image.Freeze();
                return logos[i]=image;
            }
        }
        public static void WindowBase(Window w, double width, double height)
        {
            w.WindowStyle=WindowStyle.None; w.ResizeMode=ResizeMode.NoResize; w.AllowsTransparency=true;
            w.Background=Brushes.Transparent; w.FontFamily=Font; w.UseLayoutRounding=true;
            w.Width=width;w.Height=height; w.Icon=Logo();w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
            w.SnapsToDevicePixels=true;
            TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(w,TextRenderingMode.Grayscale);
        }
        public static Border Surface(UIElement content)
        {
            var frame=Box(content,Paper,15);
            frame.BorderBrush=B("#D1D4E2");frame.BorderThickness=new Thickness(1);frame.Margin=new Thickness(12);
            frame.Effect=new System.Windows.Media.Effects.DropShadowEffect{ ShadowDepth=3, BlurRadius=17,Opacity=0.23,Color=B("#10183F").Color };
            return frame;
        }
        public static bool HeaderHit(object obj)
        {
            var o=obj as DependencyObject;
            while(o!=null)
            {
                if(o is ButtonBase || o is TextBox) return false;
                if(!(o is Visual)) break;
                o=VisualTreeHelper.GetParent(o);
            }
            return true;
        }
    }

    internal sealed class DesktopIcon:Image{
        readonly IconLoader loader;
        readonly string path;
        internal string Request;
        internal DesktopIcon(IconLoader owner,string file,int size){
            loader=owner;path=file;Width=Height=size;
            Stretch=Stretch.Uniform;HorizontalAlignment=HorizontalAlignment.Center;
            UseLayoutRounding=SnapsToDevicePixels=true;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            Loaded+=delegate{RequestIcon(VisualTreeHelper.GetDpi(this).DpiScaleX);};
        }
        protected override void OnDpiChanged(DpiScale oldDpi,DpiScale newDpi){
            base.OnDpiChanged(oldDpi,newDpi);
            if(loader!=null&&IsLoaded)RequestIcon(newDpi.DpiScaleX);
        }
        internal static int Pixels(double size,double scale){
            return Math.Max(32,Math.Min(256,(int)Math.Round(size*scale)));
        }
        void RequestIcon(double scale){
            int pixels=Pixels(Width,scale);
            string key=pixels+"\n"+path;
            if(Request==key)return;
            Request=key;loader.Get(path,this,pixels);
        }
    }
    internal sealed class IconLoader
    {
        readonly Dictionary<string, ImageSource> cache=new Dictionary<string,ImageSource>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string,List<WeakReference>> pending=new Dictionary<string,List<WeakReference>>(StringComparer.OrdinalIgnoreCase);
        readonly Queue<string> queue=new Queue<string>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        public IconLoader()
        {
            var thread=new Thread(Load); thread.SetApartmentState(ApartmentState.STA);thread.IsBackground=true;thread.Start();
        }
        readonly List<WeakReference> bins=new List<WeakReference>();
        bool? binState;
        bool checking;int binPixels=64;
        public void CheckBin(){
            bins.RemoveAll(w=>w.Target==null);
            if(checking||bins.Count==0)return;
            checking=true;
            lock(queue)queue.Enqueue(SystemItems.Bin);
            wake.Set();
        }
        void RefreshBin(){
            bool? state=null;ImageSource icon=null;int pixels=binPixels;
            try{
                state=Shell.BinFull();
                if(!state.HasValue||state!=binState){
                    if(state.HasValue)icon=Shell.BinImage(state.Value,pixels);
                    if(icon==null)icon=Shell.FileIcon(SystemItems.Bin,pixels);
                }
            }catch(Exception ex){Diag.Write("Icon.Bin",ex);}
            dispatcher.BeginInvoke(new Action(delegate{
                checking=false;if(pixels!=binPixels){binState=null;CheckBin();return;}
                if(icon==null)return;
                binState=state;cache[SystemItems.Bin]=icon;
                foreach(var weak in bins){var image=weak.Target as Image;if(image!=null)image.Source=icon;}
            }));
        }
        public void Get(string path, DesktopIcon target,int pixels)
        {
            if(string.Equals(path,SystemItems.Bin,StringComparison.OrdinalIgnoreCase)){
                if(!bins.Any(w=>w.Target==target))bins.Add(new WeakReference(target));
                if(pixels>binPixels){binPixels=pixels;binState=null;}
                ImageSource current;
                if(cache.TryGetValue(path,out current))target.Source=current;
                else binState=null;
                CheckBin();return;
            }
            path=target.Request;
            ImageSource source; if(cache.TryGetValue(path,out source)){target.Source=source;return;}
            List<WeakReference> wait;
            if(!pending.TryGetValue(path,out wait))
            {
                pending[path]=wait=new List<WeakReference>();
                lock(queue)queue.Enqueue(path);
                wake.Set();
            }
            wait.Add(new WeakReference(target));
        }
        // Retain recent pages only. Visible images hold their own reference.
        const int MaxCached=256;
        readonly Queue<string> cachedPaths=new Queue<string>();
        public void Clear() {cache.Clear();cachedPaths.Clear();}
        void Load()
        {
            while(true)
            {
                string key=null;
                lock(queue) if(queue.Count!=0) key=queue.Dequeue();
                if(key==null){wake.WaitOne();continue;}
                if(key==SystemItems.Bin){RefreshBin();continue;}
                ImageSource source=null;
                try {
                    int i=key.IndexOf('\n');
                    source=Shell.FileIcon(key.Substring(i+1),int.Parse(key.Substring(0,i)));
                } catch(Exception ex){Diag.Write("Icon.Load",ex);}
                dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate {
                    if(source!=null)
                    {
                        while(cachedPaths.Count>=MaxCached)cache.Remove(cachedPaths.Dequeue());
                        cachedPaths.Enqueue(key);
                        cache[key]=source;
                        foreach(var weak in pending[key]) { var img=weak.Target as DesktopIcon; if(img!=null&&img.Request==key)img.Source=source; }
                    }
                    pending.Remove(key);
                }));
            }
        }
    }
}
