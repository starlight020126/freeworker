using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
namespace Freeworker {
    internal sealed partial class Host {
        internal Upgrade PendingUpgrade;
        bool checking;
        internal static bool Due(Layout data,string today){
            return data.AutoCheck&&data.CheckedDay!=today;
        }
        internal async void CheckVersion(bool manual){
            string day=DateTime.Today.ToString("yyyyMMdd");
            if(checking){if(manual)Info("正在检查或下载更新，请稍候。");return;}
            if(!manual&&!Due(Data,day))return;
            if(!manual){
                await Task.Delay(6000);
                if(Quitting||checking||!Due(Data,day))return;
            }
            checking=true;
            Upgrade release=null;
            try{
                Data.CheckedDay=day;Schedule();
                release=await Task.Run(()=>Upgrade.Latest());
                if(Quitting||(!manual&&!Data.AutoCheck))return;
                if(release==null){if(manual)Info("当前已是最新正式版 "+Upgrade.Current.ToString(3));return;}
                if(!manual&&Data.SkipRelease==release.Version.ToString())return;
                var dialog=new Window{Title="freeworker · 软件更新",Width=480,SizeToContent=SizeToContent.Height,
                    WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.NoResize,Background=Ui.B("#F7F8FC")};
                if(hub.IsVisible)dialog.Owner=hub;
                bool install=false;
                var notes=Ui.Text(release.Notes.Trim(),14,Ui.Ink);
                notes.TextWrapping=TextWrapping.Wrap;
                var scroll=new ScrollViewer{Content=notes,MaxHeight=215,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                var buttons=Ui.Row(Ui.Btn("跳过此版本",delegate{Data.SkipRelease=release.Version.ToString();Schedule();dialog.Close();}),
                    Ui.Btn("稍后提醒",delegate{Data.SkipRelease=null;Schedule();dialog.Close();}).Margin(6,0),
                    Ui.Btn("立即更新",delegate{install=true;dialog.Close();},Ui.Accent,"White",Ui.Accent));
                dialog.Content=Ui.Col(Ui.Text("发现新版本 "+release.Version,21,Ui.Ink,true),
                    Ui.Text("当前 "+Upgrade.Current.ToString(3)+"   ·   GitHub 正式版",13,Ui.Muted).Margin(0,6,0,14),
                    scroll,Ui.Text("校验通过后自动重启，保留布局与偏好设置。",13,Ui.Muted).Margin(0,18,0,12),buttons).Margin(22);
                dialog.ShowDialog();
                if(!install||Quitting)return;
                tray.Text="freeworker · 正在下载并校验 "+release.Version;
                tray.ShowBalloonTip(3000,"freeworker","正在下载更新，完成后将自动重启。",System.Windows.Forms.ToolTipIcon.Info);
                var exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
                await Task.Run(()=>release.Download(exe));
                if(Quitting){release.Discard();return;}
                Schedule();Flush();
                if(dirty){release.Discard();return;}
                PendingUpgrade=release;Quit();
            }catch(Exception ex){
                Diag.Write("Update.Check",ex);
                if(!Quitting&&(manual||release!=null))Info("更新未完成，当前版本可以继续使用。\n"+ex.Message+"\n请检查网络和程序目录写入权限，或从官网手动更新。");
            }finally{
                checking=false;
                if(!Quitting&&tray!=null)tray.Text="freeworker · 双击管理桌面分区";
            }
        }
    }
}
