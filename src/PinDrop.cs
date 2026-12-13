using System;
using System.Windows;
using System.Linq;
using System.IO;
using System.Runtime.InteropServices;
namespace Freeworker
{
    // FileDrop is link/copy only. The Move effect applies exclusively to an active
    // internal drag and moves the reference between zones, never the source file.
    internal static class PinDrop
    {
        const string Format="freeworker.path";
        static string current;
        public static void Begin(FrameworkElement source,string path)
        {
            if(current!=null)return;
            try {
                current=path;
                DragDrop.DoDragDrop(source,new DataObject(Format,"pin"),DragDropEffects.Move);
            }
            catch(COMException){}
            finally { current=null; }
        }
        internal static DragDropEffects BinEffect(DragEventArgs e){
            if(SystemItems.Is(current)||(e.AllowedEffects&DragDropEffects.Move)==0)return DragDropEffects.None;
            return current!=null||e.Data.GetDataPresent(DataFormats.FileDrop,false)?DragDropEffects.Move:DragDropEffects.None;
        }
        internal static void ToBin(DragEventArgs e,Host host){
            e.Handled=true;e.Effects=DragDropEffects.None;
            try{
                if(BinEffect(e)==DragDropEffects.None)return;
                var paths=current!=null?new[]{current}:e.Data.GetData(DataFormats.FileDrop,false) as string[];
                if(paths==null||paths.Length==0)return;
                var copy=paths.Distinct(Organizer.Paths).ToArray();
                host.Dispatcher.BeginInvoke(new Action(()=>host.Recycle(copy)));
            }catch(COMException){}
        }
        internal static DragDropEffects Effect(DragEventArgs e,Zone z)
        {
            if(Organizer.Mirror(z))return DragDropEffects.None;
            if(current!=null)return DragDropEffects.Move;
            try {if(e.Data==null || !e.Data.GetDataPresent(DataFormats.FileDrop))return DragDropEffects.None;}
            catch(COMException){return DragDropEffects.None;}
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
                var files=current!=null?new[]{current}:e.Data.GetData(DataFormats.FileDrop) as string[];
                if(files==null || files.Length==0 || files.Any(f=>String.IsNullOrWhiteSpace(f)||(!SystemItems.Is(f)&&!Path.IsPathRooted(f))))return;
                host.Pin(z,files,before);e.Effects=effect;
            }
            catch(COMException){}
            catch(ArgumentException){}
        }
    }
}
