using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
[assembly:AssemblyTitle("freeworker")]
[assembly:AssemblyDescription("桌面分区与文件夹整理")]
[assembly:AssemblyProduct("freeworker")]
[assembly:AssemblyVersion("2.0.2.0")]
[assembly:AssemblyFileVersion("2.0.2.0")]
namespace Freeworker
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if(args.Length==3 && args[0]=="--recover-layer")return DesktopLayer.Watch(args);
            string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"freeworker");
            try
            {
                bool first;
                Upgrade pending;int result;
                using(var mutex=new Mutex(true,@"Local\freeworker-54b99466a2d9",out first))
                using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\freeworker-show-54b99466a2d9"))
                {
                    if(!first){signal.Set();return 0;}
                    AppContext.SetSwitch("Switch.System.Windows.DoNotScaleForDpiChanges",false);
                    var app=new Host(root,signal);
                    try{result=app.Run();pending=app.PendingUpgrade;}
                    finally
                    {
                        if(app.HidingIcons)app.RestoreIcons(true);
                        mutex.ReleaseMutex();
                    }
                }
                if(pending!=null)pending.Install(Assembly.GetExecutingAssembly().Location);
                return result;
            }
            catch(Exception error)
            {
                try{Directory.CreateDirectory(root);File.WriteAllText(Path.Combine(root,"last-error.txt"),DateTime.Now+Environment.NewLine+error);}catch{}
                MessageBox.Show("freeworker 遇到错误。\n\n"+error.Message+"\n\n错误记录目录："+root,"freeworker",MessageBoxButton.OK,MessageBoxImage.Warning);
                return 1;
            }
        }
    }
}
