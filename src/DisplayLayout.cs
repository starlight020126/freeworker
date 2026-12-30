using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Freeworker {
    internal sealed partial class Host {
        readonly Dictionary<string,Dictionary<string,Rect>> displayPlans=new Dictionary<string,Dictionary<string,Rect>>();
        string displayKey;
        static string ScreenKey(Rect[] areas){return string.Join("|",areas.Select(a=>a.ToString(System.Globalization.CultureInfo.InvariantCulture)));}
        void AdjustDisplays(Rect[] areas,DisplayArea[] old=null){
            if(areas==null||areas.Length==0)return;
            string next=ScreenKey(areas);
            if(displayKey!=null&&displayKey!=next){
                if(displayPlans.Count>8)displayPlans.Clear();
                displayPlans[displayKey]=Data.Zones.ToDictionary(z=>z.Id,z=>new Rect(z.Left,z.Top,z.Width,z.Height));
                if(old!=null)foreach(var z in Data.Zones){
                    var before=old.FirstOrDefault(d=>d.Work.Contains(z.Left+z.Width/2,z.Top+Data.BarHeight/2));
                    if(before==null)continue;
                    var after=DisplayArea.All.FirstOrDefault(d=>d.Device==before.Device);
                    if(after==null)continue;
                    z.Left=after.Work.Left+(z.Left-before.Work.Left);
                    z.Top=after.Work.Top+(z.Top-before.Work.Top);
                }
                Dictionary<string,Rect> plan;
                if(displayPlans.TryGetValue(next,out plan))foreach(var z in Data.Zones){
                    Rect r;if(plan.TryGetValue(z.Id,out r)){z.Left=r.Left;z.Top=r.Top;z.Width=r.Width;z.Height=r.Height;}
                }
            }
            displayKey=next;
            foreach(var z in Data.Zones)Organizer.Clamp(z,areas,Data.BarHeight);
        }
    }
}
