using System;
using System.IO;

namespace Freeworker
{
    // Only restore an icon layer that this session actually took over.
    internal sealed class DesktopMode
    {
        readonly string marker;
        readonly Func<bool?> read;
        readonly Func<bool,bool> set;
        public bool Owns { get; private set; }
        public DesktopMode(string folder,Func<bool?> query,Func<bool,bool> apply)
        {
            marker=Path.Combine(folder,"restore-desktop.flag");
            read=query;set=apply;
            Owns=File.Exists(marker);
        }
        public bool Activate()
        {
            if(Owns)return true;
            bool? visible=read();
            if(!visible.HasValue)return false;
            if(!visible.Value)return true;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(marker));
                File.WriteAllText(marker,"visible");
                Owns=true;
                if(set(false))return true;
            }catch(IOException){}catch(UnauthorizedAccessException){}
            Restore();
            return false;
        }
        public bool Restore()
        {
            if(!Owns)return true;
            if(!set(true))return false;
            Owns=false;
            try {File.Delete(marker);} catch(IOException){}catch(UnauthorizedAccessException){}
            return true;
        }
    }
}
