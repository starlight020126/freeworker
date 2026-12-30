using System;
using System.Linq;
using System.Threading.Tasks;

namespace Freeworker {
    internal sealed partial class Host {
        readonly bool asyncLayer;
        bool layerOwned, resyncLayer;
        Task<bool> layerJob;
        bool LayerLost {get{return layerJob==null&&layerOwned&&DesktopLayer.Lost;}}
        bool WantsLayer {get{return Data.OnlyZones&&!Data.Hidden&&Data.Zones.Any(z=>Items(z).Count>0);}}

        void SyncLayer(){
            if(layerJob!=null)resyncLayer=true;
            if(!WantsLayer){
                SetQuiet(false);
                soloActive=modeWarning=false;
                RestoreIcons();
            }else if(!soloActive&&!modeWarning&&layerJob==null)ChangeLayer(true,false);
        }
        public void RestoreIcons(bool silent=false){
            if(layerJob==null&&layerOwned)ChangeLayer(false,silent);
        }
        // One native operation at a time. Read the latest UI intent after completion,
        // so fast switches never race the recovery helper or one another.
        void ChangeLayer(bool activate,bool silent){
            Func<bool> change=()=>activate?desktop.Activate():desktop.Restore();
            if(!asyncLayer){LayerChanged(activate,change(),silent);return;}
            resyncLayer=false;
            layerJob=Task.Run(change);
            layerJob.ContinueWith(job=>Dispatcher.BeginInvoke(new Action(delegate{
                layerJob=null;
                if(Quitting)return;
                if(job.IsFaulted)Diag.Write("DesktopLayer.Worker",job.Exception);
                bool ok=!job.IsFaulted&&job.Result;
                LayerChanged(activate,ok,silent);
                if(ok&&resyncLayer)SyncLayer();
                SyncLoose();SyncDrawTimer();
            })));
        }
        void LayerChanged(bool activate,bool ok,bool silent){
            layerOwned=desktop.Owns;
            soloActive=activate&&ok;
            if(ok)return;
            Diag.Write(activate?"DesktopLayer.Activate":"DesktopLayer.Restore");
            if(activate&&WantsLayer){
                modeWarning=true;
                Info("暂时无法安全收起原桌面图标，已保留系统显示状态。可在偏好设置中重新开启「只显示分区」。");
            }else if(!activate&&!silent)Info("暂时无法恢复系统图标。请在桌面空白处右键，选择「查看 → 显示桌面图标」。");
        }
        // Only called after Application.Run returns, before releasing the single-instance mutex.
        internal void FinishLayer(){
            try{if(layerJob!=null)layerJob.Wait();}
            catch(AggregateException ex){Diag.Write("DesktopLayer.Exit",ex);}
            if(!desktop.Restore())Diag.Write("DesktopLayer.ExitRestore");
        }
    }
}
