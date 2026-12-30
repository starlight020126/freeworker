using System;
using System.Threading.Tasks;
using System.Windows;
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
                if(release==null&&!manual)return;
                if(!manual&&Data.SkipRelease==release.Version.ToString())return;
                var dialog=new UpdateDialog(Upgrade.Current.ToString(3),release);
                if(hub.IsVisible){dialog.Owner=hub;dialog.WindowStartupLocation=WindowStartupLocation.CenterOwner;}
                dialog.ShowDialog();
                if(release==null||Quitting)return;
                if(dialog.Skip){Data.SkipRelease=release.Version.ToString();Schedule();}
                else if(dialog.Remind){Data.SkipRelease=null;Schedule();}
                if(!dialog.Install)return;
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
