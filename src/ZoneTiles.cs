using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Freeworker {
    internal sealed partial class ZoneWindow {
        int lastSize=-1,lastColor=-1,lastSpacing=-1;
        string[] shown;
        void RenderPage(List<string> items){
            viewer.Visibility=Folded&&!preparing?Visibility.Collapsed:Visibility.Visible;
            pages=Math.Max(1,(items.Count+PageSize-1)/PageSize); Page=Math.Max(0,Math.Min(Page,pages-1));
            pager.Visibility=pages>1&&(!Folded||preparing)?Visibility.Visible:Visibility.Collapsed;
            pageText.Text=(Page+1)+" / "+pages;
            if(Folded&&shown!=null&&!preparing)return;
            var current=items.Skip(Page*PageSize).Take(PageSize).ToArray();
            int pixels=zone.EffectiveIconSize(host.Data);
            bool reuse=shown!=null&&pixels==lastSize&&zone.Color==lastColor&&host.Data.Spacing==lastSpacing;
            if(reuse&&current.Length>0&&shown.SequenceEqual(current))return;
            SyncTiles(current,reuse);
            shown=current;lastSize=pixels;lastColor=zone.Color;lastSpacing=host.Data.Spacing;
            if(items.Count==0)
            {
                string msg=Organizer.Mirror(zone)?host.FolderStatus(zone):"拖入文件、文件夹或快捷方式";
                var tip=Ui.Col(Ui.Glyph(Organizer.Mirror(zone)?"\uE8B7":"\uE896",26,Ui.Palette(Ui.Light,zone.Color)),
                    Ui.Text(msg,13,"#EFF4FF").Center().Margin(0,8)).Center();
                viewer.Content=tip;viewer.VerticalContentAlignment=VerticalAlignment.Center;
                return;
            }
            viewer.VerticalContentAlignment=VerticalAlignment.Top;
            viewer.Content=tiles;
        }
        void SyncTiles(string[] paths,bool reuse){
            // Compare exact spelling here: a case-only rename must replace the label
            // and the event handlers that capture the original path.
            var wanted=new HashSet<string>(paths,StringComparer.Ordinal);
            var kept=new Dictionary<string,FrameworkElement>(StringComparer.Ordinal);
            var children=tiles.Children;
            for(int i=children.Count-1;i>=0;i--){
                var tile=(FrameworkElement)children[i];
                string key=(string)tile.Tag;
                if(reuse&&wanted.Contains(key)&&!kept.ContainsKey(key))kept.Add(key,tile);
                else children.RemoveAt(i);
            }
            for(int i=0;i<paths.Length;i++){
                FrameworkElement tile;
                if(!kept.TryGetValue(paths[i],out tile)){children.Insert(i,Tile(paths[i]));continue;}
                kept.Remove(paths[i]);
                if(children[i]==tile)continue;
                children.Remove(tile);
                children.Insert(i,tile);
            }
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
            var fallback=Ui.Glyph("\uE7C3",size*0.8,Ui.Palette(Ui.Light,zone.Color));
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
