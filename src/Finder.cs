using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace Freeworker{
    internal sealed partial class Host{
        Window finder;
        internal bool searchKey;
        static readonly int[] starts={45217,45253,45761,46318,46826,47010,47297,47614,48119,49062,49324,49896,50371,50614,50622,50906,51387,51446,52218,52698,52980,53689,54481};
        internal static string Initials(string name){
            var result=new StringBuilder();
            var encoding=Encoding.GetEncoding(936);
            foreach(char c in name.ToLowerInvariant()){
                if(c<128){if(char.IsLetterOrDigit(c))result.Append(c);continue;}
                var pair=encoding.GetBytes(new[]{c});
                if(pair.Length!=2)continue;
                int code=pair[0]*256+pair[1];
                if(code<45217||code>55289)continue;
                int i=Array.BinarySearch(starts,code);
                result.Append("abcdefghjklmnopqrstwxyz"[i<0?~i-1:i]);
            }
            return result.ToString();
        }
        internal static int Rank(string name,string initials,string query){
            if(name==query)return 0;
            if(name.StartsWith(query))return 1;
            if(name.Contains(query))return 2;
            if(initials.StartsWith(query))return 3;
            int offset=0;
            foreach(var c in query){offset=initials.IndexOf(c,offset);if(offset<0)return 99;offset++;}
            return 4;
        }
        internal void FindItem(){
            if(finder!=null){finder.Activate();return;}
            var win=new Window{Title="搜索桌面",ShowInTaskbar=false};
            finder=win;Ui.WindowBase(win,560,420);
            var input=new TextBox{FontSize=18,Padding=new Thickness(8),MaxLength=100};
            var list=new ListBox{BorderThickness=new Thickness(0),Background=Ui.B(Ui.Paper),HorizontalContentAlignment=HorizontalAlignment.Stretch};
            var items=Data.Zones.SelectMany(z=>Items(z)).Concat(desktopFiles).Distinct(Organizer.Paths)
                .Select(p=>new{Path=p,Name=DesktopScan.Label(p)}).Select(x=>new{x.Name,x.Path,Key=Initials(x.Name)}).ToList();
            Action filter=delegate{
                var q=input.Text.Trim().ToLowerInvariant();
                list.Items.Clear();
                foreach(var item in items.Select(x=>new{Hit=x,Score=Rank(x.Name.ToLowerInvariant(),x.Key,q)}).Where(x=>x.Score<99).OrderBy(x=>x.Score).Take(60)){
                    var a=item.Hit;
                    list.Items.Add(new ListBoxItem{Tag=a.Path,Content=Ui.Col(Ui.Text(a.Name,14,Ui.Ink,true),Ui.Text(a.Path,11,Ui.Muted)).Margin(7,4),ToolTip=a.Path});
                }
                if(list.Items.Count>0)list.SelectedIndex=0;
                else list.Items.Add(new ListBoxItem{Content="没有找到匹配项",IsEnabled=false});
            };
            Action<bool> launch=locate=>{
                var row=list.SelectedItem as ListBoxItem;
                if(row==null||row.Tag==null)return;
                win.Close();Open((string)row.Tag,locate);
            };
            input.TextChanged+=delegate{filter();};
            list.MouseDoubleClick+=delegate(object sender,MouseButtonEventArgs e){if(ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) is ListBoxItem)launch(false);};
            win.PreviewKeyDown+=delegate(object s,KeyEventArgs e){
                if(e.Key==Key.Escape){e.Handled=true;win.Close();}
                if(e.Key==Key.Enter){e.Handled=true;launch(Keyboard.Modifiers==ModifierKeys.Control);}
                if((e.Key==Key.Up||e.Key==Key.Down)&&list.SelectedIndex>=0){
                    list.SelectedIndex=Math.Max(0,Math.Min(list.Items.Count-1,list.SelectedIndex+(e.Key==Key.Up?-1:1)));
                    list.ScrollIntoView(list.SelectedItem);e.Handled=true;
                }
            };
            var panel=new DockPanel();
            var head=Ui.Col(Ui.LineUp(Ui.Text("搜索桌面",18,Ui.Ink,true),Ui.Mini("\uE8BB","关闭",win.Close)),input.Margin(0,8,0,10));
            var foot=Ui.Text("支持拼音首字母     ↑ ↓ 选择     Enter 打开     Ctrl + Enter 定位",12,Ui.Muted).Margin(0,10);
            DockPanel.SetDock(head,Dock.Top);DockPanel.SetDock(foot,Dock.Bottom);
            panel.Children.Add(head);panel.Children.Add(foot);panel.Children.Add(list);
            win.Content=Ui.Surface(panel.Margin(20));win.Closed+=delegate{finder=null;};filter();win.Show();win.Activate();input.Focus();
        }
    }
}
