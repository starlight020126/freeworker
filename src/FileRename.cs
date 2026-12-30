using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
namespace Freeworker {
    internal sealed partial class Host {
        internal Border EditingFile;
        int renameRevision;
        static string Suffix(string path){
            string ext=Path.GetExtension(path);
            return Directory.Exists(path)||ext.Length==Path.GetFileName(path).Length?"":ext;
        }
        internal static string MoveName(string path,string value){
            string parent=Path.GetDirectoryName(path);
            if(string.IsNullOrEmpty(parent)||string.IsNullOrWhiteSpace(value)||value!=value.Trim()||
               value.EndsWith(".")||value.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
               System.Text.RegularExpressions.Regex.IsMatch(value,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9]) *(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new IOException("名称无效，请检查特殊字符、空格和末尾的句点。");
            string ext=Suffix(path);
            if(ext.Length>0&&value.EndsWith(ext,StringComparison.OrdinalIgnoreCase)&&
               !Path.GetFileNameWithoutExtension(path).EndsWith(ext,StringComparison.OrdinalIgnoreCase))value=value.Substring(0,value.Length-ext.Length);
            if(string.IsNullOrWhiteSpace(value))throw new IOException("名称不能为空。");
            string next=Path.Combine(parent,value+ext);
            if(path==next)return path;
            if(!Organizer.Paths.Equals(path,next)&&(File.Exists(next)||Directory.Exists(next)))throw new IOException("已有同名项目，请换个名称。");
            if(Directory.Exists(path))Directory.Move(path,next);else File.Move(path,next);
            return next;
        }
        internal void RenameFile(string path,string value){
            string next=MoveName(path,value);
            if(path==next)return;
            FollowName(path,next);
        }
        internal void FollowName(string path,string next,bool redraw=true){
            renameRevision++;
            Func<string,string> map=p=>string.IsNullOrEmpty(p)?p:Organizer.Paths.Equals(p,path)?next:
                p.StartsWith(path+"\\",StringComparison.OrdinalIgnoreCase)?next+p.Substring(path.Length):p;
            Action<List<string>> fix=list=>{for(int i=0;i<list.Count;i++)list[i]=map(list[i]);};
            foreach(var z in Data.Zones){fix(z.Paths);z.Folder=map(z.Folder);}
            fix(Data.Managed);fix(Data.Excluded);fix(desktopFiles);
            foreach(var list in mirrors.Values)fix(list);
            ClearChoices();Schedule();if(redraw){Flush();Refresh();}
        }
        internal void EditName(Border tile,TextBlock label,string path){
            if(EditingFile!=null||SystemItems.Is(path)||string.IsNullOrEmpty(Path.GetFileName(path)))return;
            string file=Path.GetFileName(path),ext=Suffix(path);
            var input=new TextBox{Text=file.Substring(0,file.Length-ext.Length),FontSize=13,Width=174,
                MaxLength=255,Padding=new Thickness(5,3,5,3),TextAlignment=TextAlignment.Center};
            var popup=new Popup{PlacementTarget=label,Placement=PlacementMode.Relative,HorizontalOffset=(label.ActualWidth-174)/2,
                Child=input,StaysOpen=false,AllowsTransparency=true};
            bool cancel=false;
            EditingFile=tile;
            input.PreviewKeyDown+=delegate(object s,KeyEventArgs e){
                if(e.Key!=Key.Enter&&e.Key!=Key.Escape)return;
                cancel=e.Key==Key.Escape;e.Handled=true;popup.IsOpen=false;
            };
            RoutedEventHandler unload=delegate{cancel=true;popup.IsOpen=false;};
            tile.Unloaded+=unload;
            popup.Closed+=delegate{
#if TESTING
                Console.WriteLine("popup closed "+cancel);
#endif
                tile.Unloaded-=unload;EditingFile=null;
                if(cancel||Quitting||input.Text==file.Substring(0,file.Length-ext.Length))return;
                try{RenameFile(path,input.Text);}
                catch(Exception ex){Info("无法重命名。"+ex.Message);}
            };
            popup.Opened+=delegate{
                input.Dispatcher.BeginInvoke(new Action(delegate{
                    if(!popup.IsOpen)return;
                    input.Focus();Keyboard.Focus(input);input.SelectAll();
                }),System.Windows.Threading.DispatcherPriority.Input);
            };
            popup.IsOpen=true;
        }
    }
}
