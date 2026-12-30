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
        readonly WeakReference lastTile=new WeakReference(null);
        int lastPress;
        System.Windows.Threading.DispatcherTimer renameTimer;
        void CancelTileClick(){
            lastTile.Target=null;
            if(renameTimer!=null){renameTimer.Stop();renameTimer=null;}
        }
        enum TileClick { Select, Open, Rename }
        static TileClick ClickAction(int first,int second,int limit){
            uint elapsed=unchecked((uint)(second-first));
            if(elapsed<=limit)return TileClick.Open;
            return elapsed<=limit+1000?TileClick.Rename:TileClick.Select;
        }
        void QueueRename(Zone z,Border tile,TextBlock label,string path,int delay){
            // A new fast double-click on an already selected item wins over editing.
            var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(delay)};
            renameTimer=timer;
            timer.Tick+=delegate{
                timer.Stop();
                if(renameTimer!=timer)return;
                CancelTileClick();
                if(!Quitting&&tile.IsVisible&&tile.IsKeyboardFocusWithin&&scope==z&&chosen.Count==1&&
                   chosen.Contains(path)&&Keyboard.Modifiers==ModifierKeys.None&&!PinDrop.Internal)
                    EditName(tile,label,path);
            };
            timer.Start();
        }
        readonly HashSet<string> chosen=new HashSet<string>(Organizer.Paths);
        List<string> OrderFor(Zone z){
            return z!=null?Items(z):desktopFiles.Where(loose.ContainsKey).Distinct(Organizer.Paths).ToList();
        }
        internal void PaintChoice(Zone z,Border tile){
            bool selected=scope==z&&chosen.Contains((string)tile.Tag);
            tile.Background=Ui.B(selected?(tile.IsMouseOver?"#6865AEF4":"#4965AEF4"):
                tile.IsMouseOver?"#24FFFFFF":z==null?"#01000000":"Transparent");
        }
        void PaintChoices(){
            foreach(var w in windows.Values)w.PaintChoices();
            foreach(var w in loose.Values)PaintChoice(null,(Border)w.Content);
        }
        internal void ClearChoices(){
            CancelTileClick();anchor=null;scope=null;chosen.Clear();PaintChoices();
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
        internal bool NavigateItems(Zone z,Border tile,Key key,ModifierKeys mods){
            if(tile==null||!(tile.Tag is string)||!tile.IsVisible||
               (mods&~(ModifierKeys.Shift|ModifierKeys.Control))!=0)return false;
            bool range=key==Key.Home||key==Key.End;
            if(!range&&key!=Key.Left&&key!=Key.Right&&key!=Key.Up&&key!=Key.Down)return false;
            string from=(string)tile.Tag;
            Border target=null;
            if(z!=null){
                var grid=tile.Parent as WrapPanel;
                if(grid==null)return false;
                int index=grid.Children.IndexOf(tile),count=grid.Children.Count;
                if(index<0)return false;
                int cols=1;
                while(cols<count&&Math.Abs(System.Windows.Media.VisualTreeHelper.GetOffset(grid.Children[cols]).Y-
                    System.Windows.Media.VisualTreeHelper.GetOffset(grid.Children[0]).Y)<1)cols++;
                int dest=key==Key.Home?0:key==Key.End?count-1:
                    index+(key==Key.Up?-cols:key==Key.Down?cols:key==Key.Left?-1:1);
                if(dest>=0&&dest<count)target=grid.Children[dest] as Border;
            }else{
                LooseCell cell;
                if(!loose.TryGetValue(from,out cell))return false;
                if(range){
                    var order=OrderFor(null);
                    target=loose[key==Key.Home?order.First():order.Last()].Content;
                }else{
                    bool horizontal=key==Key.Left||key==Key.Right;
                    int sign=key==Key.Left||key==Key.Up?-1:1;
                    double best=double.PositiveInfinity;
                    foreach(var other in loose.Values){
                        var v=other.Bounds.Location-cell.Bounds.Location;
                        double along=sign*(horizontal?v.X:v.Y),cross=Math.Abs(horizontal?v.Y:v.X);
                        if(along<1)continue;
                        double score=along+cross*3;
                        if(score<best){target=other.Content;best=score;}
                    }
                }
            }
            if(target!=null){
                if((mods&ModifierKeys.Shift)!=0&&(scope!=z||anchor==null))Choose(z,from,ModifierKeys.None);
                if(z==null)Window.GetWindow(target).Activate();
                target.Focus();
                Choose(z,(string)target.Tag,mods&ModifierKeys.Shift);
                target.BringIntoView();
            }
            return true;
        }
        internal void ChoiceKeys(Zone z,KeyEventArgs e){
            CancelTileClick();
            if(EditingFile!=null||e.OriginalSource is TextBox)return;
            if((Keyboard.Modifiers&ModifierKeys.Control)==0&&NavigateItems(z,Keyboard.FocusedElement as Border,e.Key,Keyboard.Modifiers)){
                e.Handled=true;return;
            }
            if(Keyboard.Modifiers==ModifierKeys.Control&&!e.IsRepeat){


                if(e.Key==Key.V){PasteFiles(z);e.Handled=true;return;}
                if(e.Key==Key.X||e.Key==Key.C){CopyFiles(SelectedFiles(z),e.Key==Key.X);e.Handled=true;return;}
            }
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
            if(unpack){Remember();ClearChoices();Organizer.Unpin(Data,z,files);Update(true);}
        }
        internal void WireChoice(Zone z,Border tile,TextBlock label,string path,Action focus,Action open){
            tile.Tag=path;PaintChoice(z,tile);
            if(!SystemItems.Is(path)&&System.IO.Directory.Exists(path))WireFolder(z,tile,path);
            tile.MouseEnter+=delegate{PaintChoice(z,tile);};
            tile.MouseLeave+=delegate{PaintChoice(z,tile);};
            Point? start=null;bool defer=false,plain=false;
            int pressedAt=0,limit=0;
            TileClick action=TileClick.Select;
            tile.PreviewMouseRightButtonDown+=delegate{CancelTileClick();};
            tile.LostKeyboardFocus+=delegate{if(lastTile.Target==tile)CancelTileClick();};
            tile.KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.F2){e.Handled=true;if(scope==z&&chosen.Count==1&&chosen.Contains(path))EditName(tile,label,path);}
            };
            tile.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                e.Handled=true;start=null;
                var mods=Keyboard.Modifiers;
                pressedAt=e.Timestamp;
                limit=System.Windows.Forms.SystemInformation.DoubleClickTime;
                plain=mods==ModifierKeys.None;
                bool same=plain&&lastTile.Target==tile&&scope==z&&chosen.Count==1&&chosen.Contains(path);
                action=same?ClickAction(lastPress,pressedAt,limit):TileClick.Select;
                CancelTileClick();
                focus();
                defer=plain&&scope==z&&chosen.Count>1&&chosen.Contains(path)&&e.ClickCount==1;
                if(!defer)Choose(z,path,mods);
                if(action==TileClick.Open){
                    open();return;
                }
                // Capture keeps drag tracking alive outside the tile. A release delivered
                // to the same tile is still a valid click if capture was unavailable.
                if(chosen.Contains(path)){
                    start=e.GetPosition(tile);
                    tile.CaptureMouse();
                }
            };
            tile.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
                bool click=start.HasValue&&plain&&!defer&&(e.GetPosition(tile)-start.Value).Length<6&&
                    Keyboard.Modifiers==ModifierKeys.None;
                if(start.HasValue&&defer)Choose(z,path,ModifierKeys.None);
                start=null;tile.ReleaseMouseCapture();
                if(!click||scope!=z||chosen.Count!=1||!chosen.Contains(path))return;
                lastTile.Target=tile;lastPress=pressedAt;
                if(action==TileClick.Rename&&!SystemItems.Is(path))QueueRename(z,tile,label,path,limit);
            };
            tile.LostMouseCapture+=delegate{start=null;};
            tile.MouseMove+=delegate(object sender,MouseEventArgs e){
                if(!start.HasValue||!tile.IsMouseCaptured)return;
                if(e.LeftButton!=MouseButtonState.Pressed){start=null;tile.ReleaseMouseCapture();return;}
                if((e.GetPosition(tile)-start.Value).Length<6)return;
                start=null;tile.ReleaseMouseCapture();
                CancelTileClick();
                var batch=OrderFor(z).Where(chosen.Contains).ToArray();
                if(scope==z&&batch.Contains(path,Organizer.Paths))DragFiles(tile,z,batch);
            };
        }
    }
}
