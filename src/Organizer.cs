using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Freeworker
{
    // All operations here change a layout, never the files it refers to.
    internal static class Organizer
    {
        internal static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
        internal static bool Mirror(Zone z) { return !String.IsNullOrWhiteSpace(z.Folder); }
        internal static bool Sync(Layout layout, IList<string> desktop,bool add=true)
        {
            if(desktop==null)return false;
            var managed=new HashSet<string>(Paths);
            bool changed=layout.Managed.RemoveAll(p=>!managed.Add(p))>0;
            if(!layout.AutoSort&&layout.Rules.Count==0)return changed;
            var current=new HashSet<string>(desktop,Paths);
            var skipped=new HashSet<string>(layout.Excluded,Paths);
            var known=new HashSet<string>(Paths);
            foreach (var zone in layout.Zones.Where(z => !Mirror(z)))
            {
                if (layout.AutoSort && zone.Paths.RemoveAll(p => managed.Contains(p) && !current.Contains(p)) > 0) changed = true;
                known.UnionWith(zone.Paths);
            }
            if(layout.AutoSort){
                managed.IntersectWith(current);
                managed.IntersectWith(known);
                if(layout.Managed.RemoveAll(p=>!managed.Contains(p))>0)changed=true;
            }
            var groups=new SortedDictionary<int,List<string>>();
            foreach(var file in desktop.Distinct(Paths)){
                if(skipped.Contains(file)||known.Contains(file))continue;
                string id;
                Zone target=null;
                if(!SystemItems.Is(file)&&layout.Rules.TryGetValue(System.IO.Path.GetExtension(file).ToLowerInvariant(),out id))
                    target=layout.Zones.FirstOrDefault(z=>z.Id==id&&!Mirror(z));
                if(target==null&&(!add||!layout.AutoSort))continue;
                // Classify once, including directories whose name matches an extension rule.
                int category=DesktopScan.Category(file);
                if(target!=null&&category!=3){
                    target.Add(new[]{file});
                    if(managed.Add(file))layout.Managed.Add(file);
                    changed=true;
                }else if(add&&layout.AutoSort){
                    List<string> group;
                    if(!groups.TryGetValue(category,out group))groups.Add(category,group=new List<string>());
                    group.Add(file);
                }
            }
            foreach (var group in groups)
            {
                Zone z = layout.Zones.FirstOrDefault(a => !Mirror(a) && a.CategoryId == group.Key);
                if (z == null)
                {
                    z = new Zone { CategoryId = group.Key, Color = group.Key, Title = DesktopScan.Categories[group.Key] };
                    layout.Zones.Add(z);
                }
                var items = group.Value.OrderBy(p => DesktopScan.Label(p), StringComparer.CurrentCultureIgnoreCase).ToList();
                z.Add(items);
                layout.Managed.AddRange(items.Where(managed.Add));
                changed = true;
            }
            return changed;
        }
        internal static void Pin(Layout layout, Zone target, IEnumerable<string> entries)
        {
            if (Mirror(target)) return;
            var paths = new HashSet<string>(entries.Where(p => !String.IsNullOrWhiteSpace(p)), Paths);
            foreach (var z in layout.Zones)
                if (z != target && !Mirror(z)) z.Paths.RemoveAll(paths.Contains);
            layout.Managed.RemoveAll(paths.Contains);
            layout.Excluded.RemoveAll(paths.Contains);
            target.Add(paths);
        }
        internal static void Unpin(Layout layout, Zone zone, IEnumerable<string> entries)
        {
            if (Mirror(zone)) return;
            var paths = new HashSet<string>(entries, Paths);
            zone.Paths.RemoveAll(paths.Contains);
            layout.Managed.RemoveAll(paths.Contains);
            var excluded = new HashSet<string>(layout.Excluded, Paths);
            foreach (var path in paths) if (excluded.Add(path)) layout.Excluded.Add(path);
        }
        internal static void StopAuto(Layout layout)
        {
            layout.AutoSort = false;
            // Keep current groups, including the category used when auto sorting resumes.
        }
        const double ColumnGap=12, RowGap=4;
        internal static bool Arrange(Layout layout, Rect area)
        {
            int n = layout.Zones.Count;
            if (n == 0) return false;
            double margin = 22;
            double w = Math.Max(244, area.Width - margin * 2), h = Math.Max(160, area.Height - margin * 2);
            int maxCols = Math.Max(1, (int)((w + ColumnGap) / (244 + ColumnGap)));
            int maxRows = Math.Max(1, (int)((h + RowGap) / (160 + RowGap)));
            int rows = Math.Min(n, Math.Min(maxRows, Math.Max(1, (int)((h + RowGap) / (230 + RowGap)))));
            int cols = Math.Min(maxCols, (n + rows - 1) / rows);
            rows = Math.Min(maxRows, (n + cols - 1) / cols);
            double width = Math.Min(388, Math.Floor((w - ColumnGap * (cols - 1)) / cols));
            double height = Math.Min(n == 1 ? 400 : 328, Math.Floor((h - RowGap * (rows - 1)) / rows));
            for (int i = 0; i < n; i++)
            {
                var z = layout.Zones[i];
                z.Width = width; z.Height = height;
                int cell = i % (cols * rows);
                int overflow = i / (rows * cols);
                z.Left = area.Right - margin - width - (cell / rows) * (width + ColumnGap) - 14 * (overflow % 5);
                z.Top = area.Top + margin + (cell % rows) * (height + RowGap) + 14 * (overflow % 5);
                Clamp(z, new[] { area },layout.BarHeight);
            }
            return n > cols * rows;
        }
        public static void Place(Layout l, Zone z, Rect a)
        {
            double width = Math.Min(388, Math.Max(244, a.Width - 44));
            double height = Math.Min(280, Math.Max(160, a.Height - 44));
            if(z.CategoryId==5)
            {
                width=Math.Min(width,244);height=Math.Min(height,164);
                foreach(var sibling in l.Zones.Where(k=>k!=z).OrderByDescending(k=>k.Left).ThenBy(k=>k.Top))
                {
                    double left=sibling.Left-width-ColumnGap;
                    double top=sibling.Top;
                    var proposed=new Rect(left,top,width,height);
                    var pad=proposed;pad.Inflate(5,5);
                    if(a.Contains(proposed) && l.Zones.All(k=>k==z||!pad.IntersectsWith(new Rect(k.Left,k.Top,k.Width,k.Collapsed?l.BarHeight:k.Height))))
                    {
                        z.Left=left;z.Top=top;z.Width=width;z.Height=height;return;
                    }
                }
            }
            z.Width = width; z.Height = height;
            for (double x = a.Right - width - 22; x >= a.Left; x -= width + ColumnGap)
                for (double y = a.Top + 22; y + height <= a.Bottom; y += 24)
                {
                    var r = new Rect(x - 5, y - 5, width + 10, height + 10);
                    if (l.Zones.All(k => k == z || !r.IntersectsWith(new Rect(k.Left, k.Top, k.Width, k.Collapsed ? l.BarHeight : k.Height))))
                    { z.Left = x; z.Top = y; return; }
                }
            z.Left = a.Left + 34 + (l.Zones.Count * 29) % Math.Max(1, (int)(a.Width - width - 60));
            z.Top = a.Top + 34 + (l.Zones.Count * 33) % Math.Max(1, (int)(a.Height - height - 60));
            Clamp(z, new[] { a },l.BarHeight);
        }
        internal static void Clamp(Zone z, Rect[] screens,int bar=48)
        {
            if(screens==null||screens.Length==0)return;
            var r = new Rect(z.Left, z.Top, z.Width, z.Collapsed ? bar : z.Height);
            Rect a = screens.OrderByDescending(s => { var i = Rect.Intersect(s,r); return i.IsEmpty ? 0 : i.Width*i.Height; }).First();
            z.Width = Math.Min(Math.Max(244, z.Width), a.Width);
            z.Height = Math.Min(Math.Max(128, z.Height), a.Height);
            z.Left = Math.Max(a.Left, Math.Min(a.Right - z.Width, z.Left));
            z.Top = Math.Max(a.Top, Math.Min(a.Bottom - (z.Collapsed ? bar : z.Height), z.Top));
        }
    }
}
