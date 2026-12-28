using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Freeworker{
    internal sealed partial class Hub{
        internal bool Scenes;
        Grid WorkspaceBanner(){
            var hero=new Grid{Height=124};
            hero.Children.Add(new Border{Background=Scenery.Art(1),CornerRadius=new CornerRadius(12)});
            hero.Children.Add(new Border{Background=new LinearGradientBrush(Ui.B("#FA103B3C").Color,Ui.B("#10133549").Color,0),CornerRadius=new CornerRadius(12)});
            var title=Ui.Col(Ui.Text("桌面工作台",23,"White",true),
                Ui.Text(app.searchKey?"Ctrl + Alt + F  随时搜索文件与应用":"Ctrl + F  搜索文件与应用",13,"#DEEFEB").Margin(0,7));
            title.VerticalAlignment=VerticalAlignment.Center;
            var search=Ui.Btn(Ui.Row(Ui.Glyph("\uE721",15,Ui.Accent),Ui.Text("搜索桌面",14,Ui.Ink,true).Margin(9)),app.FindItem,"White",Ui.Ink,Ui.Pale,38,16);
            var group=Ui.Row(Ui.Btn("撤销布局",app.UndoLayout,"#B6133238","White","#D8143C44",38,14).Margin(0,0,8),search);
            hero.Children.Add(Ui.LineUp(title,group).Margin(24,0,24));
            return hero;
        }
        UIElement ScenePage(){
            var list=new StackPanel();
            list.Children.Add(Ui.Text("保存当前桌面，随时切换",20,Ui.Ink,true).Margin(1,10,0,6));
            list.Children.Add(Ui.Text("每个场景保留分区位置、文件引用、收放状态和归类规则。修改后需重新保存。",13,Ui.Muted).Margin(1,0,0,15));
            string[] titles={"工作","游戏","自定义"};
            for(int i=0;i<3;i++){
                int slot=i+1;var path=app.ScenePath(slot);
                bool exists=File.Exists(path);
                var picture=new Border{Width=100,Height=56,CornerRadius=new CornerRadius(6),Background=Scenery.Art(i)};
                var save=Ui.Btn(exists?"覆盖保存":"保存当前布局",()=>app.SaveScene(slot),Ui.Pale,Ui.Accent);
                var use=Ui.MainBtn("切换",()=>app.LoadScene(path));use.IsEnabled=exists;
                var words=Ui.Col(Ui.Text(titles[i],16,Ui.Ink,true),Ui.Text((exists?File.GetLastWriteTime(path).ToString("MM-dd HH:mm"):"尚未保存")+(app.sceneKeys[slot]?"     Ctrl + Alt + "+slot:exists?"     快捷键被占用":""),12,Ui.Muted).Margin(0,5)).Margin(16,0);
                words.VerticalAlignment=VerticalAlignment.Center;
                list.Children.Add(Ui.Box(Ui.LineUp(picture,Ui.Row(save,use.Margin(8)),words),"White",9,12).Margin(0,0,0,8));
            }
            list.Children.Add(Setting("纯壁纸模式","隐藏全部分区与散放图标。双击空白处或从托盘恢复。",Ui.Btn("切换显示",()=>{app.ToggleQuiet();if(app.HidingIcons)Hide();},Ui.Pale,Ui.Accent)));
            list.Children.Add(Ui.Text("自动备份",16,Ui.Ink,true).Margin(2,10,0,8));
            var backups=app.Backups();
            if(backups.Length==0)list.Children.Add(Ui.Text("调整布局时自动备份，间隔至少 5 分钟，最多保留 8 份。",13,Ui.Muted));
            foreach(string path in backups){
                var p=path;
                list.Children.Add(Ui.LineUp(Ui.Text(File.GetLastWriteTime(p).ToString("yyyy-MM-dd    HH:mm:ss"),14,Ui.Ink),Ui.Btn("恢复布局",()=>app.LoadScene(p,true),"White",Ui.Accent)).Margin(4,3,4,3));
            }
            scroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Ui.SlimScroll(scroll);return scroll;
        }
        UIElement Presets(){
            var row=Ui.Row();
            Action<string,int,int,bool,string> add=(title,idle,hover,fade,tint)=>row.Children.Add(Ui.Btn(title,delegate{
                app.Data.Opacity=idle;app.Data.HoverOpacity=hover;app.Data.FadeContents=fade;app.Data.TintColor=tint;
                app.ApplyGlass();Render();
            },"White",Ui.Accent,Ui.Pale,34,10).Margin(5));
            add("简透",0,35,false,"");add("深色",38,96,true,"#142D35");add("浅色",22,54,false,"#90A8B0");add("隐形",0,88,true,"");
            row.Children.Add(Ui.Btn("自选颜色",delegate{
                using(var dialog=new System.Windows.Forms.ColorDialog{FullOpen=true}){
                    if(dialog.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                    app.Data.TintColor="#"+(dialog.Color.ToArgb()&0xFFFFFF).ToString("X6");app.ApplyGlass();Render();
                }
            },Ui.Pale,Ui.Accent).Margin(5));
            row.Children.Add(Ui.Btn("按分区配色",delegate{app.Data.TintColor="";app.ApplyGlass();Render();}).Margin(5));
            return Ui.LineUp(Ui.Text("分区风格",14,Ui.Ink,true),row).Margin(6,0,2,12);
        }
        UIElement DesignControls(ZoneGlass demo){
            var list=new StackPanel();
            var d=app.Data;
            Action<string,int,int,int,int,Action<int>> add=(label,min,max,step,initial,apply)=>{
                var slider=new Slider{Minimum=min,Maximum=max,Value=initial,TickFrequency=step,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Width=174};
                Ui.StyleSlider(slider);System.Windows.Automation.AutomationProperties.SetName(slider,label);
                var value=Ui.Text(initial.ToString(),14,Ui.Accent,true);value.Width=46;value.TextAlignment=TextAlignment.Right;
                slider.ValueChanged+=delegate{int n=(int)slider.Value;value.Text=n.ToString();apply(n);demo.Apply(d,0);app.Schedule();};
                list.Children.Add(Ui.Box(Ui.LineUp(Ui.Text(label,14,Ui.Ink,true),Ui.Row(slider,value)),"White",9,16).Margin(0,0,0,6));
            };
            add("圆角半径",0,16,1,d.Roundness,n=>{d.Roundness=n;app.ApplyGlass();});
            add("标题字号",12,22,1,d.HeadingSize,n=>{d.HeadingSize=n;app.RedrawStyle(false);});
            add("图标额外间距",0,24,2,d.Spacing,n=>{d.Spacing=n;app.RedrawStyle(true);});
            add("渐显时长（毫秒）",0,600,25,d.FadeMs,n=>{d.FadeMs=n;app.ApplyGlass();});
            return list;
        }
        UIElement RuleControls(){
            var list=new StackPanel();
            var ext=new TextBox{Width=130,Height=32,Padding=new Thickness(5),VerticalContentAlignment=VerticalAlignment.Center,ToolTip="例如 pdf 或 docx"};
            var to=new ComboBox{Width=156,Height=32,VerticalContentAlignment=VerticalAlignment.Center};
            foreach(var z in app.Data.Zones.Where(t=>!Organizer.Mirror(t)))to.Items.Add(new ComboBoxItem{Content=z.Title,Tag=z.Id});
            if(to.Items.Count>0)to.SelectedIndex=0;
            var add=Ui.Btn("添加规则",delegate{
                var dest=to.SelectedItem as ComboBoxItem;
                string suffix=ext.Text.Trim().TrimStart('.').ToLowerInvariant();
                if(dest==null||!System.Text.RegularExpressions.Regex.IsMatch(suffix,"^[a-z0-9_-]{1,24}$")){app.Info("请先创建普通分区，再输入单个扩展名，例如 pdf。");return;}
                string former;
                if(app.Data.Rules.TryGetValue("."+suffix,out former)&&former!=(string)dest.Tag&&
                    !app.Ask("已有 ."+suffix+" 规则，要改为归入「"+dest.Content+"」吗？"))return;
                app.Remember();app.Data.Rules["."+suffix]=(string)dest.Tag;app.Schedule();app.Refresh();
            },Ui.Pale,Ui.Accent);
            list.Children.Add(Setting("按扩展名归类","只整理分区外的文件。已添加的规则独立生效。",Ui.Row(ext,to.Margin(6,0,6),add)));
            foreach(var item in app.Data.Rules){
                var match=app.Data.Zones.FirstOrDefault(z=>z.Id==item.Value);string key=item.Key;
                list.Children.Add(Ui.LineUp(Ui.Text(key+"   →   "+(match==null?"分区已移除":match.Title),14,Ui.Ink),Ui.Btn("移除规则",()=>{app.Remember();app.Data.Rules.Remove(key);app.Schedule();Render();})).Margin(16,0,16));
            }
            return list;
        }
    }
    internal sealed partial class Host{
        internal void RedrawStyle(bool spacing){
            foreach(var w in windows.Values){if(spacing)w.InvalidateTiles();w.Render();}
            if(spacing)SyncLoose();Schedule();
        }
    }
}
