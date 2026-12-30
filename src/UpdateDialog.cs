using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Freeworker {
    internal sealed class UpdateDialog:Window {
        internal bool Install,Skip,Remind;

        // Treat release notes as text only. Never load external markup or images.
        static string Plain(string text){
            text=Regex.Replace(text,@"!?\[([^\]]*)\]\([^)]+\)","$1");
            text=Regex.Replace(text,@"https?://[^\s]+","");
            text=Regex.Replace(text,@"^#{1,6}\s*|\s+#+$","").Trim();
            return text.Replace("**","").Replace("__","").Replace("~~","").Replace("\u0060","").Trim();
        }
        static TextBlock Paragraph(string value,bool heading){
            var t=Ui.Text(value,heading?15:14,heading?Ui.Ink:"#354948",heading);
            t.TextTrimming=TextTrimming.None;
            t.TextWrapping=TextWrapping.Wrap;
            t.LineHeight=heading?24:22;
            return t;
        }
        static StackPanel Description(string body){
            var panel=new StackPanel();
            foreach(var raw in (body??"").Split('\n')){
                var line=raw.Trim();
                if(line.Length==0||Regex.IsMatch(line,@"^([-*_]{3,}|\x60{3,}.*)$"))continue;
                if(Regex.IsMatch(line,@"^(\[[^\]]+\]\([^)]+\)[ ·|]*)+$"))continue;
                bool heading=line.StartsWith("#")||(line.StartsWith("**")&&line.EndsWith("**"));
                bool bullet=Regex.IsMatch(line,@"^([-*+•]|\d+[.)])\s+");
                if(bullet)line=Regex.Replace(line,@"^([-*+•]|\d+[.)])\s+","");
                string text=Plain(line);
                if(text.Length==0)continue;
                FrameworkElement row=Paragraph(text,heading);
                if(bullet){
                    var dot=Ui.Box(null,Ui.Accent,3);
                    dot.Width=dot.Height=5;dot.VerticalAlignment=VerticalAlignment.Top;
                    var grid=new DockPanel();
                    grid.Children.Add(dot.Margin(1,9,11));grid.Children.Add(row);row=grid;
                }
                panel.Children.Add(row.Margin(0,panel.Children.Count==0?0:heading?14:6,10,0));
            }
            if(panel.Children.Count==0)panel.Children.Add(Paragraph("新版本已发布，可在更新后继续使用当前布局。",false));
            return panel;
        }

        internal UpdateDialog(string current,Upgrade update){
            bool available=update!=null;
            Title="freeworker · 检查更新";
            Ui.WindowBase(this,Math.Min(496,SystemParameters.WorkArea.Width),300);
            SizeToContent=SizeToContent.Height;
            var logo=new Image{Source=Ui.Logo(),Width=34,Height=34};
            RenderOptions.SetBitmapScalingMode(logo,BitmapScalingMode.HighQuality);
            var title=Ui.Text(available?"发现新版本":"已是最新版本",20,Ui.Ink,true);
            string version="freeworker  "+current+(available?"    →    "+update.Version.ToString(3):"");
            var header=Ui.LineUp(logo.Margin(0,0,14),Ui.Mini("\uE711","关闭",Close),
                Ui.Col(title,Ui.Text(version,13,Ui.Muted).Margin(0,4)));
            header.Background=Brushes.Transparent;
            header.MouseLeftButtonDown+=delegate(object s,MouseButtonEventArgs e){
                if(e.LeftButton==MouseButtonState.Pressed&&!e.Handled)DragMove();
            };
            var content=Ui.Col(header);
            if(available){
                var scroll=new ScrollViewer{
                    Content=Description(update.Notes),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                    MaxHeight=Math.Max(92,Math.Min(316,SystemParameters.WorkArea.Height-300))};
                var box=Ui.Box(scroll,"White",10,16);
                box.BorderThickness=new Thickness(1);box.BorderBrush=Ui.B(Ui.Line);
                content.Children.Add(box.Margin(0,20,0,12));
                content.Children.Add(Ui.Text("更新后将自动重启，保留你的布局和偏好设置。",12,Ui.Muted));
                var skip=Ui.Btn("跳过此版本",()=>{Skip=true;Close();},"Transparent",Ui.Muted,"#E1EBE9",34,2);
                var later=Ui.Btn("稍后提醒",()=>{Remind=true;Close();},"#E2EBE9");
                var now=Ui.MainBtn("立即更新",()=>{Install=true;Close();});
                content.Children.Add(Ui.LineUp(skip,Ui.Row(later.Margin(0,0,9),now),new Grid()).Margin(0,20));
            }else{
                content.Children.Add(Ui.MainBtn("知道了",Close).Right().Margin(0,22));
            }
            KeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;Close();}};
            Content=Ui.Surface(content.Margin(24,22,24,22));
        }
    }
}
