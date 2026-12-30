using System;
using System.Windows;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
namespace Freeworker
{
    internal static class PinDrop
    {
        static string[] batch;
        internal static string[] Selection {get{return batch;}}
        internal static bool Internal {get{return batch!=null;}}
        internal static DataObject Payload(string[] files){
            var data=new DataObject("freeworker.path","pin");
            if(files.Length>0&&files.All(p=>!SystemItems.Is(p)&&Path.IsPathRooted(p)))
                data.SetData(DataFormats.FileDrop,files,false);
            return data;
        }
        // Outside freeworker the target may copy, never move the source.
        public static void Begin(FrameworkElement source,string[] selection)
        {
            if(Internal)return;
            try {
                batch=selection;
                DragDrop.DoDragDrop(source,Payload(selection),DragDropEffects.Copy);
            }
            catch(COMException err){Diag.Write("PinDrop",err);}
            finally {batch=null;}
        }
        internal static DragDropEffects BinEffect(DragEventArgs e){
            if(Internal)return batch.Any(SystemItems.Is)?DragDropEffects.None:DragDropEffects.Copy;
            return (e.AllowedEffects&DragDropEffects.Move)!=0&&e.Data.GetDataPresent(DataFormats.FileDrop,false)?DragDropEffects.Move:DragDropEffects.None;
        }
        internal static void ToBin(DragEventArgs e,Host host){
            e.Handled=true;e.Effects=DragDropEffects.None;
            try{
                if(BinEffect(e)==DragDropEffects.None)return;
                var paths=Internal?batch:e.Data.GetData(DataFormats.FileDrop,false) as string[];
                if(paths==null||paths.Length==0)return;
                var copy=paths.Distinct(Organizer.Paths).ToArray();
                host.Dispatcher.BeginInvoke(new Action(()=>host.Recycle(copy)));
            }catch(COMException err){Diag.Write("PinDrop",err);}
        }
        internal static DragDropEffects Effect(DragEventArgs e,Zone z)
        {
            if(Organizer.Mirror(z))return DragDropEffects.None;
            if(Internal)return DragDropEffects.Copy;
            try {if(e.Data==null || !e.Data.GetDataPresent(DataFormats.FileDrop))return DragDropEffects.None;}
            catch(COMException err){Diag.Write("PinDrop.Effect",err);return DragDropEffects.None;}
            if((e.AllowedEffects&DragDropEffects.Link)!=0)return DragDropEffects.Link;
            return e.AllowedEffects & DragDropEffects.Copy;
        }
        public static void Receive(DragEventArgs e,Host host,Zone z,string before=null)
        {
            e.Handled=true;e.Effects=DragDropEffects.None;
            try
            {
                var effect=Effect(e,z);
                if(effect==DragDropEffects.None)return;
                var files=Internal?batch:e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files==null || files.Length==0 || files.Any(f=>String.IsNullOrWhiteSpace(f)||(!SystemItems.Is(f)&&!Path.IsPathRooted(f))))return;
                host.Pin(z,files,before);e.Effects=effect;
            }
            catch(COMException err){Diag.Write("PinDrop",err);}
            catch(ArgumentException err){Diag.Write("PinDrop",err);}
        }
    }
}
