using System;


namespace Freeworker
{
    // Only restore an icon layer that this session actually took over.
    internal sealed class DesktopMode
    {

        readonly Func<bool?> read;
        readonly Func<bool,bool> set;
        public bool Owns { get; private set; }
        public DesktopMode(Func<bool?> query,Func<bool,bool> apply)
        {
            read=query;set=apply;
        }
        public bool Activate()
        {
            if(Owns)return true;
            bool? visible=read();
            if(!visible.HasValue)return false;
            if(!visible.Value)return true;
            Owns=true;
            if(set(false))return true;
            Restore();
            return false;
        }
        public bool Restore()
        {
            if(!Owns)return true;
            if(!set(true))return false;
            Owns=false;

            return true;
        }
    }
}
