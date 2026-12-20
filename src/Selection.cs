using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace Freeworker {
    internal sealed partial class ZoneWindow {
        internal void PaintChoices(){
            foreach(Border tile in tiles.Children)host.PaintChoice(zone,tile);
        }
    }
    internal sealed partial class Host {
        Zone scope;
        string anchor;
        readonly HashSet<string> chosen=new HashSet<string>(Organizer.Paths);
        List<string> OrderFor(Zone z){
            return z!=null?Items(z):desktopFiles.Where(loose.ContainsKey).Distinct(Organizer.Paths).ToList();
        }
        internal void PaintChoice(Zone z,Border tile){
            tile.Background=Ui.B(scope==z&&chosen.Contains((string)tile.Tag)?"#905C9FE8":
                tile.IsMouseOver?"#30FFFFFF":z==null?"#01000000":"Transparent");
        }
        void PaintChoices(){
            foreach(var w in windows.Values)w.PaintChoices();
            foreach(var w in loose.Values)PaintChoice(null,(Border)w.Content);
        }
        internal void ClearChoices(){
            anchor=null;scope=null;chosen.Clear();PaintChoices();
        }
        void Choose(Zone z,string path,ModifierKeys mods){
            if(scope!=z){scope=z;chosen.Clear();anchor=null;}
            bool ctrl=(mods&ModifierKeys.Control)!=0,shift=(mods&ModifierKeys.Shift)!=0;
            if(!ctrl)chosen.Clear();
            if(shift&&anchor!=null){
                var items=OrderFor(z);
                int a=items.FindIndex(x=>Organizer.Paths.Equals(x,anchor)),b=items.FindIndex(x=>Organizer.Paths.Equals(x,path));
                if(a>=0&&b>=0){
                    chosen.UnionWith(items.GetRange(Math.Min(a,b),Math.Abs(a-b)+1));
                    PaintChoices();return;
                }
            }
            if(!ctrl||shift||!chosen.Remove(path))chosen.Add(path);
            anchor=path;PaintChoices();
        }
#if TESTING
        internal Action<string[]> CheckDelete {get;set;}
#endif
        internal void ChoiceKeys(Zone z,KeyEventArgs e){
            if(e.Key==Key.Delete){
                if(EditingFile!=null||e.OriginalSource is TextBox)return;
                e.Handled=true;
                if(e.IsRepeat||Keyboard.Modifiers!=ModifierKeys.None||scope!=z||chosen.Count==0||PinDrop.Internal||origin.HasValue)return;
                var tile=Keyboard.FocusedElement as Border;
                if(tile==null||!tile.IsVisible||!(tile.Tag is string)||!chosen.Contains((string)tile.Tag))return;
                var paths=OrderFor(z).Where(chosen.Contains).Distinct(Organizer.Paths).ToArray();
                if(paths.Length==0)return;
                if(paths.Any(SystemItems.Is)){Info("选中项包含系统图标，请先取消选中系统图标。");return;}
#if TESTING
                if(CheckDelete!=null){CheckDelete(paths);return;}
#endif
                Recycle(paths);
                return;
            }
            if(e.Key==Key.Escape){ClearChoices();e.Handled=true;}
            if(e.Key==Key.A&&Keyboard.Modifiers==ModifierKeys.Control){
                var all=OrderFor(z);scope=z;anchor=all.FirstOrDefault();
                chosen.Clear();chosen.UnionWith(all);PaintChoices();e.Handled=true;
            }
        }
        void DragFiles(Border tile,Zone z,string[] files){
            bool unpack=false;
            QueryContinueDragEventHandler check=delegate(object sender,QueryContinueDragEventArgs e){
                if(e.EscapePressed||(e.KeyStates&DragDropKeyStates.LeftMouseButton)!=0||!HidingIcons)return;
                if(!Shell.IsDesktop(GetAncestor(WindowFromPoint(System.Windows.Forms.Cursor.Position),2)))return;
                if(!files.All(p=>desktopFiles.Contains(p,Organizer.Paths)))return;
                e.Action=DragAction.Cancel;e.Handled=true;
                unpack=z!=null&&!Organizer.Mirror(z)&&!files.Any(SystemItems.Is);
            };
            tile.QueryContinueDrag+=check;
            try{PinDrop.Begin(tile,files);}finally{tile.QueryContinueDrag-=check;}
            if(unpack){ClearChoices();Organizer.Unpin(Data,z,files);Update(true);}
        }
        internal void WireChoice(Zone z,Border tile,TextBlock label,string path,Action focus,Action open){
            tile.Tag=path;PaintChoice(z,tile);
            if(!SystemItems.Is(path)&&System.IO.Directory.Exists(path))WireFolder(z,tile,path);
            tile.MouseEnter+=delegate{PaintChoice(z,tile);};
            tile.MouseLeave+=delegate{PaintChoice(z,tile);};
            Point? start=null;bool defer=false,rename=false;
            tile.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.F2){e.Handled=true;if(scope==z&&chosen.Count==1&&chosen.Contains(path))EditName(tile,label,path);}
            };
            tile.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                e.Handled=true;focus();start=null;
                var mods=Keyboard.Modifiers;
                bool onName=e.OriginalSource==label&&!SystemItems.Is(path);
#if TESTING
                Console.WriteLine("clicked "+e.OriginalSource+" "+onName+" "+tile.IsLoaded+" "+e.ClickCount);
#endif
                rename=onName&&mods==ModifierKeys.None&&scope==z&&chosen.Count==1&&chosen.Contains(path);
                defer=mods==ModifierKeys.None&&scope==z&&chosen.Count>1&&chosen.Contains(path)&&e.ClickCount==1;
                if(!defer)Choose(z,path,mods);
                if(e.ClickCount==2&&mods==ModifierKeys.None){
                    if(onName)Dispatcher.BeginInvoke(new Action(()=>{if(tile.IsLoaded)EditName(tile,label,path);}));
                    else open();
                    return;
                }
                if(chosen.Contains(path)&&tile.CaptureMouse())start=e.GetPosition(tile);
            };
            tile.MouseLeftButtonUp+=delegate{
                if(start.HasValue&&defer)Choose(z,path,ModifierKeys.None);
                bool edit=rename&&start.HasValue;
                start=null;tile.ReleaseMouseCapture();
                if(edit)EditName(tile,label,path);
            };
            tile.LostMouseCapture+=delegate{start=null;};
            tile.MouseMove+=delegate(object sender,MouseEventArgs e){
                if(!start.HasValue)return;
                if(e.LeftButton!=MouseButtonState.Pressed){start=null;tile.ReleaseMouseCapture();return;}
                if((e.GetPosition(tile)-start.Value).Length<6)return;
                start=null;tile.ReleaseMouseCapture();
                var batch=OrderFor(z).Where(chosen.Contains).ToArray();
                if(scope==z&&batch.Contains(path,Organizer.Paths))DragFiles(tile,z,batch);
            };
        }
    }
}
